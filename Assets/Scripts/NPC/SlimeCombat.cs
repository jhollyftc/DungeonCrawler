using UnityEngine;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    [DisallowMultipleComponent, RequireComponent(typeof(Health), typeof(NpcLocomotion))]
    public sealed partial class SlimeCombat : MonoBehaviour
    {
        public enum Move { None, Lunge, Lash, Slam, Spit }
        public event System.Action<Move, Vector3, Mitigation> Connected;
        internal static event System.Action<Power,Vector3,Vector3,float,WeaponDefinition.Edge> ElementHit;
        internal WeaponDefinition Infusion { get; private set; }
        internal Color Tint { get; private set; }

        internal void Infuse(WeaponDefinition weapon)
        {
            if (!weapon || Infusion || health.IsDead) return;
            // Read power directly so Moonstring also passes on its frost enchantment.
            Tint = weapon.power switch
            {
                Power.Frost => new Color(.47f,1.65f,2.64f),
                Power.Flame => new Color(2.65f,.57f,.055f),
                Power.Storm => new Color(1.08f,.34f,2.55f),
                Power.Bloom when weapon.Element == WeaponDefinition.Edge.Thorn => new Color(.05f,1.45f,.72f),
                Power.Bloom => new Color(.52f,1.52f,.044f),
                Power.Siphon => new Color(2.15f,.065f,.3f),
                _ => Color.clear
            };
            if (Tint.a > 0) Infusion = weapon;
        }
        [Min(0)] public float damage = 6;
        public Move Current { get; private set; }
        public bool Active => Current != Move.None;
        bool Forked => Current==Move.Slam && TryGetComponent<DepthCombat>(out var trait) && trait.splitting;
        public float ImpactTime => Forked ? 1.16f : Pose == Move.Spit ? .86f : Pose == Move.Slam ? 0.95f : Pose == Move.Lash ? 0.55f : 0.7f;
        public float Recovery => Forked ? 1.35f : Pose == Move.Slam ? 1.12f : 0.84f;
        public float Age => (float)(Time.timeAsDouble - started);
        public float DeathAge => health.IsDead ? Time.time - died : -1;
        public float Wound => Mathf.InverseLerp(0.65f, 0.08f, health.Health01);
        public bool Staggered => Time.time < staggerUntil;

        // Damage stops immediately. The rig can still unwind from the precise
        // interrupted pose, including a fully extended lunge.
        public Move Pose => Active ? Current : Time.time < interruptedAt + 0.18f ? previous : Move.None;
        public float PoseAge => Active ? Age : interruptedAge;
        public float PoseWeight => Active ? 1 : Mathf.SmoothStep(1, 0, (Time.time-interruptedAt)/0.18f);
        public struct Impact
        {
            public Vector3 direction;
            public float time, strength, compression;
            public bool heavy;
        }
        public Impact Latest { get; private set; }
        public Impact Earlier { get; private set; }

        Health health;
        NpcLocomotion body;
        Health victim;
        internal Health Victim => victim;
        Collider capsule;
        Move previous;
        double started;
        float readyAt, died;
        float interruptedAt = -1, interruptedAge, staggerUntil, priorSpeed;
        bool slowed;
        bool resolved;

        void Awake()
        {
            health = GetComponent<Health>();
            body = GetComponent<NpcLocomotion>();
            health.OnDamaged += React;
            health.OnDied += Die;
        }

        void OnDisable()
        {
            flying=false;
            Current = Move.None;
            EndStagger();
        }

        void OnDestroy()
        {
            if (!health) return;
            health.OnDamaged -= React;
            health.OnDied -= Die;
        }

        internal void Interrupt()
        {
            if (!Active) return;
            interruptedAge = Age;
            interruptedAt = Time.time;
            Current = Move.None;
        }

        void React(DamageInfo hit)
        {
            if (!isActiveAndEnabled || hit.amount <= 0) return;
            Vector3 away = Vector3.ProjectOnPlane(hit.direction, Vector3.up);
            if (away.sqrMagnitude < 0.001f && hit.instigator)
                away = Vector3.ProjectOnPlane(transform.position - hit.instigator.transform.position, Vector3.up);
            bool heavy = hit.amount >= health.max * 0.32f || hit.poiseDamage >= 38f;
            Earlier = Latest;
            Latest = new Impact {
                direction = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward,
                time = Time.time, heavy = heavy, compression = hit.DownwardStrike,
                strength = heavy ? 1 : Mathf.Lerp(0.35f, 0.72f, hit.amount / 8f)
            };
            if (!heavy || health.Current <= 0) return;
            Interrupt();
            if (!slowed) priorSpeed = body.SpeedMultiplier;
            slowed = true;
            body.SpeedMultiplier = 0;
            staggerUntil = Time.time + 0.64f;
            readyAt = Mathf.Max(readyAt, staggerUntil + 0.22f);
        }

        void EndStagger()
        {
            if (slowed && body) body.SpeedMultiplier = priorSpeed;
            slowed = false;
            staggerUntil = 0;
        }

        public void TryStart(Transform target, float distance)
        {
            if (CoopSession.Predicting || !isActiveAndEnabled || Active || health.IsDead || Time.time < readyAt || distance > 1.41f) return;
            Vector3 delta = target.position - transform.position;
            delta.y = 0;
            if (Vector3.Dot(transform.forward, delta.normalized) < 0.97f) return;
            victim = target.GetComponentInParent<Health>();
            if (!victim || victim.IsDead) return;
            capsule = victim.GetComponent<Collider>();
            if (!capsule) return;

            // Prefer a radial splash at close range and a narrow reach at the fringe.
            if (previous != Move.Slam && (distance < 1.12f || (previous == Move.Lash && distance <= 1.28f))) Current = Move.Slam;
            else if (previous == Move.Lunge || (distance > 1.3f && previous != Move.Lash)) Current = Move.Lash;
            else Current = Move.Lunge;
            CoopSession.Strike(this,(int)Current,target==CoopSession.Ally);
            BeginMove();
        }
        internal void PlayMove(Move move,Transform target)
        {
            if(!target || !body || !target.TryGetComponent(out victim))return;
            capsule=victim.GetComponent<Collider>();
            if(!capsule)return;
            Current=move;
            BeginMove();
        }
        void BeginMove()
        {
            previous = Current;
            started = Time.timeAsDouble;
            resolved = false;
            if (Current==Move.Spit) PrimeSpit();
            body.Stop();
        }

        void Update()
        {
            if (slowed && !Staggered) EndStagger();
            if (flying) AdvanceGlob(Time.deltaTime);
            if (!Active) return;
            if (body.IsPlowed)
            {
                Interrupt();
                readyAt = Time.time + 0.65f;
                return;
            }
            // Cross the marker once, including on a frame that runs long.
            if (!resolved && Age + 0.00001f >= ImpactTime)
            {
                resolved = true;
                if (Current==Move.Spit) ReleaseGlob();
                else Resolve();
            }
            if (Age >= ImpactTime + Recovery)
            {
                Current = Move.None;
                readyAt = Time.time + 0.65f;
            }
        }

        void Resolve()
        {
            if (!victim || victim.IsDead || !capsule || !capsule.enabled || !victim.gameObject.activeInHierarchy) return;
            bool slam = Current == Move.Slam, lash = Current == Move.Lash;
            Vector3 origin = transform.position + Vector3.up * (slam ? 0.13f : 0.42f);
            // Test the player's current capsule against the committed pose.
            // A sidestep avoids the narrow lash. The slam spreads in every direction.
            float reach = slam ? 0 : lash ? 1.27f : 0.98f;
            Vector3 end = origin + transform.forward * reach;
            float radius = slam ? 1.12f : lash ? 0.14f : 0.32f;
            Vector3 point = capsule.ClosestPoint(end);
            if (!slam)
            {
                end = Vector3.Project(point - origin, transform.forward) + origin;
                if (Vector3.Dot(end - origin, transform.forward) < 0) return;
                end = origin + Vector3.ClampMagnitude(end - origin, reach);
                point = capsule.ClosestPoint(end);
            }
            // A forked slam commits to two lateral lobes. Resolve at most one
            // contact and keep the original line-of-sight test from the body.
            if(Forked && (point-end).sqrMagnitude>radius*radius)
            {
                float side=Mathf.Sign(Vector3.Dot(point-origin,transform.right));
                end=origin+transform.right*(1.29f*side);
                radius=.37f;
                point=capsule.ClosestPoint(end);
            }
            if ((point - end).sqrMagnitude > radius * radius) return;
            Vector3 to = point - origin;
            if (Physics.Raycast(origin, to.normalized, out var hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(victim.transform)) return;
            ApplyHit(Current,point,(victim.transform.position-transform.position).normalized,Infusion);
        }

        void ApplyHit(Move move,Vector3 point,Vector3 incoming,WeaponDefinition imbued)
        {
            bool slam=move==Move.Slam, lash=move==Move.Lash, spit=move==Move.Spit;
            Power power = imbued ? imbued.power : Power.None;
            float extra = imbued ? Mathf.Clamp(imbued.bonus,1,4) : 0;
            if(TryGetComponent<DepthCombat>(out var training) && training.innate)extra=Mathf.Min(2,extra);
            // One guardable hit. Fire and venom pay their bonus over time.
            bool delayed = power == Power.Flame || (power == Power.Bloom && imbued.Element != WeaponDefinition.Edge.Thorn);
            victim.TakeDamage(new DamageInfo {
                amount = damage * (slam ? 1.5f : lash ? 0.75f : 1) + (delayed ? 0 : extra),
                element = power,
                instigator = gameObject, type = spit ? DamageType.Projectile : DamageType.Melee, point = point,
                direction = incoming, impulse = slam ? 3 : spit ? .9f : 1.5f, poiseDamage = slam ? 20 : 10
            });
            if (imbued && victim.LastOutcome == DamageOutcome.None && victim.LastDamage > 0)
            {
                if (power == Power.Siphon && !health.IsDead) health.Heal(Mathf.Min(extra,victim.LastDamage));
                else if (power != Power.Siphon && !victim.IsDead) SlimeExposure.Apply(victim,imbued,extra,gameObject);
                var edge = power == Power.Frost ? WeaponDefinition.Edge.Rime : imbued.Element;
                ElementHit?.Invoke(power,point,point,0,edge);
            }
            Connected?.Invoke(move, point, victim.LastMitigation);
        }

        void Die(DamageInfo hit)
        {
            Interrupt();
            died = Time.time;
            GetComponent<NpcBrain>().enabled = false;
            GetComponent<NpcPerception>().enabled = false;
            body.Stop();
            body.enabled = false;
            GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            GetComponent<CharacterController>().enabled = false;
            // Loot leaves the body at .57 s. The puddle outlives the rig.
            Destroy(gameObject, 1.15f);
        }
    }
}
