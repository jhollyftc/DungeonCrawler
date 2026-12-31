using UnityEngine;

namespace DungeonGen
{
    // Apply contact effects after both procedural rigs have posed their hands.
    [DefaultExecutionOrder(90)]
    public sealed class PatrolGuard : MonoBehaviour, IDamageMitigator
    {
        GoblinBodyLanguage goblin;
        NpcBrain brain;
        MeleeAttack attack;
        Health health;
        MeshRenderer shield;
        MeshRenderer[] gear;
        internal MeshRenderer Shield => shield;
        internal void LoseShield(){shield=null;until=0;}
        internal bool Defending => Time.time<until;
        float start, until, next, impact=-10, faceAngle=-32;
        bool blade;
        DamageOutcome pending;
        Vector3 incoming;

        void Awake()
        {
            goblin=GetComponent<GoblinBodyLanguage>();
            brain=GetComponent<NpcBrain>();
            attack=GetComponent<MeleeAttack>();
            health=GetComponent<Health>();
            if(goblin)health.RefreshMitigators();
        }

        void Start()
        {
            if(goblin)
            {
                var pos=transform.position;
                var seed=GetComponentInParent<DungeonVisualizer>();
                var roll=new System.Random(unchecked((seed?seed.seed:0)^Mathf.RoundToInt(pos.x*100)*73856093^
                    Mathf.RoundToInt(pos.z*100)*19349663^Mathf.RoundToInt(pos.y*100)));
                if(roll.NextDouble()<goblin.shieldChance)Equip();
            }
            gear=GetComponentsInChildren<MeshRenderer>(true);
        }

        internal void Equip()
        {
            if(shield || !goblin || brain && brain.Disarmed)return;
            var hand=GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.LeftHand);
            var source=Resources.Load<GameObject>("PatrolShield");
            if(!source || !hand)return;
            shield=Instantiate(source,hand,false).GetComponent<MeshRenderer>();
            shield.name="Shield";
            shield.transform.localScale=Vector3.one*(.66f/hand.lossyScale.x*100);
        }

        internal bool Prepare(bool repeated)
        {
            if(!goblin || !goblin.UsesCombat || goblin.Combat.Active || Time.time<next ||
                !attack.CanAttack || brain.Disarmed)return false;
            blade=!shield || (repeated && Random.value<.38f);
            float chance=blade?goblin.parryChance+(repeated?.2f:0):.79f;
            if(Random.value>=chance)return false;
            start=Time.time;
            until=start+(blade?.38f:.51f);
            next=start+(blade?2.35f:1.04f);
            return true;
        }

        public Mitigation Mitigate(ref DamageInfo hit)
        {
            if(!goblin || !isActiveAndEnabled || !brain.IsAlerted || brain.Disarmed || attack.Suppressed ||
               !goblin.UsesCombat || goblin.Combat.Active || hit.amount<=0 ||
               (hit.type!=DamageType.Melee && hit.type!=DamageType.Projectile))return Mitigation.None;
            Vector3 from=hit.instigator?hit.instigator.transform.position-transform.position:-hit.direction;
            if(Vector3.Dot(transform.forward,Vector3.ProjectOnPlane(from,Vector3.up).normalized)<.63f)return Mitigation.None;
            if(hit.type==DamageType.Melee && (hit.poiseDamage>=38 || (hit.instigator &&
               hit.instigator.TryGetComponent<PlayerMelee>(out var attacker) && attacker.IsBashing)))
            {
                until=0;
                next=Time.time+1;
                return Mitigation.None;
            }
            if(hit.type==DamageType.Projectile && shield && Time.time>=next)
            {
                blade=false;
                start=Time.time-.13f;
                until=Time.time+.25f;
                next=Time.time+1;
            }
            if(!Defending || Time.time-start<.045f || Time.time-start>(blade?.32f:.45f) ||
               (blade && hit.type!=DamageType.Melee) || impact>=start)return Mitigation.None;
            impact=Time.time;
            until=impact+.35f;
            float scale=blade?0:health.Injured(CreatureWear.Zone.LeftArm)?.28f:.17f;
            if(!blade && PlayerMelee.WrapsGuard(hit))scale=.7f;
            hit.amount*=scale;
            hit.impulse*=scale;
            hit.poiseDamage*=scale;
            return Mitigation.Of(blade?DamageOutcome.Parried:DamageOutcome.Blocked,SurfaceType.Metal);
        }

        internal void Pose(ref GoblinCombat.Pose action)
        {
            if(!Defending || brain.Disarmed || goblin.Combat.Active)return;
            float t=Time.time-start;
            float a=Mathf.SmoothStep(0,1,t/.105f)*Mathf.SmoothStep(0,1,(until-Time.time)/.17f);
            float kick=Mathf.Sin(Mathf.Clamp01((Time.time-impact)/.21f)*Mathf.PI);
            action=new GoblinCombat.Pose(.046f+.023f*kick,9-12*kick,blade?-21:17,blade?-6:6,
                blade?new Vector3(.015f,.04f+.06f*kick,.38f-.11f*kick):new Vector3(.23f,-.09f,.13f),
                blade?new Vector3(-.82f,.66f,.16f+.32f*kick):new Vector3(.59f,.93f,.21f),
                blade?new Vector3(-.22f,-.09f,.18f):new Vector3(.08f,.02f,.41f-.115f*kick))
                {amount=a,headPitch=-6};
        }

        internal void Contact(DamageOutcome outcome,Vector3 direction)
        {
            pending=outcome;
            incoming=direction;
        }

        void LateUpdate()
        {
            if(goblin && shield && shield.transform.IsChildOf(transform))
            {
                var t=shield.transform;
                var hand=t.parent;
                faceAngle=Mathf.MoveTowards(faceAngle,Defending&&!blade?-4:-32,Time.deltaTime*245);
                var normal=transform.rotation*Quaternion.Euler(-12,faceAngle,0);
                t.rotation=normal*Quaternion.LookRotation(Vector3.up,Vector3.left);
                t.position+=hand.position+normal*Vector3.forward*.105f-shield.bounds.center;
            }
            if(pending==DamageOutcome.None)return;
            bool parry=pending==DamageOutcome.Parried;
            Vector3 point=transform.position+Vector3.up+transform.forward*.42f;
            if(!parry && shield)point=shield.bounds.center-shield.transform.right*.092f+Vector3.up*.04f;
            else if(gear!=null)foreach(var m in gear)
            {
                if(!m || !m.enabled || !m.gameObject.activeInHierarchy)continue;
                if(parry ? m.name is "Sword" or "Hammer" or "mace_spiked" : m.name=="Shield")
                {
                    point=m.bounds.center+transform.forward*(parry?.06f:.14f);
                    if(parry)point-=m.transform.forward*.115f;
                    else point+=Vector3.up*.065f;
                    break;
                }
            }
            SurfaceImpact.GuardFlash(point,incoming,pending,health);
            pending=DamageOutcome.None;
        }
    }
}
