using UnityEngine;

namespace DungeonGen
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(HingeJoint))]
    public class PhysicsDoor : MonoBehaviour, IPushable
    {
        [Header("Opening Limits")]
        [SerializeField] private float minimumAngle = -100f;
        [SerializeField] private float maximumAngle = 100f;
        [Tooltip("Degrees of soft cushion the solver starts resisting within, BEFORE the hard limit. Was 0 (a fully hard, zero-cushion stop) — a small positive value gives the solver room to ease into the limit instead of a dead-hard wall, which can reduce violent snap/jitter specifically AT the open/closed extremes.")]
        [SerializeField] private float limitContactDistance = 3f;

        [Header("Self Closing")]
        [SerializeField] private float closedAngle = 0f;
        [SerializeField] private float springStrength = 30f;
        [SerializeField] private float springDamper = 8f;
        [SerializeField] private bool useAcceleration = true;
        [Tooltip("Seconds after the LAST push before the self-closing spring re-engages. Field lesson: while something actively pushes the door, the spring's continuous competing torque (pulling toward closedAngle) fights the push torque AND the gentle depenetration correction (maxDepenetrationVelocity) for control of the same joint every physics step — confirmed by disabling Use Spring entirely making the door far more resistant to being knocked off its hinge or 'warping' (tunneling) through the pushing capsule. Rather than lose self-closing, the spring is suppressed for this long after any push and resumes once nothing has pushed for a moment — so only ONE major torque source acts on the joint at a time.")]
        [SerializeField] private float pushSpringSuppressTime = 0.3f;

        [Header("Door Physics")]
        [SerializeField] private float doorMass = 20f;
        [SerializeField] private float angularDamping = 2f;
        [Tooltip("Max speed (m/s) the physics engine may shove this door out of an overlapping collider — THE fix for 'the player's capsule launches the door open'. Unity's default (~10) means any real penetration ejects a mass-20 door at up to 10 m/s, so it flies open with NO push (depenetration, not torque). Clamped LOW, the capsule can't push through faster than the door separates, so the door RESISTS and slows you, and the controlled hinge torque does the opening. Also stops the door being knocked off its hinge by a penetration spike. These kit doors have a thin world-space collider (tiny mesh × large scale), so they need a very gentle 0.1; raise it only if a door ever spawns embedded and can't wriggle free.")]
        [SerializeField] private float maxDepenetrationVelocity = 0.1f;

        [Header("Push")]
        [Tooltip("Stop adding torque once the door is already swinging this fast (rad/s), AND actively clamped to this every FixedUpdate regardless of source. The Push()-side check alone only stops US adding MORE torque once already fast — it can't catch velocity that arrived some other way (a solver correction, the spring, a depenetration spike). The active clamp is an unconditional safety net on top of that.")]
        [SerializeField] private float maxSwingSpeed = 6f;
        [Tooltip("A hinged door's LINEAR velocity should be ~0 by design (all real motion is rotation about the anchor) — actively clamped every FixedUpdate as a safety net. A door carrying real linear velocity is itself evidence the joint is being stressed (separating, or fighting an overlap), so this doubles as a low-cost circuit breaker against exactly that.")]
        [SerializeField] private float maxLinearSpeed = 0.5f;
        [Tooltip("Log every push (world axis, lever, torque, constraints). Turn on when a door won't move — it pinpoints a bad hinge axis, a zero lever, or a blocking constraint immediately.")]
        [SerializeField] private bool debugPush = false;

        [Header("Standoff jam (shoving match from BOTH sides)")]
        [Tooltip("When pushes arrive from OPPOSITE sides at once (player one side, NPCs the other), go briefly kinematic instead of being squeezed.\n\nTHE BUG THIS FIXES: maxDepenetrationVelocity is deliberately tiny (0.1) so the door can't launch — but that also means a door pinned between two CharacterControllers cannot separate itself. Penetration then accumulates past half the door's thin collider, and CharacterController.Move resolves the overlap to the NEAREST exit, which by that point is the FAR SIDE — the player pops through the door. Wedged between door and frame, the only free direction is UP, so instead they climb into the frame/ceiling.\n\nGoing kinematic makes the door immovable world geometry for the duration, so no penetration accumulates and there is nothing to tunnel through. It is also just physically true: two people shoving a door from opposite sides don't move it.")]
        [SerializeField] private bool jamOnOpposingPush = true;
        [Tooltip("Pushes from both sides within this many seconds count as a standoff. Wide enough to catch alternating per-frame contacts from several pushers, short enough that walking through a door someone ELSE opened a moment ago doesn't read as opposition.")]
        [SerializeField] private float opposingPushWindow = 0.25f;
        [Tooltip("How long the jam holds after the last opposing push. Covers the gap when contact flickers for a frame, and releases promptly once one side gives up (an NPC dies or backs off) so the winner's push takes effect.")]
        [SerializeField] private float jamHoldTime = 0.35f;

        [Header("Swing (one-way-per-swing)")]
        [Tooltip("Degrees the door must open before the OPPOSITE limit snaps shut at 0. From then on the door cannot swing THROUGH closed — it stops dead there and thunks, like a real door meeting its frame. Once it settles, the full range is restored so the next push can go either way. Keep SMALL — this is the physical stop, not the sound.")]
        [SerializeField] private float commitAngle = 3f;
        [Tooltip("Degrees the door must actually swing open before a CLOSING THUNK is allowed. Guards against a shoving match (player vs NPC across the door) jittering it around 0 and machine-gunning the thunk — a door barely nudged off its frame shouldn't bang shut. Deliberately much larger than Commit Angle.")]
        [SerializeField] private float thunkArmAngle = 20f;
        [Tooltip("Within this many degrees of closed counts as shut.")]
        [SerializeField] private float closedTolerance = 1.5f;
        [Tooltip("Below this swing speed (rad/s) the door counts as settled/at rest.")]
        [SerializeField] private float settleSpeed = 0.25f;
        [Tooltip("Swing speed (rad/s) above which the door counts as actually moving (fires OnSwingStart — the creak).")]
        [SerializeField] private float swingStartSpeed = 0.6f;
        [Tooltip("Within this many degrees of the OPEN limit counts as reaching the stop.")]
        [SerializeField] private float slamTolerance = 3f;
        [Tooltip("Speed (rad/s) the door must STILL be carrying when it reaches the open stop to count as a slam. The self-closing spring decelerates the door on the way out, so it usually COASTS into the limit — reaching 90° is not the same as slamming into it. Lower this if you want slams to fire more readily; the telemetry reports the actual arrival speed.")]
        [SerializeField] private float slamMinSpeed = 1.5f;
        [Tooltip("Log peak swing speed / peak angle / close-impact speed after every swing. Turn on, sprint through the door, then nudge it gently — the numbers tell you exactly what to set Full Force Speed, Thunk Arm Angle and Silent Below Speed to. No guessing.")]
        [SerializeField] private bool logSwingTelemetry = false;

        /// <summary>Door began moving from rest. float = swing speed (rad/s).</summary>
        public event System.Action<float> OnSwingStart;
        /// <summary>Door hit the closed stop. float = impact speed (rad/s) — scale volume by this.</summary>
        public event System.Action<float> OnClosed;
        /// <summary>Door slammed against its open limit. float = impact speed (rad/s).</summary>
        public event System.Action<float> OnSlamOpen;

        private enum Side { Closed, Positive, Negative }
        private Side side = Side.Closed;
        private float lastPushTime = float.NegativeInfinity;   // suppresses the self-closing spring while recently pushed — see pushSpringSuppressTime
        private bool thunked;
        private bool slammed;
        private bool swinging;
        // Widest angle reached during the current swing. The closing thunk only
        // fires if this got past thunkArmAngle, so a door jittered a few degrees
        // off its frame (a shoving match) stays silent instead of machine-gunning.
        private float peakAngle;
        private float peakSpeed;        // fastest this swing got (rad/s) — telemetry
        private float closeImpactSpeed; // speed at the moment it hit the closed stop
        private bool thunkSounded;
        private bool reachedOpenLimit;  // got within slamTolerance of the open stop
        private float openArrivalSpeed; // how fast it was still going when it got there
        // reachedOpenLimit/slammed get RESET as the door swings back off the stop,
        // so they'd read false by the time the settle summary prints. These two
        // remember what actually happened during the swing, for the log.
        private bool slamSoundedThisSwing;
        private float bestOpenArrivalSpeed;

        /// <summary>Live swing speed (rad/s). Audio polls this to drive a looping creak.</summary>
        public float SwingSpeed => doorBody != null ? doorBody.angularVelocity.magnitude : 0f;
        // The joint limit kills the velocity in the same step it's hit, so the
        // impact speed must come from the PREVIOUS step or every thunk reads 0.
        private float previousSpeed;

        private Rigidbody doorBody;
        private HingeJoint hinge;

        // Closed pose + hinge axis in WORLD space, captured once. We measure the
        // door's angle from these rather than reading HingeJoint.angle, which is
        // unreliable — it was intermittently returning 0 and even NaN (NaN then
        // poisoned peakAngle through Mathf.Max and corrupted the commit/limit
        // logic). Rotating about an axis leaves that axis unchanged, so the world
        // axis stays valid for the door's whole life.
        private Quaternion closedRotation;
        private Vector3 axisWorld;

        /// <summary>
        /// Signed door angle in degrees about the hinge axis, relative to closed.
        /// Computed from the transform — never NaN.
        /// </summary>
        private float CurrentAngle
        {
            get
            {
                Quaternion delta = transform.rotation * Quaternion.Inverse(closedRotation);
                delta.ToAngleAxis(out float degrees, out Vector3 deltaAxis);

                // ToAngleAxis gives 0..360; fold the far half back with a flipped axis.
                if (degrees > 180f)
                {
                    degrees = 360f - degrees;
                    deltaAxis = -deltaAxis;
                }
                if (float.IsNaN(degrees) || degrees < 0.0001f) return 0f;

                return degrees * (Vector3.Dot(deltaAxis, axisWorld) >= 0f ? 1f : -1f);
            }
        }

        private void Awake()
        {
            doorBody = GetComponent<Rigidbody>();
            hinge = GetComponent<HingeJoint>();

            closedRotation = transform.rotation;
            axisWorld = transform.TransformDirection(hinge.axis).normalized;

            ConfigureRigidbody();
            ConfigureHinge();
        }

        private void ConfigureRigidbody()
        {
            doorBody.mass = doorMass;
            doorBody.useGravity = false;              // vertical hinge: gravity only stresses the joint
            doorBody.isKinematic = false;
            doorBody.interpolation = RigidbodyInterpolation.Interpolate;
            doorBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            // Belt-and-suspenders against off-hinge TOPPLE: freeze the two rotation axes
            // PERPENDICULAR to the hinge, leaving the hinge axis free to swing. The
            // HingeJoint already constrains rotation to its axis, but a hard
            // CharacterController depenetration spike can violate it for a step and tip
            // the door — freezing the other two axes rigidly forbids that tilt.
            // hinge.axis = local Z here, so the perpendicular pair is X + Y. Confirmed
            // via debugPush: constraints=48, worldAxis stays (0,1,0), door swings freely.
            // (This is why the OLD "freezing welds the door" bug happened — that froze a
            // pair that INCLUDED the hinge axis. Never freeze the hinge's own axis; if a
            // door is ever authored with a different hinge.axis, change this pair to match.)
            doorBody.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;

            // THE fix: solve the joint far more tightly than the default 6 iterations,
            // so a CharacterController's hard depenetration can't rip it off the anchor.
            doorBody.solverIterations = 32;
            doorBody.solverVelocityIterations = 16;

            // Clamp how violently PhysX separates the door from an overlapping collider.
            // Unmclamped (~10 m/s default), the player's CharacterController sinking into
            // the door ejects it at up to 10 m/s — the door "flies open" with zero push
            // (it's depenetration, not torque) and can be knocked off its hinge. Clamped
            // low, the capsule can't out-push the separation, so the door RESISTS (slows
            // you) and only the controlled hinge torque opens it — the "force it open" feel.
            doorBody.maxDepenetrationVelocity = maxDepenetrationVelocity;

            doorBody.angularDamping = angularDamping;   // Unity 6 name
        }

        private void ConfigureHinge()
        {
            JointLimits limits = hinge.limits;
            limits.min = minimumAngle;
            limits.max = maximumAngle;
            limits.bounciness = 0f;
            limits.contactDistance = limitContactDistance;

            hinge.limits = limits;
            hinge.useLimits = true;

            JointSpring spring = hinge.spring;
            spring.targetPosition = closedAngle;
            spring.spring = springStrength;
            spring.damper = springDamper;

            hinge.spring = spring;
            hinge.useSpring = true;   // self-closing
            hinge.useMotor = false;
            hinge.useAcceleration = useAcceleration;

            hinge.enableCollision = false;
            hinge.enablePreprocessing = false;
        }

        private void SetLimits(float min, float max)
        {
            JointLimits limits = hinge.limits;
            limits.min = min;
            limits.max = max;
            hinge.limits = limits;
        }

        /// <summary>
        /// Swings both ways, but behaves like a one-way door on each swing:
        /// once it opens past commitAngle to one side, the OPPOSITE limit snaps
        /// shut at 0, so the returning door cannot pass through closed — it hits
        /// a hard stop there and thunks, exactly like a real door meeting its
        /// frame. When it settles the full range is restored, so the next push
        /// can go either way.
        ///
        /// A static two-way limit (-100..100) can't do this: the door would sail
        /// straight through 0 and oscillate, with nothing to latch against.
        /// </summary>
        private void FixedUpdate()
        {
            // A LOCKED DOOR HAS NO PHYSICS TO DO. It is kinematic, takes no torque and has no
            // velocity to clamp, so everything below is meaningless for it — the rattle is a
            // scripted transform nudge, not a force, precisely because a kinematic body cannot
            // be pushed. Checked before the jam, since a locked door must never be jammed
            // (Unjam would hand it back as dynamic).
            if (IsLocked)
            {
                TickRattle();
                return;
            }

            // A jammed door is kinematic — it has no velocity to clamp and takes no
            // torque, so skip the rest of the physics housekeeping entirely until the
            // standoff ends (see jamOnOpposingPush).
            if (jammed)
            {
                if (Time.time >= jammedUntil) Unjam();
                else return;
            }

            // Resume self-closing once nothing has pushed for a moment — see
            // pushSpringSuppressTime. While suppressed the push torque (and the
            // gentle depenetration correction) is the ONLY major torque acting on
            // the joint, instead of fighting the spring for control of it every step.
            if (!hinge.useSpring && Time.time - lastPushTime > pushSpringSuppressTime)
                hinge.useSpring = true;

            // Unconditional safety net, regardless of source: Push()'s maxSwingSpeed
            // check only stops US adding MORE torque once already fast — it can't
            // catch velocity that arrived some other way (a solver correction, the
            // spring, a depenetration spike). Angular is the door's real motion, so
            // clamp it directly; linear should be ~0 by design (all real motion is
            // rotation about the anchor), so any real linear speed is itself evidence
            // the joint is being stressed — clamping it doubles as a circuit breaker.
            if (doorBody.angularVelocity.sqrMagnitude > maxSwingSpeed * maxSwingSpeed)
                doorBody.angularVelocity = doorBody.angularVelocity.normalized * maxSwingSpeed;
            if (doorBody.linearVelocity.sqrMagnitude > maxLinearSpeed * maxLinearSpeed)
                doorBody.linearVelocity = doorBody.linearVelocity.normalized * maxLinearSpeed;

            float angle = CurrentAngle;   // NOT hinge.angle — that returns 0/NaN
            float speed = doorBody.angularVelocity.magnitude;

            // Creak: door starts moving from rest.
            if (!swinging && speed > swingStartSpeed)
            {
                swinging = true;
                OnSwingStart?.Invoke(speed);
            }
            else if (swinging && speed < settleSpeed)
            {
                swinging = false;
            }

            if (side == Side.Closed)
            {
                // Free to go either way — commit to whichever side it opens to,
                // and lock 0 as a hard stop behind it.
                if (angle > commitAngle)
                {
                    side = Side.Positive;
                    SetLimits(0f, maximumAngle);
                    thunked = slammed = false;
                    peakAngle = 0f;
                    if (logSwingTelemetry) Debug.Log($"[PhysicsDoor] COMMIT +  angle={angle:0.0}°  (door should look BARELY open here)");
                }
                else if (angle < -commitAngle)
                {
                    side = Side.Negative;
                    SetLimits(minimumAngle, 0f);
                    thunked = slammed = false;
                    peakAngle = 0f;
                    if (logSwingTelemetry) Debug.Log($"[PhysicsDoor] COMMIT -  angle={angle:0.0}°  (door should look BARELY open here)");
                }
            }
            else
            {
                // How far / how fast this swing actually got.
                peakAngle = Mathf.Max(peakAngle, Mathf.Abs(angle));
                peakSpeed = Mathf.Max(peakSpeed, speed);

                // Reaching the open stop is NOT the same as slamming into it: the
                // self-closing spring bleeds off speed on the way out, so the door
                // usually coasts into the limit. Only a door still carrying real
                // speed when it arrives is a slam.
                float openLimit = side == Side.Positive ? maximumAngle : minimumAngle;
                bool atOpenStop = Mathf.Abs(angle - openLimit) <= slamTolerance;

                if (atOpenStop && !reachedOpenLimit)
                {
                    reachedOpenLimit = true;
                    openArrivalSpeed = previousSpeed; // the limit zeroes it this step
                    bestOpenArrivalSpeed = Mathf.Max(bestOpenArrivalSpeed, openArrivalSpeed);
                    if (!slammed && openArrivalSpeed > slamMinSpeed)
                    {
                        slammed = true;
                        slamSoundedThisSwing = true;
                        OnSlamOpen?.Invoke(openArrivalSpeed);
                    }
                }
                else if (reachedOpenLimit && Mathf.Abs(angle - openLimit) > slamTolerance * 2f)
                {
                    reachedOpenLimit = false; // swung back off the stop — re-arm
                    slammed = false;
                }

                // Hit the closed stop — the thunk. previousSpeed, because the
                // limit has already zeroed the velocity by the time we see this.
                // Only sounds if the door actually swung open (peakAngle): a
                // door jittered a few degrees in a shoving match closes silently.
                if (!thunked && Mathf.Abs(angle) <= closedTolerance)
                {
                    thunked = true;
                    closeImpactSpeed = previousSpeed;
                    thunkSounded = peakAngle >= thunkArmAngle;
                    if (thunkSounded)
                        OnClosed?.Invoke(previousSpeed);
                    if (logSwingTelemetry)
                        Debug.Log($"[PhysicsDoor] THUNK  angle={angle:0.0}°  impact={previousSpeed:0.00} rad/s  " +
                                  $"(door should look CLOSED here — if it looks OPEN, angle-zero is the open pose)");
                }

                // Settled shut: restore the full range so the next push can go
                // either way again.
                if (thunked && speed < settleSpeed)
                {
                    if (logSwingTelemetry)
                    {
                        string slamWhy = slamSoundedThisSwing
                            ? $"PLAYED (arrived at {bestOpenArrivalSpeed:0.00} rad/s)"
                            : bestOpenArrivalSpeed > 0f
                                ? $"muted — reached the stop but only at {bestOpenArrivalSpeed:0.00} rad/s (needs > slamMinSpeed {slamMinSpeed})"
                                : $"never reached the open stop (got {peakAngle:0.0}° of {Mathf.Abs(side == Side.Positive ? maximumAngle : minimumAngle):0}°)";

                        Debug.Log($"[PhysicsDoor] swing done — peakAngle={peakAngle:0.0}°  " +
                                  $"peakSpeed={peakSpeed:0.00} rad/s (→ creakFullSpeed)  " +
                                  $"closeImpact={closeImpactSpeed:0.00} rad/s (→ impactFullSpeed) | " +
                                  $"thunk {(thunkSounded ? "PLAYED" : $"muted (peakAngle < thunkArmAngle {thunkArmAngle})")}, " +
                                  $"slam {slamWhy}");
                    }

                    side = Side.Closed;
                    thunked = slammed = thunkSounded = reachedOpenLimit = slamSoundedThisSwing = false;
                    peakAngle = peakSpeed = closeImpactSpeed = openArrivalSpeed = bestOpenArrivalSpeed = 0f;
                    SetLimits(minimumAngle, maximumAngle);
                }
            }

            previousSpeed = speed;
        }

        /// <summary>
        /// Push the door from a world-space contact. The contact is converted to
        /// PURE TORQUE about the hinge axis — never a linear force. AddForceAtPosition
        /// would inject linear velocity at the centre of mass, which the HingeJoint
        /// then has to cancel every frame; losing that fight is what rips the door
        /// off its hinge. Torque about the axis is motion the joint already allows,
        /// so there is nothing to fight.
        ///
        /// ForceMode.Impulse respects the inertia tensor, so a heavy door genuinely
        /// feels heavy, and pushing near the hinge barely moves it while pushing at
        /// the outer edge swings it — the real-feeling leverage you want.
        /// </summary>
        // A door SHOULD yield to a sustained lean, so it scales by INTENDED speed — a
        // door you shoulder stalls your achieved velocity to ~0, and achieved-velocity
        // scaling would then starve the push exactly when you want it to open. (Props
        // want the opposite; they keep the default false and resist.)
        public bool PreferIntentPush => true;

        // Standoff detection — last time a push tried to swing the door each way, by
        // torque sign about the hinge axis. See jamOnOpposingPush.
        private float lastPushTimeOpening = -99f;
        private float lastPushTimeClosing = -99f;
        private float jammedUntil = -99f;
        private bool jammed;

        /// <summary>
        /// Freeze the door as immovable world geometry for jamHoldTime. Kinematic rather
        /// than just zeroing velocity: a CharacterController treats a kinematic body as
        /// static, so it stops sinking into it at all — which is the whole point, since
        /// accumulated penetration is what lets the capsule resolve out the far side.
        /// Re-arms the timer on every opposing push, so a sustained shoving match holds.
        /// </summary>
        private void Jam()
        {
            // An already-kinematic door is a LOCKED door (the intended lock mechanism) —
            // it is immovable anyway, and jamming it would mean Unjam() later turns a
            // locked door dynamic. Never take ownership of a kinematic flag we didn't set.
            if (doorBody.isKinematic) return;

            jammedUntil = Time.time + jamHoldTime;
            if (jammed) return;

            jammed = true;
            doorBody.angularVelocity = Vector3.zero;
            doorBody.linearVelocity = Vector3.zero;
            doorBody.isKinematic = true;
            if (debugPush) Debug.Log("[PhysicsDoor] JAMMED — opposing pushes from both sides.", this);
        }

        /// <summary>Don't leave a door welded shut if this is disabled mid-standoff —
        /// the jam is a transient physics state, not a property of the door.</summary>
        private void OnDisable()
        {
            if (jammed) Unjam();
        }

        /// <summary>Release the jam and hand the door back to physics.</summary>
        private void Unjam()
        {
            jammed = false;
            doorBody.isKinematic = false;
            // Start from rest: whatever the solver had queued belongs to a standoff that
            // is over, and letting it apply would fling the door as the jam releases.
            doorBody.angularVelocity = Vector3.zero;
            doorBody.linearVelocity = Vector3.zero;
            if (debugPush) Debug.Log("[PhysicsDoor] jam released.", this);
        }

        /// <summary>
        /// Locked: the door is immovable until its lever is pulled.
        ///
        /// ITS OWN FLAG, NOT INFERRED FROM `isKinematic`. Two systems write that field — the
        /// standoff jam and this — and a shared field read back AS STATE is exactly how they
        /// would come to disagree. `Jam()` already refuses to touch a kinematic door for the
        /// mirror-image reason, so the two compose without either knowing about the other.
        /// </summary>
        public bool IsLocked { get; private set; }
        [Tooltip("Open ironwork transmits more sound than a solid door leaf.")]
        [SerializeField] bool barred;
        internal bool Barred => barred || GetComponentInParent<PrisonDoorMarker>();
        internal bool SettledClosed => isActiveAndEnabled && Mathf.Abs(CurrentAngle)<3 && SwingSpeed<.09f;

        [Header("Locked")]
        [Tooltip("How far a locked door twitches when shoved, in degrees. Small — this is a door refusing to move, not a door opening slightly.")]
        [SerializeField] private float lockedRattleAngle = 1.6f;
        [Tooltip("Seconds a rattle takes to spring back.")]
        [SerializeField] private float lockedRattleTime = 0.18f;
        [Tooltip("Minimum seconds between rattles. REQUIRED, not polish: Push() fires every frame you lean on a door, so without a gate the rattle and its sound are a machine gun. Same retrigger shape ImpactAudio carries.")]
        [SerializeField] private float lockedRattleInterval = 0.55f;

        /// <summary>
        /// Fired when a locked door is shoved, at most once per rattle interval. Carries the push
        /// strength so audio can scale with how hard you tried, and WHETHER THE PLAYER DID IT.
        ///
        /// The second argument exists because NPCs run `CharacterControllerPhysicsPush`
        /// verbatim — that is the whole point of the hybrid locomotion — so a goblin leaning on
        /// a locked door fires this exactly as the player does. The rattle and the sound SHOULD
        /// happen either way (a creature shaking a bolted door is worth hearing), but a
        /// player-facing message must not, and nothing downstream could tell the two apart.
        /// </summary>
        public event System.Action<float, bool> OnLockedRattle;
        /// <summary>Fired once when the lever unlocks this door — the cue the player hears.</summary>
        public event System.Action OnUnlocked;

        float rattleReadyAt;
        float rattleUntil;
        Quaternion rattleRestRot;
        Vector3 rattleRestPos;

        /// <summary>
        /// The locked twitch: a short rotation about the hinge that springs back.
        ///
        /// Driven on the TRANSFORM, not through the rigidbody, because a kinematic body ignores
        /// torque entirely — the same reason the portcullis is script-animated. Eased out so it
        /// reads as a door straining against a bolt rather than a door starting to open.
        /// </summary>
        void TickRattle()
        {
            if (Time.time >= rattleUntil) return;
            float k = 1f - (rattleUntil - Time.time) / Mathf.Max(0.0001f, lockedRattleTime);
            // One quick out-and-back over the window.
            float swing = Mathf.Sin(k * Mathf.PI) * lockedRattleAngle;

            if (Time.time >= rattleUntil - Time.fixedDeltaTime) swing = 0f;
            ApplyRattle(swing);
        }

        /// <summary>
        /// Pose the door `deg` degrees off rest, pivoting at the HINGE.
        ///
        /// ROTATING THE TRANSFORM ALONE PIVOTS AT ITS ORIGIN, which on these prefabs is the
        /// middle of the leaf — so the door swivelled about its own centre, both edges moving in
        /// opposite directions. A hinged door strains at its LATCH while its hinge edge stays
        /// put, and that difference is most of what makes the twitch read as "bolted" rather
        /// than "floating".
        ///
        /// The joint already knows where the hinge is, so nothing needs authoring: `hinge.anchor`
        /// and `hinge.axis` are both in the body's own local space. Rotating about a POINT rather
        /// than an axis means moving the position too — the standard
        /// `p' = pivot + R * (p - pivot)`, done in the PARENT's space because that is what
        /// localPosition/localRotation are measured in.
        ///
        /// Scale is folded into the anchor: these kit prefabs carry non-unit scale, and an
        /// unscaled anchor would pivot at the wrong distance from the leaf.
        /// </summary>
        void ApplyRattle(float deg)
        {
            if (hinge == null)
            {
                transform.localRotation = rattleRestRot * Quaternion.AngleAxis(deg, Vector3.up);
                return;
            }

            Vector3 axisParent = (rattleRestRot * hinge.axis).normalized;
            Quaternion turn = Quaternion.AngleAxis(deg, axisParent);

            // The hinge point, in parent space, at the door's rest pose.
            Vector3 anchorLocal = Vector3.Scale(hinge.anchor, transform.localScale);
            Vector3 pivot = rattleRestPos + rattleRestRot * anchorLocal;

            transform.localRotation = turn * rattleRestRot;
            transform.localPosition = pivot + turn * (rattleRestPos - pivot);
        }

        /// <summary>
        /// Shove a locked door: twitch it, and report who tried.
        ///
        /// Its own entry point rather than a branch of <see cref="Push"/> because the capsule
        /// contact path cannot reach Push at all — a locked door is kinematic, and
        /// CharacterControllerPhysicsPush filters kinematic bodies out before dispatching
        /// IPushable. That filter is also why the pusher's identity has to arrive here
        /// explicitly: it is known at the call site and nowhere else.
        /// </summary>
        public void ShoveLocked(float strength, bool fromPlayer)
        {
            if (!IsLocked || Time.time < rattleReadyAt) return;
            rattleReadyAt = Time.time + lockedRattleInterval;

            // Captured only when a rattle STARTS, and only when one is not already running —
            // re-capturing mid-twitch would take the displaced pose as rest and walk the door
            // out of its frame over repeated shoves.
            if (Time.time >= rattleUntil)
            {
                rattleRestRot = transform.localRotation;
                rattleRestPos = transform.localPosition;
            }
            rattleUntil = Time.time + lockedRattleTime;
            OnLockedRattle?.Invoke(strength, fromPlayer);
        }

        /// <summary>Lock at generation. Kinematic, so a CharacterController treats it as world geometry.</summary>
        public void Lock()
        {
            if (IsLocked) return;
            IsLocked = true;
            if (doorBody != null) doorBody.isKinematic = true;
        }

        /// <summary>Pulled by the lever. One-shot: a locked door does not re-lock.</summary>
        public void Unlock()
        {
            if (!IsLocked) return;
            IsLocked = false;
            if(TryGetComponent<PrisonLock>(out var prompt))Destroy(prompt);
            CoopSession.Publish(this);
            if (doorBody != null) doorBody.isKinematic = false;
            OnUnlocked?.Invoke();
        }

        public void Push(Vector3 contactPoint, Vector3 pushDirection, float strength)
        {
            // A LOCKED DOOR CONSUMES THE PUSH AND REPORTS IT. Returning silently would leave the
            // player shoving a door that gives no sign of being different from a stuck one.
            // Reached only by callers going through IPushable — the shield-bash cone, chiefly,
            // which is always the player. The CAPSULE contact path never gets here: a locked
            // door is kinematic and CharacterControllerPhysicsPush filters those out before
            // dispatching IPushable, so it calls ShoveLocked directly with the real identity.
            if (IsLocked) { ShoveLocked(strength, fromPlayer: true); return; }

            // Let the push win uncontested — see pushSpringSuppressTime's tooltip.
            // Recorded/applied on EVERY push (even one that's about to be speed-
            // clamped below) so sustained contact keeps the spring suppressed the
            // whole time, not just on the first frame of a shove.
            CoopSession.Push(this,contactPoint,pushDirection,strength);
            lastPushTime = Time.time;
            if (hinge.useSpring) hinge.useSpring = false;

            // Clamp SWING speed, not linear speed (see maxSwingSpeed tooltip).
            if (doorBody.angularVelocity.magnitude >= maxSwingSpeed)
            {
                if (debugPush) Debug.Log($"[PhysicsDoor] push ignored — already swinging at {doorBody.angularVelocity.magnitude:0.00} rad/s (max {maxSwingSpeed})");
                return;
            }

            Vector3 axis = transform.TransformDirection(hinge.axis).normalized;
            Vector3 anchor = transform.TransformPoint(hinge.anchor);

            // Lever arm and force, both flattened onto the hinge's rotation plane —
            // components parallel to the axis can't spin the door, only strain it.
            Vector3 lever = Vector3.ProjectOnPlane(contactPoint - anchor, axis);
            Vector3 force = Vector3.ProjectOnPlane(pushDirection.normalized, axis) * strength;

            float torque = Vector3.Dot(Vector3.Cross(lever, force), axis);

            // Which SIDE this push came from, for free: torque sign about the hinge axis.
            // Opposite signs within opposingPushWindow means the door is being squeezed —
            // see jamOnOpposingPush for why that has to be prevented rather than absorbed.
            if (torque > 0f) lastPushTimeOpening = Time.time;
            else if (torque < 0f) lastPushTimeClosing = Time.time;

            if (jamOnOpposingPush
                && Time.time - lastPushTimeOpening <= opposingPushWindow
                && Time.time - lastPushTimeClosing <= opposingPushWindow)
            {
                Jam();
                return;   // a jammed door takes no torque from either side
            }

            doorBody.AddTorque(axis * torque, ForceMode.Impulse);

            if (debugPush)
                Debug.Log($"[PhysicsDoor] PUSH  worldAxis={axis}  lever={lever.magnitude:0.00}m  torque={torque:0.00}  " +
                          $"(hinge.axis local={hinge.axis}, constraints={doorBody.constraints}, kinematic={doorBody.isKinematic})");
        }
    }
}

