using UnityEngine;

namespace DungeonGen
{
    // Visual attention only. The brain still owns facing, travel and target memory.
    internal sealed class SlimeAttention
    {
        enum Cue { None, Inspect, Neighbour, Listen, Spot }
        public struct Pose
        {
            public Vector2 lean, direction;
            public float lift, focus, reach;
        }

        readonly NpcPerception senses;
        readonly Transform root;
        readonly Collider[] nearby = new Collider[12];
        readonly int layers = LayerMask.GetMask("NPC", "Props", "Destructible");
        readonly float curiosity, side;
        public readonly float Rhythm;
        Cue cue;
        Vector3 point;
        Collider watched, last;
        float began, nextScan, nextLook, nextListen, nextSpot, forget, strength;
        Pose pose;

        public SlimeAttention(NpcPerception senses, int id)
        {
            this.senses = senses;
            root = senses.transform;
            // Mix the instance id locally without advancing dungeon generation RNG.
            uint seed = unchecked((uint)id * 2654435761u);
            curiosity = (seed & 255)/255f;
            side = (seed & 256) == 0 ? -1 : 1;
            Rhythm = 0.93f + 0.14f*((seed >> 9) & 255)/255f;
            nextScan = Time.time + 0.4f*curiosity;
        }

        public void Enable()
        {
            senses.OnHeard += Hear;
            senses.OnSpotted += Spot;
        }

        public void Disable()
        {
            senses.OnHeard -= Hear;
            senses.OnSpotted -= Spot;
            cue = Cue.None;
            watched = last = null;
            pose = default;
        }

        void Begin(Cue kind, Vector3 location, float amount)
        {
            began = Time.time;
            cue = kind;
            point = location;
            strength = amount;
            nextLook = began + (kind == Cue.Spot ? 1.25f : 4.8f - 1.8f*curiosity);
        }

        void Hear(NoiseEvent noise)
        {
            if (senses.SeesTarget || Time.time < nextListen) return;
            nextListen = Time.time + 1.5f;
            Begin(Cue.Listen, noise.position, Mathf.Lerp(0.64f,1,noise.loudness));
        }

        void Spot(Transform target)
        {
            if (Time.time < nextSpot) return;
            nextSpot = Time.time + 2.5f;
            Begin(Cue.Spot, target.position, 1);
        }

        bool Visible(Collider c)
        {
            if (!c || !c.enabled || !c.gameObject.activeInHierarchy) return false;
            Vector3 eye = root.position + Vector3.up*senses.eyeHeight;
            // End just short of the surface. Props and walls may share a dungeon root.
            Vector3 surface = Vector3.MoveTowards(c.ClosestPoint(eye),eye,0.02f);
            return (surface-eye).sqrMagnitude < 9 && senses.CanSee(surface,null);
        }

        void Scan()
        {
            nextScan = Time.time + 0.34f;
            if (cue == Cue.Inspect || cue == Cue.Neighbour)
            {
                if (Visible(watched)) point = watched.bounds.center;
                else cue = Cue.None;
                return;
            }
            if (Time.time < nextLook) return;
            Vector3 origin = root.position;
            int count = Physics.OverlapSphereNonAlloc(origin, 2.35f, nearby, layers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Collider choice = null;
            for (int i=0; i<count; ++i)
            {
                Collider c = nearby[i];
                if (c.transform.IsChildOf(root) || (c == last && Time.time < forget)) continue;
                float range = (c.bounds.center-origin).sqrMagnitude;
                if (range >= best || !Visible(c)) continue;
                best = range;
                choice = c;
            }
            if (!choice) return;
            last = watched = choice;
            forget = Time.time + 12;
            Begin(choice.GetComponentInParent<NpcLocomotion>() ? Cue.Neighbour : Cue.Inspect,
                choice.bounds.center,0.8f + 0.3f*curiosity);
        }

        static float Ease(float start, float end, float t) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        public Pose Evaluate(NpcBrain brain, bool busy)
        {
            bool calm = !senses.SeesTarget && !brain.IsAlerted && !brain.IsInvestigating;
            if (busy || (!calm && (cue == Cue.Inspect || cue == Cue.Neighbour))) cue = Cue.None;
            if (!busy && calm && Time.time >= nextScan && NpcPerception.SightEnabled) Scan();

            float t = (Time.time-began)*Rhythm;
            Pose goal = default;
            if (cue != Cue.None)
            {
                Vector3 local = root.InverseTransformDirection(point-root.position);
                Vector2 towards = new Vector2(local.x,local.z).normalized;
                float duration, lean, lift, reach;
                switch (cue)
                {
                    case Cue.Inspect:
                        // Lower the eyes, then feel the ground with the near edge.
                        duration = 2.1f;
                        float tap = Ease(0.46f,0.83f,t)*(1-Ease(1.2f,1.78f,t));
                        lean = 22 + 14*tap;
                        lift = -0.11f - 0.14f*tap;
                        reach = 0.45f*tap;
                        break;
                    case Cue.Neighbour:
                        duration = 1.65f;
                        float peek = Ease(0.5f-0.35f*curiosity,1.05f-0.42f*curiosity,t);
                        lean = Mathf.Lerp(-38+19*curiosity,12+16*curiosity,peek);
                        lift = Mathf.Lerp(-0.32f+0.16f*curiosity,0.21f,peek);
                        reach = -0.22f*(1-peek);
                        break;
                    case Cue.Listen:
                        duration = 1.42f;
                        float listen = Ease(0.26f,0.70f,t);
                        float flinch = (1-curiosity)*(1-listen);
                        lean = 32 - 56*flinch;
                        lift = 0.25f - 0.56f*flinch + 0.055f*Mathf.Sin(t*10);
                        reach = 0.16f - 0.32f*flinch;
                        break;
                    default:
                        duration = 0.84f;
                        float ready = Ease(0.21f,0.49f,t);
                        lean = Mathf.Lerp(-24,28,ready);
                        lift = Mathf.Lerp(0.39f,-0.22f,ready);
                        reach = 0.16f*ready;
                        break;
                }
                float weight = strength*(1-Ease(duration*0.67f,duration,t));
                goal.focus = Mathf.Clamp01(weight);
                goal.lean = towards*(lean*weight);
                goal.lift = lift*weight;
                goal.direction = towards;
                goal.reach = reach*weight;
                if (t >= duration) cue = Cue.None;
            }
            else if (!busy && brain.IsSearching)
            {
                float sweep = Mathf.Sin(Time.time*Rhythm*4.2f);
                goal.lean = new Vector2(side*16*sweep,6);
                goal.lift = -0.14f*Mathf.Abs(sweep);
                goal.focus = 0.8f;
            }
            float k = 1-Mathf.Exp(-Time.deltaTime*(cue == Cue.Spot ? 24 : 12));
            pose.lean = Vector2.Lerp(pose.lean,goal.lean,k);
            pose.direction = Vector2.Lerp(pose.direction,goal.direction,k);
            pose.reach = Mathf.Lerp(pose.reach,goal.reach,k);
            pose.lift = Mathf.Lerp(pose.lift,goal.lift,k);
            pose.focus = Mathf.Lerp(pose.focus,goal.focus,k);
            return pose;
        }
    }
}
