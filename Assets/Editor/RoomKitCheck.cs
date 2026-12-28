using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using DungeonGen;
using Object = UnityEngine.Object;

public static class RoomKitCheck
{
    const string DirectoryName = "AssetReview/OrganicRooms/";
    static readonly string[] models = { "BookWheel","LibraryStacks","ScholarsShelf",
        "LibraryArmillary","StudyArmillary","AbbeyMap","SurveyTable",
        "WatchIssue","GuardIssue","Stockade_P","Stockade_Skeleton_P","VigilCase" };
    static readonly Dictionary<string,int> counts = new();
    static readonly List<string> failures=new();
    static Camera cam;
    static Light sun;
    static int rays;

    static void Render(Texture2D output,int x,int y,int width,int height)
    {
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
        var old=RenderTexture.active;
        cam.targetTexture=rt;
        cam.aspect=width/(float)height;
        cam.Render(); cam.Render();
        RenderTexture.active=rt;
        output.ReadPixels(new Rect(0,0,width,height),x,y);
        RenderTexture.active=old;
        cam.targetTexture=null;
        RenderTexture.ReleaseTemporary(rt);
    }

    // Unity splits vertices on hard normals and UV boundaries. Check shared
    // geometric edges independently of those shading splits, after FBX import.
    static void CheckClosedMesh(string name)
    {
        var root=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/RoomKit/"+name+".fbx");
        var mesh=root.GetComponentInChildren<MeshFilter>().sharedMesh;
        var positions=mesh.vertices;
        var welded=new Dictionary<Vector3,int>();
        var ids=new int[positions.Length];
        for(int i=0;i<positions.Length;i++)
        {
            if(!welded.TryGetValue(positions[i],out int id))
                welded.Add(positions[i],id=welded.Count);
            ids[i]=id;
        }
        var edges=new Dictionary<(int,int),(int count,int winding)>();
        void Add(int a,int b)
        {
            var key=a<b?(a,b):(b,a);
            edges.TryGetValue(key,out var edge);
            edges[key]=(edge.count+1,edge.winding+(a<b?1:-1));
        }
        var faces=mesh.triangles;
        for(int i=0;i<faces.Length;i+=3)
        {
            int a=ids[faces[i]],b=ids[faces[i+1]],c=ids[faces[i+2]];
            Add(a,b);
            Add(b,c);
            Add(c,a);
        }
        int bad=edges.Values.Count(e=>e.count!=2 || e.winding!=0);
        if(bad!=0 || faces.Length==0)failures.Add(name+" invalid edges "+bad);
        Debug.Log("ROOMMESH "+name+" triangles="+faces.Length/3+" badEdges="+bad);
    }

    static void Gallery()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        cam=new GameObject("Gallery").AddComponent<Camera>();
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.145f,.15f,.16f);
        cam.orthographic=true;
        cam.nearClipPlane=.03f;
        cam.farClipPlane=30;
        cam.allowHDR=false;
        sun=new GameObject("Key").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.intensity=2.55f;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=Color.white*.65f;
        RenderSettings.fog=false;
        const int w=440,h=366;
        var sheet=new Texture2D(w*3,h*5,TextureFormat.RGB24,false);
        int n=0;
        foreach (string id in models.Concat(new[]{"SurveyTable","DrawstringBag","WornBag"}))
        {
            string path=id.Contains("Stockade")?"Assets/Art/Models/Props/":"Assets/Art/RoomKit/";
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path+id+".prefab"));
            var renderers=go.GetComponentsInChildren<MeshRenderer>();
            Bounds b=renderers[0].bounds;
            foreach(var r in renderers)
            {
                b.Encapsulate(r.bounds);
                foreach(var mat in r.sharedMaterials)
                    if(!mat || (mat.shader.name!="Dungeon/Living candle" &&
                       (mat.shader.name!="Dungeon/ToonLit" || !mat.GetTexture("_BaseMap"))))
                        failures.Add("Material "+id+" "+r.name);
            }
            if (b.size.x>2.95f || b.size.z>2.95f || b.size.y>2.95f || Mathf.Abs(b.min.y)>.03f)
                failures.Add(id+" bounds "+b);
            if(id=="WatchIssue")
            {
                Physics.SyncTransforms();
                foreach(var p in go.GetComponentsInChildren<WeaponPickup>())
                {
                    var rb=p.GetComponent<Rigidbody>();
                    if(!rb || !rb.isKinematic || rb.useGravity || !p.weapon || !p.weapon.viewmodelPrefab)
                        failures.Add("Not a pickup "+p.name);
                    foreach(float height in new[]{.57f,1.065f})
                    {
                        var target=p.transform.position;
                        target.y=height;
                        var eye=new Vector3(0,1.62f,1.56f);
                        if(!Physics.Raycast(eye, target-eye, out var hit, 2.3f) ||
                            hit.collider.GetComponentInParent<WeaponPickup>()!=p)
                            failures.Add("Obstructed "+p.name+" at "+height+" by "+hit.collider);
                        else rays++;
                    }
                }
            }
            var view=Quaternion.Euler(n==12?68:id=="SurveyTable"?24:12,n==12?180:163,0);
            cam.transform.SetPositionAndRotation(b.center-view*Vector3.forward*7,view);
            sun.transform.rotation=view*Quaternion.Euler(28,-33,0);
            cam.orthographicSize=Mathf.Max(b.size.x*.54f,b.size.y*.61f,b.size.z*.55f);
            Render(sheet,n%3*w,(4-n/3)*h,w,h);
            n++;
            Object.DestroyImmediate(go);
        }
        sheet.Apply();
        File.WriteAllBytes(DirectoryName+"Gallery.png",sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        Debug.Log("RoomKit gallery, pickup rays="+rays);
    }

    static void CheckSeed(DungeonVisualizer vis,int seed,int depth)
    {
        vis.config.depth=depth;
        var gen=new DungeonGenerator(vis.config,seed);
        gen.Generate();
        var root=new GameObject("Room test");
        var faces=new WallFaceRegistry();
        var packing=new DecorPacking();
        var kit=vis.kit;
        var style=vis.roomStyle;
        style.InvalidateWallCache();
        DungeonKitPlacer.Enumerate(gen,kit,new HashSet<string>(),(prefab,pos,rot,offset,cell)=>{},style,null,faces);
        var prisons=RecessPropPlacer.BuildPrisons(gen,style,3,root.transform,null,faces,packing);
        var decor=RoomPropPlacer.Build(gen,kit,style,3,root.transform,null,faces,packing);
        foreach(var parent in new[]{decor,prisons})
        foreach(Transform obj in parent.transform)
        {
            var key=obj.name.Replace("(Clone)","");
            if(!models.Contains(key))continue;
            counts.TryGetValue(key,out var seen);
            counts[key]=seen+1;
            var cell=Vector3Int.FloorToInt((obj.position+Vector3.up*.01f)/3);
            if(key.StartsWith("Stockade"))
            {
                var p=gen.Prisons.FirstOrDefault(q=>q.Cells.Contains(cell));
                if(p==null || p.MouthCell==cell || gen.IsManholeOpening(cell))
                    failures.Add(seed+" stockade in opening "+cell);
                if(p!=null)
                {
                    var mouth=new Bounds((Vector3)p.MouthCell*3+Vector3.one*1.5f,Vector3.one*2.99f);
                    if(obj.GetComponentsInChildren<Renderer>().Any(r=>r.bounds.Intersects(mouth)))
                        failures.Add(seed+" door clearance "+cell);
                }
                continue;
            }
            var room=gen.RoomAt(cell);
            if(room==null || RoomPropPlacer.ComputeZones(gen,room).Reserved.Contains(cell))
                failures.Add(seed+" threshold "+key+" "+cell);
            if(key=="WatchIssue" && obj.GetComponentsInChildren<WeaponPickup>().Length!=2)
                failures.Add(seed+" missing swords");
            var tile=new Bounds((Vector3)cell*3+Vector3.one*1.5f,Vector3.one*3.05f);
            foreach(var r in obj.GetComponentsInChildren<MeshRenderer>())
                if(!tile.Contains(r.bounds.min) || !tile.Contains(r.bounds.max))
                    failures.Add(seed+" outside tile "+key+" "+cell);
        }
        Object.DestroyImmediate(root);
        Debug.Log("ROOMCHECK seed="+seed+" depth="+depth+" prison="+gen.Prisons.Count+" "+string.Join(" ",gen.Rooms.GroupBy(r=>r.Type).Select(g=>g.Key+"="+g.Count())));
    }

    public static void Run()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use a separate batch session");
        Directory.CreateDirectory(DirectoryName);
        if(Environment.GetCommandLineArgs().Contains("-rebuildRoomKit"))RoomKitBuilder.Build();
        var args=Environment.GetCommandLineArgs();
        int list=Array.IndexOf(args,"-checkClosedMeshes");
        foreach(string name in list<0 ? new[]{"Footlocker"} : args[list+1].Split(','))
            CheckClosedMesh(name);
        Gallery();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
        if(!vis || !vis.roomStyle || vis.cellSize!=3)throw new InvalidOperationException("Missing 3m kit");
        typeof(DungeonConfig).GetField("recipeRooms",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.SetValue(vis.config,true);
        for(int i=0;i<12;i++)CheckSeed(vis,13037+i*421,2+i%6);
        foreach(string id in models)if(!counts.ContainsKey(id))failures.Add("No examples "+id);
        var result=string.Join("\n",counts.OrderBy(kv=>kv.Key).Select(kv=>kv.Key+" "+kv.Value));
        result+="\nPickup rays "+rays+"\nIssues "+failures.Count+"\n"+string.Join("\n",failures);
        File.WriteAllText(DirectoryName+"Checks.txt",result);
        Debug.Log("ROOMCHECK RESULTS\n"+result);
        if(failures.Count!=0 || rays!=4)throw new InvalidOperationException("Room kit checks failed.");
    }
}
