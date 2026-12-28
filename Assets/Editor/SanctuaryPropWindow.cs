using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Entry=SanctuaryProps.Entry;

// Native editor colours, toolbar and asset previews keep the palette legible in
// either Unity theme and dockable next to the Scene view or Inspector.
internal sealed class SanctuaryPropWindow : EditorWindow
{
    const string DragKey="Forgotten.Sanctuary.Prop";
    const float Gap=6,TileHeight=128,TileWidth=112;
    [SerializeField] string search="";
    [SerializeField] int filter;
    Vector2 scroll,down;
    Entry pressed;
    GUIStyle caption;
    string[] categories;
    Entry[] matches;
    PreviewRenderUtility studio;
    readonly Dictionary<Entry,Texture2D> previews=new();

    [MenuItem(SanctuaryLayoutEditor.Menu+"Dungeon Props",false,2)]
    internal static void Open()
    {
        if(!SanctuaryLayoutEditor.Editing)SanctuaryLayoutEditor.Open();
        if(!SanctuaryLayoutEditor.Editing)return;
        var palette=GetWindow<SanctuaryPropWindow>("Dungeon Props");
        palette.minSize=new Vector2(266,256);
        palette.Show();
    }
    [MenuItem(SanctuaryLayoutEditor.Menu+"Dungeon Props",true)]
    static bool CanOpen()=>!EditorApplication.isPlayingOrWillChangePlaymode;

    void OnEnable()
    {
        categories=new[]{"All props"}.Concat(SanctuaryProps.All.Select(x=>x.category).Distinct()).ToArray();
        filter=Mathf.Clamp(filter,0,categories.Length-1);
        wantsMouseMove=true;
        SceneView.beforeSceneGui+=Drop;
    }
    void OnDisable()
    {
        SceneView.beforeSceneGui-=Drop;
        studio?.Cleanup();
        studio=null;
        foreach(var texture in previews.Values)DestroyImmediate(texture);
        previews.Clear();
    }
    void OnHierarchyChange()=>Repaint();

    static Vector3 Clamp(Vector3 point)
    {
        return new Vector3(Mathf.Clamp(point.x,-4.4f,10.4f),0,Mathf.Clamp(point.z,46.6f,70.4f));
    }

    static void Drop(SceneView view)
    {
        var e=Event.current;
        if(!SanctuaryLayoutEditor.Editing || (e.type!=EventType.DragUpdated && e.type!=EventType.DragPerform))return;
        if(DragAndDrop.GetGenericData(DragKey) is not Entry entry)return;
        var ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);
        bool onFloor=new Plane(Vector3.up,0).Raycast(ray,out float distance);
        var hit=ray.GetPoint(distance);
        if(onFloor && Vector3.Distance(Clamp(hit),hit)<.01f){
            DragAndDrop.visualMode=DragAndDropVisualMode.Copy;
            if(e.type==EventType.DragPerform){
                DragAndDrop.AcceptDrag();
                SanctuaryProps.Place(entry,Clamp(hit));
            }
        }else DragAndDrop.visualMode=DragAndDropVisualMode.Rejected;
        e.Use();
    }

    void OnGUI()
    {
        if(!SanctuaryLayoutEditor.Editing){
            EditorGUILayout.HelpBox("Open the Sanctuary layout to place props in Edit Mode.",MessageType.Info);
            if(CanOpen() && GUILayout.Button("Open Layout"))SanctuaryLayoutEditor.Open();
            return;
        }
        caption??=new GUIStyle(EditorStyles.centeredGreyMiniLabel){
            normal={textColor=EditorStyles.label.normal.textColor},fontSize=12,wordWrap=true};
        if(Event.current.type==EventType.MouseMove)Repaint();
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)){
            EditorGUI.BeginChangeCheck();
            filter=EditorGUILayout.Popup(filter,categories,EditorStyles.toolbarPopup,GUILayout.Width(120));
            search=EditorGUILayout.TextField(search,EditorStyles.toolbarSearchField);
            if(EditorGUI.EndChangeCheck()){matches=null;scroll=Vector2.zero;}
        }
        matches??=SanctuaryProps.All.Where(x=>(filter==0 || x.category==categories[filter]) &&
            (x.label+" "+x.category+" "+System.IO.Path.GetFileNameWithoutExtension(x.path))
                .IndexOf(search.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        EditorGUILayout.HelpBox("Drag to the floor in Scene view or click to place near the view centre. Props are decorative.",MessageType.None);
        if(matches.Length==0){
            EditorGUILayout.LabelField("No matching props",EditorStyles.centeredGreyMiniLabel);
            if(GUILayout.Button("Clear filters")){filter=0;search="";matches=null;}
            return;
        }
        float width=position.width-18;
        int columns=Mathf.Max(1,(int)(width/TileWidth));
        float pitch=(width-Gap)/columns;
        bool rendered=false;
        using(var area=new EditorGUILayout.ScrollViewScope(scroll)){
            scroll=area.scrollPosition;
            var grid=GUILayoutUtility.GetRect(width,Gap+Mathf.CeilToInt((float)matches.Length/columns)*TileHeight);
            for(int i=0;i<matches.Length;i++){
                float y=grid.y+Gap+i/columns*TileHeight;
                if(y+TileHeight<scroll.y || y>scroll.y+position.height)continue;
                var rect=new Rect(grid.x+Gap+i%columns*pitch,y,pitch-Gap,TileHeight-Gap);
                Tile(matches[i],rect,ref rendered);
            }
        }
        if(rendered)Repaint();
        EditorGUILayout.LabelField($"{matches.Length} props    ·    Ctrl+D duplicate    ·    Delete",EditorStyles.centeredGreyMiniLabel);
    }

    // Unity's generic prefab thumbnails ignore the import correction on several
    // kit roots. Render their actual transforms, at most one visible tile per repaint.
    Texture2D Thumbnail(GameObject asset)
    {
        studio??=new PreviewRenderUtility();
        var camera=studio.camera;
        var pose=Quaternion.Euler(24,146,0);
        var inverse=Matrix4x4.Rotate(Quaternion.Inverse(pose));
        Bounds frame=default;
        bool first=true;
        studio.BeginStaticPreview(new Rect(0,0,144,144));
        foreach(var r in asset.GetComponentsInChildren<MeshRenderer>()){
            if(!r.enabled || !r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)continue;
            var mesh=filter.sharedMesh;
            var matrix=r.transform.localToWorldMatrix;
            var view=inverse*matrix;
            var b=mesh.bounds;
            for(int i=0;i<8;i++){
                var corner=view.MultiplyPoint3x4(new Vector3((i&1)==0?b.min.x:b.max.x,
                    (i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z));
                if(first){frame=new Bounds(corner,Vector3.zero);first=false;}
                else frame.Encapsulate(corner);
            }
            var materials=r.sharedMaterials;
            for(int i=0;i<materials.Length && i<mesh.subMeshCount;i++)
                if(materials[i])studio.DrawMesh(mesh,matrix,materials[i],i);
        }
        camera.orthographic=true;
        camera.orthographicSize=Mathf.Max(.01f,frame.extents.x,frame.extents.y)*1.1f;
        camera.transform.SetPositionAndRotation(pose*(frame.center-Vector3.forward*8),pose);
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.29f,.29f,.29f);
        studio.ambientColor=new Color(.58f,.57f,.56f);
        studio.lights[0].transform.rotation=Quaternion.Euler(42,185,0);
        studio.lights[0].intensity=2.2f;
        studio.lights[1].transform.rotation=Quaternion.Euler(23,42,0);
        studio.lights[1].intensity=1.3f;
        studio.Render(true);
        return studio.EndStaticPreview();
    }

    void Tile(Entry item,Rect rect,ref bool rendered)
    {
        var asset=item.Asset;
        var e=Event.current;
        if(asset)EditorGUIUtility.AddCursorRect(rect,MouseCursor.Link);
        if(e.type==EventType.Repaint){
            var hint=item.label+" — "+(item.solid?"Solid":"Pass-through")+"\n"+item.path;
            GUI.Box(rect,new GUIContent("",hint),EditorStyles.helpBox);
            if(rect.Contains(e.mousePosition))EditorGUI.DrawRect(rect,new Color(.22f,.55f,.9f,.19f));
            if(!previews.TryGetValue(item,out var preview) && asset && !rendered){
                rendered=true;
                previews[item]=preview=Thumbnail(asset);
            }
            if(preview)GUI.DrawTexture(new Rect(rect.x+4,rect.y+4,rect.width-8,84),preview,ScaleMode.ScaleToFit);
            GUI.Label(new Rect(rect.x+3,rect.y+88,rect.width-6,32),asset?item.label:"Asset missing",caption);
        }
        if(!asset || e.button!=0)return;
        if(e.type==EventType.MouseDown && rect.Contains(e.mousePosition)){
            pressed=item;
            down=e.mousePosition;
            e.Use();
        }else if(pressed==item && e.type==EventType.MouseDrag && (e.mousePosition-down).sqrMagnitude>16){
            pressed=null;
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.SetGenericData(DragKey,item);
            DragAndDrop.StartDrag(item.label);
            e.Use();
        }else if(pressed==item && e.type==EventType.MouseUp){
            pressed=null;
            if(rect.Contains(e.mousePosition)){
                var view=SceneView.lastActiveSceneView;
                SanctuaryProps.Place(item,Clamp(view?view.pivot:new Vector3(3,0,58.5f)));
            }
            e.Use();
        }
    }
}
