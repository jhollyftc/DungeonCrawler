using UnityEngine;

namespace DungeonGen
{
    // Both standing variants use the same impact and cancellation clock.
    [DisallowMultipleComponent, RequireComponent(typeof(MeleeAttack),typeof(SkeletonBodyLanguage))]
    public sealed class SkeletonCombat : MonoBehaviour
    {
        public enum Move { None, Rake, Thrust, Smash, Sweep, Lunge, Cleave, Pounce }
        public SkeletonGuard Guard { get; private set; }
        internal bool Bare {get; private set;}
        internal bool Wide => Bare && Current is Move.Rake or Move.Thrust;
        public Move Current { get; private set; }
        public bool Active => Current != Move.None;
        public float Age => (float)(Time.timeAsDouble - start);
        internal float heft;
        public float Impact => heft + (Current switch {
            Move.Sweep => 0.75f, Move.Lunge => 0.60f, Move.Cleave => 1f,
            Move.Pounce => .56f, Move.Smash => Bare?.91f:.83f, Move.Thrust => Bare?.66f:.52f, _ => Bare?.73f:.61f
        });
        public float ReturnTime => heft + (Current switch {
            Move.Cleave => 1.14f, Move.Lunge => 0.75f, Move.Sweep => 0.87f,
            Move.Pounce => 1.03f, Move.Smash => 1.02f, Move.Thrust => 0.62f, _ => 0.77f
        });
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
        float nextPounce, advance, advanced;
        Vector3 launch;
        static int obstacles;

        void Awake()
        {
            melee = GetComponent<MeleeAttack>();
            health = GetComponent<Health>();
            body = GetComponent<NpcLocomotion>();
            rig = GetComponent<SkeletonBodyLanguage>();
            animator = GetComponent<Animator>();
            Guard = GetComponent<SkeletonGuard>();
            Bare = !Guard && !GetComponent<ShrineNecromancer>();
            if (obstacles==0) obstacles=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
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

        internal bool CanPounce(float distance) => !Guard && isActiveAndEnabled && !Active &&
            distance>=1.72f && distance<=2.88f && Time.time>=nextPounce && melee.CanAttack &&
            !body.IsPlowed && !health.IsDead && rig.enabled && animator.enabled;

        internal bool TryPounce(Transform target,float distance)
        {
            if (CoopSession.Predicting || !CanPounce(distance) || !body.Agent.isOnNavMesh) return false;
            var delta=LimestoneGrotto.Feet(target)-transform.position;
            if (Mathf.Abs(delta.y)>.52f || Vector3.Dot(delta.normalized,transform.forward)<.95f ||
                (target.TryGetComponent<Health>(out var hp) && hp.IsDead)) return false;
            float step=Mathf.Min(1.56f,distance-1.19f);
            if (body.Agent.Raycast(transform.position+transform.forward*step,out _) ||
                Physics.SphereCast(transform.position+Vector3.up,.24f,transform.forward,out _,step,
                    obstacles,QueryTriggerInteraction.Ignore)) return false;
            body.Stop();
            PrepareUnarmed(distance,false,false,Move.Pounce);
            BeginMove();
            return Active;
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
            if (Guard && Guard.Catch>.5f)return;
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
            if (Current==Move.Pounce)
            {
                nextPounce=Time.time+4.2f;
                launch=transform.forward;
                advanced=0;
            }
            previous = Current;
            CoopSession.Strike(this,(int)Current);
        }

        void PrepareUnarmed(float distance, bool opening, bool guarded, Move forced=Move.None)
        {
            if (guarded && previous != Move.Smash) Current = Move.Smash;
            else if (opening || (distance > 1.38f && previous!=Move.Thrust)) Current = Move.Thrust;
            else if (distance < 1.26f && previous != Move.Smash) Current = Move.Smash;
            else Current = previous == Move.Rake ? Move.Thrust : previous == Move.Thrust ? Move.Smash : Move.Rake;
            if(forced!=Move.None)Current=forced;
            if(Current==Move.Pounce)
            {
                advance=Mathf.Clamp(distance-1.19f,.53f,1.56f);
                melee.damage=baseDamage*3;
                melee.recovery=baseRecovery*1.55f;
                melee.knockback=4.8f;
                melee.poiseDamage=26;
                melee.originHeight=1.15f;
                melee.sweepUpExtent=melee.sweepDownExtent=.23f;
                melee.sweepRadius=.25f;
                melee.range=1.04f;
                return;
            }
            bool smash = Current == Move.Smash, thrust = Current == Move.Thrust;
            if(Bare)
            {
                // The two open-hand cuts have the same reach as their animation.
                // The tall overhead punishes holding ground but can be sidestepped.
                melee.damage=baseDamage*(smash?3.5f:thrust?2.35f:2.65f);
                melee.recovery=baseRecovery*(smash?1.42f:1.12f);
                melee.knockback=smash?4.6f:3.3f;
                melee.poiseDamage=smash?26:17;
                melee.originHeight=smash?1.02f:1.24f;
                melee.sweepUpExtent=melee.sweepDownExtent=smash?.31f:.15f;
                melee.sweepRadius=smash?.22f:.17f;
                melee.range=(smash?1.31f:1.36f)-melee.sweepRadius;
                return;
            }
            melee.damage = baseDamage * (smash ? 2f : thrust ? 1.15f : 1.35f);
            melee.recovery = baseRecovery * (smash ? 1.35f : thrust ? 0.9f : 1);
            melee.knockback = smash ? 4 : 2;
            melee.poiseDamage = smash ? 20 : 10;
            melee.originHeight = smash ? 1.04f : 1.28f;
            melee.sweepUpExtent = melee.sweepDownExtent = smash ? 0.28f : 0.1f;
            melee.sweepRadius = smash ? 0.21f : thrust ? 0.105f : 0.27f;
            // Reach is to the near side of the player's 0.4 m capsule.
            melee.range = (thrust ? 1.39f : 1.31f) - melee.sweepRadius;

        }

        void PrepareArmed(float distance, bool opening, bool guarded, Move forced=Move.None)
        {
            heft=TryGetComponent<DepthCombat>(out var training)?training.weaponBonus:0;
            if (Guard.Riposte || opening || distance > 1.99f) Current = Move.Lunge;
            else if (guarded && previous != Move.Cleave) Current = Move.Cleave;
            else if (distance < 1.73f && previous != Move.Sweep) Current = Move.Sweep;
            else Current = previous == Move.Sweep ? Move.Lunge : previous == Move.Lunge ? Move.Cleave : Move.Sweep;
            if(forced!=Move.None)Current=forced;
            bool heavy = Current == Move.Cleave, longReach = Current == Move.Lunge;
            melee.damage = baseDamage * (heavy ? 1.5f : longReach ? 0.875f : 1);
            melee.recovery = baseRecovery * (heavy ? 1.34f : longReach ? 0.92f : 1)+heft;
            melee.knockback = heavy ? 4 : 2;
            melee.poiseDamage = heavy ? 24 : 14;
            melee.originHeight = 1.25f;
            melee.sweepUpExtent = melee.sweepDownExtent = heavy ? 0.28f : 0.13f;
            melee.sweepRadius = heavy ? 0.18f : longReach ? 0.11f : 0.31f;
            melee.range = (longReach ? 1.94f : 1.78f) - melee.sweepRadius;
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
            // Commit to a lane. Only spend this frame's share of the step,
            // so a blocked rush cannot bank movement or home in on a dodge.
            if (Current==Move.Pounce && advanced<advance && !CoopSession.Predicting &&
                body.Controller.enabled && body.Agent.isOnNavMesh)
            {
                float goal=advance*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,Impact,Age));
                if(goal>advanced)
                {
                    var step=launch*(goal-advanced);
                    if (!body.Agent.Raycast(transform.position+step,out _)) body.Controller.Move(step);
                    advanced=goal;
                }
            }
            // Facing stays fixed through release. Resolve once even on a long frame.
            if (!landed && Age + 0.00001f >= Impact)
            {
                landed = true;
                if (TryGetComponent<CreatureAudio>(out var sound) && sound.isActiveAndEnabled) sound.Swing();
                melee.PoseImpact(Wide ? 38 : 0);
            }
            if (Age >= Impact + ReturnTime) Current = Move.None;
        }
    }
}
