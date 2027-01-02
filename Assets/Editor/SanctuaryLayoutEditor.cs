using System;
using System.Collections.Generic;
using System.Linq;
using DungeonGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
internal static class SanctuaryLayoutEditor
{
    internal const string Path="Assets/Scenes/SanctuaryLayout.unity";
    const string Data="Assets/Resources/SanctuaryLayout.asset";
    internal const string Menu="Tools/Forgotten/Sanctuary/";
    const string Guides="Forgotten.Sanctuary.Guides";
    internal static Scene Current=>SceneManager.GetSceneByPath(Path);
    internal static bool Editing=>!EditorApplication.isPlayingOrWillChangePlaymode && Current.isLoaded;
    static readonly (string label,Bounds box)[] clearances={
        ("Entrance",new Bounds(new Vector3(3,1,47.1f),new Vector3(1.7f,2,1.6f))),
        ("Arrival",new Bounds(new Vector3(3,1,61.2f),new Vector3(1.25f,2,1.25f))),
        ("Recall portal",new Bounds(new Vector3(5.24f,1.2f,61.15f),new Vector3(2.55f,2.4f,2.02f))),
        ("Smithy",new Bounds(new Vector3(-4.5f,1,54),new Vector3(2,2,1.6f))),
        ("Scriptorium",new Bounds(new Vector3(-4.5f,1,63),new Vector3(2,2,1.6f))),
        ("East passage",new Bounds(new Vector3(9.95f,1,63),new Vector3(1.65f,2,1.6f)))
    };

    static SanctuaryLayoutEditor()
    {
        EditorSceneManager.sceneSaved+=Saved;
        EditorSceneManager.sceneOpened+=(scene,mode)=>{
            if(scene.path==Path && mode==OpenSceneMode.Single)
                EditorApplication.delayCall+=PrepareView;
        };
        Selection.selectionChanged+=SelectMounts;
        SceneView.duringSceneGui+=DrawGuides;
    }

    [MenuItem(Menu+"Open Layout",false,1)]
    internal static void Open()
    {
        if(!Editing){
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(Path);
        }else PrepareView();
    }
    [MenuItem(Menu+"Open Layout",true)]
    static bool CanOpen()=>!EditorApplication.isPlayingOrWillChangePlaymode;

    static GameObject Section(string name)=>Current.GetRootGameObjects().FirstOrDefault(o=>o.name==name);
    static void PrepareView()
    {
        if(!Editing || Application.isBatchMode)return;
        foreach(string name in new[]{"Architecture","Vault"}){
            var root=Section(name);
            if(root)SceneVisibilityManager.instance.DisablePicking(root,true);
        }
        Top();
    }

    // Nested meshes can be clicked repeatedly or selected in the hierarchy. Keep
    // the selection on their editable mount so child offsets can never drift.
    static void SelectMounts()
    {
        if(!Editing || !Selection.activeGameObject || Selection.activeGameObject.scene!=Current)return;
        var selection=Selection.objects;
        bool replace=false;
        for(int i=0;i<selection.Length;i++){
            if(selection[i] is not GameObject o || o.scene!=Current)continue;
            var slot=o.GetComponentInParent<SanctuaryPlacement>(true);
            if(!slot || o==slot.gameObject)continue;
            selection[i]=slot.gameObject;
            replace=true;
        }
        if(replace)Selection.objects=selection.Distinct().ToArray();
    }

    static void WorkshopCeiling(bool visible)
    {
        var architecture=Section("Architecture");
        var rooms=architecture?architecture.transform.Find("Chapel rooms"):null;
        if(!rooms)return;
        foreach(Transform child in rooms){
            if(child.localPosition.y<4)continue;
            if(visible)SceneVisibilityManager.instance.Show(child.gameObject,true);
            else SceneVisibilityManager.instance.Hide(child.gameObject,true);
        }
    }

    [MenuItem(Menu+"Top View",false,12)]
    static void Top()
    {
        var roof=Section("Vault");
        if(roof)SceneVisibilityManager.instance.Hide(roof,true);
        WorkshopCeiling(false);
        var view=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();
        view.in2DMode=false;
        float aspect=Mathf.Max(.25f,view.camera.aspect);
        bool wide=aspect>1.15f;
        float halfHeight=wide?Mathf.Max(11.6f,13.1f/aspect):Mathf.Max(13.1f,11.6f/aspect);
        view.LookAt(new Vector3(0,0,58.5f),Quaternion.Euler(90,wide?-90:0,0),
            halfHeight*Mathf.Sqrt(1+aspect*aspect),true,true);
        view.Focus();
    }

    [MenuItem(Menu+"Aisle View",false,13)]
    static void Aisle()
    {
        var roof=Section("Vault");
        if(roof)SceneVisibilityManager.instance.Show(roof,true);
        WorkshopCeiling(true);
        var view=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();
        view.in2DMode=false;
        var dir=Quaternion.Euler(-4,0,0);
        view.LookAt(new Vector3(3,1.65f,49)+dir*Vector3.forward*5,dir,2.5f,false,true);
        view.Focus();
    }

    [MenuItem(Menu+"Show Travel Clearances",false,14)]
    static void ToggleGuides()
    {
        SessionState.SetBool(Guides,!SessionState.GetBool(Guides,true));
        SceneView.RepaintAll();
    }
    [MenuItem(Menu+"Show Travel Clearances",true)]
    static bool GuideState()
    {
        UnityEditor.Menu.SetChecked(Menu+"Show Travel Clearances",SessionState.GetBool(Guides,true));
        return Editing;
    }
    static void DrawGuides(SceneView view)
    {
        if(!Editing || !SessionState.GetBool(Guides,true) || Event.current.type!=EventType.Repaint)return;
        using(new Handles.DrawingScope(new Color(.28f,.92f,.88f,.82f))){
            foreach(var (label,box) in clearances){
                Handles.DrawWireCube(box.center,box.size);
                if(view.orthographic)Handles.Label(box.center+Vector3.up*box.extents.y,label);
            }
        }
    }

    static SanctuaryPlacement[] Selected()=>Selection.gameObjects.Where(o=>o.scene==Current)
        .Select(o=>o.GetComponentInParent<SanctuaryPlacement>(true)).Where(p=>p).Distinct().ToArray();

    [MenuItem(Menu+"Reset Selected",true)]
    static bool CanReset()=>Editing && Selected().Length!=0;
    [MenuItem(Menu+"Reset Selected",false,25)]
    internal static void ResetSelected()
    {
        var slots=Selected();
        Undo.RecordObjects(slots.SelectMany(p=>new Object[]{p.gameObject,p.transform}).ToArray(),"Restore Sanctuary placement");
        foreach(var p in slots)p.Restore();
        EditorSceneManager.MarkSceneDirty(Current);
    }

    [MenuItem(Menu+"Top View",true)]
    [MenuItem(Menu+"Aisle View",true)]
    [MenuItem(Menu+"Check Layout",true)]
    [MenuItem(Menu+"Save and Open Dungeon",true)]
    static bool IsLayout()=>Editing;

    [MenuItem(Menu+"Save and Open Dungeon",false,40)]
    static void Dungeon()
    {
        if(!EditorSceneManager.SaveScene(Current) || !Inspect(Current,false,false))return;
        if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
    }

    [MenuItem(Menu+"Check Layout",false,24)]
    static void Check()=>Inspect(Current,false,true);
    static void Saved(Scene scene)
    {
        if(scene.path==Path && !EditorApplication.isPlayingOrWillChangePlaymode)Inspect(scene,true,false);
    }

    static bool Positive(float n)=>float.IsFinite(n) && n>.001f;
    static bool Unmoved(Transform t)=>t.localPosition==Vector3.zero && t.localRotation==Quaternion.identity &&
        t.localScale==Vector3.one && t.gameObject.activeSelf;

    internal static bool Inspect(Scene scene,bool publish,bool report)
    {
        var data=AssetDatabase.LoadAssetAtPath<SanctuaryLayout>(Data);
        var errors=new List<string>();
        var warnings=new List<string>();
        var edits=new List<SanctuaryLayout.Edit>();
        var props=new List<SanctuaryLayout.Addition>();
        var placements=new List<SanctuaryPlacement>();
        var catalog=new HashSet<string>(data && data.Catalog!=null?data.Catalog:Array.Empty<string>());
        if(catalog.Count==0)errors.Add("Missing Sanctuary layout catalog.");
        var groups=new HashSet<string>(catalog.Select(id=>id.Split('/')[0])){"Architecture","Vault","Dungeon props"};
        foreach(var root in scene.GetRootGameObjects()){
            // Duplicating with the parent locked, or pasting from the clipboard,
            // can put the new object directly at scene level.
            if(root.TryGetComponent<SanctuaryPlacement>(out var single)){
                placements.Add(single);
                continue;
            }
            if(!groups.Contains(root.name)){
                errors.Add("Unknown object "+root.name+". Add models through Dungeon Props.");
                continue;
            }
            if(!Unmoved(root.transform))errors.Add("Restore the group transform and enable "+root.name+".");
            if(root.name=="Architecture" || root.name=="Vault"){
                if(root.GetComponentInChildren<SanctuaryPlacement>(true))errors.Add("Move props out of "+root.name+".");
                continue;
            }
            foreach(Transform t in root.transform){
                if(t.TryGetComponent<SanctuaryPlacement>(out var p))placements.Add(p);
                else errors.Add("Unknown placement "+t.name+". Use Dungeon Props.");
            }
        }
        // Palette props may be attached directly to a workshop, e.g. shelves above
        // a desk. Bake their final scene pose, keeping the editable hierarchy intact.
        // Only a uniform parent can be flattened without shearing the child mesh.
        foreach(var parent in placements.ToArray()){
            foreach(var child in parent.GetComponentsInChildren<SanctuaryPlacement>(true)){
                if(child==parent)continue;
                var scale=parent.transform.localScale;
                if(!child.Source || child.transform.parent!=parent.transform ||
                    !Mathf.Approximately(scale.x,scale.y) || !Mathf.Approximately(scale.x,scale.z))
                    errors.Add("Move "+child.name+" to Dungeon props. Only palette items under a uniformly scaled placement can be grouped.");
                else placements.Add(child);
            }
        }
        var counts=placements.Where(p=>!p.Source && catalog.Contains(p.Key))
            .GroupBy(p=>p.Key).ToDictionary(g=>g.Key,g=>g.Count());
        foreach(var id in catalog){
            counts.TryGetValue(id,out int count);
            if(!SanctuaryPlacement.CanRemove(id)){
                if(count!=1)errors.Add("Keep exactly one "+id+" for gameplay. Undo the change.");
            }else if(count==0){
                edits.Add(new SanctuaryLayout.Edit{key=id,scale=Vector3.one,turn=Quaternion.identity,hidden=true});
            }
        }
        foreach(var p in placements){
            var t=p.transform;
            var s=t.localScale;
            var offset=t.localPosition-p.Origin;
            bool hidden=!t.gameObject.activeSelf;
            if(hidden && !p.Optional)errors.Add("Keep "+t.name+" enabled for gameplay.");
            if(!Positive(s.x) || !Positive(s.y) || !Positive(s.z) || !float.IsFinite(offset.sqrMagnitude) ||
               !float.IsFinite(Quaternion.Dot(t.localRotation,t.localRotation)))
                errors.Add(t.name+" needs a finite transform and positive scale.");
            if(p.Source){
                if(!EditorUtility.IsPersistent(p.Source))errors.Add("Missing dungeon asset for "+t.name+".");
                if(t.gameObject.activeInHierarchy)props.Add(new SanctuaryLayout.Addition{source=p.Source,position=t.position,
                    turn=t.rotation,scale=t.lossyScale,solid=p.TryGetComponent<BoxCollider>(out var box) && box.enabled});
            }else if(!catalog.Contains(p.Key)){
                errors.Add("Missing or unknown model for "+t.name+".");
            }else{
                // A default pose still counts when the same template appears more than once.
                if(counts[p.Key]==1 && !hidden && s==Vector3.one && offset==Vector3.zero &&
                   t.localRotation==Quaternion.identity)continue;
                edits.Add(new SanctuaryLayout.Edit{key=p.Key,offset=offset,turn=t.localRotation,scale=s,hidden=hidden});
            }
            if(hidden)continue;
            var pos=t.position;
            if((pos.x< -4.5f && (pos.x< -10.5f || pos.z<49.5f || pos.z>67.5f)) || pos.x>10.5f || pos.z<46.5f || pos.z>70.5f || pos.y<-.2f || pos.y>12)
                warnings.Add(t.name+" is outside the Chapel.");
            var art=t.GetComponentsInChildren<MeshRenderer>();
            foreach(var (label,box) in clearances)
                if(art.Any(r=>box.Intersects(r.bounds)))warnings.Add(t.name+" may block "+label+".");
            if(!p.Optional && Vector3.Angle(t.up,Vector3.up)>10)warnings.Add(t.name+" is tipped. Check interaction height.");
        }
        if(errors.Count==0 && publish){
            data.SetEdits(edits.OrderBy(e=>e.key,StringComparer.Ordinal).ToArray(),props.ToArray());
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }
        string summary=errors.Count>0?"Game layout unchanged. Fix the scene and save again.":
            $"{placements.Count} placements checked. {props.Count} added dungeon props, "+
            $"{counts.Values.Sum(n=>n-1)} extra copies, {catalog.Count-counts.Count} removed originals.";
        var notes=errors.Concat(warnings).Take(8).ToArray();
        string message=summary+(notes.Length>0?"\n\n"+string.Join("\n",notes):"");
        if(!Application.isBatchMode && (report || errors.Count>0))
            EditorUtility.DisplayDialog("Sanctuary layout",message,"OK");
        else if(errors.Count>0)Debug.LogError(message);
        else if(warnings.Count>0)Debug.LogWarning(message);
        return errors.Count==0;
    }
}
