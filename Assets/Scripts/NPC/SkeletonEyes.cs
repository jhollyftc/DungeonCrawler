using UnityEngine;

namespace DungeonGen
{
    // The sockets own the lights, so a glance cannot detach them from the skull.
    [DefaultExecutionOrder(95), DisallowMultipleComponent]
    public sealed class SkeletonEyes : MonoBehaviour
    {
        public MeshRenderer embers;
        NpcPerception senses;
        Health health;
        SkeletonCombat combat;
        Vector2 gaze;
        float intensity, seed;
        internal Color Hue=Color.clear;
        MaterialPropertyBlock props;
        static readonly int Pulse = Shader.PropertyToID("_Pulse");

        void Awake()
        {
            props = new MaterialPropertyBlock();
            senses = GetComponent<NpcPerception>();
            health = GetComponent<Health>();
            combat = GetComponent<SkeletonCombat>();
            seed = (GetEntityId().GetHashCode() & 255) * .23f;
        }

        void OnDisable() { if (embers) embers.enabled = false; }

        void LateUpdate()
        {
            if (!embers) return;
            if (health && health.Wear && health.Wear.Headless)
            {
                embers.enabled=false;
                return;
            }
            float dt = Time.deltaTime;
            bool dead = health && health.IsDead;
            Transform eye = !dead && senses ? senses.VisibleTargetEye : null;
            float goal = dead ? 0 : eye ? 1 : .23f;
            intensity = Mathf.MoveTowards(intensity, goal, dt*(dead ? 3.6f : 5));
            embers.enabled = intensity > 0;
            if (!embers.enabled) return;

            var sockets = embers.transform;
            Vector2 desired = Vector2.zero;
            if (eye)
            {
                var local = sockets.InverseTransformDirection(eye.position - sockets.position);
                float depth = Mathf.Max(.23f,local.z);
                desired = Vector2.ClampMagnitude(new Vector2(local.x/depth,local.y/depth)*1.65f,1);
            }
            gaze = Vector2.Lerp(gaze, desired, 1-Mathf.Exp(-21*dt));
            float t = Time.time + seed;
            float flare = combat && combat.Active ? Mathf.Clamp01(1-Mathf.Abs(combat.PoseTime-combat.Impact+.1f)*4)*combat.Strength : 0;
            float light = intensity*(1+.06f*Mathf.Sin(9*t)+.035f*Mathf.Sin(19*t)+.38f*flare);
            if(health && !dead)
                light*=1-health.Strain*(.26f+.25f*Mathf.Sin(t*21)*Mathf.Cos(t*11));
            props.SetColor("_EmberHue",Hue);
            props.SetVector(Pulse,new Vector4(gaze.x*.011f,gaze.y*.009f,light,intensity));
            embers.SetPropertyBlock(props);
        }
    }
}
