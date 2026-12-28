using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    public sealed class HallRunoff : MonoBehaviour
    {
        static readonly List<HallRunoff> sites = new();
        static readonly int WakeA = Shader.PropertyToID("_WakeA"), WakeB = Shader.PropertyToID("_WakeB");
        static Mesh geometry, rainGeometry;
        Material water;
        AudioSource loop;
        float phase, next, extent;
        bool alternate;
        internal int Kind {get; private set;}

        internal static void Build(DungeonGenerator gen,Transform root,float size,List<Vector3Int> cells,
            HashSet<Vector3Int> reserved,HashSet<Vector3Int> used,WallFaceRegistry faces)
        {
            if(size<2.9f)return;
            var shader=Resources.Load<Shader>("HallRunoff");
            if(!shader || !shader.isSupported)return;
            var grid=gen.Grid;
            var rng=new System.Random(gen.DecorSalt(7341));
            var order=new List<Vector3Int>(cells);
            for(int i=order.Count-1;i>0;i--){
                int j=rng.Next(i+1);
                (order[i],order[j])=(order[j],order[i]);
            }
            // Give the approach an early crossing without changing the seed of other decor.
            var start=gen.Rooms.Find(r=>r.Type==RoomType.Start);
            var placed=new List<Vector3Int>();
            bool Hall(Vector3Int p)=>grid.InBounds(p)&&grid[p]==CellType.Hallway&&!gen.IsAlcoveCell(p)&&!gen.IsChamberCell(p)&&!gen.IsManholeOpening(p)&&!reserved.Contains(p);
            bool Solid(Vector3Int p,Vector3Int d)=>grid.InBounds(p+d)&&grid[p+d]==CellType.Empty;
            bool Free(Vector3Int p,Vector3Int d)=>faces.WallPropsAllowed(grid.Index(p),d)&&
                faces.PropsAllowed(grid.Index(p),d)&&!faces.IsClaimed(grid.Index(p),d);
            int limit=Mathf.Clamp(cells.Count/29,3,20);
            for(int pass=0;pass<2;pass++)
            foreach(var c in order){
                if(placed.Count>=limit)return;
                if(pass==0 && (start==null || placed.Count!=0 || (start.Bounds.center-(Vector3)c).sqrMagnitude>55)) continue;
                if(!Hall(c)||used.Contains(c)||placed.Exists(p=>(p-c).sqrMagnitude<25))continue;
                var dir=Solid(c,Vector3Int.right)?Vector3Int.right:Vector3Int.forward;
                if(!Solid(c,dir)||!Solid(c,-dir))continue;
                var along=new Vector3Int(dir.z,0,-dir.x);
                if(!Hall(c+along)||!Hall(c-along))continue;
                if(rng.Next(2)==0)dir=-dir;
                if(!Free(c,dir))dir=-dir;
                if(!Free(c,dir))continue;
                bool Long(Vector3Int p)=>Solid(p,dir)&&Solid(p,-dir)&&!used.Contains(p);
                int kind=placed.Count==0?0:placed.Count==1?2:placed.Count==2?1:rng.Next(3);
                bool wide=kind==2&&Long(c+along)&&Long(c-along);
                var go=new GameObject(kind==0?"Runoff crossing":kind==1?"Masonry seep":"Flooded passage");
                go.transform.SetParent(root,false);
                go.transform.localPosition=((Vector3)c+new Vector3(.5f,0,.5f))*size;
                go.transform.localRotation=Quaternion.LookRotation(-(Vector3)dir);
                go.transform.localScale=Vector3.one*(size/3);
                var site=go.AddComponent<HallRunoff>();
                site.Setup(shader,kind,(float)rng.NextDouble()*32,wide);
                faces.Claim(grid.Index(c),dir);
                placed.Add(c);
            }
        }

        // Region bed already carries the sound. Reuse the footprint, spray and
        // foot wakes without the hallway spout or one audio source per leak.
        internal static void Rain(Transform parent,Vector3 floor,float height,float seed)
        {
            var shader=Resources.Load<Shader>("HallRunoff");
            if(!shader || !shader.isSupported)return;
            var go=new GameObject("Ceiling leak");
            go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(floor,Quaternion.Euler(0,seed*37,0));
            go.AddComponent<HallRunoff>().Setup(shader,3,seed,false,height);
        }

        void Setup(Shader shader,int kind,float seed,bool wide,float height=0)
        {
            Kind=kind;
            phase=seed;
            extent=kind==3?.79f+.24f*Mathf.Repeat(seed,1):wide?4.25f:1.43f;
            water=new Material(shader){name="Limestone runoff"};
            water.SetVector("_Site",new Vector4(kind,seed,extent,kind==3?height:kind==1?.71f:1.31f));
            water.SetVector(WakeA,new Vector4(0,0,-10,0));
            water.SetVector(WakeB,new Vector4(0,0,-10,0));
            if(kind==3){if(!rainGeometry)rainGeometry=BuildMesh(true);}
            else if(!geometry)geometry=BuildMesh(false);
            gameObject.AddComponent<MeshFilter>().sharedMesh=kind==3?rainGeometry:geometry;
            var render=gameObject.AddComponent<MeshRenderer>();
            render.sharedMaterial=water;
            render.shadowCastingMode=ShadowCastingMode.Off;
            sites.Add(this);
            if(kind==3)
            {
                render.localBounds=new Bounds(Vector3.up*(height*.5f),new Vector3(2.6f,height+.3f,2.6f));
                return;
            }
            var outlet=new GameObject("Seep");
            outlet.transform.SetParent(transform,false);
            outlet.transform.localPosition=new Vector3(0,.39f,-1.12f);
            loop=outlet.AddComponent<AudioSource>();
            loop.playOnAwake=false;
            loop.loop=true;
            loop.spatialBlend=1;
            loop.dopplerLevel=0;
            loop.rolloffMode=AudioRolloffMode.Linear;
            loop.minDistance=.65f;
            loop.maxDistance=kind==2?6:4.5f;
            loop.pitch=.78f+.24f*Mathf.Repeat(seed,1);
            loop.clip=Resources.Load<AudioClip>(kind==2?"FountainCurrent":"FountainTrickle");
            loop.priority=192;
            loop.volume=kind==2?.16f:kind==1?.075f:.125f;
            AudioOcclusion.Register(loop,loop.volume);
        }

        void Update()
        {
            if(!loop || Time.time<next)return;
            next=Time.time+.35f;
            var cam=Camera.main;
            bool near=cam && (cam.transform.position-loop.transform.position).sqrMagnitude<(loop.isPlaying?56:40);
            if(near && !loop.isPlaying && loop.clip){
                loop.time=Mathf.Repeat(phase+Time.time,loop.clip.length);
                loop.Play();
            }else if(!near && loop.isPlaying)loop.Stop();
        }

        void OnDestroy()
        {
            sites.Remove(this);
            if(loop)AudioOcclusion.Unregister(loop);
            if(water)Destroy(water);
        }

        // Mirror the shader's large-scale shoreline. No trigger colliders or navmesh changes.
        internal static bool Step(Vector3 feet)
        {
            foreach(var site in sites){
                if(!site || !site.isActiveAndEnabled || (feet-site.transform.position).sqrMagnitude>32)continue;
                var p=site.transform.InverseTransformPoint(feet);
                if(Mathf.Abs(p.y)>.22f||Mathf.Abs(p.z)>1.5f)continue;
                float mid=.19f*Mathf.Sin(3*p.z+site.phase)*Mathf.Cos(1.12f*p.z);
                float x=Mathf.Abs(p.x-mid);
                if(site.Kind==3 ? x*x/(site.extent*site.extent*.72f)+p.z*p.z/(.56f+.55f*Mathf.Repeat(site.phase*3,1))>1 :
                   site.Kind==1 ? x*x/.56f+(p.z+1.17f)*(p.z+1.17f)/.64f>1 :
                   site.Kind==2 ? x*x/(site.extent*site.extent*.83f)+p.z*p.z/2.56f>1 : x>.39f+.1f*Mathf.Sin(p.z*5+site.phase))continue;
                site.alternate=!site.alternate;
                site.water.SetVector(site.alternate?WakeA:WakeB,new Vector4(p.x,p.z,Time.time,0));
                return true;
            }
            return false;
        }

        // Single draw for the surface, divided rivulets and ballistic spray.
        static Mesh BuildMesh(bool rain)
        {
            var vertices=new List<Vector3>();
            var indices=new List<int>();
            void Strip(int n,float id){
                int k=vertices.Count;
                for(int i=0;i<=n;i++){
                    vertices.Add(new Vector3(-1,i/(float)n,id));
                    vertices.Add(new Vector3(1,i/(float)n,id));
                    if(i==n)break;
                    indices.Add(k);indices.Add(k+2);indices.Add(k+1);
                    indices.Add(k+1);indices.Add(k+2);indices.Add(k+3);k+=2;
                }
            }
            Strip(1,0);
            // Radial rings encoded as (angle, longitudinal coordinate, part).
            void Tube(int n,int sides,float id){
                for(int j=0;j<sides;j++){
                    int k=vertices.Count;
                    for(int i=0;i<=n;i++){
                        vertices.Add(new Vector3(j*Mathf.PI*2/sides,i/(float)n,id));
                        vertices.Add(new Vector3((j+1)*Mathf.PI*2/sides,i/(float)n,id));
                        if(i==n)break;
                        indices.Add(k);indices.Add(k+2);indices.Add(k+1);
                        indices.Add(k+1);indices.Add(k+2);indices.Add(k+3);k+=2;
                    }
                }
            }
            if(!rain)Tube(6,12,40);
            for(int i=1;i<=5;i++)Tube(24,i==3?10:5,i);
            for(int i=6;i<39;i++)Strip(1,i);
            var mesh=new Mesh{name="Runoff and spray"};
            mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);
            mesh.bounds=new Bounds(new Vector3(0,.8f,0),new Vector3(9,2,3.6f));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
