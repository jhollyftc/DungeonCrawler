using System;
using UnityEditor;
using UnityEngine;

// Run ArtSource/Moss/RuskKey.py after the character pass. The source uses
// Rusk's armour atlas for the original bow and stem and the recut bit.
public static class RuskKeyBuilder
{
    [MenuItem("Forgotten/Art/Rebuild Warden key")]
    public static void Build()
    {
        const string source="Assets/Art/Characters/Rusk/";
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(source+"RuskKey.fbx");
        var mesh=model.GetComponentInChildren<MeshFilter>().sharedMesh;
        var material=AssetDatabase.LoadAssetAtPath<Material>(source+"Rusk.mat");
        var bounds=mesh.bounds;
        if(!material || Mathf.Abs(bounds.max.z)>.001f || Mathf.Abs(bounds.size.z-.208f)>.002f)
            throw new InvalidOperationException("Check lock key material, size and tip axis. Bounds "+bounds);
        var key=new GameObject("RuskKey");
        try
        {
            key.AddComponent<MeshFilter>().sharedMesh=mesh;
            key.AddComponent<MeshRenderer>().sharedMaterial=material;
            if(!PrefabUtility.SaveAsPrefabAsset(key,"Assets/Resources/RuskKey.prefab"))
                throw new InvalidOperationException("Failed to save Rusk's office key");
            Debug.Log("Rusk office key ready "+bounds);
        }
        finally { UnityEngine.Object.DestroyImmediate(key); }
    }
}
