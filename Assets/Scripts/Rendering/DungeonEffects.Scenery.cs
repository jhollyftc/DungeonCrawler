using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        // Anchor each cut to its collider so moving furniture takes its marks
        // with it. One batched mesh bounds both memory and draw calls.
        struct Scar
        {
            public Collider owner;
            public Vector3 center, normal, along;
            public float until, length, depth, seed;
            public SurfaceType material;
        }

        readonly Scar[] scars = new Scar[48];
        int nextScar;
        Mesh scarMesh;
        Material scarMaterial;
        MeshRenderer scarRenderer;
        readonly List<Vector3> corners = new(384);
        readonly List<Vector4> centers = new(384), axes = new(384), widths = new(384);
        readonly List<int> faces = new(1728);
        static readonly int[] boxFaces = {
            0,2,3, 0,3,1, 4,5,7, 4,7,6, 0,4,6, 0,6,2,
            1,3,7, 1,7,5, 0,1,5, 0,5,4, 2,6,7, 2,7,3
        };

        void StrikeScenery(RaycastHit hit, SurfaceType surface, Vector3 cut, float damage, Health prop)
        {
            if (!material || (hit.point-eye).sqrMagnitude>196) return;
            var n=hit.normal.normalized;
            var p=hit.point+n*.023f;
            bool broken=prop && prop.IsDead;
            bool wood=surface==SurfaceType.Wood;
            float force=InverseLerp(4,20,damage);
            var edge=Vector3.ProjectOnPlane(cut,n);
            if (edge.sqrMagnitude<.06f) edge=Vector3.ProjectOnPlane(Y,n);
            if (edge.sqrMagnitude<.01f) edge=Vector3.right;
            edge=Quaternion.AngleAxis((Sample()-.5f)*24,n)*edge.normalized;

            if (surface!=SurfaceType.Metal)
            {
                // Sample the floor once per burst. Throw chips out of the
                // surface, keeping the sweep's tangential movement.
                var probe=p+n*.16f+Y*.07f;
                float floor=Physics.Raycast(probe,Vector3.down,out var ground,4,1,QueryTriggerInteraction.Ignore)
                    ? Min(p.y,ground.point.y) : p.y-3;
                var direction=(n*.85f+edge*.62f).normalized;
                int count=broken ? 32 : RoundToInt(10+12*force);
                Spray(wood ? Matter.Splinter : Matter.Stone,p,floor,direction,count,
                    (wood ? .96f : .73f)+.43f*force,0);
                for(int j=1;j<=count;j++)
                {
                    ref var f=ref fragments[(cursor+fragments.Length-j)%fragments.Length];
                    f.velocity+=n*Max(0,.42f-Vector3.Dot(f.velocity,n));
                    f.origin+=edge*((Sample()-.5f)*.12f);
                    f.bounce=(f.velocity.y+Sqrt(f.velocity.y*f.velocity.y+19.62f*Max(0,p.y-floor)))/9.81f;
                    f.lifetime=.85f+Sample()*.65f;
                }
                if(broken || n.y<.62f)Spray(Matter.Dust,p+n*.06f,floor,n,broken ? 17 : 9,.58f+.46f*force,.02f);
                if (surface==SurfaceType.Stone)
                    Impact(surface,p,-n,DamageOutcome.None,null);
            }
            if (broken || !hit.collider || !hit.collider.enabled) return;
            if (!scarRenderer) CreateScars();
            var t=hit.collider.transform;
            var center=t.InverseTransformPoint(hit.point);
            float depth=.42f+.34f*force;
            if (prop) depth=Max(depth,1-prop.Health01);
            // Deepen a repeated cut without stacking nearly coplanar marks.
            for(int i=0;i<scars.Length;i++)
            {
                ref var old=ref scars[i];
                if (old.owner!=hit.collider || old.until<=Time.time ||
                    (t.TransformPoint(old.center)-hit.point).sqrMagnitude>.0036f ||
                    Abs(Vector3.Dot(t.TransformDirection(old.along),edge))<.82f) continue;
                old.depth=Min(1,Max(depth,old.depth+.21f));
                old.length=Min(.275f,old.length+.032f);
                old.until=Time.time+65;
                return;
            }
            scars[nextScar]=new Scar { owner=hit.collider, center=center, normal=t.InverseTransformDirection(n),
                along=t.InverseTransformDirection(edge), material=surface, seed=Sample()*91,
                depth=depth, length=(wood ? .148f : .112f)+.087f*force, until=Time.time+65 };
            nextScar=(nextScar+1)%scars.Length;
        }

        void CreateScars()
        {
            var child=new GameObject("Impact marks");
            child.transform.SetParent(transform,true);
            scarMesh=new Mesh { name="Surface damage volumes" };
            scarMesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh=scarMesh;
            scarMaterial=new Material(Resources.Load<Shader>("ImpactMarks"));
            scarRenderer=child.AddComponent<MeshRenderer>();
            scarRenderer.sharedMaterial=scarMaterial;
            scarRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            scarRenderer.receiveShadows=false;
            scarRenderer.allowOcclusionWhenDynamic=false;
        }

        void DrawScars(float now)
        {
            if (!scarRenderer) return;
            corners.Clear(); centers.Clear(); axes.Clear(); widths.Clear(); faces.Clear();
            foreach (var s in scars)
            {
                if (!s.owner || !s.owner.enabled || s.until<=now || !s.owner.gameObject.activeInHierarchy) continue;
                var t=s.owner.transform;
                var p=t.TransformPoint(s.center);
                var n=t.TransformDirection(s.normal);
                if ((eye-p).sqrMagnitude>100 || Vector3.Dot(eye-p,n)<=0 ||
                    !GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*.65f))) continue;
                var a=t.TransformDirection(s.along);
                var b=Vector3.Cross(n,a);
                float w=s.length*(.31f+.22f*s.depth);
                float z=s.material==SurfaceType.Stone ? .135f : .064f;
                int first=corners.Count;
                for(int i=0;i<8;i++)
                {
                    corners.Add(p+a*((i&1)==0?-s.length:s.length)+b*((i&2)==0?-w:w)+n*((i&4)==0?-z:z));
                    centers.Add(new Vector4(p.x,p.y,p.z,s.seed));
                    var u=a/s.length; var v=b/w;
                    axes.Add(new Vector4(u.x,u.y,u.z,s.depth*Clamp01((s.until-now)*.5f)));
                    widths.Add(new Vector4(v.x,v.y,v.z,(float)s.material));
                }
                foreach(int index in boxFaces)faces.Add(first+index);
            }
            scarRenderer.enabled=corners.Count!=0;
            if (!scarRenderer.enabled) return;
            scarMesh.Clear();
            scarMesh.SetVertices(corners);
            scarMesh.SetUVs(0,centers); scarMesh.SetUVs(1,axes); scarMesh.SetUVs(2,widths);
            scarMesh.SetTriangles(faces,0);
        }
    }
}