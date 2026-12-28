using UnityEngine;
using System.Collections.Generic;
using H = DungeonGen.RegionDefinition.Habitat;

namespace DungeonGen
{
    // One floor mesh per site. Keep visible residue on validated room floor.
    internal sealed class RegionalEffects : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal Vector3 Focus {get; private set;}
#endif
        Mesh marks;
        Material material;
        readonly List<(Transform t,Vector3 at,float phase)> candles=new();
        Transform camp;
        Light glow;
        float seed;

        internal static HeldTorchFire Flame(Transform parent,Vector3 local,float height,float radius)
        {
            var g=new GameObject("Fire");
            g.SetActive(false);
            g.transform.SetParent(parent,false);
            g.transform.localPosition=local;
            var f=g.AddComponent<HeldTorchFire>();
            f.worldFire=true;
            f.fire=Resources.Load<Material>("CombatProps/WorldFire");
            f.radius=radius;f.height=height;
            f.sparksPerSecond=height>.5f?10:5;
            g.SetActive(true);
            return f;
        }

        internal static void Build(Transform root,RegionSite site,List<Vector3Int> cells,
            List<Vector3> placed,float size,float height,bool stew)
        {
            var h=site.Definition.habitat;
            if(!Application.isPlaying || cells.Count==0 ||
                h is not (H.Slime or H.Desecration or H.Haunted or H.Corruption or H.Occupation))return;
            var g=new GameObject("Region "+h);
            g.transform.SetParent(root,false);
            var fx=g.AddComponent<RegionalEffects>();
            var stream=new HashStream(site.Cell,17313);
            float Roll()=>stream.Next01();
            fx.seed=Roll()*27;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            fx.Focus=placed.Count>0 && h!=H.Haunted ? placed[0] :
                root.position+((Vector3)cells[0]+new Vector3(.5f,0,.5f))*size;
#endif
            if(h==H.Occupation)
            {
                if(placed.Count==0){Destroy(g);return;}
                fx.camp=new GameObject("Cooking fire").transform;
                // HeldTorchFire binds the gameplay camera in Awake. A streamed room
                // can be built before a camera exists, so wake the volume on approach.
                fx.camp.gameObject.SetActive(false);
                fx.camp.SetParent(g.transform,false);
                fx.camp.position=placed[0]+Vector3.up*.21f;
                for(int i=0;i<4;i++)
                {
                    var offset=Quaternion.Euler(0,90*i+17,0)*Vector3.forward*(stew?.237f:.13f);
                    Flame(fx.camp,offset,(stew?.38f:.51f)+.12f*Roll(),.136f);
                }
                fx.glow=fx.camp.gameObject.AddComponent<Light>();
                fx.glow.transform.position+=Vector3.up*.035f;
                fx.glow.range=5.4f;
                fx.glow.color=new Color(1,.39f,.106f);
                return;
            }
            if(h==H.Corruption)
            {
                var prefab=site.Definition.floatingCandle;
                if(!prefab){Destroy(g);return;}
                for(int i=0;i<Mathf.Min(placed.Count,5);i++)
                for(int n=0;n<3;n++)
                {
                    float angle=Roll()*44+n*120;
                    var t=Instantiate(prefab,g.transform).transform;
                    var offset=Quaternion.Euler(0,angle,0)*Vector3.forward*(.32f+Roll()*.24f);
                    t.localScale*=.62f+Roll()*.79f;
                    t.position=placed[i]+offset+Vector3.up*Mathf.Min(height-.91f,.69f+.46f*n+.31f*Roll());
                    t.rotation=Quaternion.Euler(0,angle,0);
                    fx.candles.Add((t,t.position,Roll()*15));
                }
                return;
            }
            var shader=Resources.Load<Shader>("RegionPools");
            if(!shader){Destroy(g);return;}
            // DungeonRendererCulling samples the transform, not the mesh bounds.
            // Give each floor mesh its own origin inside its room.
            var origin=((Vector3)site.Cell+new Vector3(.5f,0,.5f))*size;
            g.transform.localPosition=origin;
            var positions=new List<Vector3>();
            var uv=new List<Vector4>();
            var indices=new List<int>();
            float mode=h==H.Haunted?2:h==H.Slime?1:0;
            void Patch(Vector3 p,float radius,float angle,float width=1)
            {
                var rotation=Quaternion.Euler(0,angle,0);
                var seed=Roll()*53;
                int start=positions.Count;
                for(int j=0;j<4;j++){
                    float x=(j&1)==0?-1:1,z=(j&2)==0?-1:1;
                    positions.Add(p-origin+rotation*new Vector3(x*radius*width,.075f+.004f*Mathf.Repeat(seed,1),z*radius));
                    uv.Add(new Vector4(x,z,seed,mode));
                }
                indices.Add(start);indices.Add(start+2);indices.Add(start+1);
                indices.Add(start+1);indices.Add(start+2);indices.Add(start+3);
            }
            if(h==H.Slime)
            {
                // Start at the seed's irregularly spaced bubble vents. The grid
                // constrains the footprint, never the direction of travel.
                foreach(var vent in placed)Trail(vent-root.position);
            }
            else
            {
                if(h==H.Desecration)
                    foreach(var p in placed)Patch(p-root.position,.82f+.32f*Roll(),Roll()*360);
                int nPatches=Mathf.Min(cells.Count,h==H.Haunted?13:3);
                for(int i=0;i<nPatches;i++)
                {
                    var p=((Vector3)cells[i]+new Vector3(.5f,0,.5f))*size;
                    float r=h==H.Haunted?size*.485f:(.59f+Roll()*.45f);
                    float space=size*.49f-r;
                    p+=new Vector3(Roll()*2-1,0,Roll()*2-1)*space;
                    Patch(p,r,Roll()*360);
                }
            }

            // The shader fades to zero at unit radius. A square enclosing that
            // circle also covers every rotation of a narrower streak.
            bool Supported(Vector3 p,float radius)
            {
                for(int x=Mathf.FloorToInt((p.x-radius)/size);x<=Mathf.FloorToInt((p.x+radius)/size);x++)
                for(int z=Mathf.FloorToInt((p.z-radius)/size);z<=Mathf.FloorToInt((p.z+radius)/size);z++)
                    if(!cells.Contains(new Vector3Int(x,cells[0].y,z)))return false;
                return true;
            }

            void Trail(Vector3 p)
            {
                float angle=Roll()*360;
                float radius=size*(.33f+.16f*Roll());
                while(!Supported(p,radius))
                {
                    radius*=.79f;
                    if(radius<.25f)return;
                }
                Patch(p,radius,angle,.63f+.34f*Roll());

                int steps=2+stream.Next()%5;
                for(int step=0;step<steps;step++)
                {
                    float t=(step+1f)/steps;
                    float next=size*Mathf.Lerp(.37f,.16f,t)*(.82f+.32f*Roll());
                    float stride=(radius+next)*(.48f+.2f*Roll());
                    float heading=angle+Roll()*78-39;
                    Vector3 end=p+Quaternion.Euler(0,heading,0)*Vector3.forward*stride;
                    if(!Supported(end,next))
                    {
                        // Turn away from a wall, stair or pit. End the trail in a tight corner.
                        heading+=Roll()<.5f?-108:108;
                        end=p+Quaternion.Euler(0,heading,0)*Vector3.forward*stride;
                        if(!Supported(end,next))break;
                    }
                    Patch(end,next,heading,.28f+.35f*Roll());
                    p=end;
                    angle=heading;
                    radius=next;
                }
            }
            fx.marks=new Mesh{name="Regional floor pools"};
            fx.marks.SetVertices(positions);
            fx.marks.SetUVs(0,uv);
            fx.marks.SetTriangles(indices,0);
            fx.marks.UploadMeshData(true);
            fx.material=new Material(shader);
            g.AddComponent<MeshFilter>().sharedMesh=fx.marks;
            var mr=g.AddComponent<MeshRenderer>();
            mr.sharedMaterial=fx.material;
            mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            fx.enabled=false;
        }
        void Update()
        {
            float now=Time.time;
            if(camp)
            {
                var camera=Camera.main;
                bool near=camera && (camera.transform.position-camp.position).sqrMagnitude<19*19;
                if(camp.gameObject.activeSelf!=near)camp.gameObject.SetActive(near);
                if(near)glow.intensity=5.7f+Mathf.Sin(seed+now*12.3f)+.6f*Mathf.Sin(now*17);
            }
            foreach(var (t,at,phase) in candles)
                t.position=at+Vector3.up*(.12f*Mathf.Sin(now*(.85f+.22f*Mathf.Cos(phase))+phase)+.035f*Mathf.Cos(now*.51f+phase));
        }
        void OnDestroy()
        {
            if(marks)Destroy(marks);
            if(material)Destroy(material);
        }
    }
}
