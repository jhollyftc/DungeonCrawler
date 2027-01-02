using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DungeonGen
{
    // Both meshes are generated once. Motion and distance fading run on the GPU.
    [DefaultExecutionOrder(560)]
    internal sealed class DungeonAir : MonoBehaviour
    {
        static readonly int Strength = Shader.PropertyToID("_Strength");
        static readonly int Torch = Shader.PropertyToID("_DustTorch");
        static readonly int[] Box = {
            0,2,1, 1,2,3, 4,5,6, 5,7,6,
            0,4,2, 2,4,6, 1,3,5, 3,7,5,
            0,1,4, 1,5,4, 2,6,3, 3,6,7
        };

        internal sealed class WindowRays
        {
            internal readonly List<Vector3> vertices=new();
            internal readonly List<Vector3> sources=new();
            internal readonly List<Vector4> axes=new();
            internal readonly List<Vector4> extents=new();
            internal readonly List<Color> colors=new();
            internal readonly List<int> indices=new();
            internal void Beam(Vector3 start,Vector3 forward,float lean,float slope,float width,float height,float length,Color light)
            {
                var right=Vector3.Cross(Vector3.up,forward);
                var direction=forward+right*lean+Vector3.up*slope;
                int first=vertices.Count;
                for (int i=0;i<8;i++)
                {
                    vertices.Add(start + right*((i&1)==0?-width:width) + Vector3.up*((i&2)==0?-height:height)
                        + direction*((i&4)==0?0:length));
                    sources.Add(start);
                    axes.Add(new Vector4(forward.x,forward.z,lean,slope));
                    extents.Add(new Vector4(1/width,1/height,1/length,0));
                    colors.Add(light);
                }
                foreach (int i in Box) indices.Add(first+i);
            }

            internal void Finish(Mesh mesh)
            {
                mesh.SetUVs(0,sources);
                mesh.SetUVs(1,axes);
                mesh.SetUVs(2,extents);
                mesh.UploadMeshData(true);
            }
        }

        FogSettings settings;
        MeshRenderer shafts, dust;
        PlayerTorch player;

        internal void Build(DungeonVisualizer dungeon, GameObject sconces)
        {
            settings = dungeon.fog;
            var random = new System.Random(dungeon.Generator.DecorSalt(47313));
            float Roll() => (float)random.NextDouble();
            var rays=new WindowRays();
            var points = new List<Vector3>();
            var uv = new List<Vector4>();
            var tints = new List<Color>();
            var triangles = new List<int>();
            void Mote(Vector3 center, Color tint, float mode=1, float scale=1, float height=0, float phaseOverride=-1, float radiusOverride=0)
            {
                int n = points.Count;
                float phase = phaseOverride<0 ? Roll()*90 : phaseOverride;
                float radius = mode==(float)RoomAccent.Drift.Wick ? .066f : Mathf.Lerp(.004f,.016f,Roll()*Roll()) * scale;
                if(radiusOverride>0)radius=radiusOverride;
                // Keep the integer channel for motion. Fractional part encodes
                // the drop from a 1- to 12-storey ceiling for regional leaks.
                tint.a = mode+Mathf.Min(.48f,height*.0125f);
                for (int i=0;i<4;i++)
                {
                    points.Add(center);
                    tints.Add(tint);
                    uv.Add(new Vector4((i&1)==0?-1:1,(i&2)==0?-1:1,phase,radius));
                }
                triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                triangles.Add(n+2); triangles.Add(n+1); triangles.Add(n+3);
            }

            int solid = LayerMask.GetMask("Default","Doors","Props");
            foreach (var site in dungeon.windowSites)
            {
                var forward = site.inward;
                var right = Vector3.Cross(Vector3.up, forward);
                Vector3 start = site.pos + forward*.11f;
                // Consistent rake across adjacent panes, with a little lateral drift.
                bool slit = site.kind == "Prison slit";
                float slope = slit ? -.86f : -.68f;
                float lean = slit ? -.09f : .23f;
                Vector3 direction = forward + right*lean + Vector3.up*slope;
                float length = 5.9f;
                if (Physics.Raycast(start,direction,out var hit,length*direction.magnitude,
                    solid,QueryTriggerInteraction.Ignore))
                    length = hit.distance/direction.magnitude;
                if (length < .7f) continue;
                Color hue = site.kind.Contains("Dragon") ? new Color(.31f,.76f,1) :
                    site.kind.Contains("Priest") ? new Color(1,.64f,.28f) :
                    site.kind.Contains("Knight") ? new Color(.54f,.42f,.96f) : new Color(.46f,.58f,1);
                Color light = hue * (slit ? .22f : .043f+.04f*Roll());
                light.a = Roll()*6.28f;
                float width = slit ? .28f : .8f, height = slit ? .59f : 1.42f;
                rays.Beam(start,forward,lean,slope,width,height,length,light);
                for (int j=0;j<74;j++)
                {
                    float z = Roll();
                    Vector3 point = start + direction*(z*length) + right*(Roll()-.5f)*1.24f + Vector3.up*(Roll()-.5f)*1.86f;
                    Mote(point, (hue+Color.white*.22f)*(.18f+.48f*Roll())*(1-z*.7f));
                }
            }
            // Each sconce gets a small pocket of slowly tumbling flecks.
            if (sconces)
            foreach (var lamp in sconces.GetComponentsInChildren<Light>(true))
            {
                Color c = lamp.color.linear;
                for(int j=0;j<13;j++)
                    Mote(lamp.transform.position + new Vector3(Roll()-.5f,Roll()-.6f,Roll()-.5f)*1.65f,
                        (c+Color.white*.18f)*(.12f+.28f*Roll()));
                for(int j=0;j<5;j++)
                    Mote(lamp.transform.position + new Vector3(Roll()-.5f,0,Roll()-.5f)*.31f,
                        (c+Color.white*.14f)*.63f,2);
            }
            for(int j=0;j<890;j++)
                Mote(new Vector3(Roll(),Roll(),Roll())*9,new Color(.58f,.345f,.21f),0);

            // Append to the same GPU batch, after the original seeded cloud.
            foreach (var a in dungeon.roomAccents)
            {
                var motion = a.motion;
                if(motion==RoomAccent.Drift.Dawn && a.power>0)
                {
                    var start=a.source+Vector3.up*(a.height-1.19f)-Vector3.forward*1.1f;
                    rays.Beam(start,Vector3.forward,.19f,-a.height/1.64f,.95f,1.44f,1.68f,
                        new Color(.175f,.123f,.043f,Roll()*6));
                }
                if (motion==RoomAccent.Drift.Wick)
                {
                    var flame = new Color(3.6f,1.13f,.22f);
                    Mote(a.source,flame,(float)motion);
                    Mote(2*a.light-a.source,flame,(float)motion);
                    continue;
                }
                if(motion==RoomAccent.Drift.Apparition)
                {
                    // Like the hallway wisp, all layers follow a common path.
                    // The trailing beads sample successively older positions.
                    float phase=Roll()*90;
                    void Ghost(float lag,float radius,Color c) =>
                        Mote(a.source,c,10+lag*.45f,1,0,phase,radius);
                    Ghost(0,.45f,new Color(.018f,.082f,.13f));
                    Ghost(0,.14f,new Color(.10f,.59f,.87f));
                    Ghost(0,.055f,new Color(2.55f,3f,3.2f));
                    for(int k=1;k<=44;k++)
                    {
                        float u=k/44f;
                        Ghost(u,.068f*(1-.69f*u),new Color(.022f,.18f,.29f)*(1-u));
                    }
                    continue;
                }
                int count = motion switch {
                    RoomAccent.Drift.Drips=>28, RoomAccent.Drift.Slime=>21, RoomAccent.Drift.Pollen=>33,
                    RoomAccent.Drift.Dawn=>38, RoomAccent.Drift.Swarm=>68, RoomAccent.Drift.Blight=>20,
                    RoomAccent.Drift.Ashfall=>71, RoomAccent.Drift.Blood=>13, RoomAccent.Drift.Camp=>16,
                    RoomAccent.Drift.Steel=>14,
                    RoomAccent.Drift.Incense => 23, RoomAccent.Drift.Gnats => 9,
                    RoomAccent.Drift.Cinders => 29, RoomAccent.Drift.Glints => 6, _ => 19 };
                for(int j=0;j<count;j++)
                {
                    Vector3 spread = new Vector3(Roll()-.5f,Roll()-.5f,Roll()-.5f);
                    Color c = a.color.linear;
                    float scale = 1.1f;
                    switch (motion)
                    {
                        case RoomAccent.Drift.Drips:
                            spread=Vector3.Scale(spread,new Vector3(1.16f,0,1.16f));
                            scale=2.75f;c=new Color(.42f,.92f,1.26f);break;
                        case RoomAccent.Drift.Pollen:
                            spread*=2.12f;scale=2.45f;c=new Color(.52f,1.22f,.16f);break;
                        case RoomAccent.Drift.Dawn:
                            spread*=2.15f;scale=2.65f;c=new Color(2.1f,1.51f,.48f);break;
                        case RoomAccent.Drift.Slime:
                            spread=Vector3.Scale(spread,new Vector3(.61f,0,.61f));
                            scale=2.4f;c=new Color(.34f,.69f,.035f);break;
                        case RoomAccent.Drift.Swarm:
                            spread=Vector3.Scale(spread,new Vector3(1.85f,1.22f,1.85f));
                            scale=1.74f;c=new Color(.67f,.62f,.32f);break;
                        case RoomAccent.Drift.Blight:
                            spread*=.34f;scale=2.15f;c=new Color(.83f,.36f,1.32f);break;
                        case RoomAccent.Drift.Blood:
                            spread=Vector3.Scale(spread,new Vector3(1.45f,.14f,1.45f));
                            scale=7.8f;c=new Color(.13f,.002f,.003f);break;
                        case RoomAccent.Drift.Ashfall:
                            spread=Vector3.Scale(spread,new Vector3(2.55f,.12f,2.55f));
                            scale=2.27f;c=j%6==0?new Color(2.9f,.54f,.046f):new Color(.52f,.42f,.33f);break;
                        case RoomAccent.Drift.Steel:
                            spread=Vector3.Scale(spread,new Vector3(1.25f,.8f,1.15f));
                            c=new Color(.62f,.74f,1);scale=1.85f;break;
                        case RoomAccent.Drift.Camp:
                            spread=Vector3.Scale(spread,new Vector3(.45f,.09f,.45f));
                            scale=1.34f;c=new Color(4.2f,1.09f,.072f);break;
                        case RoomAccent.Drift.Steam:
                            spread *= .064f; c = new Color(.066f,.062f,.055f); scale=15; break;
                        case RoomAccent.Drift.Incense:
                            spread *= .052f; c = new Color(.086f,.069f,.095f); scale=17; break;
                        case RoomAccent.Drift.Cinders:
                            spread *= .22f; c = new Color(4,.77f,.073f); scale=1.45f; break;
                        case RoomAccent.Drift.Gnats:
                            spread *= .4f; c *= .46f; scale=.92f; break;
                        case RoomAccent.Drift.Glints:
                            spread *= .65f; c *= 2.15f; scale=1.9f; break;
                        case RoomAccent.Drift.Dust:
                            spread *= 1.36f; c *= .47f; break;
                        default:
                            spread *= .33f; c *= .78f; break;
                    }
                    // Steam shares the curling motion of incense, with its own colour and density.
                    var channel=motion==RoomAccent.Drift.Steam?RoomAccent.Drift.Incense:motion;
                    Mote(a.source+spread,c,(float)channel,scale,motion==RoomAccent.Drift.Drips?a.height:0);
                }
            }

            if (rays.vertices.Count>0)
            {
                shafts = Create("WindowLight", rays.vertices, rays.colors, rays.indices, out var mesh);
                rays.Finish(mesh);
            }
            dust = Create("SuspendedDust",points,tints,triangles,out var cloud);
            cloud.SetUVs(0,uv);
            // Wrapped particles can appear anywhere in the dungeon.
            var grid = dungeon.Generator.Grid;
            var size = new Vector3(grid.Width,grid.Height,grid.Depth)*dungeon.cellSize;
            cloud.bounds = new Bounds(dungeon.transform.position+size*.5f,size+Vector3.one*12);
            cloud.UploadMeshData(true);
        }

        MeshRenderer Create(string shaderName,List<Vector3> points,List<Color> colors,List<int> indices,out Mesh mesh)
        {
            var go = new GameObject(shaderName);
            go.transform.SetParent(transform,true);
            mesh = new Mesh { name = shaderName };
            if (points.Count>65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(Resources.Load<Shader>(shaderName));
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.allowOcclusionWhenDynamic = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.enabled = false;
            return r;
        }

        void Draw(Camera cam)
        {
            if (shafts)
            {
                shafts.enabled = settings.shaftStrength>0 && cam.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                    && data.requiresDepthTexture;
                shafts.sharedMaterial.SetFloat(Strength,settings.shaftStrength);
            }
            if (!dust) return;
            dust.enabled = settings.dustStrength>0;
            if (!dust.enabled) return;
            if (!player) player = cam.GetComponentInParent<PlayerTorch>();
            var light = player ? player.torchLight : null;
            Vector4 glow = Vector4.zero;
            if (light && light.isActiveAndEnabled)
            {
                glow = light.transform.position;
                glow.w = Mathf.Clamp01(light.intensity/6);
            }
            dust.sharedMaterial.SetVector(Torch,glow);
            dust.sharedMaterial.SetFloat(Strength,settings.dustStrength);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam && RenderSettings.fog) Draw(cam);
            else Hide();
        }

        void Hide()
        {
            if (shafts) shafts.enabled = false;
            if (dust) dust.enabled = false;
        }
        void OnDisable() => Hide();

        void OnDestroy()
        {
            Release(shafts);
            Release(dust);
        }

        static void Release(MeshRenderer r)
        {
            if (!r) return;
            Destroy(r.sharedMaterial);
            Destroy(r.GetComponent<MeshFilter>().sharedMesh);
        }
    }
}
