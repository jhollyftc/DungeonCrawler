using UnityEngine;
using UnityEngine.AI;
using Gesture = DungeonGen.GoblinPersonality.Gesture;

namespace DungeonGen
{
    /// <summary>
    /// The NPC's DECISION layer. Every state is a handful of lines delegating to
    /// capability components (NpcLocomotion, NpcPerception; NpcCombat/Carry/Equipment
    /// later) — the brain never touches the NavMeshAgent or CharacterController
    /// directly. That shape is what lets a Unity Behavior tree drop in later against
    /// the identical capability API, so this FSM doubles as the integration test.
    ///
    /// Phase 2 states: Wander (idle→walk), Investigate (go check a noise/last-known
    /// spot), Alerted (target in view — approach and watch; combat is Phase 4).
    /// Perception INTERRUPTS wandering: seeing the target beats hearing it beats
    /// wandering, re-evaluated every frame.
    ///
    /// DETERMINISM (golden rule 4 boundary — deliberate, do NOT "fix"): generation
    /// is deterministic, runtime AI is not. Where an NPC spawns reproduces from
    /// (seed, depth); what it decides once alive uses UnityEngine.Random, because
    /// reproducing a fight would need deterministic physics and input replay.
    /// </summary>
    [RequireComponent(typeof(NpcLocomotion))]
    [DisallowMultipleComponent]
    public partial class NpcBrain : MonoBehaviour
    {
        public enum Temperament { Standard, Cautious, Persistent, Roaming }
        [Header("Behaviour")]
        public Temperament temperament;
        [Min(0f)] public float allyAlertRadius = 8f;
        [Range(0f, 1f)] public float woundedThreshold = 0.35f;
        [Min(0f)] public float localRoamRadius = 3f;

        Health health;
        GoblinBodyLanguage goblin;
        PlayerMelee observedMelee;
        Transform observedTarget;
        Health observedHealth;
        bool sawAlive, defeated, wasSwinging, wasExposed;
        float opportunityUntil, nextOpportunity, nextTactic;
        float cheerAt = float.PositiveInfinity;
        GoblinPersonality Personality => Cautious && goblin != null && goblin.UsesCombat ? goblin.Personality : null;
        bool reactedToWindup;
        int lastSwingSeen;
        float lastLightSeen = -10;
        internal bool Slipping => (goblin && goblin.Combat != null && goblin.Combat.Slipping) ||
                                  (kobold && kobold.Slipping);
        float nextCall, nextStep, stepUntil, nextEscape, nextStrike, glanceUntil;
        Vector3 glanceDirection, idleForward;
        float glanceStart;
        bool escaping;
        bool Cautious => temperament == Temperament.Cautious;
        bool Persistent => temperament == Temperament.Persistent;

        [Header("Wander")]
        [Tooltip("Seconds idling between walks (random in range).")]
        public Vector2 idleTime = new Vector2(1.5f, 4f);
        [Tooltip("Give up on a walk after this many seconds — a stall shouldn't strand the NPC.")]
        public float walkTimeout = 45f;

        [Header("Investigate")]
        [Min(0f)] public float lookAroundTime = 3f;
        [Min(0f)] public float investigateRadius = 2f;
        [Tooltip("Maximum seconds pursuing one clue before searching in place.")]
        [Min(0.5f)] public float investigationTimeout = 9f;
        [Tooltip("Seconds to orient to an unfamiliar sight or sound before moving.")]
        public Vector2 reactionTime = new Vector2(0.16f, 0.38f);
        [Range(0f, 110f)] public float searchAngle = 72f;

        uint handledClue;
        float reactUntil, travelUntil, scanSide, blockedTime;
        Vector3 scanForward;
        public bool IsSearching => state == State.Investigate && atInvestigatePoint;
        public bool IsInvestigating => state == State.Investigate;
        public bool IsAlerted => !Disarmed && state == State.Alerted && !defeated;
        public bool IsEscaping => IsAlerted && escaping && stepUntil > Time.time;
        public bool IsRepositioning => IsAlerted && (retreating || stepUntil > Time.time);
        public bool IsGlancing => state == State.WanderIdle && Time.time >= glanceStart && Time.time < glanceUntil;

        [Header("Alerted")]
        [Tooltip("Close to within this distance of a seen target before attacking. Should be a touch under MeleeAttack.range so swings connect.")]
        public float engageDistance = 1.4f;
        [Tooltip("Back off if crowded closer than this to the target (e.g. shoved in by other NPCs). Keeps a personal-space floor instead of letting the crowd compress directly onto the player. Should be meaningfully less than engageDistance or the NPC oscillates between the two states.")]
        public float tooCloseDistance = 0.8f;
        [Tooltip("Allow a persistent NPC to back up when crowded without shortening its investigation.")]
        public bool persistentBackstep;
        [Tooltip("How far (m) a retreat step aims to open back up when too close.")]
        public float retreatStepDistance = 1f;
        [Tooltip("HYSTERESIS. Once holding position, don't resume approaching until the target is engageDistance x THIS away. Without a gap, an NPC that boids-separation nudges a centimetre past engageDistance instantly repaths inward, gets pushed out again, and jitters forever — a ring of attackers can't all sit at engageDistance anyway (circumference / separationRadius caps how many fit), so the surplus oscillates. Must be > 1; raise it if a packed crowd still shuffles.")]
        [Min(1f)] public float approachHysteresis = 1.35f;
        [Tooltip("Don't recompute the path to a moving target until it has moved at least this far (m) from the last point we pathed to. A fresh SetDestination every frame is both a full path recalculation and a source of micro-jitter.")]
        public float repathThreshold = 0.5f;

        [Tooltip("Log state transitions and destination picks. Great while proving out perception.")]
        public bool debugBrain = true;

        enum State { WanderIdle, WanderWalk, Investigate, Alerted }
        State state = State.WanderIdle;
        float timer;
        Vector3 investigatePoint;

        // Alerted-state latches. holdingGround is the hysteresis memory (see
        // approachHysteresis); stoppedAgent keeps us from calling Agent.ResetPath every
        // frame while parked, and lastRepathTarget throttles path recomputation.
        bool holdingGround;
        bool stoppedAgent;
        bool retreating;        // latched: backing off until comfortably clear (see approachHysteresis)
        bool retreatPathIssued; // the retreat destination is already set — don't repath every frame
        bool atInvestigatePoint; // latched: within the investigate band (see investigateRadius)
        Vector3 lastRepathTarget;

        NpcLocomotion body;
        NpcPerception senses;
        SlimeCombat slime;
        SkeletonCombat skeleton;
        ShrineNecromancer necromancer;
        OgreEncounter ogre;
        KoboldEncounter kobold;
        internal DungeonPopulation.Post post;
        internal LimestoneGrotto cavern;
        NavMeshPath cavePath;
        float caveRepath;
        MeleeAttack melee;      // optional — an unarmed observer NPC just watches
        DungeonVisualizer vis;
        internal DungeonVisualizer Dungeon => vis;

        void Awake()
        {
            if (searchMask==0) searchMask=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            body = GetComponent<NpcLocomotion>();
            senses = GetComponent<NpcPerception>();
            TryGetComponent(out slime);
            TryGetComponent(out skeleton);
            TryGetComponent(out necromancer);
            TryGetComponent(out ogre);
            TryGetComponent(out kobold);
            melee = GetComponent<MeleeAttack>();
            health = GetComponent<Health>();
            TryGetComponent(out goblin);
            if (goblin)
            {
                TryGetComponent(out talkAudio);
                TryGetComponent(out talkHead);
                TryGetComponent(out talkEyes);
            }
            vis = FindObjectOfType<DungeonVisualizer>();
            BeginIdle();
        }

        void Update()
        {
            if (conversation != null && conversation.first == this) conversation.Tick();
            if (discovery && !Relaxed)
            {
                LeaveBody();
                body.Stop();
            }
            if (Time.time < pushedUntil) return;
            if (goblin && CheckFlight()) return;
            if (goblin || kobold) TickPatrolSignals();
            if (contactAt > Time.time && !CommittedStrike) strikeTarget = null;
            if (ogre && ogre.Busy) return;
            if (kobold && kobold.Busy) return;
            if (slime && (slime.Active || slime.Staggered)) return;
            if (skeleton && skeleton.Active) return;
            if (necromancer && necromancer.Casting) return;
            if (Cautious && goblin != null && senses != null && ObserveOpponent(senses.CurrentTarget)) return;
            // Finish a committed action at the last facing even if sight drops.
            // Do not start a search path in the middle of the follow-through.
            if (goblin != null && goblin.Combat != null && goblin.Combat.Active &&
                goblin.Combat.Current != GoblinCombat.Move.Dodge && senses != null && !senses.SeesTarget)
                return;
            // Perception interrupts. Sight > sound > wander, checked every frame so
            // a goblin snaps to a target the instant it appears and drops back to
            // investigating the moment it loses sight.
            if (senses != null)
            {
                if (senses.CurrentTarget != null)
                {
                    if (state != State.Alerted) Enter(State.Alerted);
                }
                else if (state == State.Alerted ||
                         (state != State.Investigate && senses.HasLastKnown &&
                          senses.ClueVersion != handledClue &&
                          senses.Awareness01 >= senses.investigateThreshold))
                {
                    Enter(State.Investigate);
                }
            }

            if (discovery && InvestigateBody()) return;
            if ((state==State.WanderIdle || state==State.WanderWalk) && ListenOnPatrol()) return;
            if (conversation != null && (state == State.WanderIdle || state == State.WanderWalk) && FaceCompanion()) return;
            switch (state)
            {
                case State.WanderIdle: TickWanderIdle(); break;
                case State.WanderWalk: TickWanderWalk(); break;
                case State.Investigate: TickInvestigate(); break;
                case State.Alerted: TickAlerted(); break;
            }
        }

        // Only sample a visible opponent. A lost sight line discards openings
        // and prevents a death elsewhere from triggering a celebration.
        bool ObserveOpponent(Transform target)
        {
            if (target == null && !sawAlive && !defeated) return false;
            if (target == null || target != observedTarget)
            {
                if (observedTarget != null || defeated) goblin.Personality?.Stop();
                observedTarget = target;
                observedHealth = target != null ? target.GetComponent<Health>() : null;
                observedMelee = target != null ? target.GetComponentInChildren<PlayerMelee>(true) : null;
                sawAlive = defeated = wasSwinging = wasExposed = reactedToWindup = false;
                opportunityUntil = 0;
                cheerAt = float.PositiveInfinity;
                if (target == null) return false;
            }
            if (observedHealth != null && observedHealth.IsDead)
            {
                if (!defeated)
                {
                    defeated = true;
                    body.Stop();
                    stoppedAgent = true;
                    stepUntil = 0f;
                    // A pending hit must not fire. Let an already resolved
                    // action finish its recovery before the celebration.
                    if (melee != null && melee.IsSwinging) melee.CancelSwing();
                    goblin.Personality?.Stop();
                    if (sawAlive && !body.IsPlowed && melee != null && !melee.Suppressed)
                        cheerAt = Time.time + Random.Range(0.18f, 0.71f);
                }
                if (Time.time >= cheerAt && (goblin.Combat == null || !goblin.Combat.Active))
                {
                    cheerAt = float.PositiveInfinity;
                    if (!body.IsPlowed && !melee.Suppressed) Personality?.Display(Gesture.Victory);
                }
                return true;
            }
            bool swinging = observedMelee != null && observedMelee.isActiveAndEnabled &&
                (observedMelee.IsSwinging || observedMelee.IsBashing);
            Vector3 offset = transform.position - target.position;
            bool exposed = Vector3.Dot(target.forward, offset.normalized) < -0.38f;
            if (sawAlive && Time.time >= nextOpportunity && offset.sqrMagnitude < 9f &&
                !wasExposed && exposed)
            {
                opportunityUntil = Time.time + 0.52f;
                nextOpportunity = Time.time + 1.8f;
            }
            sawAlive = true;
            wasSwinging = swinging;
            wasExposed = exposed;
            if (!swinging && (observedMelee == null || !observedMelee.IsCharging)) reactedToWindup = false;
            return false;
        }

        // ---------------- Wander ----------------

        void BeginIdle()
        {
            timer = Random.Range(idleTime.x, idleTime.y);
            glanceStart = float.PositiveInfinity;
            if (Cautious && Random.value < 0.7f)
            {
                float angle = Random.Range(35f, 80f) * (Random.value < 0.5f ? -1 : 1);
                idleForward = transform.forward;
                glanceDirection = Quaternion.AngleAxis(angle, Vector3.up) * idleForward;
                glanceStart = Time.time + 0.5f;
                glanceUntil = Time.time + timer * 0.7f;
            }
        }

        void TickWanderIdle()
        {
            float speed = Time.time < resumeWatch ? 118f : body.turnSpeed;
            if (post != null && Time.time < glanceStart)
                body.FaceTowards(transform.position + post.Facing, speed);
            if (Time.time >= glanceStart)
                body.FaceTowards(transform.position + (Time.time < glanceUntil ? glanceDirection : idleForward), speed);
            timer -= Time.deltaTime;
            if (timer <= 0f) PickWanderDestination();
        }

        void TickWanderWalk()
        {
            timer += Time.deltaTime;

            if (body.Agent.pathStatus == NavMeshPathStatus.PathInvalid)
            {
                if (debugBrain) Debug.LogWarning($"[NPC] {name}: path invalid — rerolling.", this);
                Enter(State.WanderIdle);
                return;
            }
            // Blocked is not failure — it usually means leaning on a door, which we
            // want to continue. Only the timeout gives up.
            if (timer > walkTimeout)
            {
                if (debugBrain) Debug.LogWarning($"[NPC] {name}: walk timed out (blocked={body.IsBlocked}) — rerolling.", this);
                Enter(State.WanderIdle);
                return;
            }
            if (body.HasArrived) Enter(State.WanderIdle);
        }

        void PickWanderDestination()
        {
            if (post != null)
            {
                if (post.Move(body))
                {
                    state = State.WanderWalk;
                    timer = 0;
                }
                else BeginIdle();
                return;
            }
            if (kobold && kobold.Sentry)
            {
                BeginIdle();
                return;
            }
            if (kobold || temperament == Temperament.Roaming)
            {
                // Slow creatures drift to a nearby open patch instead of crossing the dungeon.
                for (int i = 0; i < 4; i++)
                {
                    Vector2 offset = Random.insideUnitCircle * localRoamRadius;
                    if (offset.sqrMagnitude < 0.36f) continue;
                    if (!TryLocalMove(new Vector3(offset.x, 0f, offset.y))) continue;
                    state = State.WanderWalk;
                    timer = 0f;
                    return;
                }
                timer = 1f;
                return;
            }
            var gen = vis != null ? vis.Generator : null;
            if (gen == null || gen.Rooms.Count == 0) { timer = 1f; return; }

            for (int i = 0; i < 6; i++)
            {
                Room room = gen.Rooms[Random.Range(0, gen.Rooms.Count)];
                Vector3Int fc = room.InteriorFloorCell;
                Vector3 target = vis.transform.position + new Vector3(fc.x + 0.5f, fc.y, fc.z + 0.5f) * vis.cellSize;

                if (!NavMesh.SamplePosition(target, out NavMeshHit hit, vis.cellSize, body.NavFilter))
                {
                    if (debugBrain) Debug.LogWarning($"[NPC] {name}: no navmesh under {room.Type} at {fc}.", this);
                    continue;
                }
                if (!body.SetDestination(hit.position)) continue;

                if (debugBrain) Debug.Log($"[NPC] {name}: wandering to {room.Type} at {fc}.", this);
                state = State.WanderWalk;
                timer = 0f;
                return;
            }
            timer = 2f;
        }

        // ---------------- Investigate ----------------

        void TickAlerted()
        {
            Transform t = senses.CurrentTarget;
            if (t == null) return; // interrupt handler will switch us out next frame

            var combat = goblin != null ? goblin.Combat : null;
            ReadOpponent(t);
            // The player can evade after the goblin commits to its arc.
            if (combat != null && combat.Committed)
            {
                body.FaceTowards(transform.position + transform.forward);
                return;
            }
            body.FaceTowards(t.position);
            if (combat != null && combat.Active && combat.Current != GoblinCombat.Move.Dodge) return;
            if(goblin && goblin.Defense && goblin.Defense.Defending)
            {
                body.Stop();stoppedAgent=true;
                return;
            }
            if (Time.time < reactUntil && (t.position - transform.position).sqrMagnitude > engageDistance * engageDistance)
                return;
            reactUntil = 0f;

            float dist = kobold ? kobold.EngagementDistance(t) :
                ogre ? ogre.EngagementDistance(t) : Vector3.Distance(transform.position, t.position);
            if (necromancer && necromancer.isActiveAndEnabled)
            {
                // Mages hold a firing position even between spells. Only switch
                // to the ordinary skeleton swing if the target crowds them.
                var feet=LimestoneGrotto.Feet(t);
                dist=Vector3.Distance(transform.position,feet);
                holdingGround=retreating=false;
                if (!necromancer.CanEngage(feet,dist))
                {
                    Approach(t.position);
                    return;
                }
                body.Stop();
                stoppedAgent=true;
                if (dist<=ShrineNecromancer.Touch) TryStrike(t,dist);
                else necromancer.TryCast(t,feet);
                return;
            }
            if (ogre && ogre.TryHurl(t,dist))
            {
                body.Stop();
                holdingGround=retreating=false;
                stoppedAgent=true;
                return;
            }
            // Keep the original flat-ground reach when the player is uphill.
            // The player pivot lies halfway up the capsule, unlike a mob's feet.
            if (slime || (skeleton && !necromancer))
            {
                // These contact ranges are measured between feet. A standing
                // player has a centre pivot, a co-op partner a floor pivot.
                dist=Vector3.Distance(transform.position,LimestoneGrotto.Feet(t));
            }
            else if(cavern && !ogre && !kobold){
                var feet=LimestoneGrotto.Feet(t);
                dist=Mathf.Sqrt((feet-transform.position).sqrMagnitude+(feet-t.position).sqrMagnitude);
            }
            if(cavern && !CommittedStrike && Mathf.Abs(LimestoneGrotto.Feet(t).y-transform.position.y)>(ogre?1.45f:.92f)){
                holdingGround=retreating=false;
                Approach(t.position);
                return;
            }
            if (slime && slime.CanSpit(dist) && !WaitForAlly(t,dist) && slime.TrySpit(t))
            {
                holdingGround=retreating=false;
                stoppedAgent=true;
                AnnounceContact(t,slime.ImpactTime+slime.FlightTime);
                return;
            }
            if (!necromancer && skeleton && skeleton.CanPounce(dist) && !WaitForAlly(t,dist) &&
                skeleton.TryPounce(t,dist))
            {
                holdingGround=retreating=false;
                stoppedAgent=true;
                AnnounceContact(t,skeleton.Impact);
                return;
            }
            // Stop at reach instead of indefinitely walking into low cover.
            // Recheck at contact so moving a crate during windup still matters.
            if (!slime && melee && dist > engageDistance && dist < engageDistance + 2.4f &&
                Vector3.Dot(transform.forward,(t.position-transform.position).normalized) > .85f &&
                melee.CoverAhead(Mathf.Min(.98f, dist - .35f),out _))
            {
                body.Stop();
                stoppedAgent = true;
                if (!melee.IsSwinging) TryStrike(t,engageDistance);
                return;
            }
            if (Cautious && ThinkCautious(t, dist)) return;

            // Hysteresis band. Entering engage range LATCHES holdingGround, and only a
            // meaningfully larger gap releases it — so separation nudging an NPC a few
            // centimetres past engageDistance no longer triggers an immediate repath
            // inward (which separation then undoes, forever). A crowd physically cannot
            // all sit at engageDistance, so without this the surplus jitters in place.
            if (holdingGround)
            {
                float release = engageDistance * approachHysteresis;
                if (Cautious && melee != null) release = Mathf.Min(release, engageDistance + 0.12f);
                if (dist > release) holdingGround = false;
            }
            else if (dist <= engageDistance)
            {
                holdingGround = true;
            }

            // Same deadband on the INNER boundary: latch on crossing tooCloseDistance,
            // release only once comfortably clear, so the crowd nudging an NPC across
            // that line doesn't start/stop a retreat every frame.
            if (retreating)
            {
                if (dist >= tooCloseDistance * approachHysteresis) retreating = false;
            }
            else if ((!Persistent || persistentBackstep) && dist < tooCloseDistance)
            {
                retreating = true;
                retreatPathIssued = false;
            }

            if (!holdingGround)
            {
                // Don't repath mid-swing — a goblin that walks while its hit is
                // landing looks (and plays) like it's skating.
                if (melee == null || !melee.IsSwinging)
                    Approach(t.position);
            }
            else if (retreating)
            {
                // Crowded in past the personal-space floor — step back out to
                // engage range instead of standing there while the pile compresses
                // onto the target. Still attacks; a real fighter keeps swinging
                // while giving ground, it doesn't just idle at point-blank.
                //
                // Latched with the same deadband as the approach side, and the path is
                // issued ONCE (re-issued only on arrival). Re-pathing every frame at the
                // tooCloseDistance boundary made NPCs flap between backing off and
                // parking, which is real forward/back motion — it drove the Animator's
                // VelocityZ across zero and flickered the walk-forward/back blend.
                if (melee == null || !melee.IsSwinging)
                {
                    if (!retreatPathIssued || body.HasArrived)
                    {
                        RetreatFrom(t.position);
                        retreatPathIssued = true;
                        stoppedAgent = false;
                    }
                }
                TryStrike(t, dist);
            }
            else
            {
                // Park. Stop() resets the agent's path, so calling it every frame both
                // churns the agent and re-triggers its braking each frame — latch it.
                if (!stoppedAgent)
                {
                    body.Stop();
                    stoppedAgent = true;
                }
                TryStrike(t, dist);
            }
        }

        // Only choose straight, walkable steps. Never take a long route around
        // a wall to get to an apparently nearby point on the other side.
        bool TryLocalMove(Vector3 offset)
        {
            var agent = body.Agent;
            if (agent == null || !agent.isOnNavMesh) return false;
            Vector3 start = agent.nextPosition;
            return NavMesh.SamplePosition(start + offset, out var hit, 0.55f, body.NavFilter)
                && !agent.Raycast(hit.position, out _)
                && body.SetDestination(hit.position);
        }

        void WarnAllies(Vector3 threat, bool bodyFound = false, float distress = 0)
        {
            if ((!bodyFound && !Disarmed && Time.time < nextCall) || !NpcPerception.HearingEnabled || allyAlertRadius <= 0f) return;
            if (!bodyFound) nextCall = Time.time + 6f;
            bool warned = false;
            NpcBrain first=null, second=null;
            float nearest=float.PositiveInfinity, runnerUp=float.PositiveInfinity;
            foreach (var ally in NpcPerception.All)
            {
                if (ally == null || ally == senses || ally.faction != senses.faction || (ally.SeesTarget && distress<=0)) continue;
                NpcBrain receiver=null;
                if ((goblin || kobold) && !SamePatrol(ally,out receiver)) continue;
                if (bodyFound && (receiver.IsInvestigating || receiver.IsAlerted)) continue;
                float radius = Mathf.Min(allyAlertRadius, ally.maxHearRadius * (bodyFound ? 1.6f : 1));
                Vector3 delta = ally.transform.position - transform.position;
                if (delta.sqrMagnitude > radius * radius || Mathf.Abs(delta.y) > 2f) continue;
                // Direct allies can follow the signal. Around a corner they only
                // know where the call came from. Investigators never relay it.
                float loss=AudioOcclusion.Manager.TraceFrom(
                    ally.transform.position+Vector3.up*ally.eyeHeight,
                    transform.position+Vector3.up*senses.eyeHeight,out _,out var door,.12f);
                if (loss>=1 || delta.magnitude>radius*NoiseBus.Transmission(loss)) continue;
                var clue=loss==0 ? threat : door ?? transform.position;
                if (door.HasValue) clue.y=ally.transform.position.y;
                float strength=Mathf.Max(.55f*(1-.55f*loss), ally.investigateThreshold);
                if (distress>0 && receiver)
                {
                    // Everyone who heard the cry runs. Only the nearest two
                    // voices answer, in order, even in a crowded barracks.
                    receiver.HearDistress(clue,delta.magnitude);
                    if (!receiver.talkAudio || !receiver.talkAudio.isActiveAndEnabled ||
                        receiver.talkAudio.Goblin==null) continue;
                    if (delta.sqrMagnitude<nearest)
                    {
                        second=first;
                        runnerUp=nearest;
                        first=receiver;
                        nearest=delta.sqrMagnitude;
                    }
                    else if (delta.sqrMagnitude<runnerUp)
                    {
                        second=receiver;
                        runnerUp=delta.sqrMagnitude;
                    }
                    continue;
                }
                if(receiver)
                {
                    if(!receiver.HearWarning(clue,strength,delta.magnitude))continue;
                }
                else ally.ForceAlert(clue,strength);
                warned = true;
            }
            if (first)
            {
                var role=second ? GoblinVoice.Response.Lead :
                    first.senses.SeesTarget ? GoblinVoice.Response.Cover : GoblinVoice.Response.Solo;
                float end=first.talkAudio.Goblin.AnswerHelp(distress+.1f,role);
                if (second) end=second.talkAudio.Goblin.AnswerHelp(end+.12f,GoblinVoice.Response.Cover);
                if (talkAudio) talkAudio.Goblin?.Listen(end+.55f);
            }
            if (bodyFound || Disarmed) return;
            if (warned && goblin && TryGetComponent<CreatureAudio>(out var caller)) caller.WarnPack();
            if (warned && melee != null && !melee.Suppressed && !body.IsPlowed &&
                (threat - transform.position).sqrMagnitude > 5f)
                Personality?.Display(Gesture.Signal);
        }

        bool TryPackTactic(Transform target, float distance, Vector3 away, Vector3 side, GoblinPersonality mind)
        {
            if (distance < engageDistance + 0.15f || distance > engageDistance + 2.6f ||
                Time.time < nextTactic || Time.time < opportunityUntil || mind.Current != Gesture.None) return false;
            nextTactic = Time.time + 0.45f;
            bool supported = false;
            foreach (var ally in NpcPerception.All)
            {
                if (ally == null || ally == senses || ally.faction != senses.faction || ally.CurrentTarget != target) continue;
                Vector3 gap = ally.transform.position - target.position;
                if (gap.sqrMagnitude > 16f || Mathf.Abs(gap.y) > 1.6f) continue;
                supported = true;
                // The nearer goblin keeps pressure on the target. A second
                // takes the vacant side, only along a clear NavMesh segment.
                if (mind.Reckless || gap.magnitude + 0.20f >= distance || Vector3.Dot(away,gap.normalized) < 0.34f) continue;
                if (Vector3.Dot(side,gap) > 0) side = -side;
                Vector3 forward = -away * Mathf.Min(1.35f, distance - engageDistance * 0.64f);
                Vector3 flank = side * (mind.Cunning ? 1.8f : 1.35f);
                if (!TryLocalMove(forward + flank) && !TryLocalMove(forward - flank)) continue;
                nextTactic = Time.time + 3.8f;
                stepUntil = Time.time + (mind.Cunning ? 1.24f : 0.97f);
                escaping = false;
                if (debugBrain) Debug.Log($"[Goblin] {name} {mind.Style} flanking", this);
                return true;
            }
            bool afraid = mind.Timid && !supported;
            bool confident = !mind.Timid && !mind.Cunning && (supported || mind.Reckless);
            if ((!afraid && !confident) || (health != null && health.Health01 <= woundedThreshold)) return false;
            nextTactic = Time.time + 6f;
            if (!afraid && Random.value > (mind.Reckless ? 0.65f : 0.38f)) return false;
            if (!mind.Display(afraid ? Gesture.Fear : Gesture.Taunt)) return false;
            if (TryGetComponent<CreatureAudio>(out var voice)) voice.GestureCall();
            body.Stop();
            stoppedAgent = true;
            return true;
        }

        bool ThinkCautious(Transform target, float distance)
        {
            if (melee == null) return false;
            var mind = Personality;
            if (melee.IsSwinging || melee.Suppressed || body.IsPlowed)
            {
                mind?.Stop();
                return true;
            }
            float now = Time.time;
            if (kobold && observedTarget != target)
            {
                observedTarget = target;
                observedMelee = target.GetComponentInChildren<PlayerMelee>(true);
            }
            bool windup = observedMelee != null && observedMelee.isActiveAndEnabled &&
                (observedMelee.IsCharging || observedMelee.IsSwinging || observedMelee.IsBashing);
            // A held combo can begin the next swing without a single idle frame.
            // Read the visible windup once per swing, never reroll every Update.
            bool readLight = windup && observedMelee.IncomingLight && observedMelee.SwingNumber != lastSwingSeen;
            bool repeated = readLight && now-lastLightSeen < .85f;
            if (readLight)
            {
                lastSwingSeen = observedMelee.SwingNumber;
                lastLightSeen = now;
            }
            bool threat = (readLight || (windup && observedMelee.IsCharging && !reactedToWindup)) &&
                Vector3.Dot(transform.forward,(target.position-transform.position).normalized) > .42f;
            if(TryGetComponent<DepthCombat>(out var training))
                threat=training.Respond(threat,windup,ref readLight,ref repeated);
            reactedToWindup = windup;
            bool opening = SeizeOpening || (mind != null && now < opportunityUntil && !windup);
            if (mind != null && mind.Performing)
            {
                if (!windup && !opening && distance > engageDistance + 0.1f) return true;
                mind.Stop();
            }
            if (SeizeOpening && !escaping && !body.IsPlowed && melee.CanAttack &&
                (mind == null || !goblin.Combat.Active) && (!health || health.Health01 > woundedThreshold))
            {
                if (stepUntil > 0) EndFootwork();
                return false;
            }
            // A new swing can change a circling decision. Do not interrupt
            // a committed strike, a retreat or a dodge already in progress.
            if (threat && !escaping && distance < 2.35f)
            {
                if(readLight && goblin && goblin.Defense && goblin.Defense.Prepare(repeated))
                {
                    if(stepUntil>0)EndFootwork();
                    body.Stop();stoppedAgent=true;
                    return true;
                }
                if (kobold && Random.value < (repeated ? .88f : .45f))
                {
                    kobold.Dodge(Random.value < .5f ? -1 : 1);
                    if (kobold.Busy) return true;
                }
                if (mind != null && goblin.Combat.CanDodge &&
                    Random.value < Mathf.Min(.94f,goblin.dodgeChance*mind.DodgeFactor + (repeated ? .52f : 0)))
                {
                    Vector3 slip = transform.right * (Random.value < .5f ? .84f : -.84f);
                    Vector3 advance = transform.forward * Mathf.Clamp(distance-1.35f,0,.65f);
                    if (TryLocalMove(advance+slip) || TryLocalMove(advance+(slip = -slip)))
                    {
                        goblin.Combat.Begin(GoblinCombat.Move.Dodge,false,Vector3.Dot(slip,transform.right));
                        stepUntil = now+.56f;
                        nextStrike = stepUntil;
                        opportunityUntil = stepUntil+.48f;
                        return true;
                    }
                }
            }
            if (stepUntil > 0f)
            {
                if (now < stepUntil && !body.HasArrived && (escaping || distance >= tooCloseDistance) &&
                    !(opening && !escaping && distance <= engageDistance && (!goblin || !goblin.Combat.Active))) return true;
                EndFootwork();
            }
            Vector3 away = transform.position - target.position;
            away.y = 0f;
            away.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, away);
            float retreatAt = mind != null ? mind.RetreatAt(woundedThreshold) : woundedThreshold;
            bool vulnerable = health != null && health.Health01 <= retreatAt;
            float flankSkill=kobold && TryGetComponent<DepthCombat>(out var scout)?scout.rules.T:0;
            if (kobold && !vulnerable && distance > engageDistance + .25f && distance < 4f+1.4f*flankSkill && now >= nextTactic)
            {
                nextTactic = now + .4f;
                foreach (var ally in NpcPerception.All)
                {
                    if (!ally || ally == senses || ally.CurrentTarget != target ||
                        !ally.TryGetComponent<KoboldEncounter>(out _)) continue;
                    Vector3 gap = ally.transform.position - target.position;
                    if (Mathf.Abs(gap.y) > 1.6f) continue;
                    gap.y = 0;
                    if (gap.magnitude + .12f > distance || Vector3.Dot(away, gap.normalized) < .25f) continue;
                    Vector3 flank = side * Mathf.Lerp(1.42f,1.94f,flankSkill) * (Vector3.Dot(side, gap) > 0 ? -1 : 1);
                    Vector3 advance = -away * Mathf.Min(1.65f, distance - .65f);
                    if (!TryLocalMove(advance + flank) && !TryLocalMove(advance - flank)) continue;
                    nextTactic = now + 3.2f;
                    stepUntil = now + 1.35f;
                    escaping = false;
                    return true;
                }
            }
            if (mind != null && !vulnerable && !windup && !goblin.Combat.Active &&
                TryPackTactic(target, distance, away, side, mind)) return true;
            if (distance > engageDistance + 0.6f) return false;
            if (vulnerable && now >= nextEscape)
            {
                nextEscape = now + (mind != null && mind.Timid ? 3.8f : 5f);
                if (TryLocalMove(away * 2.6f) || TryLocalMove(away + side) || TryLocalMove(away - side))
                {
                    escaping = true;
                    if (mind != null && mind.Timid) mind.Display(Gesture.Fear);
                    stepUntil = now + 1.35f;
                    return true;
                }
            }
            if (kobold) return kobold.Busy;
            if (opening && melee.CanAttack) return false;
            if (now < nextStep || distance < tooCloseDistance) return false;
            nextStep = now + Random.Range(0.65f, 1.15f);
            // Move off another attacker's line or circle during recovery.
            bool crowded = false;
            foreach (var ally in NpcPerception.All)
            {
                if (ally == null || ally == senses || ally.faction != senses.faction || ally.CurrentTarget != target) continue;
                Vector3 gap = ally.transform.position - transform.position;
                if (gap.sqrMagnitude > 4f || Vector3.Dot(gap, away) > 0f) continue;
                if (Vector3.Dot(side, gap) > 0f) side = -side;
                crowded = true;
                break;
            }
            if (!crowded && (melee.CanAttack || Random.value > 0.55f)) return false;
            if (!crowded && Random.value < 0.5f) side = -side;
            if (!TryLocalMove(side * 1.1f) && !TryLocalMove(-side * 1.1f)) return false;
            escaping = false;
            stepUntil = now + 0.55f;
            return true;
        }

        void TryStrike(Transform target, float distance)
        {
            if (!slime && (!melee || !melee.CanAttack)) return;
            if (body.IsPlowed || (slime && slime.Active)) return;
            if (WaitForAlly(target,distance)) return;
            BeginStrike(target,distance);
            if (slime && slime.Active) AnnounceContact(target,slime.ImpactTime);
            else if (melee && melee.IsSwinging)
                AnnounceContact(target,goblin && goblin.UsesCombat ? goblin.Combat.ImpactDelay : melee.windup);
        }

        void BeginStrike(Transform target, float distance)
        {
            if (kobold)
            {
                if (!retreating) kobold.TryStart(target, distance, SeizeOpening, FacingGuard);
                return;
            }
            if (ogre)
            {
                if (!retreating) ogre.TryStart(target,distance,SeizeOpening,FacingGuard);
                return;
            }
            if (skeleton)
            {
                if (skeleton.Guard && skeleton.Guard.Bracing) return;
                if (!retreating) skeleton.TryStart(target,distance,SeizeOpening,FacingGuard);
                return;
            }
            if (slime)
            {
                if (!retreating && !body.IsPlowed) slime.TryStart(target, distance);
                return;
            }
            if (melee == null || !melee.CanAttack) return;
            var mind = Personality;
            bool opportunistic = mind != null && (SeizeOpening ||
                (Time.time < opportunityUntil && !wasSwinging && (observedMelee == null || !observedMelee.IsCharging)));
            if (Cautious)
            {
                Vector3 aim = target.position - transform.position;
                aim.y = 0f;
                if (distance > engageDistance + 0.12f || Vector3.Angle(transform.forward, aim) > 32f ||
                    Time.time < nextStrike - (opportunistic ? (mind.Cunning ? 0.43f : 0.22f) : 0f)) return;
            }
            if (Cautious && goblin != null && goblin.UsesCombat)
            {
                bool wounded = health != null && health.Health01 <= woundedThreshold;
                bool bait = FacingGuard && !wounded && !mind.Reckless && goblin.Combat.CanFeint;
                var move = bait ? GoblinCombat.Move.Feint :
                    FacingGuard ? GoblinCombat.Move.Overhead :
                    opportunistic ? GoblinCombat.Move.Jab :
                    goblin.Combat.Choose(wounded, distance < tooCloseDistance, goblin.feintChance * mind.FeintFactor);
                if (!goblin.Combat.Begin(move, wounded)) return;
                if (opportunistic && debugBrain) Debug.Log($"[Goblin] {name} {mind.Style} taking opening", this);
                opportunityUntil = 0;
                mind.Stop(true);
                body.Stop();
                stoppedAgent = true;
                retreatPathIssued = false;
                if (move == GoblinCombat.Move.Feint)
                {
                    if (bait) baitUntil = Time.time + 1.25f;
                    nextStrike = Time.time + 0.68f;
                    nextStep = Time.time + 0.55f;
                    return;
                }
                nextStrike = Time.time + melee.recovery + (GetComponent<DepthCombat>()?.AttackDelay(target,opportunistic)??0) + mind.AttackDelay * (wounded ? 0.28f : Random.Range(0.48f, 0.93f));
            }
            else if (melee.TryAttack() && Cautious)
            {
                nextStrike = Time.time + melee.recovery + (GetComponent<DepthCombat>()?.AttackDelay(target,opportunistic)??0) + Random.Range(0.45f, 0.95f);
            }
        }

        /// <summary>Path toward a moving target, recomputing only once it has drifted
        /// repathThreshold from the point we last pathed to — a SetDestination every
        /// frame is a full path recalculation and adds its own micro-jitter.</summary>
        void Approach(Vector3 target)
        {
            if(cavern){
                if(Time.time<caveRepath)return;
                var feet=LimestoneGrotto.Feet(senses.CurrentTarget);
                var gap=(feet-transform.position).sqrMagnitude;
                // The scout takes a shoulder on approach, then closes to bite.
                float flank=kobold && kobold.Scout && gap>9 && gap<49?1.45f:0;
                caveRepath=Time.time+(body.IsBlocked?.52f:.32f);
                if(!stoppedAgent && body.Agent.hasPath && !body.IsBlocked &&
                    (feet-lastRepathTarget).sqrMagnitude<.09f)return;
                cavePath??=new NavMeshPath();
                if(LimestoneGrotto.Pursue(body.Agent,body.NavFilter,cavePath,feet,flank)){
                    lastRepathTarget=flank==0?feet:Vector3.positiveInfinity;
                    stoppedAgent=false;
                }else{
                    body.Stop();
                    stoppedAgent=true;
                }
                return;
            }
            if (!stoppedAgent && (target - lastRepathTarget).sqrMagnitude < repathThreshold * repathThreshold) return;
            stoppedAgent = false;
            if (body.SetDestination(target)) lastRepathTarget = target;
        }

        /// <summary>Step directly away from a point, sampled back onto the navmesh. Used
        /// to reopen personal space when the crowd shoves an NPC past tooCloseDistance.</summary>
        void RetreatFrom(Vector3 from)
        {
            Vector3 away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = -transform.forward; // degenerate: stacked exactly on the target

            Vector3 desired = transform.position + away.normalized * retreatStepDistance;
            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, retreatStepDistance + 0.5f, body.NavFilter))
                body.SetDestination(hit.position);
        }

        // ---------------- Transitions ----------------

        void Enter(State next, bool rushingToHelp = false)
        {
            bool pursue = goblin && state == State.Alerted && next == State.Investigate && senses.HasLastKnown;
            trailUntil = pursue || rushingToHelp ? Time.time + 6f : 0;
            trailDirection = pursue ? senses.LastMotion : Vector3.zero;
            if (debugBrain && next != state) Debug.Log($"[NPC] {name}: {state} → {next}.", this);
            bool wandering = state == State.WanderIdle || state == State.WanderWalk;
            if(!wandering && next==State.WanderIdle)
            {
                // A coordinated sweep deliberately separates partners. Allow
                // time to resume patrol before learning a new pairing.
                companion=null;
                meetings=0;
                nextRollCall=Mathf.Max(nextRollCall,Time.time+16);
            }
            state = next;

            switch (next)
            {
                case State.WanderIdle:
                    BeginIdle();
                    body.Stop();
                    break;
                case State.Investigate:
                    if (kobold) kobold.Sentry = false;
                    BeginInvestigation(wandering && !rushingToHelp);
                    break;
                case State.Alerted:
                    listenUntil=0;
                    opponent = null;
                    if (kobold) kobold.Sentry = false;
                    stepUntil = 0f;
                    if (Cautious || goblin || kobold) WarnAllies(senses.LastKnownPosition);
                    reactUntil = Time.time + (wandering ? Random.Range(reactionTime.x, reactionTime.y) : 0f);
                    if (wandering) body.Stop();
                    // Fresh latches: a re-alert must not inherit a stale hold or a
                    // lastRepathTarget from a previous engagement (which would suppress
                    // the first approach until the target happened to move far enough).
                    holdingGround = false;
                    stoppedAgent = false;
                    retreating = false;
                    retreatPathIssued = false;
                    lastRepathTarget = new Vector3(float.MinValue, 0f, float.MinValue);
                    break;
            }
        }

        void OnDrawGizmosSelected()
        {
            if (body == null || body.Agent == null || !body.Agent.hasPath) return;
            Gizmos.color = state == State.Alerted ? Color.red : state == State.Investigate ? Color.magenta : Color.cyan;
            Vector3 prev = transform.position;
            foreach (var corner in body.Agent.path.corners)
            {
                Gizmos.DrawLine(prev, corner);
                prev = corner;
            }
            Gizmos.DrawSphere(body.Agent.destination, 0.2f);
        }
    }
}
