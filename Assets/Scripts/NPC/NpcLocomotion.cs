using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    /// <summary>
    /// The NPC's BODY: pathfinding brain (NavMeshAgent) driving a physical
    /// capsule (CharacterController). Movement capability only — it never
    /// decides WHERE to go. Brains (NpcBrain now, a behavior tree later) call
    /// SetDestination/Stop/FaceTowards and read HasArrived/IsBlocked.
    ///
    /// WHY THE HYBRID, and not a plain NavMeshAgent: an agent moves the transform
    /// directly, so it never fires OnControllerColliderHit — which is the callback
    /// CharacterControllerPhysicsPush uses to dispatch IPushable.Push. A bare agent
    /// therefore ghosts straight through physics doors, crates, and other NPCs.
    /// Driving a CharacterController instead means that component runs VERBATIM on
    /// NPCs: same pushForce, same speed scaling, same framerate normalization the
    /// player uses. One code path, one set of tuning, and it can never drift.
    ///
    /// THE CRUX is `agent.nextPosition = transform.position` — the agent follows
    /// the BODY, not the other way round. When the capsule is stopped by a closed
    /// door, the agent's internal position stops with it, so it keeps steering
    /// forward instead of sliding on ahead. The NPC LEANS on the door, and because
    /// push force scales with actual speed, a slow walker eases it open quietly
    /// (staying under PhysicsDoor's thunkArmAngle) while a charging one slams it.
    ///
    /// AUTHORING: set agent radius >= controller radius. The agent then plans
    /// around all BAKED geometry with margin, so the capsule only ever touches
    /// things the navmesh deliberately excludes — doors and dynamic props. Contact
    /// becomes meaningful instead of constant wall-scraping.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class NpcLocomotion : MonoBehaviour, IMoveIntent
    {
        [Header("Motion")]
        [Tooltip("Degrees per second the body turns to face its travel direction. The agent's own rotation is disabled — we steer the capsule, so we own the turn.")]
        public float turnSpeed = 540f;
        [Tooltip("Gravity (m/s²). A CharacterController does not fall on its own. Mostly it keeps the capsule pinned to stairs and ramps.")]
        public float gravity = -20f;

        [Header("Blocked detection")]
        [Tooltip("Below this actual speed (m/s), while the agent still WANTS to move, counts as blocked — leaning on a door or wedged on a prop. Brains use it to give up or shove harder.")]
        public float blockedSpeed = 0.35f;
        [Tooltip("Agent must want at least this much speed (m/s) before slow movement counts as blocked, so standing still on purpose never reads as stuck.")]
        public float blockedDesiredSpeed = 0.5f;

        [Header("Recovery")]
        [Tooltip("Gravity or a shove can drop the capsule off the navmesh. If that happens, warp back within this radius (meters). ~one cell is right.")]
        public float navRecoverRadius = 3f;
        [Tooltip("Fall this far (meters) below the last grounded height and the NPC is warped back onto the navmesh with a warning. Catches a capsule that spawned inside geometry, got shoved off a ledge, or found a hole — an NPC falling forever while still pathing is a silent, confusing failure.")]
        public float maxFallDistance = 6f;
        [Tooltip("Terminal velocity (m/s). Also stops a runaway fall from tunnelling through colliders before recovery can fire.")]
        public float maxFallSpeed = 25f;

        [Header("Knockback")]
        [Tooltip("Seconds an impulse (a hit, a blast) takes to decay to nothing.")]
        public float impulseDecay = 0.2f;

        [Header("Separation (NPC vs NPC spacing)")]
        [Tooltip("NPCs closer than this (m, center to center) push each other apart. Agent avoidance only separates agents IN TRANSIT — it does nothing for a crowd converging on the same target (everyone chasing the player) — and NPC-NPC collision is off to stop capsule-climbing, so THIS is what owns spacing. ~2x capsule radius + elbow room.")]
        public float separationRadius = 1.2f;
        [Tooltip("Push-apart speed (m/s) at full overlap, fading to zero at the radius edge. Keep below walk speed or the crowd vibrates.")]
        public float separationStrength = 2f;

        [Header("Push resistance (don't let the player shove NPCs around)")]
        [Tooltip("A microscopic NUMERICAL-NOISE guard only (m) — not a physical allowance. Whenever actual horizontal displacement exceeds intended by more than this, the FULL excess is corrected out (snap to exactly intended), never leaving this tolerance itself ungranted — so it can't compound into drift no matter how long contact continues. Keep at float-rounding scale.")]
        public float pushTolerance = 0.0005f;

        [Header("Debug")]
        [Tooltip("Log per-frame INTENDED vs ACTUAL horizontal displacement, broken down by want/impulse/separation — diagnostic for 'the player can push/jitter me' investigations. Turn on, stand pressed against this NPC, and read the console: if actual >> intended while want/impulse/sep all read ~0, that confirms CharacterController's own overlap resolution is the source, independent of anything this script asked for.")]
        public bool debugPush = false;

        [Tooltip("Log this NPC's NAVIGATION state on an interval: agent type, whether it is on its own navmesh, path status, and what it currently wants to do.\n\nBuilt because 'the NPC just stands there' has many causes that all look identical from outside — wrong agent type, off the navmesh, no destination issued, a path that is only Partial, or a body that cannot fit where the agent happily planned. The agent PLANS and the CharacterController MOVES, so those two can disagree and nothing says so.")]
        public bool debugNav = false;
        [Tooltip("Seconds between debugNav lines.")]
        public float debugNavInterval = 1f;
        float debugNavTimer;

        public NavMeshAgent Agent { get; private set; }
        public CharacterController Controller { get; private set; }

        /// <summary>
        /// Actual horizontal speed (m/s) — what the body is really doing, not what the
        /// agent wanted. Deliberately NOT Controller.velocity: Unity computes that from
        /// the RAW pre-push-correction Move() result, so during a player-shove event it
        /// can report 20-40+ m/s for several frames even though RejectUnwantedPush has
        /// already cancelled the position back to net-zero that same frame (confirmed via
        /// debugPush logging — finalActual stayed 0.0000 throughout while ccVel spiked).
        /// NpcAnimatorDriver feeds this straight into the Animator's Speed parameter, so
        /// the phantom velocity was visually reading as the goblin "running in place" —
        /// legs cycling through a walk/run animation while the root stayed provably
        /// fixed. trueVelocity is OUR OWN measurement of actually-achieved displacement,
        /// computed after correction, so it can't lie this way.
        /// </summary>
        public float CurrentSpeed => new Vector3(trueVelocity.x, 0f, trueVelocity.z).magnitude;
        public float IntendedSpeed { get; private set; }
        SkeletonGuard shield;
        int doorMask;
        internal float DoorBrace { get; private set; }

        /// <summary>
        /// trueVelocity expressed in the NPC's own local space (x = right, y = forward).
        /// Feeds a directional (strafe) blend tree: when crowd separation shoves an NPC
        /// sideways while it's still facing/pathing forward, CurrentSpeed alone only
        /// blends toward the forward-walk clip, so the feet visually slide through the
        /// lateral motion. Blending on local velocity instead lets a strafe clip take
        /// over for that component. Same trueVelocity (post push-correction) as
        /// CurrentSpeed — see its doc for why not Controller.velocity.
        /// </summary>
        public Vector2 LocalVelocity
        {
            get
            {
                Vector3 local = transform.InverseTransformDirection(trueVelocity);
                return new Vector2(local.x, local.z);
            }
        }

        /// <summary>Reached the current destination (or has none).</summary>
        public bool HasArrived
        {
            get
            {
                if (Agent == null || !Agent.isOnNavMesh) return true;
                if (Agent.pathPending) return false;              // still computing — not an answer yet
                if (!Agent.hasPath) return true;                  // nothing to walk to
                // remainingDistance is Infinity on a partial/invalid path, so this
                // stays false rather than falsely reporting arrival.
                return Agent.remainingDistance <= Agent.stoppingDistance + arriveSlack;
            }
        }

        /// <summary>Wants to move but effectively isn't — leaning on a door, or wedged. THIS is the signal that the NPC is pushing something.</summary>
        public bool IsBlocked { get; private set; }

        /// <summary>Scales movement speed. Carry load, injury, stagger. 1 = normal.</summary>
        internal float depthPace=1;
        public float SpeedMultiplier { get; set; } = 1f;
        Health condition;
        internal float ElementSpeed { get; set; } = 1f;

        const float arriveSlack = 0.35f;

        float verticalVelocity;
        Vector3 impulse;
        float impulseTimer;
        float unsteadyUntil;
        bool checkedStone;
        float shoveRemaining;
        Vector3 shoveDistance;

        internal void ShieldDisplacement(Vector3 distance)
        {
            checkedStone=false;
            unsteadyUntil=Time.time+1.65f;
            shoveRemaining=1;
            shoveDistance=distance;
        }
        Vector3 plowVelocity;
        float plowTimer;
        float lastGroundedY;
        bool haveGroundedY;
        int facingLockedFrame = -1;   // last frame a brain called FaceTowards — see FaceMovement

        // Actual achieved horizontal velocity, measured AFTER RejectUnwantedPush —
        // see CurrentSpeed's doc for why this exists instead of reading
        // Controller.velocity directly.
        Vector3 trueVelocity;

        // All living NPC bodies, for separation (and, later, shouts — this is the
        // registry phase 5 wants). OnEnable/OnDisable keep it exact: death disables
        // NpcLocomotion, which removes the corpse from the crowd automatically.
        static readonly System.Collections.Generic.List<NpcLocomotion> All = new System.Collections.Generic.List<NpcLocomotion>();

        // Every living NPC's position, snapshotted ONCE per frame. Separation is
        // O(n²) over the registry, and reading `other.transform.position` inside that
        // inner loop means a managed→native transition per access — at 100 NPCs that
        // was ~30k transitions/frame and measured as ~14ms of a 24ms Update (58% of
        // the whole cost; confirmed by setting separationStrength to 0 and re-profiling).
        // The arithmetic was never the problem, the native property reads were. Reading
        // from this plain array instead keeps the inner loop entirely in managed memory.
        static Vector3[] positionCache = new Vector3[64];
        static int positionCacheFrame = -1;
        static int positionCacheCount;      // entries actually valid in positionCache

        // Per-NPC escape direction for the DEGENERATE separation case (peers at the
        // same point). This must be per-NPC and it must not be transform.right.
        //
        // The old live-position separation resolved a stack by ACCIDENT: NPC #50 read
        // NPC #0's position after #0 had already moved that frame, so update order
        // supplied the asymmetry. Snapshotting positions (for the ~8x speedup) makes
        // every NPC see identical state, which is more correct AND removes that
        // accident — so a symmetric pile stays symmetric forever. With transform.right
        // as the escape, goblins spawned coincident with the same rotation all pushed
        // the same way and drifted as one body (real bug: "they roam as a single
        // goblin, then divide into many when alerted").
        Vector3 escapeDir;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>
        /// Refresh the shared position snapshot, at most once per frame no matter how
        /// many NPCs ask. The snapshot is deliberately taken BEFORE any NPC moves this
        /// frame, so every NPC separates against the same consistent state instead of
        /// seeing neighbours that updated earlier in the frame already moved. A frame of
        /// staleness is invisible on a smooth steering force.
        ///
        /// CAUTION: that consistency also removes the update-order asymmetry the old
        /// live reads accidentally relied on to break up a perfectly stacked crowd —
        /// which is why `escapeDir` exists. Don't remove it thinking it's redundant.
        /// </summary>
        static void RefreshPositionCache()
        {
            if (positionCacheFrame == Time.frameCount) return;
            positionCacheFrame = Time.frameCount;

            if (positionCache.Length < All.Count)
                positionCache = new Vector3[Mathf.NextPowerOfTwo(All.Count)];

            positionCacheCount = All.Count;
            for (int i = 0; i < positionCacheCount; i++)
                positionCache[i] = All[i].transform.position;
        }

        void Awake()
        {
            condition=GetComponent<Health>();
            shield=GetComponent<SkeletonGuard>();
            if (shield) doorMask=LayerMask.GetMask("Doors","DoorBarred");
            Agent = GetComponent<NavMeshAgent>();
            Controller = GetComponent<CharacterController>();

            // We drive the body; the agent only plans. Set in code as well as on
            // the prefab so a fresh NPC can never be wired half-way and jitter
            // between two things both trying to move it.
            Agent.updatePosition = false;
            Agent.updateRotation = false;

            // Randomized avoidance priority: equal-priority agents split their
            // avoidance 50/50 and can deadlock or shove through each other in a
            // crowd; unequal priorities make one yield cleanly. Runtime AI —
            // deliberately not seeded.
            Agent.avoidancePriority = Random.Range(30, 70);

            // Same reasoning one level down — a stable per-NPC direction so coincident
            // spawns fan out instead of drifting as one clump (see escapeDir).
            Vector2 c = Random.insideUnitCircle.normalized;
            escapeDir = new Vector3(c.x, 0f, c.y);

            if (Agent.radius < Controller.radius)
            {
                Debug.LogWarning(
                    $"[NPC] {name}: agent radius ({Agent.radius:0.00}) is smaller than the capsule " +
                    $"({Controller.radius:0.00}). The agent will plan paths the body can't fit through and " +
                    "grind along walls. Raise the agent radius to at least the controller's.", this);
            }

            // A base-origin model (feet at the transform origin — this project's
            // convention) needs center.y = height/2, or the capsule straddles the
            // origin and spawns half-buried in the floor: it never reads as
            // grounded and falls through the world while still pathing. Caught
            // here because the symptom is baffling and the cause is one field.
            float expectedCenterY = Controller.height * 0.5f;
            if (Mathf.Abs(Controller.center.y - expectedCenterY) > 0.1f)
            {
                Debug.LogWarning(
                    $"[NPC] {name}: CharacterController center.y is {Controller.center.y:0.00} but height is " +
                    $"{Controller.height:0.00}, so the capsule spans {Controller.center.y - expectedCenterY:0.00} to " +
                    $"{Controller.center.y + expectedCenterY:0.00} relative to the origin. For a base-origin model " +
                    $"set center.y = {expectedCenterY:0.00} so the capsule stands ON the origin.", this);
            }
        }

        void Update()
        {
            if (Agent == null || Controller == null) return;

            float dt = Time.deltaTime;
            // Knockback deliberately runs on UNSCALED time — see the impulse block and
            // horizontalIntent below. Confirmed via debugPush: a melee hit also fires
            // Hitstop (a Time.timeScale dip), and scaled dt during that dip could shrink
            // to near-zero for the entire ~0.05-0.08s window depending on framerate
            // timing — sometimes most of the dip's real-time duration landed inside the
            // logged frames (killing nearly all the knockback distance), sometimes it
            // didn't (letting it through), a framerate-dependent coin flip. The world
            // visually freezing during hitstop shouldn't mean the VICTIM stops flying
            // back; that's what sells the impact.
            float udt = Time.unscaledDeltaTime;

            // desiredVelocity already contains steering + local avoidance. It reads
            // zero while a path is still being computed — don't mistake that for
            // "blocked" or the NPC stutters at the start of every walk.
            Vector3 want = Agent.pathPending ? Vector3.zero : Agent.desiredVelocity * (SpeedMultiplier*depthPace);
            want *= ElementSpeed;
            if(condition && condition.Wear)want*=condition.Wear.Speed;

            if (debugNav) TickNavDebug(want);

            // A plowed NPC's OWN steering stands down for the duration. NpcBrain keeps
            // pathing toward the player while alerted, so without this the carry and the
            // approach pull against each other and the NPC crawls forward out of the
            // windshield instead of being driven back. Same principle as facingLockedFrame:
            // while an external system owns the motion, the local one yields.
            if (plowTimer > 0f)
            {
                plowTimer -= udt;
                if (plowTimer <= 0f) plowVelocity = Vector3.zero;
                else want = Vector3.zero;
            }

            if (impulseTimer > 0f)
            {
                impulseTimer -= udt;
                impulse = Vector3.Lerp(Vector3.zero, impulse, Mathf.Clamp01(impulseTimer / Mathf.Max(0.01f, impulseDecay)));
                if (impulseTimer <= 0f) impulse = Vector3.zero;
            }

            // A CharacterController never falls by itself. The small downward bias
            // when grounded is the same trick the player controller uses to keep
            // isGrounded stable on stairs and ramps.
            if (Controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            else verticalVelocity += gravity * dt;
            verticalVelocity = Mathf.Max(verticalVelocity, -maxFallSpeed);

            Vector3 sep = Separation();
            // Pathing/separation pace with SCALED time (pauses with hitstop/slow-mo);
            // the impulse contribution paces with UNSCALED time (ignores it) — see udt.
            // The plow paces with UNSCALED time for the same reason the impulse does: a
            // bash fires Hitstop, and the victim shouldn't stop being carried because the
            // world briefly froze.
            Vector3 horizontalIntent = (want + sep) * dt + (impulse + plowVelocity) * udt;
            // Integrate a quadratic ease-out exactly. The controller still clips the
            // displacement against walls, and blocked travel never carries over.
            if (shoveRemaining>0)
            {
                float next=Mathf.Max(0,shoveRemaining-dt/.23f);
                horizontalIntent+=shoveDistance*(shoveRemaining*shoveRemaining-next*next);
                shoveRemaining=next;
            }
            if(Time.time<unsteadyUntil && Controller.isGrounded)
                horizontalIntent+=LimestoneGrotto.CurrentAt(transform.position)*dt;
            IntendedSpeed=want.magnitude;
            if (shield)
            {
                bool pushing=dt>0 && IntendedSpeed>.1f && plowTimer<=0 && impulseTimer<=0 &&
                    !CoopSession.Predicting && LeadWithShield(ref horizontalIntent,dt);
                DoorBrace=Mathf.MoveTowards(DoorBrace,pushing ? 1 : 0,dt*(pushing ? 8 : 4));
            }
            Vector3 motion = horizontalIntent + Vector3.up * verticalVelocity * dt;

            Vector3 beforePos = transform.position;
            Controller.Move(motion);
            if(!checkedStone && Time.time<unsteadyUntil && shoveRemaining<=0 && plowTimer<=0){
                checkedStone=true;
                LimestoneGrotto.Tremor(transform.position,1.5f);
            }

            // Reject-unwanted-push only engages while NOTHING legitimate is driving the
            // NPC (impulseTimer <= 0 — no active knockback). That's the one condition
            // under which "any displacement is unwanted" is actually true. Confirmed via
            // debugPush why it must exclude active impulses: a melee hit also fires
            // Hitstop (a brief Time.timeScale dip), which shrinks Time.deltaTime for a
            // few frames right after impact — horizontalIntent = (want+impulse+sep)*dt,
            // so a real, large knockback (impulse~9-10) still collapsed to a tiny
            // "intended" budget purely because dt was tiny that frame, even though the
            // knockback itself was completely legitimate. The correction then clamped
            // Move()'s real result down to that artificially tiny budget — knockback got
            // silently reduced to a fraction of a percent of its real distance. Skipping
            // correction entirely during an active impulse sidesteps the hitstop/dt
            // interaction rather than trying to out-guess it.
            // A plow is legitimate external motion, so it suspends the correction for the
            // same reason an impulse does — and additionally because the plow's whole job
            // is displacement this NPC did not ask for.
            bool rejectPush = impulseTimer <= 0f && plowTimer <= 0f;
            Vector3 rawAfterPos = transform.position;
            Vector3 rawActualHorizontal = new Vector3(rawAfterPos.x - beforePos.x, 0f, rawAfterPos.z - beforePos.z);
            float intendedMag = horizontalIntent.magnitude;
            float overshoot = rawActualHorizontal.magnitude - intendedMag;
            bool corrected = rejectPush && overshoot > pushTolerance;
            if (corrected)
            {
                Vector3 excess = rawActualHorizontal - rawActualHorizontal.normalized * intendedMag;
                transform.position -= excess;
            }

            // What ACTUALLY happened this frame, after correction — see CurrentSpeed's
            // doc comment for why this (not Controller.velocity) drives speed elsewhere.
            Vector3 finalPos = transform.position;
            Vector3 finalHorizontal = new Vector3(finalPos.x - beforePos.x, 0f, finalPos.z - beforePos.z);
            trueVelocity = dt > 0f ? finalHorizontal / dt : Vector3.zero;

            if (debugPush)
            {
                Debug.Log($"[NpcPush] {name}: intended={intendedMag:0.0000}m rawActual={rawActualHorizontal.magnitude:0.0000}m " +
                          $"finalActual={finalHorizontal.magnitude:0.0000}m corrected={corrected} rejectPush={rejectPush} " +
                          $"(want={want.magnitude:0.00} impulse={impulse.magnitude:0.00} sep={sep.magnitude:0.00}) " +
                          $"grounded={Controller.isGrounded} ccVel={Controller.velocity}", this);
            }

            // "Something is driving me and I'm not moving." While plowed the NPC's own
            // `want` is zeroed, so the drive being tested has to be the PLOW or IsBlocked
            // would read false exactly when it matters most — the bash needs it to detect
            // a body pinned against a wall and let go (the player passes through NPCs, so
            // a pinned one would otherwise end up behind the shield).
            Vector3 drive = plowTimer > 0f ? plowVelocity : want;
            IsBlocked = drive.magnitude > blockedDesiredSpeed && CurrentSpeed < blockedSpeed;

            if (!CheckFall()) return;   // recovered this frame — skip the rest

            SyncAgentToBody();
            FaceMovement(want, dt);
        }

        /// <summary>
        /// Boids-style push-apart from every other living NPC within range —
        /// linear falloff, horizontal only, capped at separationStrength. Additive
        /// with pathing, so a crowd converging on the player spreads into a loose
        /// ring instead of a single occupied point. O(n) over live NPCs per NPC,
        /// which at this game's population (tens) is nothing.
        /// </summary>
        Vector3 Separation()
        {
            if (separationStrength <= 0f) return Vector3.zero;

            RefreshPositionCache();

            // Hoisted: one native transform read for the whole loop instead of one per
            // peer. Everything inside the loop reads the managed snapshot.
            Vector3 selfPos = transform.position;
            float radiusSq = separationRadius * separationRadius;

            Vector3 push = Vector3.zero;
            // Clamped to BOTH the registry and the snapshot: an NPC dying (OnDisable)
            // or a dormant one waking (OnEnable) mid-frame changes All after the
            // snapshot was taken, so trusting either length alone would read a stale
            // slot or run off the end. One frame of slightly-off separation while they
            // resync is invisible; an index out of range is not.
            int count = Mathf.Min(All.Count, positionCacheCount);
            for (int i = 0; i < count; i++)
            {
                // ReferenceEquals, NOT ==: Unity overloads == on Object to also run a
                // native "has this been destroyed" lifetime check, which is far more
                // expensive than a pointer compare and pointless here (the registry only
                // ever holds live, enabled components — OnDisable removes them).
                if (ReferenceEquals(All[i], this)) continue;

                float dx = selfPos.x - positionCache[i].x;
                float dz = selfPos.z - positionCache[i].z;
                float distSq = dx * dx + dz * dz;
                // Reject on the SQUARED distance so the sqrt is only paid by actual
                // neighbours — in a spread-out crowd that's the small minority.
                if (distSq >= radiusSq) continue;

                float dist = Mathf.Sqrt(distSq);
                // Dead-center overlap (spawned inside each other): a stable per-NPC
                // direction rather than dividing by ~zero. NOT transform.right — see
                // escapeDir for why that silently welded coincident spawns together.
                Vector3 dir = dist > 0.01f
                    ? new Vector3(dx / dist, 0f, dz / dist)
                    : escapeDir;
                push += dir * (1f - dist / separationRadius);
            }

            return Vector3.ClampMagnitude(push * separationStrength, separationStrength);
        }

        /// <summary>
        /// Catch a runaway fall. Returns false if we recovered this frame.
        ///
        /// Checking `Agent.isOnNavMesh` alone is NOT enough: we force-sync
        /// nextPosition to the body every frame, so the agent keeps believing it's
        /// on the mesh the whole way down and happily steers a falling NPC. This
        /// watches actual vertical drop instead, which catches every cause —
        /// spawning inside geometry, a shove off a ledge, a hole in the bake.
        /// </summary>
        bool CheckFall()
        {
            if (Controller.isGrounded)
            {
                lastGroundedY = transform.position.y;
                haveGroundedY = true;
                return true;
            }
            if (!haveGroundedY)
            {
                // Never touched down yet (e.g. spawned mid-air): treat the spawn
                // height as the reference so a bad spawn still recovers.
                lastGroundedY = transform.position.y;
                haveGroundedY = true;
                return true;
            }
            if (lastGroundedY - transform.position.y < maxFallDistance) return true;

            Debug.LogWarning(
                $"[NPC] {name} fell {lastGroundedY - transform.position.y:0.0}m below its last footing — " +
                "recovering onto the navmesh. Usual cause: the CharacterController's CENTER doesn't match its " +
                $"height (center.y should be height/2 = {Controller.height * 0.5f:0.00} for a base-origin model), " +
                "so the capsule starts sunk into the floor and never registers as grounded.", this);

            if (WarpToNavMesh(transform.position, Mathf.Max(navRecoverRadius, maxFallDistance)))
            {
                lastGroundedY = transform.position.y;
                return false;
            }

            // Couldn't find mesh nearby — stop accelerating downward so it doesn't
            // fall to infinity while we wait for a brain to reroute it.
            verticalVelocity = 0f;
            return true;
        }

        /// <summary>
        /// The agent follows the BODY. Without this the agent's internal position
        /// runs on ahead while the capsule is held up by a door, and it would
        /// happily consider itself already through — so it would stop pushing.
        /// </summary>
        void SyncAgentToBody()
        {
            if (Agent.isOnNavMesh)
            {
                Agent.nextPosition = transform.position;
                // The other half of driving an agent externally, and easy to miss:
                // avoidance (RVO) predicts neighbors from their VELOCITY, and an
                // externally-moved agent reports ~zero — every NPC tells every
                // other "I'm stationary", prediction collapses, and they walk
                // straight through each other. Feed the real velocity back — OUR
                // OWN measured trueVelocity, not Controller.velocity, which can
                // spike to 20-40+ m/s for several frames during a player-push event
                // even though the position was already corrected back to net-zero
                // that same frame (see CurrentSpeed's doc). Raw Controller.velocity
                // here would tell nearby NPCs' avoidance this one is sprinting away.
                Agent.velocity = trueVelocity;
                return;
            }

            // Gravity or a hard shove can drop the capsule off the mesh. Put it back
            // rather than leaving a permanently inert NPC standing in the geometry.
            if (!WarpToNavMesh(transform.position, navRecoverRadius))
                Agent.nextPosition = transform.position;
        }

        // A shield and drawn sword lead the walking capsule by about half a
        // metre. Give the actual hinge that lead time, including in a crowd.
        bool LeadWithShield(ref Vector3 motion, float dt)
        {
            Vector3 dir=motion.normalized;
            if (Vector3.Dot(dir,transform.forward)<.65f) return false;
            Vector3 chest=transform.position+Vector3.up*1.13f;
            const float radius=.24f, reach=.82f;
            if (!Physics.SphereCast(chest,radius,dir,out var hit,reach-radius+motion.magnitude,
                doorMask,QueryTriggerInteraction.Ignore) || Vector3.Dot(hit.normal,dir)>-.36f ||
                !hit.rigidbody || !hit.rigidbody.TryGetComponent<PhysicsDoor>(out var door)) return false;
            float travel=Mathf.Max(0,hit.distance+radius-.63f);
            motion=Vector3.ClampMagnitude(motion,travel);
            if (!door.IsLocked && !hit.rigidbody.isKinematic)
                door.Push(hit.point,dir,Mathf.Clamp(IntendedSpeed, .65f,1.7f)*dt*48f);
            return true;
        }

        void FaceMovement(Vector3 want, float dt)
        {
            // A brain that explicitly aimed us owns the facing this frame — don't also
            // steer toward the travel direction. Retreating makes the two OPPOSITE
            // (FaceTowards turns to the player, travel points away), so both running
            // rotates the body back and forth every frame. That spin flips the sign of
            // InverseTransformDirection, so the Animator's VelocityZ swings between +/-
            // and the 2D blend tree flickers walk-forward / walk-back / idle — read as
            // an NPC "jittering in place" even though its POSITION is fine. Same rule as
            // ViewmodelCollision: one system owns a transform at a time.
            //
            // Frame-STAMPED, not a plain bool, because script execution order between
            // NpcBrain and NpcLocomotion is undefined — checking the previous frame too
            // means the lock holds whichever component ran first.
            if (facingLockedFrame >= Time.frameCount - 1) return;

            Vector3 flat = new Vector3(want.x, 0f, want.z);
            if (flat.sqrMagnitude < 0.0004f) return;

            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
        }

        // ---------------- Capability API (what brains call) ----------------

        /// <summary>Path to a world point. Returns false if it isn't on/near the navmesh.</summary>
        public bool SetDestination(Vector3 world)
        {
            if (Agent == null || !Agent.isOnNavMesh) return false;
            Agent.isStopped = false;
            return Agent.SetDestination(world);
        }

        public void Stop()
        {
            if (Agent == null || !Agent.isOnNavMesh) return;
            Agent.ResetPath();
            IsBlocked = false;
        }

        /// <summary>Turn to look at a point, ignoring pitch. For idling, talking, aiming a throw.
        /// Takes ownership of the facing for this frame — FaceMovement stands down so the
        /// two can't rotate the body against each other (see FaceMovement).</summary>
        public void FaceTowards(Vector3 world) => FaceTowards(world,turnSpeed);

        internal void FaceTowards(Vector3 world,float speedLimit)
        {
            facingLockedFrame = Time.frameCount;

            Vector3 flat = world - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0004f) return;
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up),
                Mathf.Min(speedLimit,turnSpeed) * Time.deltaTime);
        }

        /// <summary>
        /// Knockback etc. Decays over impulseDecay. Additive with pathing, so a hit
        /// shoves an NPC mid-stride. The VERTICAL component routes into gravity's
        /// velocity instead of the decaying impulse — an upward pop then follows a
        /// real ballistic arc (up, hang, fall) rather than being damped flat.
        /// </summary>
        public void AddImpulse(Vector3 velocity)
        {
            if (velocity.y > 0f)
            {
                verticalVelocity = Mathf.Max(verticalVelocity, 0f) + velocity.y;
                velocity.y = 0f;
            }
            impulse += velocity;
            impulseTimer = impulseDecay;
        }

        /// <summary>
        /// SUSTAINED external drive — the shield bash's "windshield" plow, where a
        /// captured NPC is carried along in front of the charging player before being
        /// flung. Call every frame while the carry lasts; it expires on its own after
        /// `holdSeconds`.
        ///
        /// A separate channel from AddImpulse deliberately. An impulse is a one-shot that
        /// DECAYS (that's what makes a hit read as a hit), so faking a sustained carry by
        /// re-triggering it every frame would silently reset impulseDecay forever and read
        /// as a bug to anyone who found it later.
        ///
        /// **This MUST be the route any external system uses to move an NPC.** Writing the
        /// transform or calling Controller.Move from outside gets clamped straight back out
        /// by the reject-unwanted-push correction in Update — that correction is what stops
        /// the player shoving NPCs through walls, and it can't tell a deliberate plow from
        /// an accidental capsule shove unless the plow declares itself here.
        ///
        /// TIMEOUT, not an explicit Clear, because the driver can vanish mid-carry: a
        /// loadout swap disables PlayerMelee, the player dies, the dungeon regenerates. Any
        /// of those with a latched flag would leave an NPC driven forever with no way to
        /// stop it. Refreshing a short expiry each frame fails safe instead.
        /// </summary>
        public void SetPlowVelocity(Vector3 velocity, float holdSeconds = 0.1f)
        {
            if(plowTimer<=0)checkedStone=false;
            unsteadyUntil=Time.time+1.65f;
            plowVelocity = new Vector3(velocity.x, 0f, velocity.z);
            plowTimer = Mathf.Max(plowTimer, holdSeconds);
        }

        /// <summary>Release a plow immediately (the carry ended, or the NPC hit a wall).</summary>
        public void ClearPlow()
        {
            plowVelocity = Vector3.zero;
            plowTimer = 0f;
        }

        /// <summary>Being carried by an external drive right now — see SetPlowVelocity.</summary>
        public bool IsPlowed => plowTimer > 0f;

        /// <summary>
        /// One line answering "why is this NPC not moving", because every cause looks the same
        /// from outside — an NPC standing still.
        ///
        /// THE SPLIT THAT MATTERS: the agent PLANS and the CharacterController MOVES
        /// (`updatePosition = false`), so `want` can be a healthy 2 m/s while the body goes
        /// nowhere because it is wedged, or the body can be free while `want` is zero because
        /// no destination was ever issued. Printing both together is what separates them, and
        /// nothing else in the project reports it.
        /// </summary>
        void TickNavDebug(Vector3 want)
        {
            debugNavTimer -= Time.unscaledDeltaTime;
            if (debugNavTimer > 0f) return;
            debugNavTimer = Mathf.Max(0.1f, debugNavInterval);

            string agentType = NavMesh.GetSettingsNameFromID(Agent.agentTypeID);
            string dest = Agent.hasPath || Agent.pathPending
                ? Agent.destination.ToString("0.0") : "<none issued>";

            // The one thing the agent cannot tell you: does the BODY fit where the plan goes?
            // A 1.5m bore takes a capsule under ~1.4m, and the failure is silent — the agent
            // steers into the opening forever while the collider refuses to enter.
            string capsule = $"cc h={Controller.height:0.00} r={Controller.radius:0.00}";

            // WHERE A PARTIAL PATH GIVES UP is the whole diagnosis, and the agent will not tell
            // you unless asked. PathPartial means the destination is unreachable on THIS agent's
            // navmesh, so it walks to the nearest point it can reach and stops — which from
            // outside is indistinguishable from being stuck, except that `want` stays healthy.
            // The last corner is a world position you can fly to in the scene view and simply
            // LOOK at: a staircase there means the agent's Step Height or Max Slope is wrong for
            // this agent type (stairs are the most fragile navmesh in the project); a crawlway
            // mouth means the tube is an island; a doorway means a prop or door narrowed it.
            string endsAt = "";
            if (Agent.hasPath && Agent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                var corners = Agent.path.corners;
                if (corners.Length > 0)
                    endsAt = $" GIVES UP AT {corners[corners.Length - 1].ToString("0.0")}" +
                             $" ({corners.Length} corner(s))";
            }

            var settings = NavMesh.GetSettingsByID(Agent.agentTypeID);

            Debug.Log(
                $"[NavDbg] {name}: agent='{agentType}' (h={settings.agentHeight:0.##} r={settings.agentRadius:0.##} " +
                $"step={settings.agentClimb:0.##} slope={settings.agentSlope:0.#}) " +
                $"onNavMesh={Agent.isOnNavMesh} pathPending={Agent.pathPending} status={Agent.pathStatus} " +
                $"dest={dest} remaining={Agent.remainingDistance:0.00} " +
                $"want={want.magnitude:0.00} actual={CurrentSpeed:0.00} blocked={IsBlocked} " +
                $"{capsule} pos={transform.position.ToString("0.0")}{endsAt}", this);
        }

        /// <summary>
        /// Query filter for THIS NPC's own agent type. Every navmesh query about this NPC must
        /// go through it.
        ///
        /// `NavMesh.SamplePosition(..., NavMesh.AllAreas)` takes an AREA MASK, not an agent, and
        /// silently uses the DEFAULT agent type — which was indistinguishable from correct while
        /// the project had exactly one. The moment a second, shorter agent exists (a crawler that
        /// fits a 1.5m bore), every such call asks "is there humanoid navmesh here?" on behalf of
        /// a kobold. Inside a crawlway the answer is no, so the destination sample fails, the
        /// brain never issues a path, and the NPC stands at the grate looking like it decided
        /// not to follow. §12's perspective rule: a shared system gained a second kind of user
        /// and its defaults were quietly wrong for them.
        ///
        /// Exposed here rather than rebuilt per call site so the four of them cannot drift, the
        /// same reason AudioSpace owns the one space resolution.
        /// </summary>
        public NavMeshQueryFilter NavFilter => new NavMeshQueryFilter
        {
            agentTypeID = Agent != null ? Agent.agentTypeID : 0,
            areaMask = NavMesh.AllAreas,
        };

        /// <summary>Teleport onto the nearest navmesh point. The CharacterController must be disabled across the move or it fights the warp.</summary>
        public bool WarpToNavMesh(Vector3 world, float maxDistance)
        {
            if (Agent == null) return false;
            if (!NavMesh.SamplePosition(world, out NavMeshHit hit, maxDistance, NavFilter)) return false;

            Controller.enabled = false;
            transform.position = hit.position;
            Controller.enabled = true;

            Agent.Warp(hit.position);
            verticalVelocity = 0f;
            return true;
        }

        void OnDrawGizmosSelected()
        {
            if (Agent == null || Controller == null) return;

            // Divergence between these two IS the visual signature of pushing:
            // the agent wants to go somewhere (yellow) and the body isn't (cyan).
            Vector3 p = transform.position + Vector3.up * 0.1f;
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(p, Agent.desiredVelocity);
            Gizmos.color = IsBlocked ? Color.red : Color.cyan;
            Vector3 v = Controller.velocity;
            Gizmos.DrawRay(p, new Vector3(v.x, 0f, v.z));
        }
    }
}
