using System;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    /// <summary>
    /// Minimal first-person controller. WASD to move, mouse to look,
    /// Space to jump, Left Shift to sprint. Escape pauses gameplay.
    /// Legacy Input Manager (same note as FlyCamera:
    /// set Active Input Handling to "Both" if you're on the new Input System).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour, IMoveIntent
    {
        public Transform cam;
        public float walkSpeed = 4.5f;
        public float sprintSpeed = 8f;
        public float jumpHeight = 1.1f;
        public float gravity = -20f;
        public float lookSensitivity = 2.2f;
        [Tooltip("Speed multiplier when moving BACKWARD. Scales with how backward the input is, so a pure retreat pays in full, a pure strafe pays nothing, and a diagonal is proportionate — a threshold would snap between the two and let you dodge the penalty by strafing at 89 degrees.\n\nBacking away should be a commitment, not a free reposition. 1 = no penalty.")]
        [Range(0.2f, 1f)] public float backwardSpeedMultiplier = 0.5f;
        public float maxSlopeAngle = 45f;
        public float maxStepHeight = 0.5f;

        [Header("Crouch / sneak")]
        [Tooltip("Hold to crouch. Moving slowly means you shove physics objects gently — a crouched player eases a door open instead of banging it, so it stays under the door's noise threshold. Stealth falls out of the physics rather than being special-cased.")]
        public KeyCode crouchKey = KeyCode.LeftControl;
        public KeyCode crouchMouseButton = KeyCode.Mouse4;
        [Tooltip("Move speed while crouched. Keep it well under walkSpeed — this is what makes doors silent.")]
        public float crouchSpeed = 1.6f;
        [Tooltip("Capsule height while crouched (standing height is taken from the CharacterController at Awake).")]
        public float crouchHeight = 1.1f;
        [Tooltip("How fast the capsule/camera ease between stand and crouch.")]
        public float crouchTransitionSpeed = 8f;
        [Tooltip("What counts as a ceiling when checking whether you can stand back up. Exclude the Player layer.")]
        public LayerMask ceilingMask = ~0;

        [Header("Ladder climbing")]
        [Tooltip("Vertical speed while inside a LadderClimbZone (W up, S down).")]
        public float climbSpeed = 3f;
        [Tooltip("Horizontal speed multiplier while climbing — enough to adjust sideways or step off, not enough to sprint mid-air.")]
        [Range(0f, 1f)] public float climbHorizontalDamp = 0.35f;
        [Tooltip("How far off the ladder you may be looking to START climbing, in degrees. You climb a ladder facing it; without this, holding forward carried you up while looking sideways or fully backwards.\n\nMeasured on the HORIZONTAL heading only, so looking up at the opening you are climbing toward — or down at your feet — never breaks the climb. That is the natural thing to do on a ladder and gating on it would be maddening.")]
        [Range(10f, 170f)] public float ladderFacingAngle = 75f;
        [Tooltip("How far you must turn before you LET GO once climbing. Must exceed ladderFacingAngle: mouse look varies continuously, so a single threshold flaps on and off around the boundary and drops you repeatedly while you glance around — the same hysteresis NpcBrain's approach bands and TorchAudioPool's steal margin exist for.")]
        [Range(10f, 179f)] public float ladderReleaseAngle = 105f;

        [Header("Developer UI")]
        [Tooltip("Draws the control list in the top-right corner. Dev aid — turn it off for a real build.")]
        public bool showControls = true;
        [Tooltip("Font size for the dev overlay. The list has grown well past what 18 could fit; the box sizes itself to the text, so this is the only dial.")]
        [Range(8, 24)] public int overlayFontSize = 12;
        [Tooltip("Highest depth PgUp will climb to. A cap because grid size scales with depth — very high depths generate huge, slow dungeons.")]
        public int maxDebugDepth = 20;

        [Header("External impulse (dash / knockback)")]
        [Tooltip("How fast an AddImpulse velocity (e.g. a shield-bash lunge) decays, per second. Higher = a shorter, snappier burst. ~10 gives a ~0.15s lunge.")]
        public float externalDamping = 10f;

        [Header("Push resistance (don't let a crowd shove the player through walls)")]
        [Tooltip("A microscopic NUMERICAL-NOISE guard only (m) — not a physical allowance. Same fix as NpcLocomotion.RejectUnwantedPush, mirrored: CharacterController.Move() always resolves whatever overlap it finds itself in, regardless of requested motion. A crowd of NPCs converging on the player each run their OWN Move() every frame, and that overlap resolution against the player's capsule accumulates displacement with nothing to do with player input — enough simultaneous pushers in one frame can exceed wall thickness and tunnel the player through. Whenever actual horizontal displacement exceeds intended (input + external impulse) by more than this tolerance, the excess is corrected out.")]
        public float pushTolerance = 0.0005f;
        [Tooltip("Log per-frame intended vs actual horizontal displacement when it gets corrected — diagnostic for crowd-push investigations.")]
        public bool debugPush = false;

        /// <summary>
        /// Ask to be slowed this frame. Multipliers COMPOSE, and the request expires on its own.
        ///
        /// THIS REPLACES A SETTABLE `moveScaleOverride` THAT WAS ALREADY BROKEN WITH TWO WRITERS.
        /// That property was a LATCH whose contract was "reset it to 1 when done" — so drawing the
        /// bow (0.65) and then charging a heavy swing (0.5) had each clobber the other, and
        /// releasing the charge reset the player to FULL SPEED while still drawing. The same latch
        /// shape that stuck a sword mid-pose through `ViewmodelSway.SetAttackPose`, and the reason
        /// `PlayerFov`, `CameraKick.SetSustained` and `PlayerVignette` are all frame-stamped.
        ///
        /// MULTIPLICATIVE, NOT ADDITIVE — unlike PlayerFov, whose offsets sum. Two independent
        /// reasons to be at half speed should leave you at a quarter, not at zero: summing
        /// penalties can reach a dead stop from two individually reasonable values, while
        /// multiplying them cannot. It also means order never matters and no caller needs to know
        /// what else is asking.
        ///
        /// Stop calling and full speed returns immediately, so a caller that dies mid-effect (a
        /// weapon swap, the player dying, a regenerate) cannot strand the player crawling.
        /// </summary>
        public void RequestMoveScale(float multiplier)
        {
            if (moveScaleFrame != Time.frameCount)
            {
                moveScaleFrame = Time.frameCount;
                pendingMoveScale = 1f;
            }
            pendingMoveScale *= Mathf.Clamp(multiplier, 0.01f, 1f);
        }

        float pendingMoveScale = 1f;
        int moveScaleFrame = -1;

        /// <summary>The combined multiplier asked for this frame, or 1 if nobody asked.</summary>
        public float MoveScale => moveScaleFrame >= Time.frameCount - 1 ? pendingMoveScale : 1f;

        /// <summary>
        /// Add a one-shot horizontal velocity that decays over the next moment — a
        /// dash/lunge/knockback. Folded into the same CharacterController.Move as normal
        /// movement, so it still collides (you can't lunge through a wall) and composes
        /// with WASD. Vertical is ignored; use jump/gravity for that.
        /// </summary>
        public void AddImpulse(Vector3 velocity)
        {
            velocity.y = 0f;
            externalVelocity += velocity;
        }

        /// <summary>
        /// The live decaying dash/knockback velocity (horizontal). Exposed so the shield
        /// bash's plow can carry NPCs at the player's ACTUAL current lunge speed rather
        /// than a copied constant — the carry then decays with the lunge automatically,
        /// one source of truth instead of two numbers that can drift apart.
        /// </summary>
        public Vector3 ExternalVelocity => externalVelocity;

        /// <summary>
        /// A SUSTAINED external velocity, re-asserted every frame by whoever owns it — a tether,
        /// a conveyor, a current. Folded into the same cc.Move as everything else, so it still
        /// collides and still composes with WASD.
        ///
        /// SEPARATE FROM AddImpulse BECAUSE THE TWO ARE DIFFERENT QUANTITIES, and faking this
        /// one with the other is a documented trap: `externalVelocity` DECAYS, which is what
        /// makes a hit read as a hit, so re-adding an impulse every frame silently resets that
        /// decay forever and reads as a bug to whoever finds it. NpcLocomotion split
        /// SetPlowVelocity out from AddImpulse for exactly this reason; this is the player's
        /// half of the same distinction.
        ///
        /// FRAME-STAMPED, NOT LATCHED: stop calling and it stops applying. Same contract as
        /// CameraKick.SetSustained and PlayerFov.AddOffset, and for the same reason — a driver
        /// that dies mid-effect (the player lets go, dies, the dungeon regenerates) must not be
        /// able to strand the player being dragged forever.
        /// </summary>
        public void SetSustainedVelocity(Vector3 velocity)
        {
            velocity.y = 0f;
            sustainedVelocity = velocity;
            sustainedFrame = Time.frameCount;
        }

        Vector3 sustainedVelocity;
        int sustainedFrame = -1;

        Vector3 ActiveSustained =>
            sustainedFrame >= Time.frameCount - 1 ? sustainedVelocity : Vector3.zero;

        /// <summary>True while crouched. Read by anything that cares how quiet the player is (future NPC alerting).</summary>
        public bool IsCrouching { get; private set; }
        // Count only intentional travel. Controller velocity includes collision
        // correction even when we restore the player's position after Move.
        internal float StrideSpeed { get; private set; }
        /// <summary>Current horizontal speed (m/s). Physics pushes scale off this, so how hard you shove things follows how fast you're actually moving.</summary>
        public float HorizontalSpeed => new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude;
        /// <summary>Grounded this frame. Head bob reads it so the camera doesn't bob mid-air. Flickers on step descents (see PlayerFootsteps' coyote time), so smooth anything that keys off it.</summary>
        public bool IsGrounded => cc != null && cc.isGrounded;

        /// <summary>
        /// INTENDED horizontal speed (m/s) this frame — input direction × the current
        /// speed (walk/sprint/crouch), BEFORE the world blocks it. The push system reads
        /// this so shouldering a stuck door still delivers a real shove (see IMoveIntent):
        /// achieved velocity drops to ~0 against a door, but intent stays high while you
        /// keep walking into it. Crouch lowers it, so sneaking still eases doors gently.
        /// </summary>
        public float IntendedSpeed { get; private set; }

        /// <summary>
        /// The same intent as <see cref="IntendedSpeed"/> but with its DIRECTION kept — where
        /// the player is trying to go, before the world blocks it.
        ///
        /// Exists for the same reason the scalar does, and the reason generalises: anything
        /// measuring effort against something the player is PRESSED AGAINST must read intent,
        /// because achieved displacement collapses to zero exactly when they are leaning on it.
        /// That cost a real bug on doors (shouldering a stuck door delivered almost no torque)
        /// and again on crawlway grates, where hauling from arm's length at a wall produced no
        /// measurable movement at all.
        /// </summary>
        public Vector3 IntendedVelocity { get; private set; }

        /// <summary>
        /// Degrees of pitch the player's LOOK INPUT applied this frame. Negative = looked up.
        ///
        /// The vertical counterpart to IntendedVelocity, and it exists for the same reason: a
        /// system measuring how hard the player is fighting something needs their INTENT, and a
        /// tether that drags the camera back means the achieved pitch says nothing about how
        /// hard they resisted.
        /// </summary>
        public float LookPitchDelta { get; private set; }

        /// <summary>
        /// Drag the camera's pitch toward <paramref name="targetPitch"/> at
        /// <paramref name="degreesPerSecond"/>, re-asserted every frame by whoever owns it.
        ///
        /// FRAME-STAMPED, NOT LATCHED — stop calling and the camera is the player's again. Same
        /// contract as CameraKick.SetSustained, SetSustainedVelocity and PlayerFov.AddOffset,
        /// and for the same reason: a driver that dies mid-effect (let go, died, the dungeon
        /// regenerated) must not be able to strand the player staring at the floor.
        ///
        /// PITCH ONLY, deliberately. Yaw is left entirely free: pinning both axes is
        /// disorienting to the point of nausea, and having to hold your gaze DOWN while heaving
        /// is the whole feel — where you face while doing it does not matter.
        /// </summary>
        public void SetPitchTether(float targetPitch, float degreesPerSecond)
        {
            pitchTetherTarget = targetPitch;
            pitchTetherPull = degreesPerSecond;
            pitchTetherFrame = Time.frameCount;
        }

        float pitchTetherTarget, pitchTetherPull;
        int pitchTetherFrame = -1;

        CharacterController cc;
        bool encounterTour;
        int tourIndex;
        Vector3 externalVelocity;   // decaying dash/knockback velocity (horizontal), driven by AddImpulse
        float pitch;
        float verticalVelocity;
        float standHeight;
        Vector3 standCenter;
        float standCamY;
        static readonly Collider[] ladderHits = new Collider[24];
        private GUIStyle style;
        private DungeonVisualizer dungeon;
        private PlayerCarry carry;
        private Health health;
        float takeoffY;
        Vector3 previousFeet;
        bool airborne;

        // Measure the height lost from the last support, not the apex of a jump.
        // A ladder catches the fall. Warps and floor changes start a fresh measurement.
        void TrackFall(Vector3 before, bool onLadder)
        {
            Vector3 feet = transform.TransformPoint(cc.center) - Vector3.up * (cc.height * .5f);
            Vector3 start = feet + (before - transform.position);
            if (!airborne || onLadder || (start - previousFeet).sqrMagnitude > .36f)
                takeoffY = start.y;
            previousFeet = feet;
            airborne = !onLadder && !cc.isGrounded;
            if (airborne || onLadder) return;

            float drop = takeoffY - feet.y;
            if (drop < 1.4f) return;

            if (dungeon && dungeon.Generator != null)
            {
                Vector3Int cell = Vector3Int.FloorToInt((feet + Vector3.up * .15f - dungeon.transform.position) / dungeon.cellSize);
                var pit = dungeon.Generator.PitAt(cell);
                if (pit != null && cell.y == pit.BottomY && TryGetComponent<PlayerFootsteps>(out var steps))
                    steps.PitImpact(drop);
            }

            if (drop <= 2.1f || !health || health.IsDead) return;
            health.TakeDamage(new DamageInfo
            {
                amount = Mathf.CeilToInt((drop - 2.1f) * 8f), type = DamageType.Fall,
                point = feet, direction = Vector3.down
            });
        }
        static readonly RoomType[] warpRoomTypes = (RoomType[])Enum.GetValues(typeof(RoomType));

        /// <summary>Warp targets that are NOT room types, appended after them. Sewer chambers
        /// and crawlways are registry entries rather than RoomTypes (§4), and they are also the
        /// two spaces you cannot reach without breaking a grate and crawling — so they are worth
        /// far more on this list than most of the rooms are.</summary>
        static readonly string[] warpSpaces = { "Sewer Chamber", "Crawlway Mouth", "Manhole", "Gate (near side)" };

        int warpTypeIndex;

        int WarpTargetCount => warpRoomTypes.Length + warpSpaces.Length;

        string WarpTargetLabel => warpTypeIndex < warpRoomTypes.Length
            ? warpRoomTypes[warpTypeIndex].ToString()
            : warpSpaces[warpTypeIndex - warpRoomTypes.Length];

        [Min(0)] public float sprintCostPerSecond=16;
        MeleeStamina stamina;
        bool sprintSpent;

        bool WantsSprint(bool held,Vector3 input)
        {
            if (!held || input.sqrMagnitude<.01f) { sprintSpent=false; return false; }
            if (stamina.Exhausted) sprintSpent=true;
            return !sprintSpent && !IsCrouching;
        }

        void Awake()
        {
            if (!TryGetComponent(out stamina)) stamina=gameObject.AddComponent<MeleeStamina>();
            cc = GetComponent<CharacterController>();
            cc.slopeLimit = maxSlopeAngle;
            cc.stepOffset = maxStepHeight;
            carry = GetComponent<PlayerCarry>();
            health = GetComponent<Health>();

            standHeight = cc.height;
            standCenter = cc.center;
            if (cam != null) standCamY = cam.localPosition.y;
        }

        void Start()
        {
            if (health)
            {
                if (!TryGetComponent<PotionBelt>(out _)) gameObject.AddComponent<PotionBelt>();
                if (!TryGetComponent<PlayerExposure>(out _)) gameObject.AddComponent<PlayerExposure>();
                PlayerVitals.Attach(health, cam);
            }
            if (!TryGetComponent<PauseMenu>(out _)) gameObject.AddComponent<PauseMenu>();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            style = new GUIStyle();
            style.fontSize = overlayFontSize;
            style.normal.textColor = Color.white;
            style.alignment = TextAnchor.UpperRight;

            // For the dev overlay's seed readout. The seed is randomized at
            // generate time (randomizeSeedOnGenerate), so the overlay reads it
            // live from the visualizer rather than caching a number that goes
            // stale the moment someone presses F1 for a new dungeon.
            dungeon = FindObjectOfType<DungeonVisualizer>();
            encounterTour = dungeon && dungeon.TryGetComponent<DungeonPopulation>(out var population) && population.playtest;
        }

        void Update()
        {
            StrideSpeed=0;
            if (Hitstop.Paused || CoopSession.Down || CoopSession.Waiting) return;
            if (FloorTransition.Active) return;
            if (!Campaign.Active)
            {
                if (Input.GetKeyDown(KeyCode.F10) && dungeon)
                {
                    ToggleGrotto();
                    return;
                }
                if (grotto && grotto.activeSelf && (Input.GetKeyDown(KeyCode.F1) ||
                    Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.PageUp) ||
                    Input.GetKeyDown(KeyCode.PageDown))) ToggleGrotto();
                if (Input.GetKeyDown(KeyCode.F1) && dungeon)
                {
                    FloorTransition.Begin(dungeon.config.depth, dungeon.config.depth, null);
                    return;
                }
                // PgUp / PgDn: change depth but keep the SAME seed, so you can watch
                // one seed grow/shrink with depth. Pinning the seed is what makes the
                // comparison meaningful rather than just a different random dungeon.
                if (Input.GetKeyDown(KeyCode.F11) && !CoopSession.Live && Time.timeScale>0 && dungeon)
                {
                    PreviewRegion();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.PageUp)) ChangeDepth(+1);
                if (Input.GetKeyDown(KeyCode.PageDown)) ChangeDepth(-1);
                if (encounterTour && Input.GetKeyDown(KeyCode.N)) NextEncounter();

                // Home / End: cycle the warp-target RoomType; F2: teleport there. Lets
                // you jump straight to a Throne/Shrine/etc. to check its props/lighting
                // without walking the whole generated layout to find one.
                if (Input.GetKeyDown(KeyCode.Home)) warpTypeIndex = (warpTypeIndex - 1 + WarpTargetCount) % WarpTargetCount;
                if (Input.GetKeyDown(KeyCode.End)) warpTypeIndex = (warpTypeIndex + 1) % WarpTargetCount;
                if (Input.GetKeyDown(KeyCode.F2))
                {
                    if (dungeon && dungeon.config.depth>=7 && !CoopSession.Live && !Campaign.Active &&
                        (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
                    {
                        if(VisitFuneral())return;
                        if(!VisitPipe())PlayerMessage.Show("No accessible speaking pipe on this landing.");
                    }
                    else if (dungeon && dungeon.config.depth==4 && !CoopSession.Live &&
                        (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
                    {
                        if(!VisitAda())PlayerMessage.Show("No clear place beside the ration list.");
                    }
                    else if (warpTypeIndex < warpRoomTypes.Length) WarpToRoomType(warpRoomTypes[warpTypeIndex]);
                    else WarpToSpace(warpTypeIndex - warpRoomTypes.Length);
                }
            }

            // Cursor capture.
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            // Look. A heavy carry drags the turn rate down too, so the whole body
            // reads as loaded — same mass signal as the move-speed penalty.
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                float look = lookSensitivity * GameOptions.Sensitivity;
                if (carry != null) look *= carry.CarryTurnMultiplier;
                transform.Rotate(0f, Input.GetAxis("Mouse X") * look, 0f);
                float pitchBefore = pitch;
                pitch -= Input.GetAxis("Mouse Y") * look;
                pitch = Mathf.Clamp(pitch, -89f, 89f);
                // Measured BEFORE the tether below, so it reports how hard the player pushed
                // rather than how far the camera actually got — intent, not achievement.
                LookPitchDelta = pitch - pitchBefore;
            }
            else LookPitchDelta = 0f;

            // The tether drags pitch back after input has been applied, so a player holding
            // their gaze up is in a genuine tug of war rather than simply winning.
            if (pitchTetherFrame >= Time.frameCount - 1)
            {
                pitch = Mathf.MoveTowards(pitch, pitchTetherTarget, pitchTetherPull * Time.deltaTime);
                pitch = Mathf.Clamp(pitch, -89f, 89f);
            }
            if (cam != null)
                cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            UpdateCrouch();

            // Move.
            Vector3 input = new Vector3(Input.GetAxis("Horizontal"), 0f, Input.GetAxis("Vertical"));
            MovePlayer(input,Input.GetKey(KeyCode.LeftShift));
        }

        void MovePlayer(Vector3 input,bool shift)
        {
            input = Vector3.ClampMagnitude(input, 1f);
            bool climbing=OnLadder();
            bool sprint=!climbing && WantsSprint(shift,input);
            float speed = IsCrouching ? crouchSpeed
                        : sprint ? sprintSpeed
                        : walkSpeed;
            // Carrying something heavy drags you down — mass is the one dial for
            // weight across carry lag, throw force, and now movement.
            if (carry != null) speed *= carry.CarrySpeedMultiplier;
            // Everything currently asking to slow us: a drawn bow, a charging heavy swing, a
            // heavy weapon in hand. Composed by RequestMoveScale rather than fought over.
            speed *= MoveScale;
            if(Alchemy.Active(this,Tonic.Windstep))speed*=1.18f;

            // BACKPEDALLING IS SLOW, AND IT SCALES WITH HOW BACKWARD YOU ARE rather than being a
            // flag. A threshold ("is z negative") would make a diagonal retreat snap between full
            // and half speed as the stick crosses an invisible line, and would let a player
            // sidestep the penalty entirely by strafing at 89 degrees. Interpolating on the
            // backward COMPONENT means a pure retreat pays in full, a pure strafe pays nothing,
            // and everything between is proportionate — which is also what makes backing away
            // from a goblin feel committed rather than free.
            //
            // Applied to the whole vector, not just its z: at half speed a diagonal retreat should
            // stay a diagonal, and scaling one axis would bend the direction you actually travel
            // away from the direction you asked for.
            if (backwardSpeedMultiplier < 1f && input.z < 0f)
                speed *= Mathf.Lerp(1f, backwardSpeedMultiplier, Mathf.Clamp01(-input.z));
            Vector3 horizontal = transform.TransformDirection(input) * speed;

            // How hard we're TRYING to move (before the world blocks it) — the push
            // system scales its shove by this, not achieved velocity, so leaning on a
            // stuck door still delivers torque. Zero when giving no input.
            IntendedVelocity = new Vector3(horizontal.x, 0f, horizontal.z);
            IntendedSpeed = IntendedVelocity.magnitude;

            if (climbing)
            {
                // Climb: gravity off, W/S map to up/down, horizontal damped
                // (enough to adjust or step off at the top). Exiting the zone
                // — cresting the opening or stepping away at the bottom —
                // returns to normal movement automatically.
                verticalVelocity = input.z * climbSpeed;
                horizontal *= climbHorizontalDamp;
            }
            else
            {
                // Gravity & jump.
                if (cc.isGrounded)
                {
                    verticalVelocity = -2f; // small downward stick so isGrounded stays reliable on ramps
                    if (Input.GetKeyDown(KeyCode.Space))
                        verticalVelocity = Mathf.Sqrt(2f * -gravity * jumpHeight);
                }
                verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 horizontalIntent = (horizontal + externalVelocity + ActiveSustained) * Time.deltaTime;
            if (!climbing && cc.isGrounded)
                horizontalIntent += LimestoneGrotto.CurrentAt(transform.TransformPoint(cc.center)-Vector3.up*(cc.height*.5f))*Time.deltaTime;
            Vector3 beforePos = transform.position;
            cc.Move(horizontalIntent + Vector3.up * verticalVelocity * Time.deltaTime);

            // Reject any horizontal displacement beyond what input/impulse actually
            // asked for this frame — see the pushTolerance tooltip for why. Vertical
            // is left alone (gravity/jump/ladder resolution is legitimate).
            Vector3 afterPos = transform.position;
            TrackFall(beforePos, climbing);
            Vector3 rawHorizontal = new Vector3(afterPos.x - beforePos.x, 0f, afterPos.z - beforePos.z);
            StrideSpeed = climbing || Time.deltaTime <= 0 ? 0 :
                Mathf.Clamp(Vector3.Dot(rawHorizontal, horizontal.normalized) / Time.deltaTime, 0, horizontal.magnitude);
            if (sprint && sprintCostPerSecond>0 && Vector3.Dot(rawHorizontal, horizontal.normalized)>.1f*Time.deltaTime)
                stamina.Drain(sprintCostPerSecond*Time.deltaTime);
            float intendedMag = horizontalIntent.magnitude;
            float overshoot = rawHorizontal.magnitude - intendedMag;
            if (overshoot > pushTolerance)
            {
                Vector3 excess = rawHorizontal - rawHorizontal.normalized * intendedMag;
                transform.position -= excess;
                if (debugPush)
                    Debug.Log($"[PlayerPush] intended={intendedMag:0.0000}m rawActual={rawHorizontal.magnitude:0.0000}m corrected excess={excess.magnitude:0.0000}m", this);
            }

            // The dash/knockback burst bleeds off exponentially (frame-rate independent).
            externalVelocity *= Mathf.Exp(-externalDamping * Time.deltaTime);

        }

        /// <summary>Bump run depth by delta, pin the current seed, and rebuild.</summary>
        void ChangeDepth(int delta)
        {
            if (dungeon == null) return;
            int next = Mathf.Clamp(dungeon.config.depth + delta, 1, Mathf.Max(1, maxDebugDepth));
            if (next == dungeon.config.depth) return; // already at the clamp — nothing to rebuild

            FloorTransition.Begin(dungeon.config.depth, next, dungeon.seed);
        }

        /// <summary>
        /// Teleport the player into the first room of the given type this seed —
        /// jump straight to a Throne/Shrine/etc. to check its props/lighting
        /// without walking the generated layout to find one. Same ground-snap
        /// approach as DungeonPlayerSpawner (RaycastAll + nearest-to-nominal-floor),
        /// so a warp lands exactly where a fresh spawn there would have.
        /// </summary>
        void WarpToRoomType(RoomType type)
        {
            if (dungeon == null || dungeon.Generator == null) return;

            Room room = null;
            foreach (var r in dungeon.Generator.Rooms)
                if (r.Type == type) { room = r; break; }

            if (room == null)
            {
                Debug.LogWarning($"[Warp] No {type} room this seed.");
                return;
            }

            WarpToCell(room.InteriorFloorCell, $"{type} room");
        }

        /// <summary>
        /// Warp to one of the spaces that is NOT a RoomType — sewer chambers and crawlways.
        ///
        /// They need their own path precisely because they are not rooms: they are registry
        /// entries whose cells are typed Hallway or left solid (§4), which is what lets a 1.5m
        /// bore exist at all. They also happen to be the two hardest places in the dungeon to
        /// reach on foot for testing — a chamber needs a grate broken and a tunnel crawled —
        /// which is exactly why they belong on this list.
        /// </summary>
        void WarpToSpace(int spaceIndex)
        {
            var gen = dungeon != null ? dungeon.Generator : null;
            if (gen == null) return;

            // NEAREST, NOT FIRST. These are debug jumps taken while testing one thing, and a
            // dungeon can hold several of each — landing at whichever the list happened to
            // return first means walking back to the one you were actually looking at.
            bool found = false;
            Vector3Int best = default;
            float bestSq = float.MaxValue;
            string label = spaceIndex == 0 ? "sewer chamber"
                         : spaceIndex == 1 ? "sewer mouth"
                         : spaceIndex == 2 ? "manhole" : "gate (near side)";

            void Consider(Vector3Int cell)
            {
                Vector3 world = dungeon.transform.position +
                                ((Vector3)cell + Vector3.one * 0.5f) * dungeon.cellSize;
                float sq = (world - transform.position).sqrMagnitude;
                if (sq >= bestSq) return;
                bestSq = sq; best = cell; found = true;
            }

            if (spaceIndex == 3)
            {
                // THE POINT OF THIS WARP IS TO CHECK WHICH SIDE YOU LAND ON. It deliberately
                // takes the cell from the gate's own NearCells — the generator's answer to
                // "your side with this shut" — rather than picking a neighbour by geometry.
                // Landing somewhere and finding the lever unreachable is then a REAL finding
                // about the reachability walk, not an artefact of the warp having guessed.
                //
                // Backed off a couple of cells so the gate is in front of you rather than in
                // your face, and so you can see whether a lever is between you and it.
                foreach (var g in gen.Gates)
                {
                    Vector3Int stand = g.Cell;
                    int bestStep = -1;
                    foreach (var c in g.NearCells)
                    {
                        int step = Mathf.Abs(c.x - g.Cell.x) + Mathf.Abs(c.y - g.Cell.y) * 4 +
                                   Mathf.Abs(c.z - g.Cell.z);
                        // Nearest cell at least 2 steps out — closer than that and a portcullis
                        // fills the view; further and you cannot tell which side you are on.
                        if (step < 2) continue;
                        if (bestStep >= 0 && step >= bestStep) continue;
                        bestStep = step; stand = c;
                    }
                    if (bestStep < 0) stand = g.Cell;   // near side is tiny; take what there is
                    Consider(stand);
                }

                if (!found)
                {
                    Debug.LogWarning("[Warp] No gates this seed — check the [Gates] log for how many " +
                                     "candidates were dropped, and at what depth gates start.");
                    return;
                }
                WarpToCell(best, label);
                return;
            }

            foreach (var cw in gen.Crawlways)
            {
                if (spaceIndex == 0)
                {
                    foreach (var ch in cw.Chambers)
                    {
                        // Prefer a cell that ISN'T the entry tile — on a wide chamber that tile
                        // is a 1x1 vestibule, and landing in it puts you nose-first against the
                        // grate you came to look past.
                        Vector3Int target = ch.MouthCell;
                        foreach (var c in ch.Cells)
                            if (c != ch.MouthCell) { target = c; break; }
                        Consider(target);
                    }
                }
                else if (spaceIndex == 1)
                {
                    // A mouth's OPEN cell, not a bore cell: it puts you in the room facing the
                    // grate. Standing IN a bore would wedge a 1.8m capsule in a 1.5m tube — the
                    // crouch is what makes bores passable, and a warp does not crouch you.
                    foreach (var m in cw.Mouths) Consider(m.OpenCell);
                }
                else
                {
                    // NOT THE MANHOLE CELL ITSELF — its floor slab is suppressed, so warping onto
                    // it drops you straight down the shaft before you have seen the cover. Land
                    // on a neighbouring cell of the same prison and look at it instead.
                    foreach (var mh in cw.Manholes) Consider(BesideManhole(gen, mh.OpenCell));
                }
            }

            if (!found) { Debug.LogWarning($"[Warp] No {label} this seed."); return; }
            WarpToCell(best, label);
        }

        /// <summary>
        /// A cell to stand on to LOOK AT a manhole, rather than the hole itself.
        ///
        /// Falls back outward through the prison: a neighbouring cell of the same cell block, then
        /// its doorway tile, then the corridor outside. A 1x1 prison whose only tile IS the drain
        /// has nowhere inside to stand, and warping into the opening would drop the player down
        /// the shaft — which is a fine thing to do on purpose and a terrible way to arrive.
        /// </summary>
        static Vector3Int BesideManhole(DungeonGenerator gen, Vector3Int openCell)
        {
            var prison = gen.PrisonAt(openCell);
            if (prison != null)
            {
                foreach (var c in prison.Cells)
                    if (c != openCell && !gen.IsManholeOpening(c)) return c;
                if (prison.MouthCell != openCell) return prison.MouthCell;
                return prison.HallCell;
            }
            return openCell;
        }

        // A preview-only shortcut. Find a standing spot with a clear view,
        // never the mob's cell or a low tunnel on the Crawler surface.
        void NextEncounter()
        {
            var root = dungeon.transform.Find("DungeonNpcs");
            if (!root) return;
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            for (int i=0; i<root.childCount; i++)
            {
                tourIndex %= root.childCount;
                var mob = root.GetChild(tourIndex++);
                if (!mob.TryGetComponent<NpcBrain>(out var brain) || !brain.isActiveAndEnabled) continue;
                Vector3 focus = mob.position + Vector3.up * .85f;
                for (int j=0; j<24; j++)
                {
                    Vector3 offset = Quaternion.Euler(0,45*(j%8),0)*mob.forward*(7-1.5f*(j/8));
                    if (!NavMesh.SamplePosition(mob.position+offset,out var hit,.8f,filter)) continue;
                    Vector3 p = hit.position;
                    float r = cc.radius+.04f;
                    if (Physics.CheckCapsule(p+Vector3.up*(r+.12f),p+Vector3.up*(cc.height-r+.12f),
                        r,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(p+Vector3.up*1.5f,focus,out var wall,Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) && !wall.transform.IsChildOf(mob)) continue;
                    cc.enabled=false;
                    transform.position=p+Vector3.up*(cc.height*.5f+.1f)-transform.TransformVector(cc.center);
                    transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(focus-p,Vector3.up));
                    pitch=7;
                    cc.enabled=true;
                    externalVelocity=Vector3.zero;
                    verticalVelocity=0;
                    Debug.Log($"[Tour] {mob.name} ({brain.post?.Role}) from {Vector3.Distance(p,mob.position):F1}m");
                    return;
                }
            }
        }

        GameObject grotto;
        CavernBranch visiting;
        Vector3 returnPoint;
        Quaternion returnFacing;
        float returnPitch;

        internal void ToggleGrotto()
        {
            var branch=dungeon.Generator?.Cavern;
            if(branch!=null)
            {
                bool arriving=visiting!=branch;
                if(arriving)
                {
                    returnPoint=transform.position;
                    returnFacing=transform.rotation;
                    returnPitch=pitch;
                }
                visiting=arriving?branch:null;
                cc.enabled=false;
                var approach=dungeon.transform.position+branch.Entrance-(Vector3)branch.Direction*1.5f;
                transform.SetPositionAndRotation(arriving ? approach+Vector3.up*(cc.height*.5f+.13f)-cc.center : returnPoint,
                    arriving?Quaternion.LookRotation(branch.Direction):returnFacing);
                pitch=arriving?0:returnPitch;
                cc.enabled=true;
                externalVelocity=Vector3.zero;
                verticalVelocity=0;
                return;
            }
            if (!grotto) grotto = LimestoneGrotto.Create(dungeon);
            bool entering = !grotto.activeSelf;
            if (entering)
            {
                returnPoint = transform.position;
                returnFacing = transform.rotation;
                returnPitch = pitch;
            }
            grotto.SetActive(entering);
            cc.enabled = false;
            transform.SetPositionAndRotation(entering ? grotto.transform.position +
                Vector3.up * (3.25f + cc.height * .5f) : returnPoint,
                entering ? Quaternion.identity : returnFacing);
            pitch = entering ? 0 : returnPitch;
            cc.enabled = true;
            externalVelocity = Vector3.zero;
            verticalVelocity = 0;
        }

        internal bool VisitAda()
        {
            if (Campaign.Active || CoopSession.Live || !dungeon || dungeon.config.depth!=4) return false;
            var scene=dungeon.GetComponentInChildren<AdaEncounter>();
            if (!scene) return false;
            if(!VisitFitting(scene.transform,1.36f,1.8f))return false;
            scene.Rehearse();
            return true;
        }

        internal bool VisitFuneral()
        {
            if(Campaign.Active || CoopSession.Live || !dungeon)return false;
            var echo=dungeon.GetComponentInChildren<FuneralEcho>();
            return echo && (VisitFitting(echo.transform,0,1.34f) || VisitFitting(echo.transform,0,1.95f));
        }

        internal bool VisitPipe()
        {
            if(Campaign.Active || CoopSession.Live || !dungeon)return false;
            var pipe=dungeon.GetComponentInChildren<StolenVoice>();
            return pipe && (VisitFitting(pipe.transform,0,1.55f) || VisitFitting(pipe.transform,0,2.05f));
        }

        bool VisitFitting(Transform rail,float height,float distance)
        {
            var foot=rail.position-Vector3.up*height;
            var mask=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            foreach(float offset in new[]{0f,.32f,-.32f,.65f,-.65f})
            {
                var at=foot+rail.forward*distance+rail.right*offset;
                if(!NavMesh.SamplePosition(at,out var ground,.4f,NavMesh.AllAreas))continue;
                var p=ground.position;
                if(Physics.CheckCapsule(p+Vector3.up*(cc.radius+.08f),p+Vector3.up*(cc.height-cc.radius),
                    cc.radius,mask,QueryTriggerInteraction.Ignore))continue;
                cc.enabled=false;
                transform.position=p+Vector3.up*(cc.height*.5f+.06f)-transform.TransformVector(cc.center);
                transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(rail.position-p,Vector3.up));
                cc.enabled=true;
                FaceOpening(10);
                externalVelocity=Vector3.zero;
                verticalVelocity=0;
                return true;
            }
            return false;
        }

        int nextRegion;
        internal void PreviewRegion()
        {
            var sites=dungeon.Generator.Regions.Sites;
            if(sites.Count==0){PlayerMessage.Show("No local regions on this depth");return;}
            int index=nextRegion++%sites.Count;
            var site=sites[index];
            var room=dungeon.Generator.Rooms.Find(r=>r.Contains(site.Cell));
            // A region's centre can be occupied by a table, altar, patrol or column.
            // Check the player's capsule before committing the warp.
            bool Clear(Vector3Int cell)
            {
                if(room==null || !room.Contains(cell) || room.Holes.Contains(cell) ||
                    PropSnap.NearStair(dungeon.Generator.Grid,cell))return false;
                var floor=dungeon.transform.position+((Vector3)cell+new Vector3(.5f,0,.5f))*dungeon.cellSize;
                float r=cc.radius+.09f;
                return !Physics.CheckCapsule(floor+Vector3.up*(r+.16f),
                    floor+Vector3.up*(1.88f-r),r,~0,QueryTriggerInteraction.Ignore);
            }
            for(int radius=0;radius<=4;radius++)
            for(int x=-radius;x<=radius;x++)
            for(int z=-radius;z<=radius;z++)
            {
                var cell=site.Cell+new Vector3Int(x,0,z);
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=radius || !Clear(cell))continue;
                WarpToCell(cell,site.Definition.Label);
                PlayerMessage.Show($"{site.Definition.Label}   ·   {index+1}/{sites.Count}   ·   Seed {dungeon.seed}");
                return;
            }
            PlayerMessage.Show("No clear footing in "+site.Definition.Label);
        }

        /// <summary>Shared teleport, so every warp target snaps to the floor the same way.</summary>
        void WarpToCell(Vector3Int fc, string what)
        {
            Vector3 floorWorld = dungeon.transform.position + new Vector3(fc.x + 0.5f, fc.y, fc.z + 0.5f) * dungeon.cellSize;
            Vector3 dest = floorWorld + Vector3.up * (cc.height * 0.5f + 0.1f);

            Vector3 rayStart = floorWorld + Vector3.up * (dungeon.cellSize * 0.9f);
            var hits = Physics.RaycastAll(rayStart, Vector3.down, dungeon.cellSize * 3f);
            if (hits.Length > 0)
            {
                RaycastHit best = hits[0];
                float bestDelta = Mathf.Abs(best.point.y - floorWorld.y);
                for (int i = 1; i < hits.Length; i++)
                {
                    float delta = Mathf.Abs(hits[i].point.y - floorWorld.y);
                    if (delta < bestDelta) { best = hits[i]; bestDelta = delta; }
                }
                dest = best.point + Vector3.up * (cc.height * 0.5f + 0.05f);
            }

            // Toggling the CharacterController off/on around the position write is
            // the safe way to teleport it — writing transform.position on an enabled
            // CC still lets its next Move() re-resolve overlap against the OLD
            // position's residual state.
            cc.enabled = false;
            transform.position = dest;
            cc.enabled = true;
            externalVelocity = Vector3.zero;
            verticalVelocity = 0f;

            Debug.Log($"[Warp] Warped to {what} at {dest}");
        }

        /// <summary>Which room (by type) the player is standing in right now, for the dev
        /// overlay. Reads PlayerRoomTracker — the SINGLE source shared with the fog, the
        /// map and the audio systems, so the readout cannot drift from what they act on.
        /// It used to compute the cell itself; that made the readout a second opinion
        /// rather than the same one.</summary>
        string CurrentRoomLabel()
        {
            if (dungeon == null || dungeon.Generator == null) return "-";
            // ONE retry, then stop — this is called from OnGUI, which Unity runs at LEAST twice a
            // frame (Layout and Repaint). `if (x == null) x = GetComponent()` caches only success,
            // so a miss here repeated several times per frame forever, and a failed GetComponent
            // in a development build builds its null-error string every time. Bounded, it is free.
            if (roomTracker == null && !triedRoomTracker)
            {
                triedRoomTracker = true;
                roomTracker = dungeon.GetComponent<PlayerRoomTracker>();
            }
            if (roomTracker == null || !roomTracker.HasPlayer) return "-";
            roomTracker.Refresh();
            Room room = roomTracker.CurrentRoom;
            return room != null ? room.Type.ToString() : "Hallway";
        }
        PlayerRoomTracker roomTracker;
        // Latched so a MISS is remembered too — see CurrentRoomLabel.
        bool triedRoomTracker;

        /// <summary>
        /// Developer control list. Unity finds OnGUI by reflecting over the CLASS,
        /// so this has to live at class scope — nested inside Update() it's just an
        /// unused local function, which compiles clean and never runs.
        /// </summary>
        internal void RecallTurn(Quaternion turn)
        {
            transform.rotation=turn*transform.rotation;
            externalVelocity=turn*externalVelocity;
            sustainedVelocity=turn*sustainedVelocity;
            IntendedVelocity=turn*IntendedVelocity;
        }

        internal void FaceOpening(float down)
        {
            pitch = down;
            if (cam) cam.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        void OnGUI()
        {
            if (Campaign.Active) return;
            if (Hitstop.Paused || CoopSession.Down || CoopSession.Waiting) return;
            if (!showControls || style == null) return;

            // Seed + depth first, so a tester who hits an edge case can read the
            // exact (seed, depth) that produced it straight off the screen — the
            // dungeon is a pure function of those two, so that pair reproduces it.
            string header = dungeon != null
                ? $"Seed: {dungeon.seed}\nDepth: {dungeon.config.depth}\nRoom: {CurrentRoomLabel()}\n" +
                  $"Warp Target: {WarpTargetLabel}\n"
                : "";
            if (health != null)
                header += $"HP: {health.Current:0}/{health.max:0}\n";
            // A FAILED PASS IS SHOWN HERE, NOT LEFT TO THE CONSOLE. A generation error scrolls
            // away behind whatever the later passes log, and the dungeon it produced looks
            // broadly fine while silently missing all of one pass's content — which is exactly
            // how a GatePlacer NullReference read as "props stopped generating" for hours. On
            // screen beside the seed, it cannot be walked past, and the seed and depth needed to
            // reproduce it are already right there.
            if (dungeon != null && dungeon.FailedPasses.Count > 0)
                header += $"!! GENERATION FAILED: {string.Join(", ", dungeon.FailedPasses)}\n";
            if (header.Length > 0) header += "\n";

            string text = header +
                "Controls\n" +
                "---------\n" +
                "WASD - Move\n" +
                "Mouse - Look\n" +
                "Space - Jump\n" +
                "Shift - Sprint\n" +
                "Ctrl / Mouse4 - Crouch\n" +
                "E - Interact / Pick up / Drop\n" +
                "1 / 2 / 3 - Sword+Shield / Bow / Torch+Shield\nT - Snuff / relight ember\nF - Douse wall torch / light with torch\nG - Toss stone\n" +
                "LMB (hold) - Light Attack / Draw Bow\n" +
                "LMB (carrying) - Throw (winds up)\n" +
                "RMB (hold) - Shield Block / tap to Parry\n" +
                "MMB (hold, release) - Heavy Attack\n" +
                "Q - Push / hold and release to charge Bash\n" +
                "3 then LMB - Swing torch / sword cuts vines\n" +
                "H - Drink health potion\n" +
                "\n" +
                "Debug\n" +
                "---------\n" +
                "F1 - New Dungeon (same depth)\n" +
                (encounterTour ? "N - Next encounter\n" : "") +
                "PgUp/PgDn - Depth +/- (same seed)\n" +
                "F11 - Visit next region\n" +
                "Home/End - Warp Target Room +/-\n" +
                "F2 - Warp to Target Room\n" +
                (dungeon && dungeon.config.depth==4 && !CoopSession.Live ? "Shift+F2 - Visit Ada\n" : "") +
                "F10 - Limestone cavern / return\n" +
                "M - Map\n" +
                "P - Path to Exit\n" +
                "F3 - NPC Awareness  F4/F5 - Sight/Hearing off\n" +
                "F6 - Melee Reticle  F7 - Audio Voices\n" +
                "F8 - Torch Shadows on/off\n" +
                "F9 - Frame time / FPS\n" +
                "K / L - Damage Nearest NPC / Self\n" +
                "Esc - Pause";

            // SIZED FROM THE TEXT, not from authored numbers. A hardcoded Rect is a second
            // thing to keep in sync with the list, and it fails in the same silent way: add
            // a key, and the last line simply vanishes off the bottom. CalcSize honours the
            // font size too, so the size dial needs no matching box change.
            //
            // THE LIST ITSELF IS STILL AUTHORED TEXT with no link to the input code, so
            // nothing catches it drifting - it had already fallen behind the melee rebind
            // once, and by the next check was missing the weapon swap (a real gameplay
            // binding) plus seven debug keys that existed and were undiscoverable. Add the
            // line when you add the key.
            Vector2 size = style.CalcSize(new GUIContent(text));
            GUI.Label(new Rect(Screen.width - size.x - 10f, 10f, size.x, size.y), text, style);
        }

        /// <summary>
        /// Hold-to-crouch. Shrinks the capsule from the TOP (feet stay put) and
        /// drops the camera with it. Standing back up is blocked while something
        /// is overhead, so you can't clip through a low ceiling by releasing.
        /// </summary>
        void UpdateCrouch()
        {
            bool wantCrouch = Input.GetKey(crouchKey) || Input.GetKey(crouchMouseButton);

            // Can't stand up under a ceiling — stay crouched until it's clear.
            if (!wantCrouch && IsCrouching && CeilingBlocked())
                wantCrouch = true;

            IsCrouching = wantCrouch;

            float targetHeight = IsCrouching ? crouchHeight : standHeight;
            if (!Mathf.Approximately(cc.height, targetHeight))
            {
                float h = Mathf.MoveTowards(cc.height, targetHeight,
                                            crouchTransitionSpeed * Time.deltaTime * standHeight);
                float shrink = standHeight - h;

                cc.height = h;
                // Lower the centre by half the shrink so the capsule's FEET stay
                // planted and only the head comes down.
                cc.center = new Vector3(standCenter.x, standCenter.y - shrink * 0.5f, standCenter.z);

                if (cam != null)
                {
                    Vector3 p = cam.localPosition;
                    p.y = standCamY - shrink;
                    cam.localPosition = p;
                }
            }
        }

        /// <summary>Is there something directly overhead blocking a stand-up?</summary>
        bool CeilingBlocked()
        {
            float needed = standHeight - cc.height;
            if (needed <= 0.01f) return false;

            // Cast up from the top of the crouched capsule.
            float radius = Mathf.Max(0.05f, cc.radius - 0.05f);
            Vector3 top = transform.position + cc.center + Vector3.up * (cc.height * 0.5f - cc.radius);
            return Physics.SphereCast(top, radius, Vector3.up, out _, needed + 0.1f,
                                      ceilingMask, QueryTriggerInteraction.Ignore);
        }

        // Polled each frame rather than relying on OnTriggerEnter/Exit —
        // trigger callbacks can miss exits on teleports/regeneration, and a
        // small overlap probe against the capsule's center is trivially cheap.
        bool OnLadder()
        {
            Vector3 probe = transform.position + cc.center;
            int n = Physics.OverlapSphereNonAlloc(probe, cc.radius + 0.25f, ladderHits,
                                                  ~0, QueryTriggerInteraction.Collide);

            // Any zone we are FACING wins. A pit can put two ladders near each other, so pick
            // the one the player is actually addressing rather than whichever the overlap
            // returned first.
            LadderClimbZone best = null;
            float bestAngle = 999f;
            for (int i = 0; i < n; i++)
            {
                var hit = ladderHits[i];
                if (hit == null || !hit.isTrigger) continue;
                var zone = hit.GetComponentInParent<LadderClimbZone>();
                if (zone == null) continue;

                float angle = FacingAngleTo(zone);
                if (angle < bestAngle) { best = zone; bestAngle = angle; }
            }

            if (best == null) { climbing = false; return false; }

            // HYSTERESIS, not a single threshold. The heading varies continuously with the
            // mouse, so one boundary flaps on and off while you glance around — and here that
            // does not merely stutter, it DROPS YOU OFF THE LADDER. Enter strict, leave loose.
            float limit = climbing ? ladderReleaseAngle : ladderFacingAngle;
            climbing = bestAngle <= limit;
            return climbing;
        }

        /// <summary>
        /// Angle between where the player is heading and the direction a climber must face.
        ///
        /// HORIZONTAL ONLY. `transform.forward` is already yaw-only (pitch lives on the camera),
        /// but the zone's facing is flattened too so a ladder authored with any tilt still
        /// compares cleanly. Looking up at the opening above you is the natural thing to do
        /// while climbing and must never break the grip.
        /// </summary>
        float FacingAngleTo(LadderClimbZone zone)
        {
            if (!zone.HasFacing) return 0f;   // unset (hand-placed ladder): rule stands down
            Vector3 want = zone.FaceDirection;
            want.y = 0f;
            if (want.sqrMagnitude < 0.0001f) return 0f;
            return Vector3.Angle(transform.forward, want.normalized);
        }

        bool climbing;
        
    }
}
