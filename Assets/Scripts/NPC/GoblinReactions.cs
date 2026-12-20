using UnityEngine;
using Pose = DungeonGen.GoblinCombat.Pose;

namespace DungeonGen
{
    // The locomotion controller owns travel. This layer shifts weight inside
    // the stance, then lets the normal gait take over as the feet start moving.
    internal sealed class GoblinReactions
    {
        float start, duration, lateral, forward, side, strength, high, compression;
        bool fatal, buckle;
        Pose previous;
        int majorFrame = -1;

        public float Begin(Transform root, DamageInfo hit, float healthMax, Pose from, bool major, bool dying)
        {
            // Poise and damage can arrive in either order on the same frame.
            if (!dying && !major && majorFrame == Time.frameCount) return duration;
            if (major) majorFrame = Time.frameCount;
            previous = from;
            start = Time.time;
            fatal = dying;
            compression = hit.DownwardStrike;
            Vector3 local = root.InverseTransformDirection(hit.direction);
            Vector2 away = new Vector2(local.x, local.z);
            if (away.sqrMagnitude < 0.01f) away = Vector2.down;
            away.Normalize();
            lateral = away.x;
            forward = away.y;
            Vector3 contact = root.InverseTransformPoint(hit.point);
            side = Mathf.Abs(lateral) > 0.24f ? Mathf.Sign(lateral) : Mathf.Sign(-contact.x);
            // A centred thrust drives the torso back without the full twist
            // of a cut. Preserve the side for choosing the recovery foot.
            if (!fatal && hit.type == DamageType.Melee)
                side *= Mathf.Lerp(.22f, 1, Mathf.Clamp01(Mathf.Abs(lateral) + Mathf.Abs(contact.x)*3));
            high = hit.point == Vector3.zero ? 0.5f : Mathf.InverseLerp(0.53f, 1.04f, contact.y);
            strength = major || fatal ? 1f : Mathf.Clamp01(Mathf.Max(
                Mathf.InverseLerp(1.5f, 7f, hit.impulse),
                Mathf.InverseLerp(0.1f, 0.46f, hit.amount / Mathf.Max(1f, healthMax))));
            buckle = fatal && (compression > .6f || forward < -0.65f && (high < 0.55f || hit.impulse < 4f));
            duration = fatal ? (buckle ? 0.36f : 0.22f) : Mathf.Lerp(0.42f, 0.94f, strength);
            return duration;
        }

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        public Pose Sample(Pose normal)
        {
            float t = Time.time - start;
            if (duration <= 0f || (!fatal && t >= duration)) return normal;
            float u = Mathf.Clamp01(t / duration);
            float attack = Ease(0, fatal ? 0.105f : 0.082f, t);
            float recoil = 1f - Ease(0.10f, 0.54f, u);
            float sink = Ease(0.10f, 0.48f, u);
            float heavy = 0.40f + 0.60f * strength;
            float lean = fatal && !buckle ? 1f : recoil;
            float fold = buckle ? Ease(0.21f, 1, u) : sink;
            float drop = buckle ? 0.174f * fold : heavy * (0.025f + (fatal ? 0.026f : 0.112f) * sink);
            float pitch = 9 + (forward * 41 * lean + 21 * fold) * heavy;
            float roll = -side * heavy * (8 + 14 * lean) - 13 * lateral * lean;
            if (fatal && !buckle)
            {
                pitch = 4 + forward * (36 + 14 * u);
                roll -= lateral * 14 * u;
            }
            if (buckle) pitch += 18 * fold;
            float crush = compression * heavy * lean;
            drop += .063f * crush;
            pitch += 32 * crush;
            roll *= 1 - .6f * crush;
            float spread = lean * heavy;
            var p = new Pose(drop, pitch, side * (14 + 24 * high) * heavy * lean, roll,
                new Vector3(0.20f + 0.12f * spread, 0.075f * spread - 0.055f, 0.15f),
                new Vector3(0.76f, 0.25f + 0.46f * spread, 0.64f),
                new Vector3(-0.14f - 0.19f * spread, -0.105f + 0.16f * high * spread, 0.21f - 0.15f * spread));
            p.shift = new Vector3(side * 0.084f, 0, forward * 0.094f) * heavy;
            if (fatal && !buckle)
                p.shift += new Vector3(lateral, 0, forward) * (0.12f * u);
            p.headPitch = heavy * (forward * 19 * lean + 22 * fold) + 19 * crush;
            p.headRoll = -side * 13 * heavy * lean;
            float step = Ease(0.048f, 0.26f, t) * (fatal ? 1 : 1 - Ease(0.57f, 1, u));
            Vector3 catchFoot = new Vector3(side * 0.124f * step, 0.075f * Mathf.Sin(Mathf.PI * step),
                forward * 0.19f * step) * strength;
            if (side > 0) p.step = catchFoot;
            else p.leftStep = catchFoot;
            if (attack < 1f) return Blend(previous, p, attack);
            return fatal ? p : Blend(p, normal, Ease(0.44f, 1, u));
        }

        // Blend from the interrupted pose, including any planted combat step.
        static Pose Blend(Pose a, Pose b, float t)
        {
            float weight = Mathf.Lerp(a.amount, b.amount, t);
            float f = weight > 0 ? t * b.amount / weight : t;
            var p = new Pose(Mathf.Lerp(a.drop,b.drop,f), Mathf.Lerp(a.pitch,b.pitch,f),
                Mathf.Lerp(a.twist,b.twist,f), Mathf.Lerp(a.roll,b.roll,f),
                Vector3.Lerp(a.wrist,b.wrist,f), Vector3.Lerp(a.shaft,b.shaft,f),
                Vector3.Lerp(a.offHand,b.offHand,f));
            p.amount = weight;
            p.shift = Vector3.Lerp(a.shift,b.shift,f);
            p.armLag = Mathf.Lerp(a.armLag,b.armLag,t);
            p.step = Vector3.Lerp(a.step,b.step,t);
            p.leftStep = Vector3.Lerp(a.leftStep,b.leftStep,t);
            p.headPitch = Mathf.Lerp(a.headPitch,b.headPitch,t);
            p.headYaw = Mathf.Lerp(a.headYaw,b.headYaw,t);
            p.headRoll = Mathf.Lerp(a.headRoll,b.headRoll,t);
            return p;
        }
    }
}
