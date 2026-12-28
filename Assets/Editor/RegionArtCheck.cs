using System;
using System.Linq;
using DungeonGen;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Batch-only art regression check. Bounds on the imported debris are padded by
// the object's axis conversion, so measure the actual ground contact vertices.
public static class RegionArtCheck
{
    static void Inspect(GameObject group,float headLength)
    {
        foreach(Transform part in group.transform)
        {
            bool bone=part.name.StartsWith("debris_bones_") || part.name.StartsWith("Pocket_Skull");
            bool plant=part.name is "Shoot" or "Sprig" or "Grass" or "Bracken" or "Sedge";
            if(!bone && !plant)continue;
            var vertices=part.GetComponentsInChildren<MeshFilter>()
                .SelectMany(m=>m.sharedMesh.vertices.Select(v=>m.transform.TransformPoint(v))).ToList();
            float y=vertices.Min(v=>v.y);
            if(y>.008f || y<(plant?-.1f:-.036f))
                throw new Exception($"Ground contact {group.name}/{part.name} min {y}");
            var b=new Bounds(vertices[0],Vector3.zero);
            foreach(var v in vertices)b.Encapsulate(v);
            if(part.name=="Pocket_Skull" && Mathf.Abs(b.size.y-headLength)>.055f)
                throw new Exception("Skull out of scale "+b.size);
            if(part.name.StartsWith("debris_bones_") && Mathf.Max(b.size.x,b.size.z)<.78f)
                throw new Exception("Undersized bones "+b.size);
            Debug.Log($"Regional ground {group.name} {part.name} min {y:F3} size {b.size:F3}");
        }
    }

    public static void Run()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException();
        var skeleton=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Art/Characters/Skeleton/Skeleton_Character.prefab"));
        var mesh=new Mesh();
        try
        {
            var skin=skeleton.GetComponentsInChildren<SkinnedMeshRenderer>()
                .OrderByDescending(r=>r.sharedMesh.vertexCount).First();
            skin.BakeMesh(mesh,false);
            // Skeleton_Character's baked skin is in centimetres.
            var points=mesh.vertices.Select(p=>skin.transform.TransformPoint(p)*.01f).ToList();
            float top=points.Max(p=>p.y);
            var crown=points.Where(p=>p.y>top-.21f).ToList();
            var b=new Bounds(crown[0],Vector3.zero);
            foreach(var v in crown)b.Encapsulate(v);
            if(top<1.7f || top>2.2f)throw new Exception("Check skeleton import units "+top);
            Debug.Log("Skeleton head "+b.size.ToString("F3"));
            foreach(var group in DepthAtlas.Current.depths.SelectMany(d=>d.regions)
                .SelectMany(r=>r.definition.floorGroups).Distinct())
                Inspect(group,Mathf.Max(b.size.x,b.size.z));
        }
        finally
        {
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(skeleton);
        }
        DepthAtlasChecks.Run();
    }
}
