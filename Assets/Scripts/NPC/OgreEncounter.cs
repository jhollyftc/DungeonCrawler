using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // Dungeon-only behaviour. The standalone Ogre still accepts scripted
    // movement and poses without running a second navigation controller.
    [DisallowMultipleComponent, RequireComponent(typeof(OgreBodyLanguage), typeof(MeleeAttack), typeof(NpcBrain))]
    [RequireComponent(typeof(NpcPerception), typeof(Poise), typeof(OgreLocomotion))]
    public sealed class OgreEncounter : MonoBehaviour
    {
        [Min(0)] public float hookDamage=16, slamDamage=28, stompDamage=21;
        [Min(0)] public float corpseSeconds=9;
        OgreBodyLanguage rig;
        OgreLocomotion gait;
        NpcBrain brain;
        NpcPerception senses;
        NpcLocomotion body;
        MeleeAttack melee;
        NavMeshAgent agent;
        Health health;
        Poise poise;
        OgreBodyLanguage.Attack previous;
        public bool Busy => rig.Attacking || rig.Incapacitated;

        void Awake()
        {
            rig=GetComponent<OgreBodyLanguage>();
            gait=GetComponent<OgreLocomotion>();
            brain=GetComponent<NpcBrain>();
            senses=GetComponent<NpcPerception>();
            body=GetComponent<NpcLocomotion>();
            agent=GetComponent<NavMeshAgent>();
            melee=GetComponent<MeleeAttack>();
            health=GetComponent<Health>();
            poise=GetComponent<Poise>();
        }

        void OnEnable()
        {
            rig.Contact+=Impact;
            melee.OnHitLanded+=PushPlayer;
            melee.OnSwingCancelled+=rig.CancelAttack;
            health.OnDamaged+=Alert;
            health.OnDied+=Die;
            poise.OnPoiseBreak+=Interrupt;
        }

        void OnDisable()
        {
            rig.Contact-=Impact;
            melee.OnHitLanded-=PushPlayer;
            melee.OnSwingCancelled-=rig.CancelAttack;
            health.OnDamaged-=Alert;
            health.OnDied-=Die;
            poise.OnPoiseBreak-=Interrupt;
            if(melee.PoseDriven) melee.CancelSwing();
            if(body)body.SpeedMultiplier=1;
        }

        void Update()
        {
            if(health.IsDead)return;
            body.SpeedMultiplier=Busy ? 0 : 1;
            float speed=brain.IsRepositioning ? gait.retreatSpeed : brain.IsAlerted ? gait.pursuitSpeed :
                brain.IsInvestigating ? gait.investigateSpeed : gait.patrolSpeed;
            agent.speed=speed;
            agent.acceleration=gait.acceleration;
            if(melee.PoseDriven && (!rig.Attacking || !rig.isActiveAndEnabled)) melee.CancelSwing();
        }

        void Alert(DamageInfo hit)
        {
            if(hit.amount>0 && health.Current>0 && hit.instigator)
                senses.ForceAlert(hit.instigator.transform.position,1);
        }

        void Interrupt(DamageInfo hit)
        {
            if(rig.CurrentAttack==OgreBodyLanguage.Attack.Hurl)rig.CancelAttack();
            if(melee.PoseDriven) melee.CancelSwing();
        }

        float nextHurl;
        internal bool TryHurl(Transform target,float distance)
        {
            if(!rig.cavernTroll || Busy || Time.time<nextHurl || distance<4.1f || distance>12 ||
               !senses.SeesTarget || !melee.CanAttack || body.IsPlowed || !brain.cavern)return false;
            var direction=Vector3.ProjectOnPlane(target.position-transform.position,Vector3.up).normalized;
            if(Vector3.Dot(transform.forward,direction)<.96f || !rig.BeginHurl(target))return false;
            nextHurl=Time.time+8.5f;
            return true;
        }

        // The player origin is at capsule centre, the Ogre origin is at its feet.
        internal float EngagementDistance(Transform target)
        {
            Vector3 feet=target.position;
            if(target.TryGetComponent<CharacterController>(out var capsule))
                feet=target.TransformPoint(capsule.center-Vector3.up*(capsule.height*.5f));
            return Vector3.Distance(feet,transform.position);
        }

        internal void TryStart(Transform target,float distance,bool opening,bool guarded)
        {
            if(!isActiveAndEnabled || Busy || !melee.CanAttack || body.IsPlowed || body.CurrentSpeed>.25f ||
                distance>brain.engageDistance*brain.approachHysteresis || !senses.SeesTarget)return;
            if(target.TryGetComponent<Health>(out var victim) && victim.IsDead)return;
            Vector3 offset=target.position-transform.position;
            offset.y=0;
            if(Vector3.Dot(transform.forward,offset.normalized)<.94f)return;
            bool cornered=health.Health01<=brain.woundedThreshold && distance<1.15f;
            var move=(guarded || cornered) && previous!=OgreBodyLanguage.Attack.Slam ? OgreBodyLanguage.Attack.Slam :
                opening ? OgreBodyLanguage.Attack.Hook :
                distance<1.15f && previous!=OgreBodyLanguage.Attack.Stomp ? OgreBodyLanguage.Attack.Stomp :
                previous==OgreBodyLanguage.Attack.Hook ? OgreBodyLanguage.Attack.Slam : OgreBodyLanguage.Attack.Hook;
            // Punish circling with a stomp, then leave room for a counter.
            if(!guarded && previous==OgreBodyLanguage.Attack.Hook && distance<1.36f &&
                TryGetComponent<DepthCombat>(out var veteran) && veteran.rules.d>=7 &&
                target.TryGetComponent<CharacterController>(out var runner) &&
                Mathf.Abs(Vector3.Dot(runner.velocity,transform.right))>1.3f)
                move=OgreBodyLanguage.Attack.Stomp;
            if(rig.cavernTroll)
            {
                if(previous==OgreBodyLanguage.Attack.None || previous==OgreBodyLanguage.Attack.Stomp)
                    move=OgreBodyLanguage.Attack.Slam;
                else if(previous==OgreBodyLanguage.Attack.Hook && !guarded && distance<1.85f)
                    move=OgreBodyLanguage.Attack.Stomp;
            }
            if(!CoopSession.Predicting)PlayMove(move);
        }

        internal void PlayMove(OgreBodyLanguage.Attack move)
        {
            if(!rig || !melee || !rig.TryAttack(move))return;
            bool slam=move==OgreBodyLanguage.Attack.Slam, stomp=move==OgreBodyLanguage.Attack.Stomp;
            melee.damage=slam ? slamDamage : stomp ? stompDamage : hookDamage;
            melee.windup=rig.ContactTime;
            melee.recovery=rig.AttackDuration-rig.ContactTime+.24f;
            if(stomp && TryGetComponent<DepthCombat>(out var veteran) && veteran.rules.d>=7)
                melee.recovery+=.18f;
            // Leave a counterattack window while the player regains footing.
            if(brain.cavern)melee.recovery+=slam ? .62f : .32f;
            melee.poiseDamage=slam ? 45 : stomp ? 34 : 22;
            melee.knockback=slam ? 6 : stomp ? 4 : 3;
            melee.originHeight=slam ? .65f : stomp ? .48f : 1.14f;
            melee.sweepRadius=slam ? .45f : stomp ? .39f : .35f;
            melee.sweepUpExtent=.14f;
            melee.sweepDownExtent=.12f;
            melee.range=stomp ? .69f : slam ? 1.05f : 1.02f;
            body.Stop();
            if(!melee.BeginAttack(true))rig.CancelAttack();
            else {previous=move;CoopSession.Strike(this,(int)move);}
        }

        void PushPlayer(IDamageable target, DamageInfo hit)
        {
            if (target is not Health victim || victim.IsDead || victim.LastOutcome==DamageOutcome.Parried ||
                !victim.TryGetComponent<FirstPersonController>(out var player)) return;
            Vector3 away=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up);
            float distance=rig.CurrentAttack switch {
                OgreBodyLanguage.Attack.Slam => .78f,
                OgreBodyLanguage.Attack.Stomp => .54f,
                OgreBodyLanguage.Attack.Hook => .38f,
                _ => 0
            };
            if (victim.LastOutcome==DamageOutcome.Blocked) distance*=.2f;
            else if(rig.cavernTroll)distance*=1.22f;
            if(Alchemy.Active(player,Tonic.Stoneblood))distance*=.35f;
            player.AddImpulse(away.normalized * (distance * Mathf.Clamp(player.externalDamping,0,12)));
        }

        void Impact(OgreBodyLanguage.Attack move)
        {
            if(!health.IsDead && !rig.Staggered && !melee.Suppressed && melee.PoseDriven)
            {
                melee.PoseImpact();
                if(move==OgreBodyLanguage.Attack.Slam)LimestoneGrotto.Tremor(rig.GroundContact,8f);
                if (move != OgreBodyLanguage.Attack.Hook)
                    melee.BreakNearbyCover(rig.GroundContact,move == OgreBodyLanguage.Attack.Slam);
            }
            else if(melee.PoseDriven) melee.CancelSwing();
        }

        void Die(DamageInfo hit)
        {
            Interrupt(hit);
            melee.Suppressed=true;
            brain.enabled=false;
            senses.enabled=false;
            agent.enabled=false;
            body.enabled=false;
            GetComponent<CharacterController>().enabled=false;
            Destroy(gameObject,OgreBodyLanguage.FallDuration+corpseSeconds);
        }
    }
}
