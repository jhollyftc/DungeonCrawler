using UnityEngine;

namespace DungeonGen
{
    public sealed class ChestMimic : MonoBehaviour
    {
        enum Phase { Reveal, Bounce, Bite, Lash, Rest, Recoil, Defeated }
        Phase phase;
        ChestHinge shell;
        Transform body;
        MimicMouth mouth;
        Health player, hp;
        BoxCollider hitbox;
        Vector3 strike;
        float age, clock, travel, nextFlinch;
        int attacks, walls;
        bool struck;
        AudioClip awaken, bite, lashHit, hinge, draw, collapse;
        readonly AudioClip[] hops=new AudioClip[3];
        int landing;
        internal float ElementSpeed { get; set; }=1;

        internal static void Wake(ChestHinge chest, Transform opener)
        {
            var root=new GameObject("Mimic");
            root.SetActive(false);
            root.layer=LayerMask.NameToLayer("NPC");
            root.transform.SetParent(chest.transform.parent,false);
            root.transform.SetPositionAndRotation(chest.transform.position,Quaternion.LookRotation(-chest.transform.right));
            var beast=root.AddComponent<ChestMimic>();
            beast.shell=chest;
            beast.player=opener.GetComponentInParent<Health>();
            beast.walls=LayerMask.GetMask("Default","Props","Doors","Destructible","DoorBarred");
            root.AddComponent<FactionMember>().faction=Faction.Dungeon;
            beast.hp=root.AddComponent<Health>();
            beast.hp.max=46;
            beast.hp.debugDamage=false;
            beast.hp.OnDamaged+=beast.Hit;
            beast.hp.OnDied+=_=>beast.Enter(Phase.Defeated);
            beast.hitbox=root.AddComponent<BoxCollider>();
            beast.hitbox.size=new Vector3(.86f,.9f,.62f);
            beast.hitbox.center=Vector3.up*.45f;
            beast.body=new GameObject("Spring").transform;
            beast.body.SetParent(root.transform,false);
            chest.GetComponent<Collider>().enabled=false;
            chest.lid.GetComponentInChildren<Collider>().enabled=false;
            chest.transform.SetParent(beast.body,true);
            beast.mouth=new GameObject("Jaws").AddComponent<MimicMouth>();
            beast.mouth.transform.SetParent(beast.body,false);
            beast.mouth.Build(chest);
            AudioClip Cue(string name)=>Resources.Load<AudioClip>("Mimic/"+name);
            beast.awaken=Cue("Awaken");
            beast.bite=Cue("Bite");
            beast.lashHit=Cue("Lash");
            beast.hinge=Cue("Hinge");
            beast.draw=Cue("Draw");
            beast.collapse=Cue("Collapse");
            for(int i=0;i<beast.hops.Length;i++)beast.hops[i]=Cue("Hop"+(i+1));
            root.SetActive(true);
            beast.Enter(Phase.Reveal);
        }

        void Sound(AudioClip clip,float volume,float pitch)
        {
            if(clip)OneShotAudioPool.Play(clip,transform.position+Vector3.up*.45f,volume,pitch,null,AudioSpatial.Default);
        }

        void Enter(Phase next)
        {
            phase=next;
            age=0;
            struck=false;
            switch(next)
            {
                case Phase.Reveal: Sound(awaken,.72f,1);break;
                case Phase.Recoil: Sound(hinge,.28f,.79f);break;
                case Phase.Defeated: Sound(collapse,.77f,1);break;
                case Phase.Bite: Sound(hinge,.42f,1);break;
            }
        }

        void Hit(DamageInfo info)
        {
            if(hp.Current>0 && clock>=nextFlinch && phase!=Phase.Recoil && phase!=Phase.Reveal && info.amount>=10)
            {
                nextFlinch=clock+2.2f;
                Push(-transform.forward);
            }
        }

        internal bool Push(Vector3 direction)
        {
            if(hp.IsDead)return false;
            strike=direction.normalized;
            Enter(Phase.Recoil);
            return true;
        }

        void Step(Vector3 direction,float amount)
        {
            if(amount<=0)return;
            var origin=transform.position;
            if(Physics.CapsuleCast(origin+Vector3.up*.37f,origin+Vector3.up*.62f,.34f,direction,
                amount+.04f,walls,QueryTriggerInteraction.Ignore))return;
            var dest=origin+direction*amount;
            if(Physics.Raycast(dest+Vector3.up*.23f,Vector3.down,out var ground,.51f,1,QueryTriggerInteraction.Ignore)
                && ground.normal.y>.84f)transform.position=ground.point;
        }

        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Arc(float t,float a,float b)
        {
            float u=Mathf.InverseLerp(a,b,t);
            return 4*u*(1-u);
        }

        void Update()
        {
            float dt=Time.deltaTime*(hp.IsDead?1:ElementSpeed);
            clock+=dt;
            age+=dt;
            float t=age;
            if(CoopSession.Live && CoopSession.LocalRoot)
                player=CoopSession.Closest(transform.position,CoopSession.LocalRoot).GetComponent<Health>();
            var delta=player ? player.transform.position-transform.position : Vector3.zero;
            float height=delta.y;
            delta.y=0;
            float dist=delta.magnitude;
            if(phase==Phase.Rest && dist>16)return;
            bool sees=player && !player.IsDead && Mathf.Abs(height)<1.6f && dist<10 &&
                !Physics.Linecast(transform.position+Vector3.up*.59f,player.transform.position,walls,QueryTriggerInteraction.Ignore);
            bool attack=phase==Phase.Bite || phase==Phase.Lash;
            if(sees && dist>.05f && !hp.IsDead && !attack && phase!=Phase.Recoil)
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),310*dt);

            float wave=Mathf.Sin(clock*6);
            float gape=48+wave*6, stretch=1+.035f*wave, hop=0, pitch=0, tilt=0, lash=0, reach=1;
            switch(phase)
            {
                case Phase.Reveal:
                    float rise=Ease(t,.16f,.37f);
                    hop=.39f*Arc(t,.17f,.69f);
                    stretch=1-.23f*Arc(t,0,.2f)+.18f*Arc(t,.2f,.49f)-.2f*Arc(t,.63f,.81f);
                    gape=rise*(gape+40*(1-Ease(t,.52f,.92f)));
                    reach=Ease(t,.23f,.49f);
                    pitch=-16*Arc(t,.16f,.66f);
                    tilt=10*Arc(t,.19f,.58f);
                    if(t>.69f && t-dt<=.69f)Sound(hops[landing++%3],.47f,.92f);
                    if(t>1.06f)Enter(Phase.Rest);
                    break;
                case Phase.Rest:
                    if(sees && t>.2f && Vector3.Dot(transform.forward,delta.normalized)>.8f)
                    {
                        strike=transform.forward;
                        if(dist<1.62f || (dist<2.32f && attacks%2==1))
                        {
                            attacks++;
                            Enter(attacks%2==1?Phase.Bite:Phase.Lash);
                        }
                        else
                        {
                            travel=Mathf.Min(1.19f,Mathf.Max(0,dist-1.07f));
                            Enter(Phase.Bounce);
                        }
                    }
                    break;
                case Phase.Bounce:
                    hop=.37f*Arc(t,.13f,.56f);
                    stretch=1-.22f*Arc(t,0,.16f)+.15f*Arc(t,.17f,.42f)-.19f*Arc(t,.53f,.69f);
                    pitch=14*hop*Mathf.Sin((t-.32f)*12);
                    tilt=hop*16;
                    gape+=hop*53;
                    if(t>.13f && t<.56f && sees)Step(strike,Mathf.Min(dist-.92f,travel*dt/.43f));
                    if(t>.56f && t-dt<=.56f)Sound(hops[landing++%3],.38f,1);
                    if(t>.7f)Enter(Phase.Rest);
                    break;
                case Phase.Bite:
                case Phase.Lash:
                    bool tongue=phase==Phase.Lash;
                    float contact=tongue?.72f:.57f;
                    float wind=Ease(t,0,contact-.2f)*(1-Ease(t,contact-.17f,contact));
                    float snapDown=Ease(t,contact-.1f,contact+.025f)*(1-Ease(t,contact+.12f,contact+.44f));
                    hop=(tongue?.08f:.33f)*Arc(t,contact-.22f,contact+.19f);
                    pitch=-wind*15+(tongue?-4:6)*snapDown;
                    stretch=1-.22f*wind+.12f*hop-.18f*Arc(t,contact+.17f,contact+.36f);
                    gape+=wind*(tongue?24:41)+snapDown*(tongue?19:-38);
                    reach=1-(tongue?.34f*wind:.98f*Ease(t,.19f,.42f)*(1-Ease(t,.75f,.98f)));
                    if(tongue)lash=Ease(t,.50f,.71f)*(1-Ease(t,.76f,1.11f));
                    if(!tongue && sees && t>contact-.22f && t<contact)
                        Step(strike,Mathf.Min(dist-1.01f,dt*3.15f));
                    if(tongue && t>.33f && t-dt<=.33f)Sound(draw,.4f,1);
                    if(t>=contact && !struck)
                    {
                        struck=true;
                        Sound(tongue?lashHit:bite,tongue?.66f:.74f,1);
                        if(sees && dist<(tongue?2.16f:1.31f) && Vector3.Dot(strike,delta.normalized)>(tongue?.89f:.65f))
                        {
                            player.TakeDamage(new DamageInfo{amount=tongue?9:15,poiseDamage=16,
                                direction=strike,point=player.transform.position,type=DamageType.Melee,
                                instigator=gameObject,impulse=tongue?1.6f:2.7f});
                            if(player.LastOutcome==DamageOutcome.Parried)Push(-strike);
                        }
                    }
                    if(t>contact+.73f)Enter(Phase.Rest);
                    break;
                case Phase.Recoil:
                    pitch=-19*Arc(t,0,.45f);
                    tilt=12*Arc(t,0,.35f);
                    gape+=22*Arc(t,0,.52f);
                    if(t<.19f)Step(strike,dt*2.1f);
                    if(t>.64f)Enter(Phase.Rest);
                    break;
                case Phase.Defeated:
                    hop=.22f*Arc(t,0,.49f);
                    tilt=22*Arc(t,0,.53f);
                    stretch=1-.26f*Arc(t,.43f,.7f);
                    reach=1-Ease(t,0,.45f);
                    gape=(gape+33*Arc(t,0,.44f))*(1-Ease(t,.4f,.58f));
                    if(t>.72f){Release();return;}
                    break;
            }
            body.localScale=new Vector3(1.5f-stretch*.5f,stretch,1.5f-stretch*.5f);
            body.localRotation=Quaternion.Euler(pitch,0,tilt);
            body.localPosition=Vector3.up*(hop+.006f*Mathf.Abs(pitch)+.007f*Mathf.Abs(tilt));
            hitbox.center=body.localPosition+Vector3.up*.45f;
            shell.lid.localRotation=Quaternion.AngleAxis(gape,Vector3.up);
            mouth.Pose(clock,reach,lash,hop,dist,gape,transform.position.y);
        }

        void Release()
        {
            shell.transform.SetParent(transform.parent,true);
            shell.lid.localRotation=Quaternion.identity;
            shell.GetComponent<Collider>().enabled=true;
            shell.lid.GetComponentInChildren<Collider>().enabled=true;
            shell.Unlock();
            Destroy(gameObject);
        }
    }
}
