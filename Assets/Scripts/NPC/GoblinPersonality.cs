using UnityEngine;
using Pose = DungeonGen.GoblinCombat.Pose;

namespace DungeonGen
{
    public enum GoblinDisposition { Varied, Aggressive, Cowardly, Cunning, Reckless }

    // Per-instance policy and short social gestures. The brain still owns paths,
    // perception and attack permission. Gestures never start a melee swing.
    internal sealed class GoblinPersonality
    {
        public enum Gesture { None, Signal, Taunt, Fear, Victory }

        readonly GoblinDisposition rolled = (GoblinDisposition)Random.Range(1, 5);
        public GoblinDisposition Style { get; private set; }
        public bool Timid => Style == GoblinDisposition.Cowardly;
        public bool Cunning => Style == GoblinDisposition.Cunning;
        public bool Reckless => Style == GoblinDisposition.Reckless;
        public float DodgeFactor => Reckless ? 0.18f : Timid ? 1.55f : Cunning ? 1.28f : 0.76f;
        public float FeintFactor => Reckless ? 0 : Cunning ? 2.4f : Timid ? 1.2f : 0.6f;
        public float AttackDelay => Timid ? 1.34f : Cunning ? 1.06f : Reckless ? 0.51f : 0.72f;
        public float RetreatAt(float wounded) => Timid ? Mathf.Max(0.62f, wounded) :
            Reckless ? 0.1f : Style == GoblinDisposition.Aggressive ? wounded * 0.7f : wounded;

        float started, duration, nextDisplay, stopAt, fadeFrom;
        Gesture gesture;
        public Gesture Current => Time.time < started + duration && Time.time < stopAt + 0.12f ? gesture : Gesture.None;
        public bool Performing => Current != Gesture.None && Time.time < stopAt;

        public GoblinPersonality(GoblinDisposition style) => SetStyle(style);
        public void SetStyle(GoblinDisposition style) => Style = style == GoblinDisposition.Varied ? rolled : style;

        public bool Display(Gesture next)
        {
            if (next != Gesture.Victory && (Time.time < nextDisplay || Current != Gesture.None)) return false;
            gesture = next;
            started = Time.time;
            stopAt = float.PositiveInfinity;
            duration = next == Gesture.Signal ? 0.78f : next == Gesture.Fear ? 1.02f :
                next == Gesture.Taunt ? 1.14f : 2.24f;
            nextDisplay = started + (next == Gesture.Signal ? 3.5f : 7f);
            return true;
        }

        public void Stop(bool immediate = false)
        {
            if (immediate) { gesture = Gesture.None; return; }
            if (!Performing) return;
            fadeFrom = Envelope(Time.time - started);
            stopAt = Time.time;
        }

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,t));
        float Envelope(float t) => Ease(0,0.18f,t) * (1 - Ease(duration - 0.26f,duration,t));

        public Pose Sample()
        {
            float t = Mathf.Min(Time.time, stopAt) - started;
            float weight = Performing ? Envelope(t) : fadeFrom * (1 - Ease(0,0.12f,Time.time - stopAt));
            Pose p;
            switch (Current)
            {
                case Gesture.Signal:
                    // Lift, glance toward the pack and sweep the free hand ahead.
                    float call = Ease(0.19f,0.48f,t);
                    p = new Pose(0.025f, 8+9*call, 28-37*call, 9-12*call,
                        new Vector3(0.235f,-0.115f,0.09f), new Vector3(0.72f,0.39f,0.6f),
                        Vector3.Lerp(new Vector3(-0.255f,0.238f,0.03f), new Vector3(-0.14f,0.015f,0.31f),call));
                    p.headRoll = 12 * (1-call);
                    p.headYaw = -38 * (1-call);
                    break;
                case Gesture.Taunt:
                    // Two impatient beckons, leaning in on the second one.
                    float pull = 0.5f - 0.5f*Mathf.Cos(2*Mathf.PI*2*Mathf.InverseLerp(0.17f,0.91f,t));
                    p = new Pose(0.042f+0.032f*pull, 14+9*pull, 25, -9,
                        new Vector3(0.265f,-0.105f,-0.025f), new Vector3(0.72f,0.41f,0.46f),
                        new Vector3(-0.14f-0.08f*pull, -0.05f+0.17f*pull, 0.308f-0.143f*pull));
                    p.headPitch = -10+15*pull;
                    p.shift = new Vector3(-0.047f,0,0.055f*pull);
                    break;
                case Gesture.Fear:
                    float glance = Ease(0.12f,0.31f,t)-2*Ease(0.35f,0.60f,t)+Ease(0.69f,0.98f,t);
                    p = new Pose(0.11f, -8, 14, 8,
                        new Vector3(0.18f,0.015f,0.24f), new Vector3(0.34f,0.85f,0.4f),
                        new Vector3(-0.15f,0.068f,0.265f));
                    p.headYaw = 49*glance;
                    p.headRoll = -8*glance;
                    p.shift = new Vector3(0.04f*glance,0,-0.075f);
                    break;
                case Gesture.Victory:
                    int beats = Reckless ? 3 : Timid ? 1 : 2;
                    float cheer = 0.5f-0.5f*Mathf.Cos(2*Mathf.PI*beats*Mathf.InverseLerp(0.15f,1.95f,t));
                    float rock = Mathf.Sin(5.3f*t);
                    p = new Pose(0.102f-0.134f*cheer, 12-29*cheer, 19*rock, -12*rock,
                        new Vector3(0.29f,0.025f+0.206f*cheer,0.075f), new Vector3(0.14f,1,-0.27f),
                        new Vector3(-0.28f,0.21f*cheer-0.04f,0.09f));
                    p.shift = new Vector3(0.07f*rock,0,0);
                    p.headPitch = -19*cheer;
                    p.headYaw = -20*rock;
                    break;
                default: return default;
            }
            p.amount = weight;
            p.headPitch *= weight;
            p.headRoll *= weight;
            p.headYaw *= weight;
            return p;
        }
    }
}
