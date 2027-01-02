using UnityEngine;
using Pose = DungeonGen.GoblinCombat.Pose;

namespace DungeonGen
{
    // The locomotion controller owns travel. This layer shifts weight inside
    // the stance, then lets the normal gait take over as the feet start moving.
    internal sealed class GoblinReactions
    {
        float start, duration, lateral, forward, side, strength, high, compression;
        bool fatal;
        enum Fall { Front, Rear, Left, Right, Overhead }
        Fall fall;
        enum Recovery { Stagger, Fold, Reel }
        Recovery recovery;

        // Each direction cycles through all three attempts to recover balance.
        // Keep this stream separate from equipment and loot rolls.
        static readonly System.Random rolls = new System.Random();
        static readonly int[] remaining = new int[5], last = new int[5];
        static Recovery NextRecovery(Fall direction)
        {
            int i = (int)direction;
            int choices = remaining[i];
            if (choices == 0) choices = 7 & ~last[i];
            int pick = rolls.Next(3);
            while ((choices & (1 << pick)) == 0) pick = rolls.Next(3);
            last[i] = 1 << pick;
            remaining[i] = (remaining[i] == 0 ? 7 : remaining[i]) & ~last[i];
            return (Recovery)pick;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal string Variation => recovery.ToString();
#endif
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
            duration = Mathf.Lerp(.42f, .94f, strength);
            if (fatal)
            {
                // Names refer to the attacker's side. Travel points away from it.
                fall = compression > .6f ? Fall.Overhead :
                    Mathf.Abs(lateral) > Mathf.Abs(forward) ? (lateral > 0 ? Fall.Left : Fall.Right) :
                    forward > 0 ? Fall.Rear : Fall.Front;
                recovery = NextRecovery(fall);
                duration = fall == Fall.Overhead ? .44f : fall == Fall.Front ? .37f : .33f;
                duration += recovery == Recovery.Fold ? .045f : recovery == Recovery.Reel ? -.035f : 0;
            }
            return duration;
        }

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        public Pose Sample(Pose normal)
        {
            float t = Time.time - start;
            if (duration <= 0f || (!fatal && t >= duration)) return normal;
            float u = Mathf.Clamp01(t / duration);
            if (fatal) return Collapse(u);
            float attack = Ease(0, 0.082f, t);
            float recoil = 1f - Ease(0.10f, 0.54f, u);
            float sink = Ease(0.10f, 0.48f, u);
            float heavy = 0.40f + 0.60f * strength;
            float lean = recoil;
            float fold = sink;
            float drop = heavy * (0.025f + 0.112f * sink);
            float pitch = 9 + (forward * 41 * lean + 21 * fold) * heavy;
            float roll = -side * heavy * (8 + 14 * lean) - 13 * lateral * lean;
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
            p.headPitch = heavy * (forward * 19 * lean + 22 * fold) + 19 * crush;
            p.headRoll = -side * 13 * heavy * lean;
            float step = Ease(0.048f, 0.26f, t) * (1 - Ease(0.57f, 1, u));
            Vector3 catchFoot = new Vector3(side * 0.124f * step, 0.075f * Mathf.Sin(Mathf.PI * step),
                forward * 0.19f * step) * strength;
            if (side > 0) p.step = catchFoot;
            else p.leftStep = catchFoot;
            if (attack < 1f) return Blend(previous, p, attack);
            return Blend(p, normal, Ease(0.44f, 1, u));
        }

        Pose Collapse(float u)
        {
            // Impact, failed recovery, then release while the hips are still moving.
            float reach = Ease(.16f, .92f, u);
            float tip = u * u;
            float lift = .09f * Mathf.Sin(Mathf.PI * reach);
            Pose p;
            switch (fall)
            {
                case Fall.Front:
                    // One hand to the wound, the other thrown back.
                    p = new Pose(.03f + .09f*tip, -19 - 35*tip, 17*reach, 9*reach,
                        new Vector3(-.17f, -.12f, .17f), Vector3.right,
                        new Vector3(-.28f, .14f, .16f - .34f*reach));
                    p.shift = new Vector3(-.04f, 0, -.06f - .14f*tip);
                    p.leftStep = new Vector3(-.08f*reach, lift, -.21f*reach);
                    p.headPitch = -24 + 36*tip;
                    break;
                case Fall.Rear:
                    // Stumble onto the lead foot and brace for impact.
                    p = new Pose(.03f + .105f*tip, 24 + 40*tip, -14*reach, -12*reach,
                        new Vector3(.13f, -.28f, .24f), Vector3.forward,
                        new Vector3(-.14f, -.21f + .23f*reach, .32f));
                    p.shift = new Vector3(.04f, 0, .06f + .16f*tip);
                    p.step = new Vector3(.035f, lift, .22f*reach);
                    p.leftStep = new Vector3(0, .11f*tip, -.10f*reach);
                    p.headPitch = 18 + 14*reach;
                    break;
                case Fall.Overhead:
                    p = new Pose(.08f + .14f*reach, 36 + 31*tip, 18, 17*tip,
                        new Vector3(-.09f, .20f - .43f*reach, .22f), Vector3.down,
                        new Vector3(-.12f, -.36f, .07f));
                    p.shift = new Vector3(-.10f*tip, 0, -.07f + .16f*tip);
                    p.step = new Vector3(.09f, lift, -.24f*reach);
                    p.headPitch = 38;
                    break;
                default:
                    float sign = fall == Fall.Left ? 1 : -1;
                    var lead = new Vector3(sign*.31f, -.19f*reach, -.11f);
                    var trail = new Vector3(sign*.18f, .12f, .26f);
                    p = new Pose(.035f + .10f*tip, 8 + 12*reach, sign*(17 + 31*reach),
                        -sign*(19 + 34*tip), sign > 0 ? lead : trail, Vector3.forward, sign > 0 ? trail : lead);
                    p.shift = new Vector3(sign*(.05f + .15f*tip), 0, -.05f*reach);
                    var drag = new Vector3(sign*.14f*reach, lift, .18f*reach);
                    if (sign > 0) p.leftStep = drag;
                    else p.step = drag;
                    p.headRoll = -sign*24;
                    p.headYaw = -sign*18;
                    break;
            }
            // Preserve the initial impact, then change the supporting leg,
            // rotation and arm paths together before physics takes over.
            float turn = fall == Fall.Left ? 1 : fall == Fall.Right ? -1 : 0;
            if (recovery == Recovery.Fold)
            {
                float side = turn != 0 ? turn : 1;
                p.drop = Mathf.Lerp(p.drop, .21f, reach);
                p.pitch += (fall == Fall.Front ? 44 : 15) * reach;
                p.twist -= side * 46 * reach;
                p.roll -= side * (turn == 0 ? 24 : 4) * reach;
                p.shift += new Vector3(.085f * side, 0, .04f) * tip;
                p.step = new Vector3(.09f * reach, lift, -.19f * reach);
                p.leftStep = new Vector3(-.07f, 0, .12f) * reach;
                p.wrist = Vector3.Lerp(p.wrist, new Vector3(.15f, -.34f, .08f), reach);
                p.offHand = Vector3.Lerp(p.offHand, new Vector3(.18f, -.14f, .19f), reach);
                p.headPitch += 18 * reach;
                if (turn != 0)
                {
                    // Keep the lower arm clear of the knee on the falling side.
                    var brace = new Vector3(turn*.22f, -.08f, .19f);
                    var tuck = new Vector3(turn*.10f, -.14f, .21f);
                    p.wrist = Vector3.Lerp(p.wrist, turn>0 ? brace : tuck, reach);
                    p.offHand = Vector3.Lerp(p.offHand, turn<0 ? brace : tuck, reach);
                    p.drop -= .055f*reach;
                    p.roll += turn*12*reach;
                }
                if (fall == Fall.Rear)
                {
                    // Brace ahead of the shoulder before the body reaches the
                    // floor. A straight arm below the ribs traps the forearm.
                    p.pitch -= 29 * reach;
                    p.drop -= .075f * reach;
                    p.wrist = Vector3.Lerp(p.wrist, new Vector3(.17f, -.09f, .235f), reach);
                    p.offHand = Vector3.Lerp(p.offHand, new Vector3(-.09f, -.16f, .21f), reach);
                }
            }
            else if (recovery == Recovery.Reel)
            {
                float side = turn != 0 ? turn : -1;
                p.drop *= 1 - .40f * reach;
                p.pitch -= (fall == Fall.Overhead ? 57 : 27) * reach;
                p.twist += side * 35 * reach;
                p.roll -= side * 17 * reach;
                p.shift += new Vector3(.09f * side, 0, -.07f) * tip;
                p.leftStep = new Vector3(-.19f * reach, lift + .09f * tip, .13f * reach);
                p.step = new Vector3(.04f, 0, -.11f) * reach;
                p.wrist = Vector3.Lerp(p.wrist, new Vector3(.31f, .21f, .07f), reach);
                p.offHand = Vector3.Lerp(p.offHand, new Vector3(-.32f, -.13f, -.14f), reach);
                p.headPitch -= 19 * reach;
            }
            // Keep the shins below the pelvis and reach past the knees.
            p.drop = Mathf.Min(p.drop, .135f);
            p.pitch = Mathf.Clamp(p.pitch, -58, 58);
            p.headPitch = Mathf.Clamp(p.headPitch,-20,22);
            p.wrist.x = Mathf.Max(p.wrist.x, .08f);
            p.offHand.x = Mathf.Min(p.offHand.x, -.08f);
            return Blend(previous, p, Ease(0, .29f, u));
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
