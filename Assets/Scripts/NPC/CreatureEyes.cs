using UnityEngine;

namespace DungeonGen
{
    // The eye pivots share the head's bind axes. Solve after the neck,
    // gestures and facial expressions have finished moving the sockets.
    [DefaultExecutionOrder(90), DisallowMultipleComponent]
    public sealed class CreatureEyes : MonoBehaviour
    {
        public Transform left, right;
        public SkinnedMeshRenderer skin;
        [Range(0,30)] public float yawLimit = 21;
        [Range(0,25)] public float pitchLimit = 15;
        [Range(60,480)] public float speed = 300;

        NpcPerception senses;
        NpcBrain brain;
        Health health;
        int blink;
        float phase;
        Vector2 glance;

        void Awake()
        {
            if (!left || !right || !skin || !skin.sharedMesh) { enabled = false; return; }
            senses = GetComponent<NpcPerception>();
            brain = GetComponent<NpcBrain>();
            health = GetComponent<Health>();
            blink = skin.sharedMesh.GetBlendShapeIndex("Blink");
            phase = (GetEntityId().GetHashCode() & 1023) * .017f;
        }

        void LateUpdate()
        {
            if ((!skin.isVisible && !skin.updateWhenOffscreen) || (health && health.IsDead)) return;
            Transform target = senses ? senses.VisibleTargetEye : null;
            if (!target && brain) target = brain.ExaminedBody;
            if (!target && brain) target = brain.ConversationEye;
            float t = Time.time + phase;
            // Keep idle glances binocular. During pursuit both eyes instead
            // converge on the same world point, even while the head turns.
            Vector2 drift = target ? Vector2.zero : new Vector2(
                9 * Mathf.Sin(t*1.63f) + 4 * Mathf.Sin(t*3.7f), 4 * Mathf.Sin(t*2.37f));
            glance = Vector2.Lerp(glance, drift, 1 - Mathf.Exp(-15 * Time.deltaTime));
            // A squint uses the same shape as a blink. Only relax the eye
            // pivots as the lids actually close.
            float open = blink < 0 ? 1 : 1 - Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(60, 100, skin.GetBlendShapeWeight(blink)));
            Aim(left, target, open);
            Aim(right, target, open);
        }

        void Aim(Transform eye, Transform target, float open)
        {
            Vector2 angles = glance;
            if (target)
            {
                Vector3 d = eye.parent.InverseTransformDirection(target.position - eye.position);
                // Bound convergence when a diving attack takes the sockets
                // past the camera, or a raised target is directly overhead.
                float forward = Mathf.Max(.46f, d.z);
                angles.x += Mathf.Atan2(d.x, forward)*Mathf.Rad2Deg;
                angles.y -= Mathf.Atan2(d.y, Mathf.Sqrt(d.x*d.x + forward*forward))*Mathf.Rad2Deg;
            }
            float yaw = Mathf.Clamp(angles.x, -yawLimit, yawLimit);
            float pitch = Mathf.Clamp(angles.y, -pitchLimit, pitchLimit);
            eye.localRotation = Quaternion.RotateTowards(eye.localRotation,
                Quaternion.Euler(pitch*open, yaw*open, 0), speed*Time.deltaTime);
        }
    }
}
