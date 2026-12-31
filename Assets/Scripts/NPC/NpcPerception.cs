using System;
using UnityEngine;

namespace DungeonGen
{
    // Vision only. Leave door collision, navigation and physical attacks alone.
    internal static class CreatureSight
    {
        static readonly int bars = LayerMask.GetMask("DoorBarred");
        static readonly RaycastHit[] hits = new RaycastHit[24];

        static bool IsGate(Collider collider)
        {
            // A PrisonDoorMarker can also span the solid stone frame.
            var door = collider.GetComponentInParent<PhysicsDoor>();
            if (door) return door.Barred;
            var hinge = collider.GetComponentInParent<HingedDoor>();
            return hinge && hinge.GetComponentInParent<PrisonDoorMarker>();
        }

        internal static bool Clear(Vector3 from, Vector3 to, int mask, Transform target = null)
        {
            mask &= ~bars;
            var delta = to - from;
            float length = delta.magnitude;
            if (!Physics.Raycast(from, delta, out var first, length, mask, QueryTriggerInteraction.Ignore))
                return true;
            if (target && first.transform.IsChildOf(target)) return true;
            if (!IsGate(first.collider)) return false;

            // Some bars share Doors with wood. Test everything behind the
            // first gate, stopping at the nearest non-bar hit (unordered).
            int count = Physics.RaycastNonAlloc(from, delta, hits, length, mask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            float nearest = float.PositiveInfinity;
            bool clear = true;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || IsGate(hit.collider)) continue;
                nearest = hit.distance;
                clear = target && hit.transform.IsChildOf(target);
            }
            return clear;
        }
    }

    /// <summary>
    /// The NPC's SENSES: hearing (via the NoiseBus) and sight (view cone + line of
    /// sight). A capability component — it reports what the NPC knows and never
    /// decides what to do about it; NpcBrain reads CurrentTarget / LastKnownPosition
    /// / Awareness01 and acts.
    ///
    /// Awareness01 is a METER, not a boolean, which is what gives suspicious →
    /// investigate → hunt from a single number: a distant noise nudges it, a clear
    /// line of sight drives it up fast, and it decays when nothing is sensed. Sight
    /// is TICKED on a stagger (never every frame) so a room full of goblins isn't a
    /// room full of per-frame raycasts.
    /// </summary>
    [DisallowMultipleComponent]
    public class NpcPerception : MonoBehaviour
    {
        [Header("Identity")]
        [Tooltip("This NPC's faction. It reacts to noises/targets NOT of this faction — so goblins ignore each other's footsteps (Faction.Dungeon) but hear the player and thrown props.")]
        public Faction faction = Faction.Dungeon;

        [Header("Hearing")]
        [Tooltip("Hearing radius (m) for a FULL-loudness (1.0) noise. A quieter noise is heard proportionally closer: a 0.25 crouch-step only carries a quarter as far. This is the whole stealth dial.")]
        public float maxHearRadius = 20f;

        [Header("Sight")]
        [Tooltip("How far the NPC can see (m).")]
        public float viewRadius = 14f;
        [Tooltip("Full field-of-view angle (deg). A target outside this cone is unseen however close.")]
        public float viewAngle = 110f;
        [Tooltip("Eye height (m) the view cone and line-of-sight ray originate from.")]
        public float eyeHeight = 1.5f;
        [Tooltip("Layers tested for solid cover. Prison bars allow sight through their gaps. Frames, wooden doors, walls and large props block it.")]
        public LayerMask sightBlockMask = ~0;

        [Header("Awareness")]
        [Tooltip("Awareness gained per second while the target is in clear view. High = spots you fast.")]
        public float sightGainPerSecond = 2.5f;
        [Tooltip("Awareness added instantly by a heard noise, scaled by its loudness.")]
        public float hearGain = 0.6f;
        [Tooltip("Awareness lost per second when nothing is being sensed. Low = stays suspicious and keeps investigating for a while.")]
        public float decayPerSecond = 0.35f;
        [Tooltip("At/above this awareness the NPC will investigate its last-known position. Below it, it forgets and returns to normal.")]
        [Range(0f, 1f)] public float investigateThreshold = 0.3f;

        [Header("Performance")]
        [Tooltip("Seconds between sight checks. Phase-offset per NPC so their raycasts don't bunch on one frame.")]
        public float tickInterval = 0.15f;

        /// <summary>Raised the frame a noise is heard (already faction-filtered and in range).</summary>
        public event Action<NoiseEvent> OnHeard;
        /// <summary>Raised when a target enters clear view (edge-triggered, not every tick).</summary>
        public event Action<Transform> OnSpotted;

        /// <summary>The recognised target currently in view, or null. Non-null = "I can see them right now."</summary>
        public Transform CurrentTarget { get; private set; }
        /// <summary>Where the NPC last saw/heard something worth checking.</summary>
        public Vector3 LastKnownPosition { get; private set; }
        public bool HasLastKnown { get; private set; }
        // A fading memory is not a new reason to repeat a completed search.
        public uint ClueVersion { get; private set; }
        /// <summary>0 oblivious → 1 fully alert.</summary>
        public float Awareness01 { get; private set; }

        // ---- Debug isolation switches (see NpcPerceptionDebug) ----
        // Static so one keypress silences a whole dungeon's worth of goblins; testing
        // hearing against sight is otherwise impossible with a crowd. Reset on play-mode
        // entry for the same reason NoiseBus resets its event — statics survive fast
        // enter-playmode and would silently carry a disabled sense into the next session.
        public static bool SightEnabled = true;
        public static bool HearingEnabled = true;

        /// <summary>Every live perception component — for the debug overlay to iterate.</summary>
        public static readonly System.Collections.Generic.List<NpcPerception> All =
            new System.Collections.Generic.List<NpcPerception>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SightEnabled = true;
            HearingEnabled = true;
            All.Clear();
        }

        /// <summary>True while a target is in direct view THIS tick — including recognition.</summary>
        public bool SeesTarget => CurrentTarget != null;
        internal Transform VisibleTargetEye => !SeesTarget ? null : CurrentTarget==player ? playerEye : CoopSession.OtherEye;
        /// <summary>Seconds since this NPC last heard something (for the debug overlay).</summary>
        public float SinceHeard => Time.time - lastHeardTime;

        Transform player;      // root, for occlusion comparison
        Transform playerEye;   // where to aim the sight test (the camera — lowers when crouched, so cover works)
        CharacterController body;
        float nextTick;
        float lastHeardTime = -999f;
        internal float GuardedUntil {get; private set;}

        void Awake() => body = GetComponent<CharacterController>();

        void OnEnable()
        {
            NoiseBus.OnNoise += HandleNoise;
            All.Add(this);
        }

        void OnDisable()
        {
            NoiseBus.OnNoise -= HandleNoise;
            All.Remove(this);
            localSight=peerSight=default;
            CurrentTarget=null;
        }

        void Start()
        {
            goblin = TryGetComponent<GoblinBodyLanguage>(out _);
            twilight=TryGetComponent<KoboldBodyLanguage>(out _) || TryGetComponent<SkeletonBodyLanguage>(out _);
            scent=TryGetComponent<SlimeCombat>(out _);
            // Stagger the first tick randomly per NPC, so N NPCs spread their
            // raycasts across the interval instead of all firing on the same frame.
            // (Random, not GetInstanceID — that API is deprecated in Unity 6.5, and
            // runtime AI is deliberately non-deterministic anyway.)
            nextTick = Time.time + UnityEngine.Random.value * tickInterval;
        }

        void Update()
        {
            if (Time.time < nextTick) return;
            nextTick = Time.time + tickInterval;

            EnsurePlayer();
            TickSight(tickInterval);
        }

        struct Observation
        {
            public Transform subject;
            public float confidence;
            public bool clue;
            public float recognisedUntil;
        }

        Observation localSight, peerSight;
        bool twilight, scent, goblin;
        internal Vector3 LastMotion { get; private set; }
        Vector3 visualPoint;
        float seenAt;

        // Geometry is always a hard gate. A glimpse can prompt a search, but the
        // brain receives a live target only after this observer recognises it.
        float Observe(Transform root,Transform eye,ref Observation observation,float dt)
        {
            if(observation.subject!=root) observation=new Observation{subject=root};
            // An opponent just fought is easier to recognise in peripheral
            // vision. Each co-op player keeps their own recognition window.
            bool recent = goblin && Time.time < observation.recognisedUntil;
            bool clear=SightEnabled && root && eye && InSight(eye.position,root,
                recent ? Mathf.Max(144,viewAngle) : viewAngle);
            // Footsteps normally give a direction to investigate. At arm's length
            // a goblin can locate a moving player even before the next footfall.
            if (!clear && goblin && HearingEnabled && SightEnabled && root && eye)
            {
                Vector3 offset = eye.position - (transform.position + Vector3.up * eyeHeight);
                if (offset.sqrMagnitude < 2.4f * 2.4f && root.TryGetComponent<PlayerExposure>(out var nearby))
                {
                    float reachBehind = nearby.Low ? .85f : nearby.Motion > .1f ? 2.4f : 1.35f;
                    clear = offset.sqrMagnitude <= reachBehind * reachBehind && InSight(eye.position, root, 360f);
                }
            }
            float distance=clear ? Vector3.Distance(transform.position+Vector3.up*eyeHeight,eye.position) : 0;
            float light=1, move=0, flame=0;
            bool low=false;
            if(clear && root.TryGetComponent<PlayerExposure>(out var profile))
            {
                light=profile.Exposure;
                move=profile.Motion;
                low=profile.Low;
                flame=profile.Raised;
            }

            bool tracking=CurrentTarget && CurrentTarget==root;
            float baseline=scent?.62f:twilight?.37f:.23f;
            // Upright movement reads in silhouette. A crouched player in deep
            // shadow keeps the old advantage, even when crossing the view cone.
            float motion=low ? move*.42f : .09f+move*.63f;
            float visibility=Mathf.Clamp01(baseline+light*.79f+motion-(low?.1f*(1-flame):0));
            bool concealed=clear && !tracking && !recent && Alchemy.Active(root,Tonic.Nightshade);
            if(concealed)visibility*=.62f;
            float reach=Mathf.Lerp(1.65f,viewRadius,visibility);
            // Keep a recognised target longer, but never track through masonry.
            if(tracking || recent)reach=Mathf.Min(viewRadius,reach+viewRadius*.27f);
            if(!clear || distance>reach)
            {
                observation.confidence=Mathf.Max(0,observation.confidence-dt*1.7f);
                if(observation.confidence==0) observation.clue=false;
                return 0;
            }

            float close=1-Mathf.InverseLerp(1.8f,viewRadius,distance);
            float rate=sightGainPerSecond*(.22f+.88f*visibility+.44f*close+.31f*move);
            if(HasLastKnown && (LastKnownPosition-root.position).sqrMagnitude<9)
                rate*=1+.54f*Awareness01;
            if(concealed)rate*=.65f;
            if(distance<=1.85f || tracking || recent) observation.confidence=1;
            else observation.confidence=Mathf.Min(1,observation.confidence+dt*rate);
            if(observation.confidence<1)
            {
                if(!observation.clue && observation.confidence>=.39f && !CurrentTarget)
                {
                    observation.clue=true;
                    LastKnownPosition=root.position;
                    HasLastKnown=true;
                    ClueVersion++;
                    rememberUntil=Time.time+.65f;
                }
                Awareness01=Mathf.Max(Awareness01,observation.confidence*.84f);
                return 0;
            }
            if(goblin) observation.recognisedUntil=Time.time+4.5f;
            return (tracking?1.35f:1)*(.6f+visibility)/Mathf.Max(1,distance);
        }

        void TickSight(float dt)
        {
            if(CoopSession.Live)
            {
                player=CoopSession.LocalRoot;
                playerEye=player?player.GetComponent<FirstPersonController>().cam:null;
            }
            var other=CoopSession.OtherEye;
            float self=Observe(player,playerEye,ref localSight,dt);
            float ally=Observe(other?other.parent:null,other,ref peerSight,dt);
            var seen=ally>self ? other.parent : self>0 ? player : null;
            var previous=CurrentTarget;
            CurrentTarget=seen;
            if (seen)
            {
                if (goblin)
                {
                    float elapsed = Time.time - seenAt;
                    Vector3 travel = Vector3.ProjectOnPlane(seen.position - visualPoint, Vector3.up);
                    LastMotion = previous == seen && elapsed > 0 && elapsed < .55f
                        ? Vector3.ClampMagnitude(travel / elapsed, 5) : Vector3.zero;
                    visualPoint = seen.position;
                    seenAt = Time.time;
                    rememberUntil = Time.time + 5;
                }
                GuardedUntil=Time.time+4;
                LastKnownPosition=seen.position;
                ClueVersion++;
                HasLastKnown=true;
                Awareness01=1;
                if (previous!=seen) OnSpotted?.Invoke(seen);
            }
            else
            {
                // Retain only the last witnessed point when a player hides.
                if (Time.time>=rememberUntil) Awareness01=Mathf.Max(0,Awareness01-decayPerSecond*dt);
                if (Awareness01<=0) HasLastKnown=false;
            }
        }

        float rememberUntil, clueStrength;
        internal bool UrgentNoise => Time.time < urgentUntil && SinceHeard < .65f;
        float urgentUntil;

        void HandleNoise(NoiseEvent e)
        {
            if (!HearingEnabled || e.faction==faction || SeesTarget || e.source==transform) return;
            if (!NoiseBus.Receive(ref e,transform.position,eyeHeight,maxHearRadius,out float strength)) return;

            // Loud steps, deliberate distractions and clashes warrant a search
            // even when the source is behind us. Receive has already applied
            // distance and occlusion and moved muffled clues to the near door.
            bool urgent = e.kind switch {
                NoiseKind.Step => e.faction == Faction.Player && strength >= .44f,
                NoiseKind.Distraction => strength >= .37f,
                NoiseKind.Combat => strength >= .39f,
                _ => false
            };
            // Coalesce shattering props without letting their smaller secondary
            // contacts drown out the next deliberate impact.
            float age=Time.time-lastHeardTime;
            if (!urgent && age<.75f && strength<clueStrength*.65f) return;
            float gain=age<.16f ? Mathf.Max(0,strength-clueStrength) : strength;
            if (gain<=0) return;
            clueStrength=strength;
            lastHeardTime=Time.time;
            rememberUntil=Mathf.Max(rememberUntil,Time.time+(urgent ? 1.8f : .72f));
            LastKnownPosition=e.alertTarget;
            ClueVersion++;
            HasLastKnown=true;
            if (urgent && hearGain>0)
            {
                urgentUntil=Time.time+.65f;
                gain=Mathf.Max(gain,(investigateThreshold+.08f-Awareness01)/hearGain);
            }
            Awareness01=Mathf.Clamp01(Awareness01+hearGain*gain);
            OnHeard?.Invoke(e);
        }

        /// <summary>In view radius, inside the cone, and no geometry blocking the line to it.</summary>
        public bool CanSee(Vector3 worldPoint, Transform targetRoot) => InSight(worldPoint,targetRoot,viewAngle);

        bool InSight(Vector3 worldPoint, Transform targetRoot, float cone)
        {
            // Start the ray just OUTSIDE the NPC's own capsule so it can't self-hit.
            float skin = (body != null ? body.radius : 0.35f) + 0.1f;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;

            Vector3 to = worldPoint - eye;
            float dist = to.magnitude;
            if (dist > viewRadius || dist < 0.01f) return false;

            Vector3 dir = to / dist;
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude > 0.0001f &&
                Vector3.Angle(transform.forward, flat) > cone * 0.5f) return false;

            Vector3 origin = eye + dir * skin;
            float rayLen = dist - skin;
            if (rayLen <= 0f) return true; // essentially on top of it

            return CreatureSight.Clear(origin, worldPoint, sightBlockMask, targetRoot);
        }

        /// <summary>External alert (a squadmate's shout, a scripted trigger). Jumps awareness and points the NPC at a threat.</summary>
        public void ForceAlert(Vector3 threatPosition, float awareness)
        {
            ClueVersion++;
            if(awareness>=.85f)GuardedUntil=Time.time+4;
            LastKnownPosition = threatPosition;
            HasLastKnown = true;
            Awareness01 = Mathf.Clamp01(Mathf.Max(Awareness01, awareness));
        }

        void EnsurePlayer()
        {
            if (player != null) return;
            var fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc == null) return;
            player = fpc.transform;
            playerEye = fpc.cam != null ? fpc.cam : fpc.transform;
        }

        void OnDrawGizmosSelected()
        {
            Vector3 eye = transform.position + Vector3.up * eyeHeight;

            // View cone.
            Gizmos.color = CurrentTarget != null ? Color.red : new Color(1f, 0.9f, 0.2f, 0.6f);
            Vector3 fwd = transform.forward;
            Quaternion l = Quaternion.AngleAxis(-viewAngle * 0.5f, Vector3.up);
            Quaternion r = Quaternion.AngleAxis(viewAngle * 0.5f, Vector3.up);
            Gizmos.DrawRay(eye, l * fwd * viewRadius);
            Gizmos.DrawRay(eye, r * fwd * viewRadius);

            // Hearing radius (at full loudness).
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, maxHearRadius);

            // Last-known marker + awareness bar.
            if (HasLastKnown)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(LastKnownPosition, 0.4f);
            }
            Gizmos.color = Color.Lerp(Color.green, Color.red, Awareness01);
            Gizmos.DrawRay(transform.position + Vector3.up * 2.2f, Vector3.up * Awareness01);
        }
    }
}
