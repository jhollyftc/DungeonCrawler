using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // The mouth sits at local (0,3,-run). The vault lies beyond the grid.
    public sealed partial class LimestoneGrotto : MonoBehaviour
    {
        Mesh shell, formations, spires;
        Material rock;
        float seed,run;
        int variant;
        CavernBranch branch;
        float Hand => (variant&1)==0?1:-1;

        DungeonVisibility visibility;
        int mouthIndex;
        Renderer[] pieces;
        Light[] lights;
        bool shown=true;

        // Only sample the scalar field and triangulate off-thread. Layout and
        // seed are fixed before dispatch. Mesh upload and physics stay on the main thread.
        Task<(List<Vector3> points,List<int> faces)> carving;
        internal bool GeometryReady=>carving==null || carving.IsCompleted;

        internal static LimestoneGrotto Prepare(DungeonVisualizer dungeon,DungeonGenerator gen,int worldSeed,Transform parent)
        {
            var site=Setup(dungeon,gen,worldSeed,parent);
            if(site)site.carving=Task.Run(site.CarveData);
            return site;
        }

        static LimestoneGrotto Setup(DungeonVisualizer dungeon,DungeonGenerator gen,int worldSeed,Transform parent)
        {
            var plan=CavernBranch.Plan(gen);
            if(plan==null || !Resources.Load<Shader>("GrottoStone"))return null;
            var go=new GameObject("DungeonGrotto");
            go.SetActive(false);
            go.transform.SetParent(parent,false);
            var site=go.AddComponent<LimestoneGrotto>();
            site.branch=plan;
            site.mouthIndex=gen.Grid.Index(plan.Cell);
            site.seed=(worldSeed&255)*.37f;
            site.variant=plan.Variant;
            site.Layout=(CavernType)((gen.DecorSalt(80433)&int.MaxValue)%6);
            uint denRoll=unchecked((uint)gen.DecorSalt(80447));
            var population=dungeon.GetComponent<DungeonPopulation>();
            var trollPlan=population?.cavernTrolls;
            bool den=trollPlan!=null && trollPlan.overrideDefaults ? trollPlan.Roll(gen.DecorSalt(61013))>0 : (denRoll^(denRoll>>16))%5==0;
            site.trollDen=site.Generated && den && (!population || population.Revealed(trollPlan,gen.Config.depth)) &&
                dungeon.TryGetComponent<DungeonNavBaker>(out var baker) && gen.Config.depth>=baker.ogreMinDepth;
            site.PlanLayout(gen.DecorSalt(80434));
            site.run=plan.Run+1.6f;
            go.transform.localRotation=Quaternion.LookRotation(plan.Direction);
            go.transform.localPosition=plan.Entrance+(Vector3)plan.Direction*site.run-Vector3.up*3;
            if(dungeon.roomStyle)site.FitMasonry(dungeon.roomStyle.stonework);
            return site;
        }

        public static void Attach(DungeonVisualizer dungeon,DungeonVisibility visibility)
        {
            foreach(var stage in AttachSteps(dungeon,visibility)) { }
        }

        internal static IEnumerable<string> AttachSteps(DungeonVisualizer dungeon,DungeonVisibility visibility)
        {
            var gen=dungeon.Generator;
            var site=gen.PreparedCave;
            gen.PreparedCave=null;
            if(!site)site=Setup(dungeon,gen,dungeon.seed,dungeon.transform);
            if(!site)yield break;
            site.visibility=visibility;
            var go=site.gameObject;
            go.transform.SetParent(dungeon.transform,false);
            site.enabled=false;
            go.SetActive(true);
            try{
                foreach(var stage in site.BuildSteps())yield return stage;
                site.pieces=go.GetComponentsInChildren<Renderer>();
                site.lights=go.GetComponentsInChildren<Light>();
                gen.Cavern=site.branch; // Open only after the replacement collision is ready.
                site.enabled=true;
            }finally{
                if(site && !site.enabled){go.SetActive(false);Destroy(go);}
            }
        }
        public static GameObject Create(DungeonVisualizer dungeon)
        {
            var go=new GameObject("The Weeping Grotto • prototype");
            go.transform.SetParent(dungeon.transform,false);
            go.transform.localPosition=new Vector3(-64,12,0);
            var cave=go.AddComponent<LimestoneGrotto>();
            cave.seed=(dungeon.seed&255)*.37f;
            cave.PlanLayout(0);
            foreach(var stage in cave.BuildSteps()) { }
            go.SetActive(false);
            return go;
        }

        static float Merge(float a,float b,float k)
        {
            float f=Max(k-Abs(a-b),0);
            return Min(a,b)-f*f*(.25f/k);
        }
        static float Vault(float x,float y,float z,float w,float h,float d)
        {
            x/=w;y/=h;z/=d;
            return (Sqrt(x*x+y*y+z*z)-1)*Min(w,Min(h,d));
        }
        float Ground(float x,float z)
        {
            x*=Hand;
            float descent=SmoothStep(0,1,InverseLerp(4,24,z));
            float shelf=SmoothStep(0,1,InverseLerp(3,12,-x));
            float natural=3-3.55f*descent+2.45f*shelf+.18f*Sin(x*.65f+z*.57f)+.12f*Sin(z*.84f-x*.41f);
            if(Generated)natural-=2.05f*shelf;
            if(Layout==CavernType.Ravine)natural+=Terrace(x,z);
            if(trollDen){
                float shelfWeight=SmoothStep(0,1,InverseLerp(-2,-7,x))*SmoothStep(0,1,InverseLerp(5,2,Abs(z-29)));
                natural=Lerp(natural,-.14f+.055f*Sin(x*1.5f)*Sin(z),shelfWeight);
            }
            return RiverBed(x,z,natural);
        }

        // Negative means air. Warping affects the roof and walls independently
        // of the gentler walking surface. Two rock piers split the routes.
        float Field(float x,float y,float z,float floor,float warp,Vector2 section)
        {
            if(branch!=null && z<.01f){
                float f=SmoothStep(0,1,InverseLerp(-run,-run+1.3f,z));
                float width=1.5f-f*(.23f+.095f*Sin(z*1.83f+y)+.06f*Sin(y*4+x));
                float roof=6-f*(.31f+.12f*Sin(z*2.2f+x)+.16f*x*x);
                float grade=3+.035f*f*Sin(z*2+x);
                if(dressedPortal)grade=Lerp(2.985f,grade,SmoothStep(0,1,InverseLerp(1.3f,2.6f,z+run)));
                return Max(Abs(x)-width,Max(y-roof,grade-y));
            }
            x*=Hand;
            float a=x+warp+.33f*Sin(1.62f*y+.4f*z)+.14f*Sin(y*4+x);
            float b=z+.48f*Sin(y*.94f+x*.67f)+.23f*Sin(y*2.54f+z);
            float c=y+warp*.75f+.45f*Sin(.9f*x+.73f*z);
            float d;
            if(Generated)d=GalleryField(x,z,y,floor,a,b,c,section);
            else{
                d=Vault(a-1,c-4.4f,b-18,11.8f,10,12.5f);
                d=Merge(d,Vault(a+7,c-3,b-22,7,6.5f,8),2);
                d=Merge(d,Vault(a-5,c-1.4f,b-29,6,6,6.2f),1.6f);
                d=Merge(d,Vault(a+5,c-5,b-11,5,5.6f,5.3f),1.4f);
            }
            float throat=x-.95f*Sin(z*.46f)+.2f*Sin(y*3+z)+warp*.24f;
            float u=y-4.2f+.19f*Sin(z*2);
            float v=z-Clamp(z,-1,10);
            d=Merge(d,Sqrt(throat*throat+u*u*.82f+v*v)-2.02f,1.45f);
            if(!Generated){
                float flare=.073f*(y-4)*(y-4);
                if(variant>=2)d=Merge(d,Vault(a-9,c-3,b-13,5,6.4f,5),1.4f);
                float col=Vault(a-(variant>=2?4.25f:2.9f)+.22f*y,y-4,b-17,1.48f,60,2.14f)-flare;
                float spur=Vault(a+6.3f,y-4,b-22,1.32f,60,1.64f)-flare*.72f;
                d=-Merge(-d,Min(col,spur),.95f);
            }
            if(z>9 && z<14 && x< -5) d=Spillway(d,x,z,y,true);
            if(z>30 && z<37) d=Spillway(d,x,z,y,false);
            float carved=-Merge(-d,y-floor,.6f);
            // Cut a low, dry gallery below the head pool. Leave a continuous
            // stone sill between its roof and the water feeding the falls.
            if(BehindFalls && z>PoolZ && z<36.5f){
                float across=x-Course(PoolZ);
                float into=z-PoolZ;
                float h=y-Level(PoolZ);
                float side=Abs(across)+.08f*Sin(z*4+h*3);
                float sill=Lerp(-.31f,.12f,SmoothStep(0,1,InverseLerp(1.6f,4.2f,into)));
                float roof=2.66f-.23f*across*across+.065f*Sin(z*6+across);
                float pocket=Max(Max(side-1.46f,into-6.68f+.17f*side),Max(h-roof,sill-h));
                carved=Merge(carved,Max(pocket,.55f-into),.18f);
            }
            if(branch!=null && z<2.4f)
                carved=Lerp(Max(Abs(x)-1.28f,Max(y-5.66f,3-y)),carved,SmoothStep(0,1,z/2.4f));
            return carved;
        }

        // Surface nets (dual marching cubes). Each intersected voxel gets a
        // shared vertex at the mean edge crossing. Emit one quad per sign change.
        (List<Vector3> points,List<int> faces) CarveData()
        {
            const int nx=111,ny=70,plane=nx*ny;
            const float step=.32f;
            float begin=branch!=null?-run-step*.5f:-5;
            int nz=CeilToInt((38-begin)/step)+1;
            Vector3 origin=new(-17,-4,begin);
            var field=new float[plane*nz];
            var ids=new int[field.Length];
            var points=new List<Vector3>();
            var faces=new List<int>();
            int[] stride={1,nx,plane};
            for(int k=0;k<nz;k++)
            for(int i=0;i<nx;i++){
                float x=origin.x+i*step,z=origin.z+k*step;
                float warp=ShellWarp(x,z);
                float floor=Ground(x,z)+warp*.11f;
                Vector2 section=Generated && z>=0?Section(x*Hand,z):default;
                for(int j=0;j<ny;j++)
                    field[k*plane+j*nx+i]=Field(x,origin.y+j*step,z,floor,warp,section);
            }
            for(int k=0;k<nz-1;k++)
            for(int j=0;j<ny-1;j++)
            for(int i=0;i<nx-1;i++){
                int index=k*plane+j*nx+i;
                bool air=field[index]<0;
                int mask=0;
                for(int corner=1;corner<8;corner++){
                    int offset=(corner&1)+((corner>>1)&1)*nx+(corner>>2)*plane;
                    if((field[index+offset]<0)!=air)mask|=1<<corner;
                }
                if(mask==0)continue;
                Vector3 sum=default;
                int count=0;
                for(int axis=0;axis<3;axis++){
                    int v=(axis+1)%3,w=(axis+2)%3;
                    for(int c=0;c<4;c++){
                        int corner=((c&1)<<v)+((c>>1)<<w);
                        if(((mask>>corner)^(mask>>(corner+(1<<axis))))%2==0)continue;
                        int offset=index+(c&1)*stride[v]+(c>>1)*stride[w];
                        float from=field[offset],to=field[offset+stride[axis]];
                        sum[axis]+=from/(from-to);
                        sum[v]+=c&1;sum[w]+=c>>1;
                        count++;
                    }
                    if((mask&(1<<(1<<axis)))==0 || (k==0 && axis!=2))continue;
                    int l=stride[v],r=stride[w];
                    if(air)(l,r)=(r,l);
                    int a=points.Count,b=ids[index-l],c1=ids[index-l-r],d=ids[index-r];
                    faces.Add(a);faces.Add(b);faces.Add(c1);
                    faces.Add(a);faces.Add(c1);faces.Add(d);
                }
                ids[index]=points.Count;
                var point=origin+(new Vector3(i,j,k)+sum/count)*step;
                if(branch!=null && k==0)point.z=-run;
                points.Add(point);
            }
            if(branch!=null)LinePortal(points,faces);
            return (points,faces);
        }

        static Mesh Make(string label,List<Vector3> vertices,List<int> triangles)
        {
            var m=new Mesh{name=label,indexFormat=IndexFormat.UInt32};
            m.SetVertices(vertices);m.SetTriangles(triangles,0);m.RecalculateNormals();
            return m;
        }
        void Render(GameObject target,Mesh mesh)
        {
            target.AddComponent<MeshFilter>().sharedMesh=mesh;
            target.AddComponent<MeshRenderer>().sharedMaterial=rock;
        }

        bool BehindFalls=>branch!=null && Layout is CavernType.Cathedral or CavernType.Flooded or CavernType.WeepingGrotto;

        // MeshCollider.sharedMesh cooks triangles synchronously on first use.
        // Finish a worker cook with the default collider options before assignment.
        struct CookStone : IJob
        {
            public EntityId id;
            public void Execute()=>Physics.BakeMesh(id,false);
        }
        JobHandle cook;

        IEnumerable<string> Cook(Mesh mesh)
        {
            if(!DepthCrossing.Streaming)yield break;
            cook=new CookStone{id=mesh.GetEntityId()}.Schedule();
            JobHandle.ScheduleBatchedJobs();
            while(!cook.IsCompleted)yield return "collision";
            cook.Complete();
        }

        IEnumerable<string> BuildSteps()
        {
            rock=new Material(Resources.Load<Shader>("GrottoStone"));
            rock.SetVector("_Origin",transform.position);
            // Signed axial distance to the threshold, in metres for every orientation.
            if(branch!=null)rock.SetFloat("_PortalRun",run);
            var data=carving==null?CarveData():carving.GetAwaiter().GetResult();
            carving=null;
            shell=Make("Limestone shell",data.points,data.faces);
            Render(gameObject,shell);
            foreach(var step in Cook(shell))yield return step;
            var wall=gameObject.AddComponent<MeshCollider>();
            wall.sharedMesh=shell;
            Physics.SyncTransforms();
            yield return "shell";
            foreach(var stage in Grow(wall))yield return stage;
            yield return "calcite";
            BuildWater();
            yield return "water";
            if(BehindFalls)Lamp(Course(PoolZ)+.6f,Level(PoolZ)+1.53f,PoolZ+5.18f,3.9f,4.2f,new Color(1,.54f,.19f));
            DressCavern(wall);
            if(Application.isPlaying)BuildHazards(wall);
            if(branch!=null){
                // Keep the cool cue inside the bore. The hall lights own the facade.
                Lamp(0,4.8f,-run+2.48f,3.9f,1.35f,new Color(.58f,.78f,.87f));
                for(float z=-run+5;z<0;z+=5)Lamp(.6f,4.7f,z,5,1.85f,new Color(.45f,.73f,.82f));
            }
            Lamp(0,4.75f,2.8f,5,2.2f, new Color(1,.52f,.21f));
        }
        void Lamp(float x,float y,float z,float range,float energy,Color color)
        {
            var lamp=new GameObject("Grotto bounce").AddComponent<Light>();
            lamp.transform.SetParent(transform,false);
            lamp.transform.localPosition=new Vector3(x*Hand,y,z);
            lamp.range=range;lamp.intensity=energy;lamp.color=color;lamp.type=LightType.Point;
            PlayerExposure.Register(lamp,true);
        }

        IEnumerable<string> Grow(MeshCollider wall)
        {
            var rng=new System.Random(312+(int)(seed*100));
            float Rand(float min,float max)=>Lerp(min,max,(float)rng.NextDouble());
            var vertices=new List<Vector3>();
            var tris=new List<int>();
            var solid=new List<int>();
            var finish=new List<Vector2>();
            void Spire(Vector3 root,float height,float radius,float tilt,bool rubble){
                int start=vertices.Count,first=tris.Count;
                int sides=rubble?6:10;
                int bands=rubble?3:8;
                float turn=Rand(0,6);
                for(int j=0;j<=bands;j++){
                    float u=j/(float)bands;
                    float width=rubble?Sqrt(1-u*u):Pow(1-u,.67f)*(1+.38f*Exp(-u*12)+.09f*Sin(turn+u*17));
                    for(int n=0;n<sides;n++){
                        float a=n*PI*2/sides+turn;
                        float rib=Sin(4*a+turn+.47f*u);
                        float r=Max(.002f,width*radius*(rubble?Rand(.76f,1.18f):1+.15f*rib+Rand(-.05f,.05f)));
                        vertices.Add(root+new Vector3(r*Cos(a)+tilt*u,height*u,r*Sin(a)*.81f));
                        finish.Add(new Vector2(rubble?.08f:.32f+.41f*u+.12f*rib,.4f*(1-u)));
                        if(j==bands)continue;
                        int l=start+j*sides+n,h=start+j*sides+(n+1)%sides;
                        if(height<0)(l,h)=(h,l);
                        tris.Add(l);tris.Add(l+sides);tris.Add(h);
                        tris.Add(h);tris.Add(l+sides);tris.Add(h+sides);
                    }
                }
                if(!rubble && Abs(height)>.45f)
                    for(int i=first;i<tris.Count;i++)solid.Add(tris[i]);
            }
            for(int i=0;i<217;i++){
                float x=Rand(-14,12),z=Rand(2.6f,34);
                bool roof=i<112;
                float y=Ground(x,z)+1.55f;
                int sign=roof?-1:1;
                float size=Rand(.23f,1);
                int cluster=rng.Next(3,9);
                for(int j=0;j<cluster;j++){
                    Vector3 from=new(x+Rand(-.85f,.85f),y,z+Rand(-.7f,.7f));
                    if(!wall.Raycast(new Ray(transform.TransformPoint(from),Vector3.down*sign),out var hit,18))continue;
                    bool rubble=!roof&&hit.normal.y>.82f;
                    float length=roof?Min(hit.distance-1.1f,size*Rand(.65f,4.6f)):
                        rubble?Rand(.055f,.23f):size*Rand(.42f,2.3f);
                    if(length<.05f)continue;
                    float radius=rubble?length*Rand(1,2.2f):.07f+length*Rand(.08f,.21f);
                    var normal=transform.InverseTransformDirection(hit.normal);
                    if(!rubble && Abs(normal.y)<.48f)continue;
                    float inset=radius*(rubble?.32f:1.24f);
                    Vector3 root=transform.InverseTransformPoint(hit.point)-normal*inset;
                    float height=(length+inset*.48f)*sign,tilt=Rand(-.34f,.34f)*radius;
                    if(Generated && !roof && !rubble && Clearance(root)<radius)continue;
                    Spire(root,height,radius,tilt,rubble);
                    if(roof)Tip(root+new Vector3(tilt,height,0));
                }
            }
            yield return "spires";
            Deposits(wall,vertices,tris,solid,finish);
            if(branch!=null)Threshold(vertices,tris,solid,rng);
            while(finish.Count<vertices.Count)finish.Add(Vector2.zero);
            yield return "minerals";
            formations=Make("Calcite and scree",vertices,tris);
            formations.SetUVs(1,finish);
            var child=new GameObject("Calcite curtains");
            child.transform.SetParent(transform,false);
            // Physics only needs referenced positions. Omit overhead sheets,
            // loose gravel, shading normals and the mineral vertex channel.
            yield return "scree";
            int[] remap=new int[vertices.Count];
            var hull=new List<Vector3>();
            for(int i=0;i<solid.Count;i++){
                int id=solid[i];
                if(remap[id]==0){
                    hull.Add(vertices[id]);
                    remap[id]=hull.Count;
                }
                solid[i]=remap[id]-1;
            }
            spires=new Mesh{name="Calcite collision",indexFormat=IndexFormat.UInt32};
            spires.SetVertices(hull);
            spires.SetTriangles(solid,0);
            foreach(var step in Cook(spires))yield return step;
            // Adding the collider after the filter would cook the entire visual
            // mesh synchronously before we can assign our pre-baked hull.
            child.AddComponent<MeshCollider>().sharedMesh=spires;
            Render(child,formations);
        }
        readonly LongSightline caveView=new();
        void LateUpdate()
        {
            var camera=Camera.main;
            if(camera)WaterSound(camera.transform.position);
            if(camera && shown && Application.isPlaying){UpdateColonies(camera);TickHazards();WatchSeam();}
            if(branch!=null){
                if(!camera){Restore();return;}
                Vector3 local=camera.transform.position-transform.parent.position;
                bool inside=branch.Contains(local);
                bool near=(local-branch.Entrance).sqrMagnitude<100;
                bool show=inside || near || visibility.IsVisible(mouthIndex);
                if(shown!=show){
                    foreach(var piece in pieces)piece.enabled=show;
                    foreach(var lamp in lights)lamp.enabled=show;
                    shown=show;
                }
                if(!inside && (!near || Vector3.Dot(camera.transform.forward,branch.Direction)<.2f)){Restore();return;}
            }
            caveView.Clear(camera);
        }

        void OnDisable()=>Restore();
        void Restore()=>caveView.Restore();

        void OnDestroy(){cook.Complete();ReleaseHazards();ReleaseHabitat();ReleaseWater();Destroy(spires);Destroy(shell);Destroy(formations);Destroy(rock);}
    }
}
