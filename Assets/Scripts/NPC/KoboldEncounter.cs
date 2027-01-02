using UnityEngine;
using UnityEngine.AI;

using Attack = KoboldBodyLanguage.Attack;

namespace DungeonGen
{
    // Dungeon-only behaviour. The standalone Kobold still accepts scripted
    // movement and poses without running a second navigation controller.
    [DisallowMultipleComponent, RequireComponent(typeof(KoboldBodyLanguage), typeof(MeleeAttack), typeof(NpcBrain))]
    [RequireComponent(typeof(NpcPerception), typeof(Poise), typeof(KoboldLocomotion))]
    public sealed class KoboldEncounter : MonoBehaviour
    {
        [Min(0)] public float rakeDamage=6, feintDamage=8, biteDamage=10;
        [Min(0)] public float corpseSeconds=9;
        KoboldBodyLanguage rig;
        KoboldLocomotion gait;
        NpcBrain brain;
        NpcPerception senses;
        NpcLocomotion body;
        MeleeAttack melee;
        NavMeshAgent agent;
        Health health;
        Poise poise;
        KoboldBodyLanguage.Attack previous;
        public bool Busy => rig.Attacking || rig.Locked;
        internal bool Slipping => rig && rig.Slipping;

        CapsuleCollider skull;
        SphereCollider muzzle;

        // The head projects well beyond the movement capsule, especially in a crouch.
        // Use the animated head for projectile contacts and weapon queries only.
        void FitHead()
        {
            if (!rig.skin) return;
            var bones = rig.skin.bones;
            if (bones.Length < 4 || !bones[3]) return;
            var head = new GameObject("Kobold head target") { layer = gameObject.layer };
            head.transform.SetParent(bones[3], false);
            head.AddComponent<Hitbox>();
            int ignore = ~LayerMask.GetMask("Projectile");
            skull = head.AddComponent<CapsuleCollider>();
            skull.direction = 2;
            skull.center = new Vector3(0, .155f, .084f);
            skull.radius = .176f;
            skull.height = .45f;
            skull.excludeLayers = ignore;
            muzzle = head.AddComponent<SphereCollider>();
            muzzle.center = new Vector3(0, .09f, .295f);
            muzzle.radius = .106f;
            muzzle.excludeLayers = ignore;
        }

        void Awake()
        {
            rig=GetComponent<KoboldBodyLanguage>();
            gait=GetComponent<KoboldLocomotion>();
            brain=GetComponent<NpcBrain>();
            senses=GetComponent<NpcPerception>();
            body=GetComponent<NpcLocomotion>();
            agent=GetComponent<NavMeshAgent>();
            melee=GetComponent<MeleeAttack>();
            health=GetComponent<Health>();
            poise=GetComponent<Poise>();
            FitHead();
        }

        void OnEnable()
        {
            rig.Contact+=Impact;
            melee.OnSwingCancelled+=rig.CancelAttack;
            health.OnDamaged+=Alert;
            health.OnDied+=Die;
            poise.OnPoiseBreak+=Interrupt;
        }

        void OnDisable()
        {
            rig.Contact-=Impact;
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
            var dungeon=brain.Dungeon;
            if (dungeon && dungeon.Generator!=null)
            {
                // Start ducking before the snout reaches a low lintel, even when backing in.
                Vector3 feet=transform.position+Vector3.up*.15f-dungeon.transform.position;
                bool Low(Vector3 offset) => dungeon.Generator.IsCrawlwayCell(Vector3Int.FloorToInt((feet+offset)/dungeon.cellSize));
                var reach=transform.forward*.64f;
                var travel=agent.isOnNavMesh ? Vector3.ClampMagnitude(agent.desiredVelocity*.24f,.78f) : Vector3.zero;
                rig.underCover=Low(Vector3.zero)||Low(reach)||Low(-reach)||Low(travel);
            }
            rig.gazeTarget=senses.VisibleTargetEye;
            CheckGrate();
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
            obstruction=null;
            if(melee.PoseDriven) melee.CancelSwing();
        }

        // The player origin is at capsule centre, the Kobold origin is at its feet.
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
            var trained=GetComponent<DepthCombat>();
            if(Vector3.Dot(transform.forward,offset.normalized)<(trained?.965f-.045f*trained.rules.T:.94f))return;
            if(trained && trained.rules.d<4)guarded=false;
            // Give the scout a different opener. Save the leap for longer reaches.
            var move=previous switch
            {
                _ when guarded && previous!=Attack.Feint => Attack.Feint,
                _ when opening => distance>1.1f ? Attack.Snap : Attack.Rake,
                _ when health.Health01<=brain.woundedThreshold && distance>.96f && previous!=Attack.Snap => Attack.Snap,
                Attack.None when Scout => Attack.Feint,
                Attack.None when distance>.96f => Attack.Snap,
                Attack.Rake => Attack.Feint,
                Attack.Feint when distance>.96f => Attack.Snap,
                _ => Attack.Rake
            };
            if(rig.pike)move=previous==Attack.Rake && distance<.94f ? Attack.Feint : Attack.Rake;
            if (rig.underCover && move==Attack.Snap) move=previous==Attack.Rake ? Attack.Feint : Attack.Rake;
            if(!CoopSession.Predicting)PlayMove(move);
        }

        internal void PlayMove(KoboldBodyLanguage.Attack move)
        {
            if(!rig || !melee || !rig.TryAttack(move))return;
            bool bite=move==Attack.Snap, low=move==Attack.Feint;
            melee.damage=bite ? biteDamage : low ? feintDamage : rakeDamage;
            melee.windup=rig.ContactTime;
            melee.recovery=rig.AttackDuration-rig.ContactTime+.25f;
            if(brain.cavern)melee.recovery+=.24f;
            melee.poiseDamage=bite ? 14 : low ? 10 : 7;
            melee.knockback=bite ? 2 : 1;
            melee.originHeight=low ? .51f : bite ? 1.04f : .9f;
            melee.sweepRadius=.23f;
            melee.sweepUpExtent=.11f;
            melee.sweepDownExtent=.11f;
            melee.range=bite ? 1.08f : .84f;
            if(rig.pike && move==Attack.Rake)
            {
                melee.damage*=1.1f;
                melee.range=1.43f;
                melee.sweepRadius=.13f;
                melee.recovery+=.18f;
            }
            body.Stop();
            if(!melee.BeginAttack(true))rig.CancelAttack();
            else {previous=move;CoopSession.Strike(this,(int)move);}
        }

        float nextDodge;
        internal bool Sentry { get; set; }
        internal bool Scout { get; set; }
        internal void Dodge(float side)
        {
            if(Time.time>=nextDodge && rig.TryEvade(side))nextDodge=Time.time+(TryGetComponent<DepthCombat>(out var training)?4.2f-1.25f*training.rules.T:3.5f);
        }

        // Only pry at an actual obstruction on an active search path.
        // Never disturb a floor cover or a grate the player is holding.
        CrawlwayGrate obstruction;
        void CheckGrate()
        {
            if(Busy)return;
            if((brain.IsInvestigating || brain.IsAlerted) &&
                agent.isOnNavMesh && agent.hasPath && !agent.pathPending && agent.remainingDistance>1f &&
                Physics.Raycast(transform.position+Vector3.up*.62f,agent.steeringTarget-transform.position,
                    out var hit,1.04f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<CrawlwayGrate>() is CrawlwayGrate grate &&
                grate.mode==CrawlwayGrate.GrateMode.WallGrate && !grate.IsOpen && !grate.IsGripped)
            {
                if(melee.CanAttack && Vector3.Dot(transform.forward, (agent.steeringTarget-transform.position).normalized)>.75f &&
                    rig.TryAttack(Attack.Rake))obstruction=grate;
            }
            else obstruction=null;
        }

        void Impact(KoboldBodyLanguage.Attack move)
        {
            if(obstruction && !melee.PoseDriven)
            {
                var grate=obstruction;
                obstruction=null;
                if(grate.IsOpen || grate.IsGripped || !grate.blockingCollider ||
                    grate.blockingCollider.bounds.SqrDistance(transform.position+Vector3.up*.62f)>1.35f)return;
                // The grate emits a neutral noise synchronously. Keep following
                // the original clue instead of investigating our own noise.
                Vector3 clue=senses.LastKnownPosition;
                grate.Break();
                if(!senses.SeesTarget)senses.ForceAlert(clue,senses.investigateThreshold);
                // Hook the bars across the room-side lip. Never throw a panel
                // into the bore where it would wedge between the pipe walls.
                Transform panel=grate.grate ? grate.grate : grate.transform;
                if(Vector3.Dot(transform.forward,grate.OutwardDirection)<0 &&
                    panel.TryGetComponent<Rigidbody>(out var loose))
                {
                    Vector3 side=Vector3.Cross(Vector3.up,grate.OutwardDirection).normalized;
                    Vector3 origin=panel.position+grate.OutwardDirection*.65f;
                    if(Physics.Raycast(origin,side,1.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        side=-side;
                    StartCoroutine(PullAside(loose,grate.OutwardDirection,side));
                }
                return;
            }
            if(!health.IsDead && !rig.Staggered && !melee.Suppressed && melee.PoseDriven) melee.PoseImpact();
            else if(melee.PoseDriven) melee.CancelSwing();
        }

        System.Collections.IEnumerator PullAside(Rigidbody panel,Vector3 outward,Vector3 side)
        {
            // Clear the recessed stone rim before moving sideways.
            panel.linearVelocity=outward*2.4f;
            panel.angularVelocity=Vector3.zero;
            yield return new WaitForSeconds(.15f);
            if(!panel || panel.isKinematic)yield break;
            panel.linearVelocity=outward*.65f+side*4.5f;
            panel.angularVelocity=Vector3.Cross(Vector3.up,side)*3f;
        }

        void Die(DamageInfo hit)
        {
            Interrupt(hit);
            melee.Suppressed=true;
            if (skull) skull.enabled = false;
            if (muzzle) muzzle.enabled = false;
            brain.enabled=false;
            senses.enabled=false;
            agent.enabled=false;
            body.enabled=false;
            GetComponent<CharacterController>().enabled=false;
            Destroy(gameObject,KoboldBodyLanguage.FallDuration+corpseSeconds);
        }
    }
}
