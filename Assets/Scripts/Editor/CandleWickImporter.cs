using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;

// Bake the height above each individual wick once at import. FBX UV seams
// split vertices, so connect by position before measuring each flame.
sealed class CandleWickImporter : AssetPostprocessor
{
    void OnPostprocessModel(GameObject root)
    {
        if(!assetPath.StartsWith("Assets/Art/Models/"))return;
        string name=Path.GetFileNameWithoutExtension(assetPath);
        bool wall=name.StartsWith("Wall_Candles_");
        if(!wall && !name.StartsWith("Candle_Single_") && !name.StartsWith("Chandelier") &&
            name!="Shrine" && name!="StudyDesk" && name!="Wall_Signil" && name!="Lantern_hanging" && name!="Altar")return;
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mesh=r.GetComponent<MeshFilter>().sharedMesh;
            var mats=r.sharedMaterials;
            for(int sub=0;sub<Mathf.Min(mesh.subMeshCount,mats.Length);sub++){
                if(!(wall && sub==1) && (!mats[sub] || !mats[sub].name.ToLowerInvariant().Contains("emiss")))continue;
                var v=mesh.vertices;
                var triangles=mesh.GetTriangles(sub);
                var parent=new Dictionary<Vector3,int>();
                int Root(int i){
                    while(parent.TryGetValue(v[i],out var j) && j!=i)i=j;
                    return i;
                }
                for(int i=0;i<triangles.Length;i+=3){
                    int a=Root(triangles[i]);
                    parent[v[a]]=a;
                    parent[v[Root(triangles[i+1])]]=a;
                    parent[v[Root(triangles[i+2])]]=a;
                }
                var bounds=new Dictionary<int,Bounds>();
                var data=new Vector4[v.Length];
                foreach(int j in triangles){
                    int key=Root(j);
                    var p=r.transform.TransformPoint(v[j]);
                    if(!bounds.TryGetValue(key,out var b))b=new Bounds(p,Vector3.zero);
                    b.Encapsulate(p);
                    bounds[key]=b;
                }
                // Rebuild just the emissive islands with tapered rings. Retain
                // original topology on non-flame pieces such as lantern glass.
                var points=new List<Vector3>(v);
                var normals=new List<Vector3>(mesh.normals);
                var wick=new List<Vector4>(data);
                var faces=new List<int>();
                var built=new HashSet<int>();
                for(int t=0;t<triangles.Length;t+=3){
                    int key=Root(triangles[t]);
                    var b=bounds[key];
                    float height=b.size.y;
                    if(height<.015f || height>.32f || Mathf.Max(b.size.x,b.size.z)>height*.97f){
                        faces.Add(triangles[t]);faces.Add(triangles[t+1]);faces.Add(triangles[t+2]);
                        continue;
                    }
                    if(!built.Add(key))continue;
                    const int sides=7;
                    float phase=b.center.x*17+b.center.z*29+b.center.y*6;
                    // The tall candlestick has an unusually long exposed wick.
                    if(name=="Candle_Single_03") b.center-=Vector3.up*(height*.19f);
                    float radius=Mathf.Clamp((b.size.x+b.size.z)*.27f,height*.13f,height*.245f);
                    int start=points.Count;
                    for(int ring=0;ring<6;ring++){
                        float h=ring switch{0=>0,1=>.145f,2=>.31f,3=>.53f,4=>.76f,_=>1};
                        float width=ring switch{0=>.23f,1=>.87f,2=>1,3=>.71f,4=>.31f,_=>.014f};
                        for(int i=0;i<sides;i++){
                            float a=2*Mathf.PI*i/sides;
                            var axis=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                            var p=b.center+axis*(radius*width)+Vector3.up*((h-.5f)*height);
                            p.x+=Mathf.Sin(phase+h*5)*h*h*radius*.43f;
                            points.Add(r.transform.InverseTransformPoint(p));
                            normals.Add(r.transform.InverseTransformDirection(axis));
                            wick.Add(new Vector4(h,phase,height,1));
                            if(ring==0)continue;
                            int j=start+(ring-1)*sides+i,k=start+(ring-1)*sides+(i+1)%sides;
                            faces.Add(j);faces.Add(j+sides);faces.Add(k);
                            faces.Add(k);faces.Add(j+sides);faces.Add(k+sides);
                        }
                    }
                }
                if(built.Count==0)continue;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetUVs(3,wick);
                mesh.SetTriangles(faces,sub);
                mesh.RecalculateBounds();
            }
        }
    }
}
