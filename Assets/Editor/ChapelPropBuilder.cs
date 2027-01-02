using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ChapelPropBuilder
{
    const string Path="Assets/Resources/Memories/";
    public static void LionBanner()
    {
        var lion=new GameObject("ChapelLion");
        var cloth=new GameObject("Lion standard",typeof(MeshFilter),typeof(MeshRenderer));
        cloth.transform.SetParent(lion.transform,false);
        cloth.transform.localPosition=new Vector3(0,.36f,.222f);
        cloth.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/RoomKit/LionCloth.fbx").OfType<Mesh>().Single();
        cloth.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/RoomKit/LionCloth.mat");
        if(!PrefabUtility.SaveAsPrefabAsset(lion,Path+"ChapelLion.prefab"))throw new System.Exception("Lion export failed");
        Object.DestroyImmediate(lion);
    }

    public static void Bake()
    {
        foreach(var atlas in new[]{"ChapelWood","ChapelKeepsakes"})
        {
            RoomKitBuilder.Dress(atlas,.0018f);
            var file="Assets/Art/RoomKit/"+atlas;
            var surface=AssetDatabase.LoadAssetAtPath<Material>(file+".mat");
            foreach(var mesh in AssetDatabase.LoadAllAssetsAtPath(file+".fbx").OfType<Mesh>())
            {
                var part=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                part.GetComponent<MeshFilter>().sharedMesh=mesh;
                part.GetComponent<MeshRenderer>().sharedMaterial=surface;
                Debug.Log($"Chapel prop {mesh.name} {mesh.bounds.size:F3}");
                if(!PrefabUtility.SaveAsPrefabAsset(part,Path+mesh.name+".prefab"))
                    throw new System.Exception("Chapel prop export failed");
                Object.DestroyImmediate(part);
            }
        }
    }

    public static void Chancel()
    {
        if(!Application.isBatchMode)throw new System.InvalidOperationException();
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/SanctuaryLayout.unity");
        var markers=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<DungeonGen.SanctuaryPlacement>(true)).ToArray();
        var shrine=markers.Single(o=>o.Key=="Shrine/Binding stone").transform;
        var root=new GameObject("Chancel");
        var floor=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Prefabs/Floors/cobblestone_tiled.fbx");
        var mesh=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/RoomKit/Chancel.fbx").OfType<Mesh>().Single();
        var slab=new GameObject("Processional steps",typeof(MeshFilter),typeof(MeshRenderer));
        slab.transform.SetParent(root.transform,false);
        slab.GetComponent<MeshFilter>().sharedMesh=mesh;
        slab.GetComponent<MeshRenderer>().sharedMaterials=floor.GetComponentInChildren<MeshRenderer>().sharedMaterials;
        if(mesh.bounds.center.z>0)slab.transform.localRotation=Quaternion.Euler(0,180,0);
        slab.transform.localPosition=Vector3.down*.36f;
        var altar=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Path+"Furnishings.prefab").transform.Find("Altar"),root.transform,false);
        altar.name="Funeral altar";
        altar.localRotation=Quaternion.Euler(0,180,0);
        var pieces=altar.GetComponentsInChildren<MeshRenderer>();
        var bounds=pieces[0].bounds;
        foreach(var piece in pieces)bounds.Encapsulate(piece.bounds);
        float scale=2.12f/bounds.size.x;
        altar.localScale*=scale;
        altar.localPosition=new Vector3(0,0,-2.89f)-scale*new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        Debug.Log($"Chancel slab {mesh.bounds} altar {bounds.size*scale:F3} materials {mesh.subMeshCount}");
        var lamp=new GameObject("Altar light").AddComponent<Light>();
        lamp.transform.SetParent(root.transform,false);
        lamp.transform.localPosition=new Vector3(-.31f,1.68f,-4.25f);
        lamp.type=LightType.Point;
        lamp.color=new Color(1,.65f,.36f);
        lamp.intensity=5.7f;
        lamp.range=4.5f;
        if(!PrefabUtility.SaveAsPrefabAsset(root,Path+"Chancel.prefab"))throw new System.Exception("Chancel prefab failed");
        var old=shrine.Find("Chancel");
        if(old)Object.DestroyImmediate(old.gameObject);
        root.transform.SetParent(shrine,false);
        if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Layout save failed");
    }
}
