using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        // Shared bounded history keeps simultaneous attacks independent and
        // leaves the fading ends in world space when the attacker turns.
        struct ClawMark
        {
            public Vector3 prior, from, to, spread;
            public float born, strength, duration;
        }
        struct Fleck
        {
            public Vector3 origin, velocity;
            public float born, life, radius;
            public bool wet;
        }
        readonly ClawMark[] claws = new ClawMark[192];
        readonly Fleck[] flecks = new Fleck[96];
        int clawCursor, fleckCursor;

        void SweepClaws(Vector3 prior, Vector3 from, Vector3 to, Vector3 spread, float intensity)
        {
            if ((eye-to).sqrMagnitude > 64) return;
            Vector3 motion = to-from;
            float length = motion.magnitude;
            if (length > .7f || length < .0001f) return;
            float strength = intensity * Clamp01(length / (Time.deltaTime * 2.6f));
            if (strength < .035f) return;
            claws[clawCursor++ % claws.Length] = new ClawMark {
                prior=prior, from=from, to=to, spread=spread, strength=strength, duration=Time.deltaTime, born=Time.time
            };
            // Emit by distance so a high frame rate doesn't add extra dust.
            if (Sample() < length * strength * 6)
                ThrowFleck(to + (Sample()*2-1)*spread, motion.normalized*.55f, false);
        }

        void SnapDroplets(Vector3 mouth, Vector3 forward)
        {
            if ((eye-mouth).sqrMagnitude > 64) return;
            for (int i=0; i<9; i++)
                ThrowFleck(mouth, forward*(.25f+Sample()*.78f), true);
        }

        void ThrowFleck(Vector3 origin, Vector3 drift, bool wet)
        {
            flecks[fleckCursor++ % flecks.Length] = new Fleck {
                origin=origin, velocity=drift+Radial(Sample()*2*PI)*.75f+Y*(Sample()*1.35f-.28f),
                born=Time.time, life=(wet ? .22f : .095f)+Sample()*.105f,
                radius=.003f+Sample()*.004f, wet=wet
            };
        }

        void DrawClawBand(Vector3 from, Vector3 to, Vector3 spread, float fade)
        {
            for (int finger=-1; finger<=1; finger++)
            {
                Vector3 delta = spread*finger;
                Vector3 a = from+delta, b = to+delta;
                float opacity = fade*(finger==0 ? .82f : .58f);
                float width = .0048f*Sqrt(fade);
                Line(a,b,width*2.7f,new Color(.88f,.61f,.37f,opacity*.18f));
                Line(a,b,width,new Color(1.45f,1.17f,.83f,opacity));
            }
        }

        void DrawKoboldStrikes(float now)
        {
            const float life = .127f;
            foreach (var cut in claws)
            {
                float age = now-cut.born;
                if (cut.strength<=0 || age>=life) continue;
                // Quadratic sections meet at the midpoint between consecutive
                // poses with matching tangents, even at coarse frame rates.
                Vector3 start = (cut.prior+cut.from)*.5f;
                Vector3 end = (cut.from+cut.to)*.5f;
                int slices = Clamp(CeilToInt((end-start).magnitude/.04f),1,6);
                Vector3 a = start;
                for (int j=1; j<=slices; j++)
                {
                    float u = (float)j/slices;
                    Vector3 b = (1-u)*(1-u)*start + 2*u*(1-u)*cut.from + u*u*end;
                    float fade = Clamp01(1-(age+(1-u)*cut.duration)/life)*cut.strength;
                    if (fade>.01f) DrawClawBand(a,b,cut.spread,fade);
                    a=b;
                }
                if (age==0) DrawClawBand(end,cut.to,cut.spread,cut.strength*.78f);
            }
            foreach (var f in flecks)
            {
                float t = now-f.born;
                if (t>=f.life) continue;
                float fade = 1-t/f.life;
                Vector3 p = f.origin+f.velocity*t-Y*(4.9f*t*t);
                Vector3 tail = p-(f.velocity-Y*(9.8f*t))*.014f;
                var tint = f.wet ? new Color(.76f,.91f,1,.82f*fade) : new Color(1,.78f,.54f,.64f*fade);
                Line(p,tail,f.radius*fade,tint,.15f);
                Glow(p,f.radius*1.6f,tint);
            }
        }
    }
}
