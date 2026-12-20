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

        FogSettings settings;
        MeshRenderer shafts, dust;
        PlayerTorch player;

        internal void Build(DungeonVisualizer dungeon, GameObject sconces)
        {
            settings = dungeon.fog;
            var random = new System.Random(dungeon.Generator.DecorSalt(47313));
            float Roll() => (float)random.NextDouble();
            var vertices = new List<Vector3>();
            var sources = new List<Vector3>();
            var axes = new List<Vector4>();
            var extents = new List<Vector4>();
            var colors = new List<Color>();
            var indices = new List<int>();
            var points = new List<Vector3>();
            var uv = new List<Vector4>();
            var tints = new List<Color>();
            var triangles = new List<int>();
            void Mote(Vector3 center, Color tint, float mode=1)
            {
                int n = points.Count;
                float phase = Roll()*90;
                float radius = Mathf.Lerp(.004f,.016f,Roll()*Roll());
                tint.a = mode; // 0 wraps around the viewer, 1 drifts, 2 rises as ash.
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
                const float slope = -.68f, lean = .23f;
                Vector3 direction = forward + right*lean + Vector3.up*slope;
                float length = 5.9f;
                if (Physics.Raycast(start,direction,out var hit,length*direction.magnitude,
                    solid,QueryTriggerInteraction.Ignore))
                    length = hit.distance/direction.magnitude;
                if (length < .7f) continue;
                Color hue = site.kind.Contains("Dragon") ? new Color(.31f,.76f,1) :
                    site.kind.Contains("Priest") ? new Color(1,.64f,.28f) :
                    site.kind.Contains("Knight") ? new Color(.54f,.42f,.96f) : new Color(.46f,.58f,1);
                Color light = hue * (.043f+.04f*Roll());
                light.a = Roll()*6.28f;
                const float width = .8f, height = 1.42f;
                int first = vertices.Count;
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

            if (vertices.Count>0)
            {
                shafts = Create("WindowLight", vertices, colors, indices, out var mesh);
                mesh.SetUVs(0,sources);
                mesh.SetUVs(1,axes);
                mesh.SetUVs(2,extents);
                mesh.UploadMeshData(true);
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