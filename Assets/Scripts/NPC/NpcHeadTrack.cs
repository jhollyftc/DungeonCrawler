using UnityEngine;
using UnityEngine.Serialization;

namespace DungeonGen
{
    /// <summary>
    /// The goblin watches you: the head bone turns toward the player when they're
    /// close, blended smoothly and clamped to a believable neck range. Runs in
    /// LateUpdate on top of the Animator's pose (same layering as NpcBoneReaction),
    /// so it rides walking/idling — the body keeps doing whatever it's doing while
    /// the head gives you the goblin's attention. Cheap, and it does more for
    /// perceived awareness than any AI logic: being LOOKED AT is what makes an NPC
    /// feel alive.
    ///
    /// Rig-agnostic on purpose: rather than assuming the head bone's local axes
    /// (a Blender bone's "forward" is rarely Unity's +Z), it applies a rotation
    /// delta from the body's forward toward the target, clamped to yaw/pitch
    /// limits. Works on any armature — assign the head bone, done.
    ///
    /// Also REST-ORIENTATION-agnostic: the yaw/pitch clamp is measured in the
    /// body's own local frame (transform.right/up/forward), not world axes — a
    /// standing NPC's "flat, world-Y-up" plane happens to match its own horizontal
    /// plane only because it's upright, not because that's a rule. The identical
    /// component works unmodified on an NPC lying flat (e.g. a skeleton in a
    /// coffin, its own forward pointing at the ceiling): yaw still means "turns its
    /// head side to side," pitch still means "tips it up/down," both correct
    /// relative to however the body actually sits in the world.
    /// </summary>
    [DisallowMultipleComponent]
    public class NpcHeadTrack : MonoBehaviour
    {
        [Tooltip("The head bone from the armature hierarchy. Left empty, the first skinned bone whose name contains 'head' is used (and a warning names the pick so you can verify).")]
        public Transform headBone;
        [Tooltip("Which transform's forward/up/right defines the neck's rest frame for the yaw/pitch clamp. Left empty, uses this NPC's own root — correct for a standing NPC, whose root rotation IS its visual orientation. But if the rest pose comes from ANIMATION instead of a rotated root — e.g. a skeleton lying flat in a coffin via a 'lying down' clip, its root left completely unrotated at the standing default — the root's forward/up no longer means anything relative to what's actually on screen. Assign a bone that DOES track the current animated pose (its hips or spine/chest bone) so the clamp measures against the character's real current orientation instead of an un-posed root.")]
        public Transform bodyReference;

        /// <summary>The transform whose forward/up/right defines "body orientation" for the clamp and the final rotation — bodyReference if assigned, else this NPC's own root.</summary>
        Transform Body => bodyReference != null ? bodyReference : transform;

        [Header("When to track")]
        [Tooltip("Track the player when they're within this range (m).")]
        public float trackRadius = 6f;
        [Tooltip("ON: the head only goes to things the NPC has actually EARNED — the player while genuinely in sight, otherwise the spot it's suspicious about (its last-known position). OFF: track anyone close regardless — spookier, but it telegraphs detection the stealth system hasn't granted.\n\nThe distinction matters: awareness also rises from HEARING, and a goblin that only heard a noise doesn't know where you ARE, it knows where the NOISE was. Driving the head from awareness made it swivel onto your live position through a wall, leaking exactly what hearing is supposed to leave uncertain. Looking at the last-known spot instead is honest AND a better tell — you can watch it stare at the wrong place.")]
        [FormerlySerializedAs("onlyWhenAware")]
        [FormerlySerializedAs("onlyWhenSeen")]
        public bool onlyWhatItKnows = true;
        [Tooltip("Lifts the gaze off the floor when looking at a suspected spot (m). Noise positions are often near ground level — a thrown barrel's landing point — and staring straight at the floor reads as confusion rather than suspicion.")]
        public float suspicionLookHeight = 1.1f;

        [Header("Neck limits")]
        [Tooltip("Max head yaw (deg) away from body forward. Beyond it the head gives up rather than owl-turning.")]
        public float maxYaw = 70f;
        [Tooltip("Max head pitch (deg) up/down.")]
        public float maxPitch = 35f;

        [Header("Feel")]
        [Tooltip("How fast the head turns onto / off the target (higher = snappier).")]
        public float blendSpeed = 6f;
        [Tooltip("Full head-turn strength up close fades to zero at trackRadius, starting to fade at this fraction of it.")]
        [Range(0f, 1f)] public float falloffStart = 0.6f;

        NpcPerception senses;
        NpcBrain brain;
        Health health;
        Transform playerEye;
        GoblinBodyLanguage goblin;
        bool skeleton;
        NpcFace face;
        float flinch;
        float weight;
        internal float GestureBlend { get; set; }
        Vector3 lastLookDir;   // held while the weight fades out, so losing the target EASES the head back instead of snapping it

        void Awake()
        {
            senses = GetComponent<NpcPerception>();
            brain = GetComponent<NpcBrain>();
            health = GetComponent<Health>();
            TryGetComponent(out goblin);
            skeleton = TryGetComponent<SkeletonEyes>(out _);
            if (goblin || skeleton) face = GetComponent<NpcFace>();

            if (headBone == null)
            {
                foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    foreach (var b in smr.bones)
                    {
                        if (b != null && b.name.ToLowerInvariant().Contains("head"))
                        {
                            headBone = b;
                            break;
                        }
                    }
                    if (headBone != null) break;
                }
                if (headBone != null)
                    Debug.Log($"[NPC] {name}: head tracking auto-picked bone '{headBone.name}' — assign Head Bone explicitly if that's wrong.", this);
            }
            if (headBone == null)
            {
                Debug.LogWarning($"[NPC] {name}: no head bone found (none assigned, none named '*head*') — head tracking disabled.", this);
                enabled = false;
            }
        }

        void LateUpdate()
        {
            if (health != null && health.IsDead) { weight = 0f; return; }

            if (!onlyWhatItKnows || !senses) EnsurePlayer();
            bool watching = goblin && senses && senses.VisibleTargetEye;
            if (goblin || skeleton)
                flinch = Mathf.MoveTowards(flinch, face && face.ReactingToHit ? 1 : 0, Time.deltaTime * 9);

            float target = 0f;
            Vector3 lookDir = Vector3.zero;

            var mate = goblin && brain && !watching ? brain.TalkingTo : null;
            if (mate)
            {
                // The pair has already passed its own range and occlusion checks.
                // Hold the gaze across the pause, even near the patrol range limit.
                var direction = mate.position - headBone.position;
                if (direction.sqrMagnitude > .01f)
                {
                    lookDir = Vector3.RotateTowards(transform.forward, direction.normalized,
                        Mathf.Min(92f,maxYaw)*Mathf.Deg2Rad,0);
                    target = 1;
                }
            }
            else if (TryPickLookPoint(out Vector3 lookPoint))
            {
                Vector3 to = lookPoint - headBone.position;
                if (skeleton) to -= headBone.up * .122f;
                // Lift the goblin's chin a few degrees to clear the lowered brow.
                if (watching) to += transform.up * (.065f * to.magnitude);
                float dist = to.magnitude;

                bool wants = dist < trackRadius;

                if (wants && dist > 0.05f)
                {
                    lookDir = to / dist;

                    // Clamp to the neck's range, measured in Body's OWN local frame
                    // (right/up/forward) rather than world axes — a standing goblin's
                    // "flat, world-Y-up" plane happens to match its own horizontal
                    // plane, but that's a coincidence of being upright, not a rule. A
                    // skeleton lying flat on its back in a coffin has its OWN forward
                    // pointing at the ceiling and its OWN up pointing at its feet;
                    // measuring against world axes there would be nonsense — and if
                    // that lying-flat pose comes from ANIMATION rather than a rotated
                    // root, even the ROOT's own axes are wrong (see bodyReference).
                    // Atan2 is SIGNED (-180..180), unlike the old Vector3.Angle it
                    // replaced (always unsigned, 0..180) — MUST compare its Abs(),
                    // exactly like pitch already does. Missing this was a real bug:
                    // any time the player was behind-and-to-ONE-side (a negative yaw),
                    // "yaw <= maxYaw" passed trivially (any negative number is <= a
                    // positive maxYaw), completely bypassing the clamp on that side —
                    // the head could track all the way around behind, but only from
                    // one direction, which is exactly the asymmetric symptom this
                    // produced.
                    // The goblin prefab uses the animated head as Body. Measure
                    // its limits against the root so a windup can't break eye contact.
                    Vector3 localLook = (goblin ? transform : Body).InverseTransformDirection(lookDir);
                    float yaw = Mathf.Atan2(localLook.x, localLook.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(localLook.y, new Vector2(localLook.x, localLook.z).magnitude) * Mathf.Rad2Deg;

                    if (Mathf.Abs(yaw) <= maxYaw && Mathf.Abs(pitch) <= maxPitch)
                    {
                        // Full strength up close, fading out toward the radius edge.
                        float fadeFrom = trackRadius * falloffStart;
                        target = dist <= fadeFrom ? 1f
                               : 1f - Mathf.InverseLerp(fadeFrom, trackRadius, dist);
                    }
                }
            }

            if (target > 0f)
            {
                if ((goblin || skeleton) && weight > .001f)
                    lastLookDir = Vector3.Slerp(lastLookDir, lookDir, 1 - Mathf.Exp(-24 * Time.deltaTime));
                else lastLookDir = lookDir;
            }

            float speed = watching ? Mathf.Max(6, blendSpeed) : mate ? Mathf.Max(4, blendSpeed) : blendSpeed;
            weight = Mathf.MoveTowards(weight, target, speed * Time.deltaTime);
            if (weight < 0.001f || lastLookDir == Vector3.zero) return;

            // Goblin and skeleton head +Z follows the face. Correct from the animated pose
            // to compensate for torso twists. Other rigs use their configured reference.
            Vector3 forward = goblin || skeleton ? headBone.forward : Body.forward;
            Quaternion delta = Quaternion.FromToRotation(forward, lastLookDir);
            if (goblin) delta = Quaternion.RotateTowards(Quaternion.identity, delta, 79f);
            if (skeleton) delta = Quaternion.RotateTowards(Quaternion.identity, delta, 50f);
            headBone.rotation = Quaternion.Slerp(Quaternion.identity, delta,
                weight * (1-GestureBlend) * (1-flinch)) * headBone.rotation;
            if (goblin && goblin.Dialogue.focus > 0 && !watching)
                headBone.rotation *= Quaternion.Euler(goblin.Dialogue.head * (weight*(1-flinch)));
        }

        /// <summary>
        /// What the head is allowed to look at, from what this NPC legitimately knows:
        ///   SEEING the player  → their live position (it can watch them move)
        ///   merely SUSPICIOUS  → LastKnownPosition, the spot it believes something is
        ///   neither           → nothing; the head eases back to its animated pose
        ///
        /// The middle case is the point. A goblin that heard a barrel land knows where
        /// the NOISE was, not where you are — so it stares at the noise while you slip
        /// past behind it. That's honest (no knowledge it hasn't earned) and reads far
        /// better than either alternative: tracking your real position through a wall
        /// leaks your location, while not tracking at all makes a suspicious NPC look
        /// oblivious at exactly the moment it's meant to look unnerved.
        /// </summary>
        bool TryPickLookPoint(out Vector3 point)
        {
            point = default;

            // "Spooky" mode: no knowledge gating at all, just track whoever's close.
            if (!onlyWhatItKnows || senses == null)
            {
                if (playerEye == null) return false;
                point = playerEye.position;
                return true;
            }

            if (senses.VisibleTargetEye)
            {
                point = senses.VisibleTargetEye.position;
                return true;
            }

            if (brain && brain.SearchLook(out point)) return true;
            if (senses.HasLastKnown && senses.Awareness01 >= senses.investigateThreshold)
            {
                point = senses.LastKnownPosition + Vector3.up * suspicionLookHeight;
                return true;
            }

            return false;
        }

        void EnsurePlayer()
        {
            if (playerEye != null) return;
            var fpc = FindObjectOfType<FirstPersonController>();
            if (fpc != null) playerEye = fpc.cam != null ? fpc.cam : fpc.transform;
        }
    }
}
