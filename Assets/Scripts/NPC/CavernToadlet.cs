using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // Ambient wildlife. No faction, health, collision or steering obstacle.
    public sealed partial class CavernToadlet : MonoBehaviour
    {
        PlayerRoomTracker observer;
        SkinnedMeshRenderer skin;
        Transform[] joints;
        Vector3 home,start,goal;
        NavMeshQueryFilter filter;
        System.Random rng;
        int solid;
        float size,next,age,flight,height;
        bool hopping;
        float nextCall,callStart=-10;
        int lastCall=-1;
        AudioClip[] calls;
        static float quietUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCalls()=>quietUntil=0;

        void Croak()
        {
            int index=(lastCall+1+rng.Next(lastCall<0?3:2))%3;
            lastCall=index;
            var clip=calls[index];
            nextCall=Time.time+R(24,52);
            if(!clip)return;
            callStart=Time.time;
            quietUntil=Time.time+R(9,18);
            next=Max(next,Time.time+clip.length+.12f);
            var spatial=AudioSpatial.Default;
            spatial.maxDistance=10;
            spatial.rolloff=AudioRolloffMode.Linear;
            OneShotAudioPool.Play(clip,transform.position+Vector3.up*.1f,R(.115f,.155f),R(.91f,1.08f),null,spatial);
        }
        float R(float lo,float hi)=>Lerp(lo,hi,(float)rng.NextDouble());

        internal static void Scatter(Transform parent,PlayerRoomTracker player,LimestoneGrotto cave,
            Vector3[] sites,int seed,CreatureSpawnRule plan)
        {
            var prefab=Resources.Load<GameObject>("StoneToad/Toadlet");
            if(!prefab)return;
            var calls=new[]{Resources.Load<AudioClip>("StoneToad/SmallA"),
                Resources.Load<AudioClip>("StoneToad/SmallB"),Resources.Load<AudioClip>("StoneToad/SmallC")};
            var random=new System.Random(seed);
            var nav=new NavMeshQueryFilter{agentTypeID=0,areaMask=NavMesh.AllAreas};
            int mask=LayerMask.GetMask("Default","Doors","Props","Destructible","DoorBarred");
            var used=new System.Collections.Generic.List<Vector3>();
            int count=plan.Groups(random.Next(3,6));
            for(int i=0;i<sites.Length*12 && used.Count<count;i++){
                var site=sites[(plan.overrideDefaults?used.Count/plan.Size+i/(plan.Size*3):i)%sites.Length];
                float angle=(float)random.NextDouble()*PI*2;
                var local=site+new Vector3(Cos(angle),0,Sin(angle))*(.25f+(i<sites.Length*3?.86f:3f)*(float)random.NextDouble());
                var world=cave.transform.TransformPoint(local);
                if(!NavMesh.SamplePosition(world,out var navHit,1.45f,nav) ||
                   !Physics.Raycast(navHit.position+Vector3.up*.35f,Vector3.down,out var floor,.75f,1,QueryTriggerInteraction.Ignore)
                   || floor.normal.y<.88f || cave.UnderWater(floor.point) ||
                   Physics.CheckSphere(floor.point+Vector3.up*.23f,.19f,mask,QueryTriggerInteraction.Ignore) ||
                   used.Exists(p=>(p-floor.point).sqrMagnitude<2.25f))continue;
                used.Add(floor.point);
                plan.placed++;
                var go=Instantiate(prefab,floor.point,Quaternion.Euler(0,angle*Rad2Deg,0),parent);
                go.name="Cavern toadlet";
                var t=go.AddComponent<CavernToadlet>();
                t.rng=new System.Random(random.Next());
                t.observer=player;t.home=go.transform.position;t.filter=nav;t.solid=mask;
                t.cave=cave;
                t.size=t.R(.19f,.31f);
                go.transform.localScale=Vector3.one*t.size;
                t.skin=go.GetComponent<SkinnedMeshRenderer>();
                t.skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                t.joints=t.skin.bones;
                t.next=Time.time+t.R(.18f,2.6f);
                t.calls=calls;
                t.plop=Resources.Load<AudioClip>("StoneToad/Breach");
                t.nextCall=Time.time+t.R(5,31);
            }
        }
        LimestoneGrotto cave;

        bool PickHop(Vector3 away,bool flee)
        {
            start=transform.position;
            if(!NavMesh.SamplePosition(start,out var from,.5f,filter))return false;
            for(int i=0;i<6;i++){
                Vector3 heading=flee?away:(home-start).sqrMagnitude>25?home-start:transform.forward;
                heading.y=0;
                var dir=Quaternion.Euler(0,R(-1,1)*(flee?52:105)*(1+i*.24f),0)*heading.normalized;
                float length=R(.54f,1.16f)*(flee?1.36f:1);
                if(!NavMesh.SamplePosition(start+dir*length,out var to,.34f,filter) ||
                   NavMesh.Raycast(from.position,to.position,out _,filter) ||
                   !Physics.Raycast(to.position+Vector3.up*.34f,Vector3.down,out var floor,.67f,1,QueryTriggerInteraction.Ignore)
                   || floor.normal.y<.84f || cave.UnderWater(floor.point))continue;
                if(!flee && (floor.point-home).sqrMagnitude>Max(2.25f,(start-home).sqrMagnitude))continue;
                goal=floor.point;
                Vector3 delta=goal-start;
                if(delta.sqrMagnitude<.14f || Abs(delta.y)>.29f ||
                   Physics.CheckCapsule(start+Vector3.up*.2f,goal+Vector3.up*.2f,.135f,solid,QueryTriggerInteraction.Ignore))continue;
                height=.105f+delta.magnitude*.19f;
                flight=Sqrt(8*height/12);
                age=0;
                next=R(.12f,.32f)+(flee || rng.Next(3)==0?0:R(.85f,3.9f));
                return true;
            }
            return false;
        }

        void Update()
        {
            if(!observer || !observer.player || !cave || Hitstop.Paused)return;
            var away=transform.position-observer.player.position;
            bool near=away.sqrMagnitude<225;
            if(skin.enabled!=near)skin.enabled=near;
            if(!near && !hopping)return;
            bool flee=away.sqrMagnitude<6.25f;
            if(swimming){Swim(away,flee);return;}
            if(!hopping && near && (Time.time>=next || (flee && next-Time.time>.38f))){
                hopping=(flee && FindWater(away)) || PickHop(away,flee);
                if(!hopping)next=Time.time+.32f;
            }
            if(!hopping && !flee && away.sqrMagnitude<90 && Time.time>=nextCall){
                if(Time.time<quietUntil || Physics.Linecast(transform.position+Vector3.up*.2f,observer.player.position,solid,QueryTriggerInteraction.Ignore))
                    nextCall=Time.time+R(3,9);
                else Croak();
            }
            float reach=0,squat=0;
            if(hopping){
                age+=Time.deltaTime;
                float t=Clamp01((age-.17f)/flight);
                transform.rotation=Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(goal-start,Vector3.up)),Time.deltaTime*1050);
                transform.position=Vector3.Lerp(start,goal,t)+Vector3.up*(height*4*t*(1-t));
                reach=Sin(PI*Pow(t,.72f));
                squat=Sin(PI*Clamp01(age/.21f))+.75f*Sin(PI*Clamp01((age-.17f-flight)/.19f));
                if(diving && t>=1){
                    diving=hopping=false;
                    swimming=true;
                    next=Time.time+.15f;
                    leave=Time.time+R(6,14);
                    cave.Paddle(goal,1.6f);
                    OneShotAudioPool.Play(plop,goal,.11f,R(1.42f,1.64f),null,AudioSpatial.Default);
                }
                else if(age>=flight+.36f){hopping=false;next+=Time.time;}
            }
            transform.localScale=size*new Vector3(1+.09f*squat,1-.25f*squat,1+.05f*squat);
            joints[0].localRotation=Quaternion.Euler(-14*Sin(2*PI*Clamp01((age-.17f)/Max(.01f,flight))),0,0);
            float pulse=hopping?0:Sin(PI*Clamp01((Time.time-callStart)/.68f));
            joints[2].localScale=Vector3.one*(1+.07f*Sin(5*Time.time+home.z)+.23f*pulse);
            for(int k=5;k<=11;k+=6){
                joints[k].localRotation=Quaternion.Euler(-24*reach,0,0);
            }
            ToadStroke.Paddles(joints,.74f*reach,.65f*reach,.67f*reach,.76f*reach,.35f*reach);
        }
    }
}
