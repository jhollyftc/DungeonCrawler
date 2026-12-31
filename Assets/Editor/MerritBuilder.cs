using UnityEditor;
using UnityEngine;

// Author the memory as a single reusable wall prop. +Z goes into the wall.
// The cup shares the prison cup mesh and material, without loot or physics scripts.
public static class MerritBuilder
{
    public static void Bake()
    {
        const string prisoner="ChainedPrisoner";
        const string kit="Assets/Art/RoomKit/ChainedPrisoner";
        RoomKitBuilder.Dress(prisoner,.0018f);
        var root=new GameObject("Merrit");
        try
        {
            var bones=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(kit+".fbx"),root.transform);
            var renderer=bones.GetComponentInChildren<MeshRenderer>();
            renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(kit+".mat");
            var frame=renderer.bounds;
            // Face the seated prisoner into the room, with the free hand on the left.
            if(frame.center.z>0)bones.transform.localRotation=Quaternion.Euler(0,180,0)*bones.transform.localRotation;
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Props/cup_normal_p.prefab");
            var cup=new GameObject("Cup");
            cup.transform.SetParent(root.transform,false);
            cup.AddComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
            var pottery=cup.AddComponent<MeshRenderer>();
            pottery.sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials;
            cup.transform.localRotation=source.transform.localRotation;
            var size=pottery.bounds.size;
            cup.transform.localScale=Vector3.one*(.178f/Mathf.Max(size.x,size.z));
            var bounds=pottery.bounds;
            cup.transform.localPosition=new Vector3(-.991f,0,-.421f)-bounds.center+Vector3.up*bounds.extents.y;
            var end=new GameObject("Within reach").transform;
            end.SetParent(root.transform,false);
            end.localPosition=cup.transform.localPosition+Vector3.right*.304f;
            Debug.Log($"Merrit bounds {renderer.bounds} cup {pottery.bounds} {pottery.sharedMaterial}");
            PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Moss/Merrit.prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }
}
