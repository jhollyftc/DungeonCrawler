using UnityEngine;

namespace DungeonGen
{
    // Added only to the equipped prefab. The guard pose and damage response
    // sample the same value, including while coming out of recovery.
    [DisallowMultipleComponent, RequireComponent(typeof(SkeletonCombat))]
    public sealed class SkeletonGuard : MonoBehaviour, IDamageMitigator
    {
        [Range(0,1)] public float reduction = 0.6f;
        public float Raised { get; private set; }
        SkeletonCombat combat;
        NpcBrain brain;
        MeleeAttack melee;
        Animator animator;
        Health health;
        float firstBlock = -10, nextParry, riposteUntil;
        float struck=-10;
        bool blade;
        internal float Catch => Mathf.SmoothStep(0,1,1-Mathf.InverseLerp(.12f,.36f,Time.time-struck));
        internal float Blade => blade?Catch:0;
        internal float Block => blade?0:Catch;
        internal bool Riposte => Time.time < riposteUntil;
        float braceWindow=.88f;
        internal bool Bracing => Time.time-firstBlock < braceWindow && Time.time>=nextParry;
        internal float BracePose { get; private set; }

        void Awake()
        {
            combat = GetComponent<SkeletonCombat>();
            brain = GetComponent<NpcBrain>();
            melee = GetComponent<MeleeAttack>();
            animator = GetComponent<Animator>();
            health = GetComponent<Health>();
            gameObject.AddComponent<PatrolGuard>();
        }

        void Update()
        {
            bool ready = brain.IsAlerted && animator.enabled && !health.IsDead && !melee.Suppressed;
            Raised = Mathf.MoveTowards(Raised, ready ? 1 : 0, Time.deltaTime*3.5f);
            BracePose = Mathf.MoveTowards(BracePose, ready && Bracing ? 1 : 0,Time.deltaTime*6);
        }

        public Mitigation Mitigate(ref DamageInfo hit)
        {
            if (!isActiveAndEnabled || Raised < 0.9f || combat.Active || melee.Suppressed ||
                !animator.enabled || hit.amount <= 0 ||
                (hit.type != DamageType.Melee && hit.type != DamageType.Projectile)) return Mitigation.None;
            Vector3 offset = hit.instigator ? hit.instigator.transform.position - transform.position : -hit.direction;
            offset.y = 0;
            if (Vector3.Dot(transform.forward,offset.normalized) < 0.60f) return Mitigation.None;
            if(hit.type==DamageType.Melee && hit.poiseDamage>=38){firstBlock=-10;return Mitigation.None;}
            bool unshielded=health.Wear && health.Wear.Broken;
            if(unshielded && (hit.type!=DamageType.Melee || Time.time<nextParry || Random.value>.23f))return Mitigation.None;
            if(TryGetComponent<DepthCombat>(out var training) && !training.Brace())return Mitigation.None;
            struck=Time.time;
            blade=false;
            if (hit.type == DamageType.Melee)
            {

                if (unshielded || (Bracing && Time.time-firstBlock > .2f))
                {
                    blade=true;
                    nextParry=Time.time+3.4f;
                    riposteUntil=Time.time+.64f;
                    hit.amount=hit.impulse=hit.poiseDamage=0;
                    return Mitigation.Of(DamageOutcome.Parried,SurfaceType.Metal);
                }
                firstBlock=Time.time;
                // Hold the visible guard a little longer with a living shield mate.
                braceWindow=.88f;
                if(training && training.rules.d>=6)
                foreach(var ally in NpcPerception.All)
                {
                    if(!ally || ally.transform==transform || !ally.TryGetComponent<SkeletonGuard>(out var mate)
                        || mate.Raised<.9f || !mate.health || mate.health.IsDead ||
                        (mate.transform.position-transform.position).sqrMagnitude>9f ||
                        Vector3.Dot(mate.transform.forward,transform.forward)<.5f)continue;
                    braceWindow+=.18f*training.rules.T;
                    break;
                }
            }
            float coverage=health.Injured(CreatureWear.Zone.LeftArm)?reduction*.85f:reduction;
            if(PlayerMelee.WrapsGuard(hit))coverage=Mathf.Min(coverage,.3f);
            hit.amount *= 1-coverage;
            hit.impulse *= 1-reduction;
            hit.poiseDamage *= 1-reduction;
            return Mitigation.Of(DamageOutcome.Blocked, SurfaceType.Metal);
        }
    }
}
