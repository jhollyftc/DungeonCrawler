using System;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// One authored melee swing — the whole recipe for a single attack: its arc,
    /// timing, combat values, feel, and how it pushes a victim. PlayerMelee holds a
    /// LIST of these (the light combo) plus one heavy, and drives whichever is
    /// active. Each swing's `slash - windup` pose delta becomes its blow direction
    /// (ComputeBlowDirection), so a right-slash, left-slash, and overhead each shove
    /// a goblin a different way and fire a different NpcFlinch profile — for free.
    ///
    /// Plain [Serializable], not a MonoBehaviour or ScriptableObject: inline on the
    /// component so the previewT scrub + arc gizmo stay live-tunable per swing.
    /// Lifts wholesale into a MeleeWeapon SO when phase-6 equipment lands.
    /// </summary>
    [Serializable]
    public class SwingDefinition
    {
        internal SwingDefinition Copy() => (SwingDefinition)MemberwiseClone();
        [Tooltip("Label only (Right Slash, Left Slash, Overhead, Heavy…).")]
        public string name = "Swing";

        [Header("Timing (seconds / normalized 0..1)")]
        [Tooltip("Total swing time, windup through recovery.")]
        public float duration = 0.6f;
        [Tooltip("Normalized t where the windup ends and the slash launches.")]
        [Range(0.05f, 0.9f)] public float windupEnd = 0.3f;
        [Tooltip("Normalized t of the IMPACT — the single frame the sweep fires.")]
        [Range(0.1f, 0.95f)] public float impactT = 0.42f;
        [Tooltip("Normalized t where the slash arc ends and recovery eases back.")]
        [Range(0.2f, 0.95f)] public float slashEnd = 0.55f;
        [Tooltip("Fraction of the arc at contact. Zero retains the original shield/legacy curve.")]
        [Range(0, .95f)] public float contactArc;
        [Tooltip("Extra forward reach at the crest of the blade arc, in metres.")]
        public float arcReach;
        internal float cleaveHalfAngle;
        internal bool pointFirst;
        internal float disengage;
        internal FlailMotion flail;
        // Optional camera-space contact key for long weapons. Blend its
        // correction along the existing arc, zero at both ends of the cut.
        Vector3 contactOffset, contactTurn;
        internal void PassThrough(Vector3 position,Vector3 angles)
        {
            contactOffset=contactTurn=Vector3.zero;
            ComputePose(impactT,out var p,out var e,out _);
            float arc=4*contactArc*(1-contactArc);
            contactOffset=(position-p)/arc;
            contactTurn=(angles-e)/arc;
        }
        [Tooltip("Extra seconds after the swing before the next can start.")]
        public float cooldown = 0.05f;

        [Header("Arc (camera-local offsets from the rest pose)")]
        [Tooltip("Pose at the top of the windup — coiled.")]
        public Vector3 windupPosition = new Vector3(0.06f, 0.07f, -0.12f);
        public Vector3 windupEuler = new Vector3(-35f, 25f, 15f);
        [Tooltip("Pose at the end of the slash. The windup→slash DELTA is also the blow direction.")]
        public Vector3 slashPosition = new Vector3(-0.10f, -0.06f, 0.16f);
        public Vector3 slashEuler = new Vector3(50f, -35f, -25f);

        [Header("Combat (pushed onto MeleeAttack before the sweep)")]
        public float damage = 10f;
        public float knockback = 5f;
        [Tooltip("Poise damage — chips the victim's poise pool. Enough in one hit = a guaranteed poise break (heavy).")]
        public float poiseDamage = 25f;
        [Tooltip("Sweep reach (m). 0 = keep MeleeAttack's default.")]
        public float range = 1.8f;
        [Tooltip("Sweep radius / swing width (m). 0 = keep MeleeAttack's default.")]
        public float sweepRadius = 0.45f;

        [Header("Feel — bigger on a heavy")]
        public float localHitstop = 0.09f;
        public float recoilDistance = 0.045f;
        [Tooltip("On a HIT, after the freeze, the blade RETREATS from the contact point back to rest over this many seconds — it met resistance, so it doesn't follow through the rest of the arc. A WHIFF ignores this and completes the arc normally.")]
        public float hitRetractTime = 0.28f;
        public float globalDipDuration = 0.05f;
        [Range(0f, 1f)] public float globalDipScale = 0.12f;
        [Tooltip("Camera punch on a LANDED hit (deg: pitch, yaw, roll).")]
        public Vector3 hitKickEuler = new Vector3(1.8f, -0.7f, -2.2f);
        [Tooltip("Tiny camera counter-motion at swing START, for weight even on a whiff.")]
        public Vector3 swingKickEuler = new Vector3(-0.5f, 0.3f, 0.7f);

        [Header("Blow direction")]
        [Tooltip("Bias toward straight-forward vs. the swing's own lateral direction. 0 = recoil purely along the slash; 1 = always straight back.")]
        [Range(0f, 1f)] public float blowForwardBias = 0.4f;
        [Tooltip("How much of the swing's VERTICAL motion becomes vertical push. Low by default (short enemies), high for a chop that visibly drives down.")]
        [Range(0f, 1f)] public float blowVerticalScale = 0.3f;

        /// <summary>
        /// The procedural arc as a pure function of normalized time: rest → windup
        /// (coil) → slash → recovery (ease out). Shared by the
        /// live swing, the preview scrub, and the gizmo so they can't disagree.
        /// </summary>
        public void ComputePose(float nt, out Vector3 pos, out Vector3 euler, out float suppress)
        {
            if (nt < windupEnd)
            {
                float k = Mathf.SmoothStep(0f, 1f, nt / Mathf.Max(0.0001f, windupEnd));
                pos = Vector3.Lerp(Vector3.zero, windupPosition, k);
                euler = Vector3.Lerp(Vector3.zero, windupEuler, k);
                suppress = k;
            }
            else if (nt < slashEnd && flail!=null)
            {
                flail.Pose(FlailMotion.Frame(this,nt),out pos,out euler);
                suppress=1f;
            }
            else if (nt < slashEnd)
            {
                // Two Hermite segments meet at impact with the same velocity.
                // The wrist leads the point into the cut and rolls back underneath on exit.
                bool curved = contactArc > 0 && windupEnd < impactT && impactT < slashEnd;
                float k;
                if (curved)
                {
                    float entry = impactT - windupEnd, exit = slashEnd - impactT;
                    float speed = Mathf.Min(1.65f / (entry + exit),
                        2.6f * Mathf.Min(contactArc / entry, (1 - contactArc) / exit));
                    bool inbound = nt < impactT;
                    float u = inbound ? (nt - windupEnd) / entry : (slashEnd - nt) / exit;
                    float distance = (inbound ? contactArc : 1 - contactArc) * u*u*(3 - 2*u)
                        - speed * (inbound ? entry : exit) * u*u*(1 - u);
                    k = inbound ? distance : 1 - distance;
                }
                else k = Mathf.Pow((nt - windupEnd) / Mathf.Max(0.0001f, slashEnd - windupEnd), 0.6f);
                pos = Vector3.LerpUnclamped(windupPosition, slashPosition, k);
                euler = Vector3.LerpUnclamped(windupEuler, slashEuler, k);
                if (curved)
                {
                    float arc = 4 * k * (1 - k);
                    pos.z += arcReach * arc;
                    if(!pointFirst)
                    {
                        pos.y += .032f * arc;
                        euler.z += 7 * arc * (1 - 2*k);
                    }
                    else if(disengage!=0 && k<contactArc)
                    {
                        // Circle the guard on entry. Return to the line of
                        // the point with zero sideways speed at impact.
                        float loop=Mathf.Sin(Mathf.PI*k/contactArc);
                        euler.y+=disengage*loop*loop;
                    }
                    pos += contactOffset * arc;
                    euler += contactTurn * arc;
                }
                suppress = 1f;
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (nt - slashEnd) / Mathf.Max(0.0001f, 1f - slashEnd));
                pos = Vector3.Lerp(slashPosition, Vector3.zero, k);
                euler = Vector3.Lerp(slashEuler, Vector3.zero, k);
                if (contactArc > 0)
                {
                    float gather = 4 * k * (1 - k);
                    pos += new Vector3(.035f, -.085f, -.11f) * gather;
                    euler.z -= 13 * gather;
                }
                suppress = 1f - k;
            }
        }
    }
}
