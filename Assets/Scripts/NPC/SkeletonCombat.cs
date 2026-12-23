using UnityEngine;

namespace DungeonGen
{
    // Both standing variants use the same impact and cancellation clock.
    [DisallowMultipleComponent, RequireComponent(typeof(MeleeAttack),typeof(SkeletonBodyLanguage))]
    public sealed class SkeletonCombat : MonoBehaviour
    {
        public enum Move { None, Rake, Thrust, Smash, Sweep, Lunge, Cleave }
        public SkeletonGuard Guard { get; private set; }
        public Move Current { get; private set; }
        public bool Active => Current != Move.None;
        public float Age => (float)(Time.timeAsDouble - start);
        public float Impact => Current switch {
            Move.Sweep => 0.75f, Move.Lunge => 0.60f, Move.Cleave => 1f,
            Move.Smash => 0.90f, Move.Thrust => 0.57f, _ => 0.65f
        };
        public float ReturnTime => Current switch {
            Move.Cleave => 1.14f, Move.Lunge => 0.75f, Move.Sweep => 0.87f,
            Move.Smash => 1.02f, Move.Thrust => 0.62f, _ => 0.77f
        };
        public float PoseTime => interrupted ? frozen : Age;
        public float Strength => interrupted ? Mathf.SmoothStep(1,0,(Age-frozen)/0.16f) : 1;

        MeleeAttack melee;
        Health health;
        NpcLocomotion body;
        SkeletonBodyLanguage rig;
        Animator animator;
        double start;
        float frozen, baseDamage, baseRecovery;
        bool landed, interrupted;
        Move previous;

        void Awake()
        {
            melee = GetComponent<MeleeAttack>();
            health = GetComponent<Health>();
            body = GetComponent<NpcLocomotion>();
            rig = GetComponent<SkeletonBodyLanguage>();
            animator = GetComponent<Animator>();
            Guard = GetComponent<SkeletonGuard>();
            baseDamage = melee.damage;
            baseRecovery = melee.recovery;
        }

        void OnEnable()
        {
            melee.OnSwingCancelled += Interrupt;
            health.OnDamaged += Hit;
        }

        void OnDisable()
        {
            melee.OnSwingCancelled -= Interrupt;
            health.OnDamaged -= Hit;
            if (Active && melee.PoseDriven) melee.CancelSwing();
            Current = Move.None;
        }

        void Hit(DamageInfo hit)
        {
            if (health.Current <= 0) Interrupt();
        }

        void Interrupt()
        {
            if (!Active || interrupted) return;
            frozen = Age;
            interrupted = true;
            if (melee.PoseDriven) melee.CancelSwing();
        }

        public void TryStart(Transform target, float distance, bool opening=false, bool guarded=false)
        {
            if (!isActiveAndEnabled || Active || !melee.CanAttack || body.IsPlowed || health.IsDead ||
                !rig.enabled || !animator.enabled || body.CurrentSpeed > 0.18f) return;
            Vector3 offset = target.position - transform.position;
            offset.y = 0;
            if (Vector3.Dot(transform.forward,offset.normalized) < 0.97f) return;
            if (target.TryGetComponent<Health>(out var victim) && victim.IsDead) return;

            if(CoopSession.Predicting)return;
            if (Guard) PrepareArmed(distance, opening, guarded);
            else PrepareUnarmed(distance, opening, guarded);
            BeginMove();
        }
        internal void PlayMove(Move move)
        {
            if(!melee || !melee.CanAttack || Active)return;
            if(Guard)PrepareArmed(1,false,false,move);
            else PrepareUnarmed(1,false,false,move);
            BeginMove();
        }
        void BeginMove()
        {
            melee.windup = Impact;
            start = Time.timeAsDouble;
            landed = interrupted = false;
            if (!melee.BeginAttack(true)) { Current = Move.None; return; }
            previous = Current;
            CoopSession.Strike(this,(int)Current);
        }

        void PrepareUnarmed(float distance, bool opening, bool guarded, Move forced=Move.None)
        {
            if (guarded && previous != Move.Smash) Current = Move.Smash;
            else if (opening || distance > 1.38f) Current = Move.Thrust;
            else if (distance < 1.26f && previous != Move.Smash) Current = Move.Smash;
            else Current = previous == Move.Rake ? Move.Thrust : previous == Move.Thrust ? Move.Smash : Move.Rake;
            if(forced!=Move.None)Current=forced;
            bool smash = Current == Move.Smash, thrust = Current == Move.Thrust;
            melee.damage = baseDamage * (smash ? 1.5f : thrust ? 0.75f : 1);
            melee.recovery = baseRecovery * (smash ? 1.35f : thrust ? 0.9f : 1);
            melee.knockback = smash ? 4 : 2;
            melee.poiseDamage = smash ? 20 : 10;
            melee.originHeight = smash ? 1.04f : 1.28f;
            melee.sweepUpExtent = melee.sweepDownExtent = smash ? 0.28f : 0.1f;
            melee.sweepRadius = smash ? 0.21f : thrust ? 0.105f : 0.27f;
            // Reach is to the near side of the player's 0.4 m capsule.
            melee.range = (thrust ? 1.09f : 1.01f) - melee.sweepRadius;

        }

        void PrepareArmed(float distance, bool opening, bool guarded, Move forced=Move.None)
        {
            if (Guard.Riposte || opening || distance > 1.99f) Current = Move.Lunge;
            else if (guarded && previous != Move.Cleave) Current = Move.Cleave;
            else if (distance < 1.73f && previous != Move.Sweep) Current = Move.Sweep;
            else Current = previous == Move.Sweep ? Move.Lunge : previous == Move.Lunge ? Move.Cleave : Move.Sweep;
            if(forced!=Move.None)Current=forced;
            bool heavy = Current == Move.Cleave, longReach = Current == Move.Lunge;
            melee.damage = baseDamage * (heavy ? 1.5f : longReach ? 0.875f : 1);
            melee.recovery = baseRecovery * (heavy ? 1.34f : longReach ? 0.92f : 1);
            melee.knockback = heavy ? 4 : 2;
            melee.poiseDamage = heavy ? 24 : 14;
            melee.originHeight = 1.25f;
            melee.sweepUpExtent = melee.sweepDownExtent = heavy ? 0.28f : 0.13f;
            melee.sweepRadius = heavy ? 0.18f : longReach ? 0.11f : 0.31f;
            melee.range = (longReach ? 1.76f : 1.62f) - melee.sweepRadius;
        }

        void Update()
        {
            if (!Active) return;
            if (health.IsDead || melee.Suppressed || body.IsPlowed || !animator.enabled || !rig.enabled)
                Interrupt();
            if (interrupted)
            {
                if (Strength <= 0) Current = Move.None;
                return;
            }
            // Facing stays fixed through release. Resolve once even on a long frame.
            if (!landed && Age + 0.00001f >= Impact)
            {
                landed = true;
                if (TryGetComponent<CreatureAudio>(out var sound) && sound.isActiveAndEnabled) sound.Swing();
                melee.PoseImpact();
            }
            if (Age >= Impact + ReturnTime) Current = Move.None;
        }
    }
}
