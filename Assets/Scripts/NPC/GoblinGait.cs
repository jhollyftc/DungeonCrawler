using UnityEngine;

namespace DungeonGen
{
    // One cycle is two steps. Each ankle keeps its contact in world space
    // until toe-off. The character controller remains the only source of travel.
    internal sealed class GoblinGait
    {
        internal sealed class Foot
        {
            public Vector3 position;
            public Quaternion rotation;
            public bool planted;
            public float lift;
            public Vector3 takeoff;
            public Quaternion takeoffRotation;
            public bool initialized;
        }

        public readonly Foot left = new Foot(), right = new Foot();
        public float blend, run, stride, turn, sideways, backward, load;
        public Vector3 pelvis;
        public Quaternion hipsRotation;
        int lastFrame = -2;
        float cycle, rate, yaw, contact, motion, motionVelocity, cadenceVelocity;
        Vector3 velocity;
        readonly Transform root;

        public GoblinGait(Transform root) => this.root = root;

        public void Tick(float dt, Vector2 local, bool enabled, float scale, float stalk, float guard, NpcFootsteps sound)
        {
            float heading = root.eulerAngles.y;
            bool reset = lastFrame != Time.frameCount - 1;
            lastFrame = Time.frameCount;
            float spin = reset || dt <= 0f ? 0f : Mathf.DeltaAngle(yaw, heading) / dt;
            yaw = heading;
            if (reset || !enabled)
            {
                left.planted = right.planted = false;
                left.initialized = right.initialized = false;
                blend = run = turn = motion = motionVelocity = cadenceVelocity = 0f;
                cycle = 0.24f;
                rate = 0.95f;
                velocity = Vector3.zero;
                if (!enabled) return;
            }
            if (dt <= 0f) return;
            float speed = local.magnitude / Mathf.Max(0.01f, scale);
            float smooth = 1f - Mathf.Exp(-18f * dt);
            velocity = Vector3.Lerp(velocity, root.TransformDirection(new Vector3(local.x, 0f, local.y)), smooth);
            turn = Mathf.Lerp(turn, Mathf.Clamp(spin / 320f, -1f, 1f), smooth);
            float effort = Mathf.Max(speed, Mathf.Min(1.6f, Mathf.Abs(spin) * 0.003f));
            motion = Mathf.SmoothDamp(motion, Mathf.InverseLerp(0.08f, 0.32f, effort),
                ref motionVelocity, 0.105f, Mathf.Infinity, dt);
            blend = Mathf.SmoothStep(0f, 1f, motion);
            if (blend < 0.001f)
            {
                blend = 0f;
                left.planted = right.planted = false;
                left.initialized = right.initialized = false;
                run = stride = load = sideways = backward = 0f;
                cycle = 0.24f;
                rate = 0.95f;
                cadenceVelocity = 0f;
                return;
            }

            Vector2 direction = local.normalized;
            sideways = Mathf.Lerp(sideways, Mathf.Abs(direction.x), smooth);
            backward = Mathf.Lerp(backward, Mathf.Max(0f, -direction.y), smooth);
            run = Mathf.MoveTowards(run, Mathf.InverseLerp(1.32f, 2.36f, speed) *
                Mathf.Clamp01(direction.y), dt * 5f);
            // Short steps for a shuffle. Above a walk a brief flight phase
            // lets the short legs cover more ground without stretching.
            float length = 0.338f + 0.175f * run - 0.055f * stalk - 0.04f * sideways;
            rate = Mathf.SmoothDamp(rate, Mathf.Clamp(effort / (2f * length), 0.95f, 2.85f),
                ref cadenceVelocity, 0.085f, Mathf.Infinity, dt);
            contact = 0.51f - 0.19f * run - 0.07f * Mathf.Max(sideways, backward);
            cycle = Mathf.Repeat(cycle + dt * rate, 1f);
            float wave = cycle * 2f * Mathf.PI;
            stride = Mathf.Cos(wave);
            load = Mathf.Sin(wave);
            float bounce = -Mathf.Sin(wave * 2f);
            float height = 0.446f - 0.036f * stalk - 0.032f * guard - 0.026f * sideways
                         + bounce * (0.018f + 0.015f * run - 0.009f * stalk) + 0.006f * load;
            pelvis = new Vector3(-0.035f * load, height, -0.024f - 0.025f * stalk);
            hipsRotation = Quaternion.Euler(0, stride * (8f + 5f * run) + turn * 9f, 4f * load);
            bool landed = Place(left, cycle, -1f, scale, stalk);
            landed |= Place(right, Mathf.Repeat(cycle + 0.5f, 1f), 1f, scale, stalk);
            if (sound != null) sound.GaitFrame(landed);
        }

        bool Place(Foot foot, float phase, float side, float scale, float stalk)
        {
            bool landing = phase < contact && !foot.planted;
            float t = Mathf.InverseLerp(contact, 1f, phase);
            float arch = Mathf.Sin(t * Mathf.PI);
            foot.lift = arch * arch * (0.095f + 0.075f * run - 0.044f * stalk + side * 0.009f);
            float halfStance = contact / (2f * rate);
            float sweep = phase < contact ? 1f - 2f * phase / contact : 1f;
            float width = 0.163f + 0.03f * sideways;
            Vector3 travel = Vector3.ClampMagnitude(velocity * halfStance, 0.177f * scale);
            Quaternion facing = root.rotation * Quaternion.Euler(0, turn * 22f * sweep, 0);
            Vector3 target = root.position + facing * new Vector3(side * width, 0.12f, -0.033f) * scale + travel * sweep;
            // Leave the actual planted point, even during a reversal. Hermite
            // interpolation brings world velocity back to zero at touchdown.
            if (phase >= contact)
            {
                if (foot.planted || !foot.initialized)
                {
                    foot.takeoff = foot.initialized ? foot.position : target - 2f * travel;
                    foot.takeoffRotation = foot.initialized ? foot.rotation : facing * Quaternion.Euler(-57f, side * 7f, 180f);
                }
                float ease = t * t * (3f - 2f * t);
                float remaining = (1f - phase) / rate;
                Vector3 destination = target + velocity * remaining;
                foot.position = Vector3.Lerp(foot.takeoff, destination, ease)
                    + (Vector3.up * foot.lift + root.right * (side * 0.025f * arch * arch)) * scale;
                float toe = Mathf.Sin(2f * Mathf.PI * t) * arch * (9f + 14f * run) * (1f - 2f * backward);
                foot.rotation = Quaternion.Slerp(foot.takeoffRotation, facing * Quaternion.Euler(-57f, side * 7f, 180f), ease)
                    * Quaternion.AngleAxis(-toe, Vector3.right);
            }
            else if (landing)
            {
                if (Physics.Raycast(target + Vector3.up * (scale * 0.21f), Vector3.down,
                    out var hit, 0.58f * scale, 1, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.65f)
                    target.y = hit.point.y + 0.12f * scale;
                foot.position = target;
                foot.rotation = facing * Quaternion.Euler(-57f, side * 7f, 180f);
            }
            foot.initialized = true;
            foot.planted = phase < contact;
            return landing && blend > 0.45f;
        }
    }
}
