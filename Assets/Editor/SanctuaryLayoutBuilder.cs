using System;
using System.Collections.Generic;
using System.Linq;
using DungeonGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// One-time authoring asset exporter. Run in an isolated Editor via -executeMethod.
// The resulting scene contains just visual references, lights and editable mounts.
// Never overwrite a designer's existing layout or a scene already open in the Editor.
internal static class SanctuaryLayoutBuilder
{
    const string Preview="Assets/Editor/SanctuaryPreview.asset";
    const string SceneFile="Assets/Scenes/SanctuaryLayout.unity";
    const string LayoutFile="Assets/Resources/SanctuaryLayout.asset";

    public static void Export()
    {
        if(!Application.isBatchMode || new[]{Preview,SceneFile,LayoutFile}.Any(System.IO.File.Exists))
            throw new InvalidOperationException("Sanctuary export requires batch mode and unused output paths.");
        var game=EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        var source=game.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<DungeonVisualizer>(true)).Single();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var reference=SanctuaryLayout.CreateReference(source);
        var vault=reference.GetComponentsInChildren<MeshFilter>(true).First(f=>f.name=="Sanctuary ribs and growth");
        AssetDatabase.CreateAsset(vault.sharedMesh,Preview);
        var assets=new Dictionary<Object,Object>();
        Object Art(Object asset)
        {
            if(!asset || EditorUtility.IsPersistent(asset))return asset;
            if(!assets.TryGetValue(asset,out var clone)){
                clone=Object.Instantiate(asset);
                clone.name=asset.name+" "+assets.Count;
                clone.hideFlags=HideFlags.None;
                AssetDatabase.AddObjectToAsset(clone,Preview);
                assets.Add(asset,clone);
            }
            return clone;
        }

        var groups=new Dictionary<string,Transform>();
        Transform Section(string label)
        {
            if(!groups.TryGetValue(label,out var t)){
                t=new GameObject(label).transform;
                groups.Add(label,t);
            }
            return t;
        }

        bool CopyArt(Transform original,Transform parent,bool context)
        {
            if(!original.gameObject.activeSelf)return false;
            var o=new GameObject(original.name.Replace("(Clone)",""));
            var t=o.transform;
            t.SetParent(parent,false);
            t.SetLocalPositionAndRotation(original.localPosition,original.localRotation);
            t.localScale=original.localScale;
            bool used=false;
            if(original.TryGetComponent<MeshRenderer>(out var r) && r.enabled &&
               original.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh){
                o.AddComponent<MeshFilter>().sharedMesh=(Mesh)Art(f.sharedMesh);
                var output=o.AddComponent<MeshRenderer>();
                output.sharedMaterials=r.sharedMaterials.Select(m=>(Material)Art(m)).ToArray();
                output.shadowCastingMode=r.shadowCastingMode;
                used=true;
            }
            if(original.TryGetComponent<Light>(out var lamp) && lamp.enabled){
                EditorUtility.CopySerialized(lamp,o.AddComponent<Light>());
                used=true;
            }
            foreach(Transform child in original)used|=CopyArt(child,t,context);
            if(!used)Object.DestroyImmediate(o);
            else if(context)o.hideFlags=HideFlags.NotEditable;
            return used;
        }

        var ids=new List<string>();
        foreach(Transform sourceRoot in reference.transform){
            if(sourceRoot.TryGetComponent<SanctuaryPlacement>(out var src)){
                var category=src.Key.Split('/')[0];
                var t=new GameObject(sourceRoot.name).transform;
                t.SetParent(Section(category),false);
                t.localPosition=src.Origin;
                var marker=t.gameObject.AddComponent<SanctuaryPlacement>();
                marker.Initialize(src.Key,src.Origin,src.Optional);
                ids.Add(src.Key);
                foreach(Transform child in sourceRoot)CopyArt(child,t,false);
                if(!t.GetComponentInChildren<MeshRenderer>())throw new Exception("Empty placement "+src.Key);
            }else{
                bool overhead=sourceRoot.localPosition.y>4 || sourceRoot==vault.transform;
                CopyArt(sourceRoot,Section(overhead?"Vault":"Architecture"),true);
            }
        }
        if(ids.Count!=ids.Distinct().Count())throw new Exception("Duplicate Sanctuary placement");
        Object.DestroyImmediate(reference);
        foreach(var t in groups.Values)t.gameObject.hideFlags=HideFlags.NotEditable;
        var catalog=ScriptableObject.CreateInstance<SanctuaryLayout>();
        catalog.Initialize(ids.OrderBy(x=>x,StringComparer.Ordinal).ToArray());
        AssetDatabase.CreateAsset(catalog,LayoutFile);
        AssetDatabase.SaveAssets();
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.49f,.49f,.52f);
        RenderSettings.fog=false;
        if(!EditorSceneManager.SaveScene(scene,SceneFile))throw new Exception("Sanctuary scene save failed.");
        Debug.Log("EXPORTED "+ids.Count+" placements, "+assets.Count+" art resources, "+
            string.Join(", ",groups.Select(g=>g.Key+" "+g.Value.childCount)));
        EditorApplication.Exit(0);
    }
}