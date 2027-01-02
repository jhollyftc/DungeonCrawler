using UnityEngine;

namespace DungeonGen
{
    public sealed class SpiderHunt : MonoBehaviour
    {
        AudioClip silk;
        static readonly CritterCue floor=new("Scurry",.16f), ceiling=new("Ceiling",.22f),
            spool=new("Spinner",.28f), fangs=new("Fangs"), impact=new("Leap"),
            snare=new("Snare"), crumble=new("Carapace"), bite=new("Pierce");
        internal void Chitter(float gain,float pitch)=>fangs.Play(transform.position+transform.up*.22f,gain,pitch);
        internal void Bite()=>bite.Play(transform.position+transform.forward*.29f+transform.up*.21f,.39f);
        DungeonEffects fx;
        Health prey;
        Vector3 aim,bolt,direction;
        float nextWeb,footAt,remaining;
        int walls;
        internal bool Waiting {get;private set;}=true;

        void Awake()
        {
            silk=Resources.Load<AudioClip>("StoneSpider/Silk");
            walls=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            fx=FindAnyObjectByType<DungeonEffects>();
            enabled=false;
        }

        static float nearbyCastUntil;
        static Health webTarget;
        static float safeUntil;
        static Vector3 lastCast;
        internal bool Ready(float distance,Health target)
        {
            // Let one spider cast while its neighbours close for a bite.
            if(Time.time>=nextWeb && Time.time<nearbyCastUntil && (transform.position-lastCast).sqrMagnitude<25)
                nextWeb=Time.time+3.5f;
            Waiting=false;
            if(webTarget==target && Time.time<safeUntil)return false;
            return distance>3.1f && distance<8.6f && Time.time>=nextWeb;
        }

        internal void Aim(Health player)
        {
            prey=player;
            var trained=TryGetComponent<DepthCombat>(out var pack);
            nearbyCastUntil=Time.time+(trained?2.9f:1.4f);
            if(trained){webTarget=player;safeUntil=Time.time+3.8f;}
            lastCast=transform.position;
            var body=player.GetComponent<CharacterController>();
            aim=body ? body.bounds.center : player.transform.position;
            if(body && trained && pack.rules.d>=6)
                aim+=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(body.velocity,Vector3.up)*.16f,.46f*pack.rules.T);
            nextWeb=Time.time+(trained?9f-2*pack.rules.T:7.5f);
            Chitter(.28f,1.12f);
        }

        internal void Shoot()
        {
            bolt=transform.position+Vector3.up*.29f;
            direction=(aim-bolt).normalized;
            remaining=9.2f;
            enabled=true;
            OneShotAudioPool.Play(silk,bolt,.4f,.93f,null,AudioSpatial.Default);
        }

        // The aim is fixed at the warning. Sweep against scenery before applying the snare.
        void Update()
        {
            if(!prey || prey.IsDead){enabled=false;return;}
            float step=Mathf.Min(remaining,Time.deltaTime*21f);
            if(step<=0)return;
            bool contact=Physics.SphereCast(bolt,.093f,direction,out var hit,step,
                walls | (1<<prey.gameObject.layer),QueryTriggerInteraction.Ignore);
            Vector3 end=contact?hit.point:bolt+step*direction;
            if(fx)fx.SilkTrail(transform.position+Vector3.up*.29f+transform.forward*.33f,end,contact);
            bolt=end;
            remaining-=step;
            if(contact)snare.Play(end,.24f);
            if(contact || remaining<=0)enabled=false;
            if(!contact || hit.collider.GetComponentInParent<Health>()!=prey)return;
            prey.TakeDamage(new DamageInfo{amount=1,point=end,direction=direction,instigator=gameObject,
                type=DamageType.Projectile,poiseDamage=3});
            if(prey.LastOutcome==DamageOutcome.None && prey.LastDamage>0 && !prey.IsDead)
                SpiderAffliction.For(prey).Snare();
        }

        internal void Inject(Health victim)
        {
            if(!victim.IsDead)SpiderAffliction.For(victim).Poison(gameObject);
            if(fx)fx.VenomSpray(transform.position+transform.forward*.39f+Vector3.up*.2f,transform.forward);
        }
        internal void Scuttle(float speed,float dist,DungeonRat.State state,bool overhead=false)
        {
            if(speed<.26f || dist>(overhead?11:8) || state!=DungeonRat.State.Run || Time.time<footAt)return;
            footAt=Time.time+(overhead?.81f:Mathf.Lerp(.87f,.46f,speed*.36f));
            (overhead?ceiling:floor).Play(transform.position+transform.up*.09f,overhead?.22f:.125f,overhead?.93f: .81f+.1f*speed);
        }
        internal void Unspool()=>spool.Play(transform.position,.32f,.89f);
        internal void Tug(Vector3 point)=>spool.Play(point,.115f,1.16f);
        internal void Land()
        {
            footAt=Time.time+.54f;
            impact.Play(transform.position+Vector3.up*.12f,.4f);
        }
        internal void Thread(Vector3 top,Vector3 end){if(fx)fx.Dragline(top,end);}
        internal void Collapse()=>crumble.Play(transform.position,.42f);
    }
}
