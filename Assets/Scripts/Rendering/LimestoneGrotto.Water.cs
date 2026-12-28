using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        const float SpringZ=11.5f,PoolZ=28.4f;
        static readonly List<LimestoneGrotto> rivers=new();
        readonly List<Vector3> tips=new();
        readonly List<Vector4> drops=new();
        readonly List<AudioSource> currents=new();
        readonly AudioClip[] drips=new AudioClip[3];
        readonly List<(AudioSource source,Vector3 bottom,Vector3 top,float gain)> falls=new();
        Mesh stream;
        Material river;
        AmbientDirector director;
        float nextAudio,lastDrip;
        int wake;

        static float Level(float z)=>3.04f-3.52f*SmoothStep(0,1,InverseLerp(4,24,z));
        static float Bell(float t)=>Exp(-t*t);
        float Course(float z)=>-4.65f+3.46f*SmoothStep(0,1,InverseLerp(10,16,z))
            +5.67f*SmoothStep(0,1,InverseLerp(19,27,z))+.52f*Sin(.67f*z+seed)+ChannelShift(z);
        static float Basin(float z)=>Bell((z-SpringZ)/2.05f)+Bell((z-PoolZ)/3.28f);
        float Width(float z)=>.82f+.18f*Sin(z*1.55f+seed)+1.7f*Bell((z-SpringZ)/1.86f)
            +3.94f*Bell((z-PoolZ)/3.18f)+ExtraWater(z);
        float Bank(float x,float z)=>Min(Min(z-8.3f,33-z),Width(z)-Abs(x-Course(z)));
        float RiverBed(float x,float z,float natural)
        {
            float edge=Bank(x,z);
            if(edge<-1.5f)return natural;
            float depth=.178f+.22f*Basin(z);
            float bed=Level(z)+Lerp(.14f,-depth,SmoothStep(0,1,InverseLerp(-.47f,.66f,edge)))
                      +.042f*Sin(3*x+z)*Sin(z*4);
            return Lerp(natural,bed,SmoothStep(0,1,InverseLerp(-1.5f,-.12f,edge)));
        }
        static float Rise(bool upper)=>upper?3.06f:3.52f;
        static float Lip(bool upper)=>upper?2.02f:2.72f;
        static float Mouth(bool upper)=>upper?1.06f:1.94f;
        // Signed distance inside the head pool. The throat flares into a
        // scalloped bowl and the rock, water and footsteps share its rim.
        static float HeadBank(float side,float back,bool upper)
        {
            float throat=Mouth(upper)*.54f;
            float span=Lerp(throat,upper?1.34f:1.89f,SmoothStep(0,1,back*.72f));
            float radius=span+.08f*Sin(5*back+side*3)+.045f*Sin(9*back-side);
            return radius-Sqrt(side*side+Pow(Max(0,back-1.87f),2));
        }
        bool InSpring(Vector3 p){
            bool upper=p.z<20;
            float z=upper?SpringZ:PoolZ;
            float x=p.x*Hand-Course(z);
            float back=(upper?-x:p.z-z)-Lip(upper);
            float h=p.y-Level(z)-Rise(upper)-.08f;
            return h<=.055f && h>=-.65f && back>=0 && HeadBank(upper?p.z-z:x,back,upper)>-.05f;
        }

        // A calcite apron continuous with the shell and its collision surface.
        // The centre is worn lower than the shoulders of the spillway.
        float Spillway(float air,float x,float z,float y,bool upper)
        {
            float lateral=upper?z-SpringZ:x-Course(PoolZ);
            float width=upper?1.84f:2.45f;
            if(Abs(lateral)>width+.35f)return air;
            float back=upper?Course(SpringZ)-x:z-PoolZ;
            float h=y-Level(upper?SpringZ:PoolZ);
            float margin=Abs(lateral)/width;
            float t=back-Lip(upper);
            float bank=HeadBank(lateral,t,upper);
            float crest=Rise(upper)+.08f+Lerp(.38f,-.34f,SmoothStep(0,1,InverseLerp(-.31f,.42f,bank)))
                        +.045f*Sin(6*t+4*lateral);
            // Shallow sill supports the water where the bowl opens onto the cliff.
            crest=Max(crest,Rise(upper)-.04f-.24f*SmoothStep(0,1,t*1.5f));
            // Cut into the hillside where a generated wall would bury the spring.
            if(t>-.6f && t<4.6f){
                float niche=Vault(lateral,h-Rise(upper)-.85f,t-1.55f,width+.17f,2.23f,3.03f);
                air=Merge(air,niche,.24f);
            }
            float face=Lip(upper)+margin*margin*.74f+
                .12f*Sin(h*6+lateral*2)+.065f*Sin(lateral*9+h)-.45f*Bell(h*.8f);
            float ledge=Max(face-back,Abs(lateral)-width+.11f*Sin(h*5));
            return -Merge(-air,Max(ledge,h-crest),.33f);
        }

        void Tip(Vector3 p)
        {
            if(Bank(p.x*Hand,p.z)>.22f && p.y-Level(p.z)>1.6f)tips.Add(p);
        }

        float Rapids(float x,float z)
        {
            float run=SmoothStep(0,1,InverseLerp(13.2f,16,z))*SmoothStep(0,1,InverseLerp(25.6f,22,z));
            return run*SmoothStep(0,1,InverseLerp(.04f,Min(1.35f,Width(z)*.84f),Bank(x,z)));
        }

        internal static Vector3 CurrentAt(Vector3 feet)
        {
            foreach(var cave in rivers){
                if(!cave || !cave.isActiveAndEnabled || !cave.shown)continue;
                var p=cave.transform.InverseTransformPoint(feet);
                if(p.z<13.2f || p.z>25.6f)continue;
                float depth=Level(p.z)-p.y;
                if(depth<=0 || depth>.65f || cave.Frozen(p))continue;
                float flow=cave.Rapids(p.x*cave.Hand,p.z)*SmoothStep(0,1,depth/.13f);
                if(flow<=0)continue;
                float dx=cave.Course(p.z+.5f)-cave.Course(p.z-.5f);
                var tangent=new Vector3(dx*cave.Hand,0,1).normalized;
                return cave.transform.TransformDirection(tangent)*flow*(cave.Layout==CavernType.Flooded?1.55f:1.08f);
            }
            return Vector3.zero;
        }

        // The controller pivot is at mid-body. Probe from the bottom of its
        // capsule so dry banks and stones sticking through water stay silent.
        internal static bool Wade(Transform actor)
        {
            foreach(var cave in rivers){
                if(!cave || !cave.isActiveAndEnabled)continue;
                Vector3 p=cave.transform.InverseTransformPoint(actor.position);
                if(p.z<8 || p.z>36)continue;
                if(actor.TryGetComponent<CharacterController>(out var cc))
                    p.y+=cc.center.y-cc.height*.5f;
                float level=Level(p.z);
                if(!cave.InSpring(p) && (p.y>level+.055f || p.y<level-.65f || cave.Bank(p.x*cave.Hand,p.z)<-.15f))continue;
                if(cave.Frozen(p) && cave.Wet(p))return false;
                cave.Ring(p);
                return true;
            }
            return false;
        }
        static readonly int[] Waves={Shader.PropertyToID("_Ring0"),Shader.PropertyToID("_Ring1"),Shader.PropertyToID("_Ring2")};
        void Ring(Vector3 local)=>river.SetVector(Waves[wake++%3],new Vector4(local.x,local.z,Time.time,1));

        static readonly int[] Paddles={Shader.PropertyToID("_Paddle0"),Shader.PropertyToID("_Paddle1"),
            Shader.PropertyToID("_Paddle2"),Shader.PropertyToID("_Paddle3"),Shader.PropertyToID("_Paddle4")};
        int paddle;
        internal bool SwimSurface(Vector3 world,out Vector3 surface)
        {
            var p=transform.InverseTransformPoint(world);
            p.y=Level(p.z);
            surface=transform.TransformPoint(p);
            return river && Bank(p.x*Hand,p.z)>.45f && !Frozen(p);
        }
        internal bool DeepWater(Vector3 world)
        {
            var p=transform.InverseTransformPoint(world);
            return river && p.z>=24.9f && Bank(p.x*Hand,p.z)>1.02f &&
                Level(p.z)-p.y>=.24f && Wet(p) && !Frozen(p);
        }
        internal void Paddle(Vector3 world,float strength=1)
        {
            if(!river)return;
            var p=transform.InverseTransformPoint(world);
            if(!Frozen(p))river.SetVector(Paddles[paddle++%Paddles.Length],new Vector4(p.x,p.z,Time.time,strength));
        }

        void BuildWater()
        {
            var shader=Resources.Load<Shader>("GrottoWater");
            if(!shader)return;
            river=new Material(shader){name="Karst springs"};
            director=FindAnyObjectByType<AmbientDirector>();
            var points=new List<Vector3>();
            var triangles=new List<int>();
            var data=new List<Vector4>();
            var extra=new List<Vector4>();
            void Grid(int across,int along){
                int offset=points.Count;
                for(int j=0;j<along;j++)
                for(int i=0;i<across;i++){
                    int a=offset+j*(across+1)+i,b=a+across+1;
                    triangles.Add(a);triangles.Add(b);triangles.Add(a+1);
                    triangles.Add(a+1);triangles.Add(b);triangles.Add(b+1);
                }
            }
            void Add(Vector3 p,Vector4 uv,Vector4 attr=default){
                points.Add(p);data.Add(uv);extra.Add(attr);
            }
            // The outer row sinks into the bank; opaque rock cuts the shoreline.
            Grid(32,210);
            for(int j=0;j<=210;j++){
                float z=8+j*.12f;
                for(int i=0;i<=32;i++){
                    float side=i/16f-1,x=Course(z)+side*(Width(z)+.42f);
                    float b=Bank(x,z);
                    Add(new Vector3(x*Hand,Level(z)-.29f*SmoothStep(0,1,-b*2.5f),z),
                        new Vector4(side,z,0,b),new Vector4(Basin(z),Rapids(x,z),0,0));
                }
            }

            var rng=new System.Random((int)(seed*700)+77);
            float Rand()=> (float)rng.NextDouble();
            void Sprite(Vector3 center,float kind,float id,Vector4 attr){
                Grid(1,1);
                for(int j=0;j<4;j++)Add(center,new Vector4((j%2)*2-1,(j/2)*2-1,kind,id),attr);
            }

            void Fall(float z,bool upper){
                Vector3 target=new(Course(z)*Hand,Level(z),z);
                Vector3 inward=upper?Vector3.right*Hand:Vector3.back;
                var across=Vector3.Cross(Vector3.up,inward);
                float crest=Rise(upper);
                float width=Mouth(upper);
                Vector3 lip=target+Vector3.up*(crest+.08f)-inward*Lip(upper);
                surveySites.Add((lip,Feature.Falls));
                Grid(36,36);
                for(int j=0;j<=36;j++)
                for(int i=0;i<=36;i++){
                    float back=j*.122f-.14f,side=(i/18f-1)*(upper?1.72f:2.29f);
                    float bank=HeadBank(-side*Hand,back,upper);
                    Vector3 p=lip-inward*back+across*side;
                    p.y-=.19f*SmoothStep(0,1,-bank*3.8f)+.025f*SmoothStep(0,1,1-back*4);
                    Add(p,new Vector4(side,-back,5,bank),new Vector4(1,0,0,0));
                }
                Vector3 spring=lip-inward*1.95f+Vector3.up*.46f;
                Lamp(spring.x*Hand,spring.y+.35f,spring.z,4.6f,2.7f,new Color(.12f,.78f,.83f));
                Emitter(spring,"FountainCurrent",.115f,upper?.93f:.83f,5.6f);
                target-=inward*(upper?.86f:1.56f);
                river.SetVector(upper?"_Spring":"_Pool",new Vector4(target.x,target.z,width,0));
                for(int strand=0;strand<16;strand++){

                    float offset=(strand-7.5f+Rand()*.34f)*width*.065f,thick=width*(.045f+.038f*Rand());
                    float start=Rand(),drift=(Rand()-.5f)*.43f;
                    Grid(3,32);
                    for(int j=0;j<=32;j++){
                        float u=(j-4)/28f;
                        Vector3 center=Vector3.LerpUnclamped(lip,target,u);
                        center.y=Lerp(lip.y,target.y-.1f,Max(0,u)*Max(0,u));
                        center+=inward*(Min(0,u)*2.4f+.09f*Sin(PI*u)+drift*u);
                        for(int k=0;k<=3;k++){
                            float w=k/1.5f-1;
                            var p=center+across*(offset*(1+.065f*u)+w*thick)+inward*(w*w*.034f+.09f*start);
                            Add(p,new Vector4(w,u,1,start),new Vector4(across.x,across.z,offset,width));
                        }
                    }
                }
                for(int i=0;i<112;i++){
                    float off=(Rand()-.5f)*width;
                    Sprite(target+across*off,i<95?2:3,Rand(),new Vector4(Rand(),Rand(),Rand(),width));
                }
                Lamp(target.x*Hand,target.y+1.4f,target.z-.77f,5.8f,upper?3:4,new Color(.4f,.76f,.87f));
                Vector3 bottom=target+Vector3.up*.55f;
                var roar=Emitter(bottom,"GrottoFalls",upper?.115f:.14f,upper?1.05f:.86f,12);
                falls.Add((roar,bottom,lip+Vector3.up*.36f,roar.volume));
            }
            Fall(SpringZ,true);
            Fall(PoolZ,false);
            Emitter(new Vector3(Course(18)*Hand,Level(18)+.27f,18),"FountainCurrent",.12f,.78f,7);

            Physics.SyncTransforms();
            foreach(var p in tips){
                var origin=transform.TransformPoint(p);
                float distance=p.y-Level(p.z);
                if(Physics.Raycast(origin-Vector3.up*.04f,Vector3.down,distance-.04f,1,QueryTriggerInteraction.Ignore))continue;
                if(drops.Exists(d=>(new Vector2(p.x-d.x,p.z-d.z)).sqrMagnitude<2))continue;
                float phase=Rand()*9;
                drops.Add(new Vector4(p.x,p.y,p.z,phase));
                Sprite(p,4,phase,new Vector4(distance,0,0,0));
                if(drops.Count==9)break;
            }
            for(int i=0;i<3;i++)drips[i]=Resources.Load<AudioClip>("DungeonAtmosphere/Drop"+(i+1));
            stream=new Mesh{name="Underground water"};
            stream.SetVertices(points);stream.SetUVs(0,data);stream.SetUVs(1,extra);
            stream.SetTriangles(triangles,0);
            var bounds=stream.bounds;bounds.Expand(4);stream.bounds=bounds;
            var go=new GameObject("Underground river");
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=stream;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=river;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            rivers.Add(this);
        }

        AudioSource Emitter(Vector3 p,string clip,float volume,float pitch,float range)
        {
            var go=new GameObject(clip);
            go.transform.SetParent(transform,false);
            go.transform.localPosition=p;
            var source=go.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.loop=true;
            source.spatialBlend=1;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=1.25f;
            source.maxDistance=range;
            source.volume=volume;
            source.pitch=pitch;
            source.priority=170;
            source.dopplerLevel=0;
            if(director)source.outputAudioMixerGroup=director.oneShotGroup;
            source.clip=Resources.Load<AudioClip>(clip);
            AudioOcclusion.Register(source,volume);
            currents.Add(source);
            return source;
        }
        void WaterSound(Vector3 eye)
        {
            float now=Time.time;
            if(!river || now<nextAudio)return;
            float previous=nextAudio-.06f;
            nextAudio=now+.06f;
            // One continuous loop per cascade. Keep the sound on the exposed
            // face while ascending, then lift it clear of the occluding rim.
            float listenerHeight=transform.InverseTransformPoint(eye).y;
            foreach(var fall in falls){
                float u=InverseLerp(fall.bottom.y+.34f,fall.top.y,listenerHeight);
                var p=Vector3.Lerp(fall.bottom,fall.top,u*u);
                p.y=Lerp(fall.bottom.y,fall.top.y,u);
                fall.source.transform.localPosition=p;
                // Retain the close roar at both ends of the falls. Beyond the
                // bank leave room for quieter transients and their echoes.
                float distance=Vector3.Distance(eye,fall.source.transform.position);
                float gain=SmoothStep(1f,.32f,InverseLerp(2,8,distance));
                AudioOcclusion.SetBaseVolume(fall.source,fall.gain*gain);
            }
            foreach(var source in currents){
                bool active=shown && (source.transform.position-eye).sqrMagnitude<Pow(source.maxDistance+1,2);
                if(active && !source.isPlaying && source.clip){
                    source.time=Repeat(now+seed,source.clip.length);
                    source.Play();
                }else if(!active && source.isPlaying)source.Stop();
            }
            if(!shown || now<lastDrip+1.2f)return;
            for(int i=0;i<drops.Count;i++){
                var d=drops[i];
                float y=Level(d.z),fall=Sqrt((d.y-y)/4.905f);
                float age=Repeat(now+d.w,3.6f+.18f*d.w)-fall;
                if(age<0 || age>Min(.17f,now-previous))continue;
                var p=new Vector3(d.x,y,d.z);
                var point=transform.TransformPoint(p);
                if((point-eye).sqrMagnitude>36)continue;
                Ring(p);
                lastDrip=now;
                if(drips[i%3] && director){
                    var spatial=AudioSpatial.Default;
                    spatial.minDistance=.6f;spatial.maxDistance=5;
                    spatial.rolloff=AudioRolloffMode.Linear;spatial.customRolloff=false;
                    OneShotAudioPool.Play(drips[i%3],point,.18f*director.oneShotVolume,.88f+.1f*Sin(d.w),
                        director.oneShotGroup,spatial);
                }
                break;
            }
        }
        void ReleaseWater()
        {
            rivers.Remove(this);
            foreach(var source in currents)if(source)AudioOcclusion.Unregister(source);
            Destroy(spray);Destroy(stream);Destroy(river);
        }
    }
}
