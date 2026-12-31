using UnityEditor;
using UnityEngine;

// Run after exporting the new desk with ArtSource/Moss/StoryFurnishings.py.
public static class WardenRegisterBuilder
{
    public static void Bake()
    {
        const string rose="Assets/Resources/Undercroft/";
        var glass=AssetDatabase.LoadAssetAtPath<Material>(rose+"RoseWindow.mat");
        if(!glass)
        {
            glass=new Material(AssetDatabase.LoadAssetAtPath<Shader>(rose+"RoseGlass.shader"));
            AssetDatabase.CreateAsset(glass,rose+"RoseWindow.mat");
        }
        glass.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(rose+"SanctuaryRose.jpg"));
        EditorUtility.SetDirty(glass);
        AssetDatabase.SaveAssetIfDirty(glass);
        var window=AssetDatabase.LoadAssetAtPath<GameObject>(rose+"SanctuaryRose.fbx");
        var mesh=window.GetComponentInChildren<MeshFilter>().sharedMesh;
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string guid,out long id);
        Debug.Log($"Rose mesh {guid} {id} {mesh.bounds} {window.transform.localRotation} {window.transform.localScale}");
        const string key="WardenRegister";
        const string path="Assets/Art/RoomKit/"+key;
        RoomKitBuilder.Dress(key,.0017f);
        var root=new GameObject(key);
        try
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path+".fbx");
            var model=(GameObject)PrefabUtility.InstantiatePrefab(source,root.transform);
            var r=model.GetComponentInChildren<MeshRenderer>();
            r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            Debug.Log("Warden register "+r.bounds+" "+r.sharedMaterial);
            if(!PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Moss/"+key+".prefab"))
                throw new System.InvalidOperationException("Failed to save the Warden's register");
        }
        finally { Object.DestroyImmediate(root); }
    }
}
