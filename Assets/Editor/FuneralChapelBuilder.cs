using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Linq;

// A visual snapshot only. No live shrine, interactables, growth, or campaign state.
public static class FuneralChapelBuilder
{
    [MenuItem("Tools/Forgotten/Bake funeral chapel")]
    public static void Bake()
    {
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/SanctuaryLayout.unity");
        var root=new GameObject("FuneralChapel");
        try
        {
            foreach(var r in scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>()))
            {
                string n=r.name;
                if(!(n.StartsWith("Wall_") || n.StartsWith("Archway_") || n.Contains("pillar") || n.Contains("pier") ||
                    n is "Briar" or "Tendril" or "cobblestone_tiled" or "Ceiling_P" or "Pew" or "Rose of the forgotten" or "Lion standard" or
                    "Crossed swords" or "HighRib" or "AisleRib" or "AisleShelf" or "Chandelier_02" or
                    "CornerPillar_inside_P" or "Processional steps" or "Funeral altar" or "Masonry corner"))continue;
                var mesh=r.GetComponent<MeshFilter>();
                if(!mesh || !mesh.sharedMesh || r.transform.position.z<45)continue;
                var item=new GameObject(n,typeof(MeshFilter),typeof(MeshRenderer));
                item.transform.SetParent(root.transform,false);
                item.transform.SetPositionAndRotation(r.transform.position-new Vector3(3,0,60),r.transform.rotation);
                item.transform.localScale=r.transform.lossyScale;
                item.GetComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                item.GetComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
                if(n is "Rose of the forgotten" or "Funeral altar" or "Processional steps")
                    Debug.Log($"Funeral landmark {n} {item.GetComponent<MeshRenderer>().bounds}");
            }
            if(root.transform.childCount<200 || !PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Memories/FuneralChapel.prefab"))
                throw new System.Exception("Incomplete chapel snapshot");
            Debug.Log("Funeral architecture "+root.transform.childCount);
        }
        finally {Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
