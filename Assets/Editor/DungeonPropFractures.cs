using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using DungeonGen;

// Rebuild only these authored variants. Slice original triangles in the editor
// so the shards retain the actual model's silhouette, material, UVs and scale.
public static class DungeonPropFractures
{
    const string Folder="Assets/Art/PropFragments";
    struct Vertex
    {
        public Vector3 p,n;
        public Vector2 uv;
        public static Vertex Between(Vertex a,Vertex b,float t)=>new Vertex {
            p=Vector3.Lerp(a.p,b.p,t), n=Vector3.Lerp(a.n,b.n,t).normalized, uv=Vector2.Lerp(a.uv,b.uv,t)};
    }
    [MenuItem("Tools/Dungeon/Rebuild table and pottery fragments")]
    public static void Bake()
    {
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Art","PropFragments");
        Build("Forgotten/Urn",false,14);
        Build("Prefabs/Props/Table_square_prefab",true,34);
        Build("Prefabs/Props/ButcherTable_prefab",true,42);
        Build("Prefabs/Props/Skull_P",false,8,true);
        foreach(var name in new[]{"bowl_small_p","bowl_large_p","cup_normal_p","cup_pint_p"})
            Build("Models/Props/"+name,false,5);
        AssetDatabase.SaveAssets();
    }

    static void Build(string asset,bool table,float hp,bool bone=false)
    {
        string path="Assets/Art/"+asset+".prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        var parts=new GameObject(root.name+" fragments");
        try
        {
            var mesh=root.GetComponent<MeshFilter>().sharedMesh;
            var mat=root.GetComponent<MeshRenderer>().sharedMaterial;
            if(mesh.subMeshCount!=1)throw new System.Exception(path+" expects a single material");
            string dest=Folder+"/"+root.name;
            var bounds=mesh.bounds;
            var tr=root.transform;
            var scale=tr.localScale;
            var matrix=Matrix4x4.TRS(Vector3.zero,tr.localRotation,scale);
            var extent=matrix.MultiplyVector(bounds.extents);
            var sites=new List<Vector3>();
            // The root rotation includes Blender's import axis conversion.
            Vector3 Axis(Vector3 v)=>matrix.inverse.MultiplyVector(Vector3.Scale(v,
                new Vector3(Mathf.Abs(extent.x),Mathf.Abs(extent.y),Mathf.Abs(extent.z))))+bounds.center;
            if(table)
            {
                for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2)
                {
                    sites.Add(Axis(new Vector3(side*.8f,-.45f,end*.75f)));
                    sites.Add(Axis(new Vector3(side*.76f,.77f,end*.46f)));
                }
                sites.Add(Axis(new Vector3(-.1f,.85f,.36f)));
                sites.Add(Axis(new Vector3(.09f,.84f,-.63f)));
            }
            else
            {
                for(int j=0;j<6;j++)
                    sites.Add(Axis(new Vector3(.64f*Mathf.Cos(j*1.047f),j%2==0?.35f:-.19f,.63f*Mathf.Sin(j*1.047f))));
                sites.Add(Axis(new Vector3(.04f,-.82f,-.04f)));
            }

            using var raw=MeshUtility.AcquireReadOnlyMeshData(mesh);
            var data=raw[0];
            using var pos=new NativeArray<Vector3>(data.vertexCount,Allocator.Temp);
            using var normal=new NativeArray<Vector3>(data.vertexCount,Allocator.Temp);
            using var tex=new NativeArray<Vector2>(data.vertexCount,Allocator.Temp);
            using var tri=new NativeArray<int>(data.GetSubMesh(0).indexCount,Allocator.Temp);
            data.GetVertices(pos); data.GetNormals(normal); data.GetUVs(0,tex); data.GetIndices(tri,0);
            var vertices=new Vertex[data.vertexCount];
            for(int i=0;i<vertices.Length;i++)vertices[i]=new Vertex{p=pos[i],n=normal[i],uv=tex[i]};
            for(int k=0;k<sites.Count;k++)
            {
                // Intersect every face with the cell of the nearest fracture seed.
                var planes=new List<Plane>();
                foreach(var other in sites)
                    if(other!=sites[k])planes.Add(new Plane((sites[k]-other).normalized,(sites[k]+other)*.5f));
                var poly=new List<Vertex>(12);
                var next=new List<Vertex>(12);
                var vs=new List<Vector3>();
                var ns=new List<Vector3>();
                var uv=new List<Vector2>();
                var indices=new List<int>();
                var cache=new Dictionary<(Vector3,Vector3,Vector2),int>();
                var face=new List<int>(12);
                int Add(Vertex v)
                {
                    var key=(v.p,v.n,v.uv);
                    if(cache.TryGetValue(key,out int i))return i;
                    cache.Add(key,vs.Count);
                    vs.Add(v.p);ns.Add(v.n);uv.Add(v.uv);
                    return vs.Count-1;
                }
                var seam=new List<(Vertex,Vertex)>();
                for(int i=0;i<tri.Length;i+=3)
                {
                    poly.Clear();
                    for(int j=0;j<3;j++)poly.Add(vertices[tri[i+j]]);
                    bool cut=false;
                    foreach(var plane in planes)
                    {
                        next.Clear();
                        var prev=poly[^1];
                        float da=plane.GetDistanceToPoint(prev.p);
                        foreach(var v in poly)
                        {
                            float db=plane.GetDistanceToPoint(v.p);
                            if((da>=0)!=(db>=0))
                            {
                                next.Add(Vertex.Between(prev,v,da/(da-db)));
                                cut=true;
                            }
                            if(db>=0)next.Add(v);
                            prev=v;da=db;
                        }
                        (poly,next)=(next,poly);
                        if(poly.Count<3)break;
                    }
                    if(poly.Count<3)continue;
                    face.Clear();
                    foreach(var v in poly)face.Add(Add(v));
                    for(int j=2;j<poly.Count;j++)
                    {
                        indices.Add(face[0]);indices.Add(face[j-1]);indices.Add(face[j]);
                    }
                    if(!cut)continue;
                    for(int j=0;j<poly.Count;j++)
                    {
                        var a=poly[j];var b=poly[(j+1)%poly.Count];
                        foreach(var plane in planes)
                        {
                            float tol=bounds.size.magnitude*.00002f;
                            if(Mathf.Abs(plane.GetDistanceToPoint(a.p))>tol || Mathf.Abs(plane.GetDistanceToPoint(b.p))>tol)continue;
                            seam.Add((a,b));break;
                        }
                    }
                }
                if(vs.Count<3)continue;
                var hull=new Bounds(vs[0],Vector3.zero);
                foreach(var p in vs)hull.Encapsulate(p);
                // Turn the cut edges inward. Keep the UV at the cut, avoiding
                // stretched strips sampled from other parts of the atlas.
                foreach(var edge in seam)
                {
                    var a=edge.Item1;var b=edge.Item2;
                    var tip=Vertex.Between(a,b,.5f);
                    tip.p=hull.center;
                    // Small imported props can be scaled up 300x in the scene.
                    // Vector3.normalized rounds their tiny face areas to zero.
                    var faceNormal=Vector3.Cross(a.p-b.p,tip.p-b.p);
                    float area=faceNormal.magnitude;
                    if(!(area>0))continue;
                    a.n=b.n=tip.n=faceNormal/area;
                    indices.Add(Add(b));indices.Add(Add(a));indices.Add(Add(tip));
                }
                for(int j=0;j<vs.Count;j++)vs[j]-=hull.center;
                string meshPath=dest+"_"+k+".asset";
                var shard=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if(!shard)shard=new Mesh{name=root.name+" piece "+k};
                shard.Clear();
                if(vs.Count>65535)shard.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                shard.SetVertices(vs);shard.SetNormals(ns);shard.SetUVs(0,uv);
                shard.SetTriangles(indices,0);shard.RecalculateTangents();
                if(!AssetDatabase.Contains(shard))AssetDatabase.CreateAsset(shard,meshPath);
                else EditorUtility.SetDirty(shard);
                var child=new GameObject("Fragment "+k);
                child.layer=LayerMask.NameToLayer("Ignore Raycast");
                child.transform.SetParent(parts.transform,false);
                child.transform.localPosition=hull.center;
                child.AddComponent<MeshFilter>().sharedMesh=shard;
                child.AddComponent<MeshRenderer>().sharedMaterial=mat;
                child.AddComponent<BoxCollider>().size=hull.size*.81f;
                child.AddComponent<Rigidbody>().mass=table?1.75f:.075f;
            }
            var assembled=PrefabUtility.SaveAsPrefabAsset(parts,dest+".prefab");
            if(!assembled || parts.transform.childCount<4)throw new System.Exception("Invalid fragments "+asset);
            var life=root.GetComponent<Health>()??root.AddComponent<Health>();
            life.max=hp;life.debugDamage=false;
            var tag=root.GetComponent<Surface>()??root.AddComponent<Surface>();
            tag.type=table?SurfaceType.Wood:bone?SurfaceType.Bone:SurfaceType.Stone;
            var prop=root.GetComponent<DestructibleProp>()??root.AddComponent<DestructibleProp>();
            prop.surfaceLibrary=AssetDatabase.LoadAssetAtPath<SurfaceLibrary>("Assets/_Settings/SurfaceLibrary.asset");
            prop.fracturedPrefab=assembled;prop.matchSourceScale=true;
            prop.inheritBlowSpeed=table?1.35f:1.9f;
            prop.burstForce=table?1.9f:1.26f;
            prop.burstTorque=table?2.4f:5;
            prop.inheritVelocity=.32f;
            prop.breakLoudness=table?.89f:.54f;
            prop.extraBreakBursts=table?2:0;
            prop.debrisLifetime=table?6:3;
            prop.fractureSpeed=table||bone?0:5.8f;
            root.layer=LayerMask.NameToLayer("Props");
            if(table)
            {
                var so=new SerializedObject(prop);
                so.FindProperty("timberVoice").enumValueIndex=2;
                so.ApplyModifiedPropertiesWithoutUndo();
                if(root.TryGetComponent<Rigidbody>(out var rb))rb.mass=34;
            }
            PrefabUtility.SaveAsPrefabAsset(root,path);
            Debug.Log($"TEST baked {root.name} {parts.transform.childCount} parts {mesh.vertexCount} source verts");
        }
        finally
        {
            Object.DestroyImmediate(parts);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
