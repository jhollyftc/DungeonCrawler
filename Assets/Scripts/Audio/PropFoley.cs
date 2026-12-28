using UnityEngine;
using UnityEngine.Audio;

namespace DungeonGen
{
    // One shared bank per material. Variations never consume gameplay RNG.
    internal sealed class WorldCue
    {
        static readonly System.Random random = new();
        readonly string path;
        readonly AudioClip[] clips;
        int previous = -1;

        internal WorldCue(string name, int count = 3)
        {
            path = "WorldFoley/" + name;
            clips = new AudioClip[count];
        }

        internal AudioClip Pick()
        {
            int i = random.Next(clips.Length);
            if (previous == i) i = (i + 1) % clips.Length;
            previous = i;
            if (!clips[i]) clips[i] = Resources.Load<AudioClip>(path + (i + 1));
            return clips[i];
        }

        internal void Play(Vector3 point, float gain, float pitch = 1, AudioMixerGroup group = null)
        {
            if (!AudioCull.TooFar(point, 18))
                OneShotAudioPool.Play(Pick(), point, gain, pitch, group, AudioSpatial.Default);
        }

        internal static readonly WorldCue Latch = new("Unlock"), Stop = new("OakStop"),
            Gate = new("GateRelease"), Scree = new("Scree");
    }

    [DisallowMultipleComponent]
    internal sealed class PropFoley : MonoBehaviour
    {
        internal enum Kind { Silent, Furniture, Bowl, Cup, Chalice, Grate, Gem, Tome, Shield, Bone }
        static readonly WorldCue wood = new("WoodDrop"), bowl = new("Bowl"), cup = new("Cup"),
            chalice = new("Chalice"), scrape = new("Skid"), bars = new("DragBars");
        Rigidbody body;
        WorldCue drop, slide;
        float nextImpact, nextSlide;
        static float lastSmall, lastScrape;
        bool small, hasImpact;
        float tone=1;

        internal static void Attach(Rigidbody body, Kind kind)
        {
            if (kind == Kind.Silent || body.TryGetComponent<PropFoley>(out _)) return;
            var sound = body.gameObject.AddComponent<PropFoley>();
            sound.body = body;
            sound.slide = kind == Kind.Grate ? bars : kind == Kind.Furniture ? scrape : null;
            sound.small = sound.slide == null;
            sound.tone=kind switch {Kind.Gem=>1.46f, Kind.Tome=>1.18f,Kind.Shield=>1.17f,Kind.Bone=>.88f,_=>1};
            sound.drop = kind switch {
                Kind.Bowl => bowl, Kind.Cup => cup, Kind.Chalice => chalice,
                Kind.Gem => chalice, Kind.Shield => bars, Kind.Bone => bowl,
                Kind.Grate => WorldCue.Gate, _ => wood
            };
            // Heavy props already own a speed-sensitive impact source.
            sound.hasImpact = body.TryGetComponent<ImpactAudio>(out _);
            sound.nextImpact = Time.time + .18f;
        }

        internal void Lift()
        {
            (small ? drop : slide).Play(body.worldCenterOfMass, small ? .11f : .16f, 1.14f);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (hit.contactCount == 0) return;
            var contact = hit.GetContact(0);
            float speed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, contact.normal));
            if (speed < .72f) return;
            float now = Time.time;
            nextSlide = now + .16f;
            if (hasImpact || drop == null) return;
            if(body.TryGetComponent<DestructibleProp>(out var breakable) && breakable.BrittleImpact(contact.point,speed))return;
            if(now<nextImpact && speed<4)return;
            float force = Mathf.InverseLerp(.72f, 6, speed);
            // The listener's audio cull radius must never silence a decoy for nearby guards.
            if (speed >= 2f)
            {
                NoiseBus.Emit(contact.point, Mathf.Lerp(.22f,.87f,force), transform,
                    Faction.Neutral,NoiseKind.Distraction);
                nextImpact = now + .18f;
            }
            if (AudioCull.TooFar(contact.point, 10)) return;
            // A whole place setting can fall on a single physics tick.
            if (small && now >= lastSmall && now - lastSmall < .055f) return;
            if (small) lastSmall = now;
            nextImpact = now + .18f;
            drop.Play(contact.point, Mathf.Lerp(.09f, small ? .32f : .59f, force), (1.09f - .19f * force)*tone);
        }

        void OnCollisionStay(Collision hit)
        {
            float now = Time.time;
            if (slide == null || now < nextSlide || body.isKinematic ||
                (now >= lastScrape && now - lastScrape < .13f) || hit.contactCount == 0 ||
                AudioCull.TooFar(transform, 9)) return;
            var c = hit.GetContact(0);
            if (c.normal.y < .59f) return;
            // Slip at the contact patch excludes a rolling barrel and airborne props.
            Vector3 velocity = body.GetPointVelocity(c.point);
            if (hit.rigidbody) velocity -= hit.rigidbody.GetPointVelocity(c.point);
            float speed = Vector3.ProjectOnPlane(velocity, c.normal).magnitude;
            if (speed < .32f) return;
            float force = Mathf.InverseLerp(.32f, 2.5f, speed);
            nextSlide = now + Mathf.Lerp(.64f, .46f, force);
            lastScrape = now;
            slide.Play(c.point, .13f + .23f * force, .87f + .26f * force);
        }
    }
}
