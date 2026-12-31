using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // The agent follows the floor. Only the skin and hurt volume leave the ground.
    public sealed partial class StoneToad : MonoBehaviour
    {
        enum Phase { Submerged, Breach, Watch, Lash, Bite, Inflate, Leap, Recover, Stagger, Dead }
        Phase phase;
        PlayerRoomTracker tracker;
        Health target, vitality;
        NavMeshAgent agent;
        CapsuleCollider body;
        Transform skin;
        Transform[] bones;
        internal Transform Carapace=>bones[0];
        Vector3 home, heading, back, shove;
        float clock, travel, duration, altitude, nextLook, swell, compression, extension;
        int walls;
        AudioClip spring;
        static readonly CritterCue call=new("ToadSwell"), slap=new("ToadLand"),
            chomp=new("ToadBite"), threat=new("ToadWarn"), rise=new("ToadBurst"),
            latch=new("ToadStick"), lastBreath=new("ToadFade");
        const float BiteContact=.68f;
        bool biteResolved;
        internal float ElementSpeed {get;set;}=1;

        internal static bool Spawn(Transform actors,PlayerRoomTracker tracker,Vector3 point,Vector3 water,LimestoneGrotto pool=null)
        {
            var prefab=Resources.Load<GameObject>("StoneToad/StoneToad");
            if(!prefab)return false;
            var go=new GameObject("Stone Toad");
            go.SetActive(false);
            go.transform.SetParent(actors,false);
            go.transform.SetPositionAndRotation(point,Quaternion.LookRotation(Vector3.ProjectOnPlane(water-point,Vector3.up)));
            var frog=go.AddComponent<StoneToad>();
            frog.tracker=tracker;
            frog.home=point;
            frog.walls=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            frog.spring=Resources.Load<AudioClip>("StoneToad/Spring");
            frog.skin=Instantiate(prefab,go.transform,false).transform;
            frog.skin.localScale=Vector3.one*1.36f;
            frog.bones=frog.skin.GetComponent<SkinnedMeshRenderer>().bones;
            frog.PrepareTongue();
            frog.back=frog.bones[0].localPosition;
            foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=LayerMask.NameToLayer("NPC");
            go.AddComponent<FactionMember>().faction=Faction.Dungeon;
            var hp=go.AddComponent<Health>();
            frog.vitality=hp;
            hp.max=36;hp.debugDamage=false;
            hp.OnDied+=frog.Die;
            hp.OnDamaged+=frog.Hit;
            frog.body=go.AddComponent<CapsuleCollider>();
            frog.body.direction=2;frog.body.height=1.12f;frog.body.radius=.41f;
            frog.body.center=Vector3.up*.41f;
            frog.agent=go.AddComponent<NavMeshAgent>();
            frog.agent.radius=.43f;frog.agent.height=.89f;
            frog.agent.updateRotation=false;frog.agent.autoTraverseOffMeshLink=false;
            if(pool)frog.HideInPool(pool);
            go.SetActive(true);
            return true;
        }

        void Play(CritterCue cue,float gain,float pitch)
            => cue.Play(transform.position+Vector3.up*.4f,gain,pitch);

        void Play(AudioClip clip,float gain,float pitch)
        {
            if(clip)OneShotAudioPool.Play(clip,transform.position+Vector3.up*.4f,gain,pitch,null,AudioSpatial.Default);
        }
        void Enter(Phase next)
        {
            if(phase==Phase.Lash || phase==Phase.Bite){tongueView.enabled=false;caught=null;}
            if((phase==Phase.Submerged || phase==Phase.Breach) && next!=Phase.Breach){
                if(pool && next!=Phase.Dead)pool.Splash(transform.position,transform.forward);
                body.radius=.41f;
                body.center=Vector3.up*.41f;
                if(next==Phase.Dead){skin.localPosition=Vector3.zero;bones[0].localRotation=Quaternion.identity;bones[1].localRotation=Quaternion.identity;}
            }
            if(next!=Phase.Leap)emerging=false;
            phase=next;clock=0;
            if(next==Phase.Bite)biteResolved=false;
        }
        void Hit(DamageInfo hit)
        {
            nextLook=0;
            if(phase==Phase.Submerged && pool && !pool.PoolFrozen(transform.position))StartBreach();
            else if(phase==Phase.Watch)Push(hit.direction,.16f);
        }
        internal bool Push(Vector3 direction,float distance=1.2f)
        {
            if(phase==Phase.Dead || !agent.isOnNavMesh)return false;
            shove=Vector3.ProjectOnPlane(direction,Vector3.up).normalized*distance;
            Enter(Phase.Stagger);
            return true;
        }
        void Die(DamageInfo hit)
        {
            Vector3 momentum=Vector3.zero;
            if(phase==Phase.Leap)
                momentum=heading*(travel/duration)+Vector3.up*(4*(1-2*clock/duration)*jumpHeight/duration);
            Enter(Phase.Dead);
            agent.enabled=false;body.enabled=false;
            Play(lastBreath,.49f,Random.Range(.9f,1.03f));
            Ragdoll(hit,momentum);
            Destroy(gameObject,11);
        }

        bool Sees(Vector3 feet)=>Abs(feet.y-transform.position.y)<1.25f &&
            CreatureSight.Clear(transform.position+Vector3.up*.5f,feet+Vector3.up*.68f,walls);
        bool Clear(Vector3 feet)=>Abs(feet.y-transform.position.y)<1.25f &&
            !Physics.Linecast(transform.position+Vector3.up*.5f,feet+Vector3.up*.68f,walls,QueryTriggerInteraction.Ignore);

        void Update()
        {
            if((Hitstop.Paused && !CoopSession.Live) || Time.deltaTime<=0)return;
            if(phase==Phase.Dead)return;
            float dt=Time.deltaTime*ElementSpeed;
            clock+=dt;
            cooldown-=dt;
            if(!agent.isOnNavMesh || !tracker || !tracker.player)return;
            var player=CoopSession.Closest(transform.position,tracker.player);
            if((phase==Phase.Watch || phase==Phase.Submerged) && (player.position-transform.position).sqrMagnitude>144)return;
            if(!target || target.transform!=player)target=player.GetComponent<Health>();
            var feet=LimestoneGrotto.Feet(player);
            Vector3 delta=Vector3.ProjectOnPlane(feet-transform.position,Vector3.up);
            float dist=delta.magnitude;
            switch(phase)
            {
                case Phase.Submerged:
                case Phase.Breach:
                    WaitInPool(feet,delta,dist,dt);
                    if(phase!=Phase.Leap)return;
                    break;
                case Phase.Watch:
                    if(Time.time<nextLook)break;
                    nextLook=Time.time+.2f;
                    if(target && !target.IsDead && dist<8 && (feet-home).sqrMagnitude<121 && Sees(feet)){
                        heading=dist>.08f?delta.normalized:transform.forward;
                        if(dist>2.05f && dist<5.1f && cooldown<=0){
                            cooldown=5.6f;contacted=false;
                            aim=feet+Vector3.up*.92f;
                            Enter(Phase.Lash);
                        }else Enter(Phase.Inflate);
                        Play(phase==Phase.Lash?threat:call,.48f,Random.Range(.92f,1.06f));
                    }
                    break;
                case Phase.Lash:
                    Lash(feet,dt);
                    break;
                case Phase.Bite:
                    Bite(feet,delta);
                    break;
                case Phase.Inflate:
                    if(clock<.48f && dist>.1f)heading=delta.normalized;
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(heading),dt*375);
                    if(clock>=.76f){
                        Launch(delta,false);
                    }
                    break;
                case Phase.Leap:
                    float t=Clamp01(clock/duration);
                    float previous=Clamp01((clock-dt)/duration);
                    agent.Move(heading*travel*(t-previous));
                    altitude=4*t*(1-t)*jumpHeight;
                    if(t>=1){
                        Enter(Phase.Recover);
                        if(!pool || !pool.Splash(transform.position,heading,.66f))
                            Play(slap,.5f,Random.Range(.9f,1.1f));
                        delta=Vector3.ProjectOnPlane(feet-transform.position,Vector3.up);
                        if(target && !target.IsDead && delta.sqrMagnitude<1.46f*1.46f && Vector3.Dot(delta,heading)>-.12f && Clear(feet)){
                            target.TakeDamage(new DamageInfo{amount=10,poiseDamage=12,point=player.position-Vector3.up*.22f,
                                type=DamageType.Melee,direction=heading,instigator=gameObject,impulse=1.2f});
                            if(target.LastOutcome==DamageOutcome.Parried)Push(-heading);
                        }
                    }
                    break;
                case Phase.Stagger:
                    altitude=MoveTowards(altitude,0,4*dt);
                    agent.Move(shove*(Clamp01(clock/.21f)-Clamp01((clock-dt)/.21f)));
                    if(clock>.68f)Enter(Phase.Watch);
                    break;
                case Phase.Recover:
                    if(clock>1.25f)Enter(Phase.Watch);
                    break;
            }
            body.center=Vector3.up*(.41f+altitude);
            Pose(dt);
        }

        void Bite(Vector3 feet,Vector3 delta)
        {
            // The player is already free. Commit to one line and evaluate
            // the actual target at jaw closure, never at tongue contact.
            if(clock<.19f){
                var root=bones[1].TransformPoint(0,-.039f,.135f);
                var pad=bones[17].TransformPoint(0,.058f,.168f);
                DrawTongue(root,Vector3.Lerp(tip,pad,SmoothStep(0,1,clock/.19f)),0);
            }else tongueView.enabled=false;

            if(clock>=BiteContact && !biteResolved){
                biteResolved=true;
                Play(chomp,.58f,Random.Range(.93f,1.04f));
                float forward=Vector3.Dot(heading,delta);
                float side=Abs(Vector3.Dot(Vector3.Cross(Vector3.up,heading),delta));
                if(target && !target.IsDead && forward>.1f && forward<1.43f && side<.61f &&
                   Abs(transform.position.y-feet.y)<.85f && Clear(feet)){
                    target.TakeDamage(new DamageInfo{amount=12,poiseDamage=17,point=feet+Vector3.up*.82f,
                        type=DamageType.Melee,direction=heading,instigator=gameObject,impulse=1.35f});
                    if(target.LastOutcome==DamageOutcome.Parried)Push(-heading);
                }
            }
            if(clock>1.04f)Enter(Phase.Recover);
        }

        void LookAtPlayer(float dt)
        {
            var focus=CoopSession.Closest(transform.position,tracker.player).position+Vector3.up*.48f;
            for(int i=3;i<=4;i++){
                var eye=bones[i];
                var sight=bones[1].InverseTransformDirection(focus-eye.position);
                var goal=Quaternion.identity;
                if(sight.z>0 && sight.sqrMagnitude<88 && target && !target.IsDead){
                    float yaw=Clamp(Atan2(sight.x,sight.z)*Rad2Deg,-24,24);
                    float pitch=Clamp(-Atan2(sight.y,new Vector2(sight.x,sight.z).magnitude)*Rad2Deg,-14,12);
                    goal=Quaternion.Euler(pitch,yaw,0);
                }
                eye.localRotation=Quaternion.Slerp(eye.localRotation,goal,1-Exp(-dt*(i==3?14:12)));
            }
        }

        void Pose(float dt)
        {
            float leap=phase==Phase.Leap?Clamp01(clock/duration):0;
            float open=phase==Phase.Lash?SmoothStep(0,1,(clock-.32f)/.39f)*(1-SmoothStep(0,1,(clock-1.32f)/.24f)):0;
            float brace=0,thrust=0;
            if(phase==Phase.Bite){
                brace=SmoothStep(0,1,clock/.47f)*(1-SmoothStep(0,1,(clock-.51f)/.15f));
                thrust=SmoothStep(0,1,(clock-.51f)/.17f)*(1-SmoothStep(0,1,(clock-.71f)/.32f));
                open=(1-.53f*Sin(PI*Clamp01(clock/.46f)))*(1-SmoothStep(0,1,(clock-.57f)/.12f));
            }
            gape=MoveTowards(gape,open,dt*(phase==Phase.Bite?14:7));
            bones[17].localRotation=Quaternion.Euler(39*gape,0,0);
            float callPose=phase==Phase.Inflate?SmoothStep(0,1,clock/.46f):0;
            float squat=phase==Phase.Inflate?SmoothStep(0,1,(clock-.44f)/.24f):
                phase==Phase.Recover?Exp(-clock*8):phase==Phase.Stagger?.6f:0;
            if(phase==Phase.Lash)callPose=(1-gape)*SmoothStep(0,1,clock/.26f);
            swell=Lerp(swell,callPose,1-Exp(-18*dt));
            compression=Lerp(compression,squat,1-Exp(-30*dt));
            extension=Lerp(extension,Sin(PI*Pow(leap,.7f)),1-Exp(-32*dt));
            float weary=phase==Phase.Watch || phase==Phase.Recover ? vitality.Strain:0;
            float breath=.5f+.5f*Sin(Time.time*3.6f+home.x+weary*Sin(Time.time*2.5f));
            // Rock onto the rear legs, then spring up toward the player's chest.
            float rear=phase==Phase.Bite?SmoothStep(0,1,clock/.28f)*(1-SmoothStep(0,1,(clock-.74f)/.29f)):0;
            skin.localPosition=Vector3.up*(altitude+.12f*rear+.30f*thrust)+Vector3.forward*(.37f*thrust-.10f*brace-.13f*rear);
            float press=.15f*compression;
            skin.localScale=1.36f*new Vector3(1+press*.27f,1-press,1+press*.09f);
            bones[0].localPosition=back+Vector3.up*(.006f*breath);
            bones[0].localRotation=Quaternion.Euler(-11*Sin(2*PI*leap)-19*rear-4*brace-10*thrust,0,weary*(3+3*breath));
            bones[1].localRotation=Quaternion.Euler(-9*swell-6*extension-18*gape-9*thrust,0,0);
            bones[2].localScale=Vector3.one*(1+.34f*swell+breath*(.046f+.13f*weary));
            if(phase==Phase.Leap && emerging)Surface(1-SmoothStep(0,1,leap/.29f));
            LookAtPlayer(dt);
            for(int i=5;i<=11;i+=6){
                bones[i].localRotation=Quaternion.Euler(9*swell-21*extension-16*thrust,0,0);
                bones[i+1].localRotation=Quaternion.Euler(-12*swell-10*extension,0,0);
                bones[i+2].localRotation=Quaternion.Euler(19*extension,0,0);
            }
            float kick=.82f*extension+.16f*thrust+.08f*rear;
            ToadStroke.Paddles(bones,kick,.92f*kick,.91f*kick,kick,.22f*extension);
        }
    }
}
