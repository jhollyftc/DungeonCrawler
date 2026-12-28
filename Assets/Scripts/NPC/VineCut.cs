using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    // Bake once at the strike frame. Clip crossed triangles on both sides of
    // the same plane, retaining the skin's UVs and the deformed surface normals.
    public sealed class VineCut : MonoBehaviour
    {
        Mesh piece;
        System.Collections.IEnumerator Wither()
        {
            var r=GetComponent<MeshRenderer>();
            var props=new MaterialPropertyBlock();
            for(int i=1;i<=28 && r;i++)
            {
                r.GetPropertyBlock(props);
                props.SetVector("_Wear",new Vector4(7,i/28f,0,0));
                r.SetPropertyBlock(props);
                yield return new WaitForSeconds(.24f);
            }
        }
        void OnDestroy(){if(piece)Destroy(piece);}

        // Cache the chain before the live plant is removed. Bend short sections
        // around the pinned root, letting excess length trail along the floor.
        System.Collections.IEnumerator Droop(Transform[] chain,int end,float floor,Vector3 blow)
        {
            var path=new Vector3[end+1];
            var points=piece.vertices;
            var normals=piece.normals;
            var segment=new int[points.Length];
            var lengths=new float[end];
            var bend=new Quaternion[end];
            var curve=new Vector3[end+1];
            for(int i=0;i<=end;i++)path[i]=transform.InverseTransformPoint(chain[i].position);
            for(int i=0;i<end;i++)lengths[i]=Vector3.Distance(path[i+1],path[i]);
            for(int v=0;v<points.Length;v++){
                float best=float.PositiveInfinity;
                for(int i=0;i<end;i++){
                    var delta=points[v]-path[i];
                    var axis=path[i+1]-path[i];
                    float d=(delta-axis*Mathf.Clamp01(Vector3.Dot(delta,axis)/Mathf.Max(.000001f,axis.sqrMagnitude))).sqrMagnitude;
                    if(d<best){best=d;segment[v]=i;}
                }
            }
            var forward=Vector3.ProjectOnPlane(path[1]-path[0],Vector3.up).normalized;
            var side=Vector3.Cross(Vector3.up,forward);
            if(Vector3.Dot(side,blow)<0)side=-side;
            float bottom=floor+.105f-transform.position.y;
            var pos=new Vector3[points.Length];
            var nrm=new Vector3[points.Length];
            curve[0]=path[0];
            for(float time=0;;time+=Time.deltaTime){
                for(int i=0;i<end;i++){
                    float u=(float)i/end;
                    float t=Mathf.Max(0,time-.18f*u);
                    float fall=Mathf.SmoothStep(0,1,t/.52f);
                    float sway=Mathf.Sin(t*11)*Mathf.Exp(-3*t)*Mathf.Clamp01(1.35f-time);
                    var hang=Vector3.down+forward*(.045f+1.65f*Mathf.Exp(-19*u)+.22f*sway)
                             +side*(.08f+.48f*sway+.09f*Mathf.Sin(u*6));
                    var original=path[i+1]-path[i];
                    var delta=Vector3.Slerp(original.normalized,hang.normalized,fall).normalized*lengths[i];
                    if(curve[i].y+delta.y<bottom && fall>0){
                        float y=Mathf.Clamp(bottom-curve[i].y,-lengths[i],0);
                        delta=(side+forward*.23f).normalized*Mathf.Sqrt(Mathf.Max(0,lengths[i]*lengths[i]-y*y))+Vector3.up*y;
                    }
                    curve[i+1]=curve[i]+delta;
                    bend[i]=Quaternion.FromToRotation(original,delta);
                }
                for(int v=0;v<points.Length;v++){
                    int i=segment[v];
                    var axis=path[i+1]-path[i];
                    float f=Mathf.Clamp01(Vector3.Dot(points[v]-path[i],axis)/Mathf.Max(.000001f,axis.sqrMagnitude));
                    var rot=f<.5f?Quaternion.Slerp(bend[Mathf.Max(0,i-1)],bend[i],f+.5f)
                                 :Quaternion.Slerp(bend[i],bend[Mathf.Min(end-1,i+1)],f-.5f);
                    pos[v]=Vector3.Lerp(curve[i],curve[i+1],f)+rot*(points[v]-Vector3.Lerp(path[i],path[i+1],f));
                    nrm[v]=rot*normals[v];
                }
                piece.vertices=pos;piece.normals=nrm;piece.RecalculateBounds();
                if(time>=1.35f)yield break;
                yield return null;
            }
        }

        struct Vertex
        {
            internal Vector3 p,n;
            internal Vector2 uv;
            internal float d;
            internal Vertex Cross(Vertex b)
            {
                float t=d/(d-b.d);
                return new Vertex{p=Vector3.Lerp(p,b.p,t),n=Vector3.Lerp(n,b.n,t).normalized,uv=Vector2.Lerp(uv,b.uv,t)};
            }
        }
        internal static void Split(SkinnedMeshRenderer skin,Plane plane,Transform[] chain,int end,float floor,Vector3 blow,Transform parent,Transform player)
        {
            // The imported armature has a separate FBX unit transform. Work
            // directly in world space so the mesh scale is applied only once.
            var anchor=chain[0].position;
            var baked=skin.sharedMesh;
            var frames=baked.bindposes;
            var bones=skin.bones;
            var weights=baked.boneWeights;
            for(int i=0;i<frames.Length;i++)frames[i]=bones[i].localToWorldMatrix*frames[i];
            var indices=baked.triangles;
            var xyz=baked.vertices;
            var uv=baked.uv;
            var normal=baked.normals;
            var points=new Vertex[xyz.Length];
            for(int i=0;i<xyz.Length;i++)
            {
                var w=weights[i];
                Vector3 p=default,n=default;
                void Skin(int index,float weight)
                {
                    if(weight<=0)return;
                    p+=frames[index].MultiplyPoint3x4(xyz[i])*weight;
                    n+=frames[index].MultiplyVector(normal[i])*weight;
                }
                Skin(w.boneIndex0,w.weight0);Skin(w.boneIndex1,w.weight1);
                Skin(w.boneIndex2,w.weight2);Skin(w.boneIndex3,w.weight3);
                points[i]=new Vertex{p=p,n=n.normalized,uv=uv[i],d=plane.GetDistanceToPoint(p)};
            }
            for(int side=-1;side<=1;side+=2)
            {
                var verts=new List<Vector3>(xyz.Length);
                var normals=new List<Vector3>(xyz.Length);
                var coords=new List<Vector2>(xyz.Length);
                var triangles=new List<int>(indices.Length);
                var remap=new int[xyz.Length];
                int Add(Vertex v)
                {
                    verts.Add(v.p);normals.Add(v.n);coords.Add(v.uv);
                    return verts.Count-1;
                }
                int At(int id)
                {
                    if(remap[id]==0)remap[id]=Add(points[id])+1;
                    return remap[id]-1;
                }
                var polygon=new int[4];
                var rim=new List<Vertex>();
                for(int i=0;i<indices.Length;i+=3)
                {
                    int count=0;
                    for(int j=0;j<3;j++)
                    {
                        int k=indices[i+j];
                        var a=points[k];var b=points[indices[i+(j+1)%3]];
                        bool inside=a.d*side>=0;
                        if(inside)polygon[count++]=At(k);
                        if(inside==(b.d*side>=0))continue;
                        var cut=a.Cross(b);
                        polygon[count++]=Add(cut);
                        rim.Add(cut);
                    }
                    for(int j=2;j<count;j++)
                    {
                        triangles.Add(polygon[0]);triangles.Add(polygon[j-1]);triangles.Add(polygon[j]);
                    }
                }
                if(verts.Count<3)continue;
                if(rim.Count>1)
                {
                    Vector3 center=Vector3.zero;
                    foreach(var v in rim)center+=v.p;
                    center/=rim.Count;
                    Vector3 n=-side*plane.normal;
                    int cap=Add(new Vertex{p=center,n=n,uv=rim[0].uv});
                    for(int i=1;i<rim.Count;i+=2)
                    {
                        var a=rim[i-1];var b=rim[i];
                        if(Vector3.Dot(Vector3.Cross(a.p-center,b.p-center),n)<0)(a,b)=(b,a);
                        a.n=b.n=n;
                        triangles.Add(cap);triangles.Add(Add(a));triangles.Add(Add(b));
                    }
                }
                Bounds bounds=new(verts[0],Vector3.zero);
                foreach(var v in verts)bounds.Encapsulate(v);
                for(int i=0;i<verts.Count;i++)verts[i]-=bounds.center;
                var mesh=new Mesh{name="Severed vine"};
                mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,coords);mesh.SetTriangles(triangles,0);
                var go=new GameObject("Severed vine"){layer=LayerMask.NameToLayer("Ignore Raycast")};
                go.transform.SetParent(parent,false);
                go.transform.position=bounds.center;
                go.AddComponent<VineCut>().piece=mesh;
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
                // Leave the capped root on the wall, with no collider across the opening.
                if((side>0)==plane.GetSide(anchor)){
                    go.name="Vine stump";
                    var stump=go.GetComponent<VineCut>();
                    stump.StartCoroutine(stump.Wither());
                    stump.StartCoroutine(stump.Droop(chain,end,floor,blow));
                    continue;
                }
                var box=go.AddComponent<BoxCollider>();
                if(player && player.TryGetComponent<CharacterController>(out var cc))Physics.IgnoreCollision(box,cc);
                box.size=Vector3.Max(Vector3.Scale(bounds.size,new Vector3(.77f,.42f,.77f)),Vector3.one*.09f);
                foreach(var other in Physics.OverlapBox(bounds.center,bounds.extents,Quaternion.identity,
                    LayerMask.GetMask("Player","NPC","Props","Ignore Raycast"),QueryTriggerInteraction.Ignore))
                    if(other!=box)Physics.IgnoreCollision(box,other);
                var body=go.AddComponent<Rigidbody>();
                body.mass=.45f;
                body.linearVelocity=blow.normalized*.84f+side*plane.normal*.27f;
                body.angularVelocity=Vector3.Cross(plane.normal,Vector3.up)*side*2.6f;
                Destroy(go,12);
            }
        }
    }
}
