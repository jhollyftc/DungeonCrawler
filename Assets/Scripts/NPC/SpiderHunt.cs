using UnityEngine;

namespace DungeonGen
{
    public sealed class SpiderHunt : MonoBehaviour
    {
        AudioClip silk,feet,crumble;
        DungeonEffects fx;
        Health prey;
        Vector3 aim,bolt,direction;
        float nextWeb,footAt,remaining;
        int walls;
        internal bool Waiting {get;private set;}=true;

        void Awake()
        {
            feet=Resources.Load<AudioClip>("StoneSpider/Scuttle");
            silk=Resources.Load<AudioClip>("StoneSpider/Silk");
            crumble=Resources.Load<AudioClip>("StoneSpider/Collapse");
            walls=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            fx=FindAnyObjectByType<DungeonEffects>();
            enabled=false;
        }

        static float nearbyCastUntil;
        static Vector3 lastCast;
        internal bool Ready(float distance)
        {
            // Let one spider cast while its neighbours close for a bite.
            if(Time.time>=nextWeb && Time.time<nearbyCastUntil && (transform.position-lastCast).sqrMagnitude<25)
                nextWeb=Time.time+3.5f;
            Waiting=false;
            return distance>3.1f && distance<8.6f && Time.time>=nextWeb;
        }

        internal void Aim(Health player)
        {
            prey=player;
            nearbyCastUntil=Time.time+1.4f;
            lastCast=transform.position;
            var body=player.GetComponent<CharacterController>();
            aim=body ? body.bounds.center : player.transform.position;
            nextWeb=Time.time+7.5f;
            OneShotAudioPool.Play(Resources.Load<AudioClip>("StoneSpider/Chitter"),
                transform.position,.23f,1.24f,null,AudioSpatial.Default);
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
        internal void Scuttle(float speed,float dist,DungeonRat.State state)
        {
            if(speed<.26f || dist>8 || state!=DungeonRat.State.Run || Time.time<footAt)return;
            footAt=Time.time+Mathf.Lerp(.89f,.49f,speed*.44f);
            OneShotAudioPool.Play(feet,transform.position,.095f,.79f+.11f*speed,null,AudioSpatial.Default);
        }
        internal void Unspool()=>OneShotAudioPool.Play(silk,transform.position,.27f,.76f,null,AudioSpatial.Default);
        internal void Thread(Vector3 top,Vector3 end){if(fx)fx.Dragline(top,end);}
        internal void Collapse()=>OneShotAudioPool.Play(crumble,transform.position,.42f,.91f,null,AudioSpatial.Default);
    }
}
