using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    public sealed partial class CreatureWear
    {
        // The original scapulae are separate islands. The two Tripo meshes have
        // continuous shells. Leave an inset under the torn-off outer surface.
        sealed class Section
        {
            public Mesh remaining;
            public int[] fragment;
        }
        static readonly Dictionary<Mesh,Section> Parts=new();
        // BakeMesh and GetVertices run synchronously on Unity's main thread.
        // Copy just the selected triangles into a new, independently owned chip.
        static readonly List<Vector3> posePoints=new(), poseNormals=new(), chipPoints=new(), chipNormals=new();
        static readonly List<Vector2> poseUV=new(), chipUV=new();
        static readonly List<int> chipFaces=new();
        SkinnedMeshRenderer brokenBody;
        Mesh intact;
        int pieces;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSections(){Parts.Clear();ResetBones();}

        internal Mesh FallenSkin(Mesh source)
        {
            if(lost!=0 && source && anatomy!=null)return anatomy.Skin(source,lost);
            if(!source || !source.isReadable || !intact || intact.name!="Skeleton_Wrists")return source;
            for(int i=0;i<pieces;i++)
            {
                var section=Split(source,true,i==0?-1:1);
                if(section==null)break;
                source=section.remaining;
            }
            return source;
        }

        // Pay the one-time connectivity cost during population, not on impact.
        // Each mesh has just two successive damage states shared by every instance.
        internal static void Prepare(Mesh source)
        {
            if(!source || !source.isReadable || source.subMeshCount!=1 || Parts.ContainsKey(source))return;
            bool original=source.name is "Skeleton_Wrists" or "Skeleton_Separated";
            if(!original && source.name!="ArmoredSkeleton" && source.name!="ShrineSkeleton")return;
            var left=Split(source,original,-1);
            if(left==null)return;
            var right=Split(left.remaining,original,1);
            int count=Mathf.Max(left.fragment.Length,right?.fragment.Length??0);
            if(posePoints.Capacity<source.vertexCount)
            {
                posePoints.Capacity=poseNormals.Capacity=poseUV.Capacity=source.vertexCount;
            }
            if(chipPoints.Capacity<count)
            {
                chipPoints.Capacity=chipNormals.Capacity=chipUV.Capacity=count;
                chipFaces.Capacity=count*2;
            }
        }

        static Section Split(Mesh source,bool original,int side)
        {
            if(Parts.TryGetValue(source,out var known))return known;
            var verts=source.vertices;
            var indices=source.triangles;
            var keep=new List<int>(indices.Length);
            var drop=new List<int>();
            // These meshes share the same T-pose in centimetre-scaled FBX space.
            var center=new Vector3(side*.00232f,.00048f,.01625f);
            var owner=new bool[verts.Length];
            if(original)
            {
                // Weld only UV seams, then flood the verified scapula component.
                var roots=new int[verts.Length];
                int Root(int v)
                {
                    while(roots[v]!=v){roots[v]=roots[roots[v]];v=roots[v];}
                    return v;
                }
                var map=new Dictionary<Vector3Int,int>(verts.Length);
                float quantize=100000/source.bounds.size.magnitude;
                for(int i=0;i<verts.Length;i++)
                {
                    var key=Vector3Int.RoundToInt(verts[i]*quantize);
                    if(!map.TryGetValue(key,out int id))map[key]=id=i;
                    roots[i]=id;
                }
                for(int i=0;i<indices.Length;i+=3)
                {
                    int parent=Root(indices[i]);
                    roots[Root(indices[i+1])]=parent;
                    roots[Root(indices[i+2])]=parent;
                }
                int seed=side<0?6524:8932;
                if(seed>=verts.Length)return null;
                int group=Root(seed),n=0;
                for(int i=0;i<verts.Length;i++)if(Root(i)==group){owner[i]=true;n++;}
                if(n<350 || n>600)return null;
            }
            else
            {
                for(int i=0;i<verts.Length;i++)
                {
                    var offset=verts[i]-center;
                    float r=Vector3.Scale(offset,new Vector3(1,.56f,1.28f)).magnitude;
                    float depth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.00156f,.0006f,r));
                    owner[i]=r<.00122f && verts[i].z>center.z-.00014f;
                    if(verts[i].z>center.z-.00058f)
                        verts[i].z-=depth*Mathf.Min(.00043f,(verts[i].z-center.z+.00058f)*.39f);
                }
            }
            for(int i=0;i<indices.Length;i+=3)
            {
                bool shed=owner[indices[i]] && owner[indices[i+1]] && owner[indices[i+2]];
                for(int j=0;j<3;j++)
                {
                    if(shed)drop.Add(indices[i+j]);
                    if(!original || !shed)keep.Add(indices[i+j]);
                }
            }
            if(drop.Count==0)return null;
            var mesh=Object.Instantiate(source);
            if(original)mesh.SetTriangles(keep,0,false);
            else mesh.vertices=verts;
            mesh.name=source.name+" chipped";
            return Parts[source]=new Section{remaining=mesh,fragment=drop.ToArray()};
        }

        void BreakSection(int band,DamageInfo hit)
        {
            if(band<3)return;
            if(!brokenBody)
            {
                var breakup=GetComponent<SkeletonBreakup>();
                if(!breakup || !breakup.body)return;
                brokenBody=breakup.body;
                intact=brokenBody.sharedMesh;
            }
            if(!intact || !intact.isReadable || intact.subMeshCount!=1)return;
            bool original=intact.name=="Skeleton_Wrists";
            if(!original && intact.name!="ArmoredSkeleton" && intact.name!="ShrineSkeleton")return;
            while(pieces<band-2)
            {
                var cut=Split(brokenBody.sharedMesh,original,pieces==0?-1:1);
                if(cut==null)return;
                if(brokenBody.isVisible && !AudioCull.TooFar(transform,12))
                    Eject(cut.fragment,hit.direction);
                brokenBody.sharedMesh=cut.remaining;
                pieces++;
            }
        }

        GameObject Eject(int[] indices,Vector3 direction,SkinnedMeshRenderer skin=null,Transform carriedBy=null)
        {
            if(!skin)skin=brokenBody;
            if(indices.Length==0 || !skin)return null;
            var pose=new Mesh();
            skin.BakeMesh(pose,false);
            pose.GetVertices(posePoints);
            pose.GetNormals(poseNormals);
            pose.GetUVs(0,poseUV);
            Destroy(pose);
            if(poseNormals.Count!=posePoints.Count || poseUV.Count!=posePoints.Count)return null;
            chipPoints.Clear();
            chipNormals.Clear();
            chipUV.Clear();
            chipFaces.Clear();
            var center=Vector3.zero;
            var tr=skin.transform;
            // BakeMesh(false) has already removed the renderer scale. Reapplying
            // the FBX's 100x import scale sends the loose bones outside the room.
            var toWorld=Matrix4x4.TRS(tr.position,tr.rotation,Vector3.one);
            for(int j=0;j<indices.Length;j++)
            {
                int v=indices[j];
                var point=toWorld.MultiplyPoint3x4(posePoints[v]);
                center+=point;
                chipPoints.Add(point);
                chipUV.Add(poseUV[v]);
                chipNormals.Add(tr.TransformDirection(poseNormals[v]));
                chipFaces.Add(j);
            }
            // Only the torn shell needs a back face. Duplicating closed bones
            // lets the inverted-hull outline cover their entire surface.
            if(anatomy==null)
                for(int j=indices.Length-1;j>=0;j--)chipFaces.Add(j);
            center/=indices.Length;
            for(int i=0;i<chipPoints.Count;i++)chipPoints[i]-=center;
            var chip=new Mesh{name="Dislodged fragment"};
            chip.SetVertices(chipPoints);
            chip.SetNormals(chipNormals);
            chip.SetUVs(0,chipUV);
            chip.SetTriangles(chipFaces,0);
            chip.RecalculateTangents();
            var go=new GameObject("Fallen fragment"){layer=LayerMask.NameToLayer("Ignore Raycast")};
            go.transform.SetParent(transform.parent,true);
            go.transform.position=center;
            go.AddComponent<MeshFilter>().sharedMesh=chip;
            go.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
            go.AddComponent<FallenFragment>().mesh=chip;
            var box=go.AddComponent<BoxCollider>();
            box.center=chip.bounds.center;
            box.size=Vector3.Max(chip.bounds.size*(anatomy==null?.65f:.9f),Vector3.one*.035f);
            box.excludeLayers=LayerMask.GetMask("Player","NPC","Projectile","Ignore Raycast");
            if(carriedBy)
            {
                go.transform.SetParent(carriedBy,true);
                return go;
            }
            var rb=go.AddComponent<Rigidbody>();
            rb.mass=.28f;
            rb.linearVelocity=direction.normalized*.75f+Vector3.up*.58f+transform.right*(pieces==0?-1:1);
            rb.angularVelocity=transform.forward*6;
            go.AddComponent<DebrisCleanup>().lifetime=9;
            return go;
        }
    }

    sealed class FallenFragment:MonoBehaviour
    {
        internal Mesh mesh;
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
