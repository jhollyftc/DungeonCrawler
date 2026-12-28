using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System;
using System.Linq;
using System.Reflection;
using DungeonGen;
using Object=UnityEngine.Object;

// Batch-only Test Dungeon run. Use -roomSetB to aim at the smaller cluster.
[InitializeOnLoad]
public static class GlowcapPlay
{
    const string Key="Glowcap.Play";
    static bool Second=>Environment.GetCommandLineArgs().Contains("-roomSetB");
    static GlowcapPlay(){
        if(!Application.isBatchMode || !SessionState.GetBool(Key,false))return;
        SceneManager.sceneLoaded+=(scene,mode)=>{
            if(scene.name!="DungeonProc")return;
            DungeonVisualizer.PendingSeed=Second?17247:14721;
            DungeonVisualizer.PendingDepth=6;
        };
        EditorApplication.update+=Step;
    }
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static int n,frame;
    static Camera cam;
    static PlayerInteractor input;
    static Collider[] clumps;
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
    static object Read(object o,string f)=>o.GetType().GetField(f,Flags).GetValue(o);
    static void Snap(string id){
        var rt=cam.targetTexture;
        RenderTexture.active=rt;
        var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        img.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);img.Apply();
        RenderTexture.active=null;
        System.IO.File.WriteAllBytes("Logs/Harvest"+(Second?"B":"A")+id+".jpg",img.EncodeToJPG(95));
        Object.Destroy(img);
    }
    static void Step(){
        if(!EditorApplication.isPlaying || !Application.isPlaying || Time.frameCount==frame)return;
        frame=Time.frameCount;
        try{
            if(frame<18)return;
            if(!cam){
                var slots=Object.FindAnyObjectByType<PlayerWeaponSlots>();
                if(!slots && frame<120)return;
                var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
                clumps=vis.GetComponentsInChildren<Collider>(true).Where(c=>c.name=="Glowcaps"&&c.isTrigger).ToArray();
                Debug.Log("HARVEST count "+clumps.Length+" "+string.Join(", ",clumps.Select(c=>c.bounds.ToString())));
                if(clumps.Length!=2)throw new Exception("No paired harvest");
                cam=Camera.main;cam.targetTexture=new RenderTexture(1024,576,24);
                input=slots.GetComponentInChildren<PlayerInteractor>();
                slots.GetComponent<FirstPersonController>().enabled=false;
                slots.GetComponent<CharacterController>().enabled=false;
                foreach(var npc in Object.FindObjectsByType<NpcBrain>(FindObjectsSortMode.None))npc.gameObject.SetActive(false);
                var point=clumps[Second?1:0].bounds.center;
                var dir=vis.transform.position+(Vector3)Vector3Int.FloorToInt((point-vis.transform.position)/3)*3+Vector3.one*1.5f-point;
                dir.y=0;
                var pos=point+dir.normalized*1.36f+Vector3.up*1.45f;
                slots.transform.position=pos-Vector3.up*1.61f;
                cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(point-pos));
                Physics.SyncTransforms();
                Time.timeScale=1;
            }
            if(n==18){
                var focus=Read(input,"current") as IInteractable;
                Debug.Log("HARVEST focus "+focus+" "+focus?.Prompt);
                if(focus==null || !focus.Prompt.Contains("glowcaps"))throw new Exception("No focus");
                Snap("Before");
                focus.Interact(input.transform);
                clumps[1].GetComponent<IInteractable>().Interact(input.transform);
                var units=(int[])Read(Read(input,"testMaterials"),"units");
                Debug.Log("HARVEST quantity "+units.Sum());
                if(units.Sum()<2 || units.Sum()>4 || !focus.Prompt.StartsWith("Gather "+units.Sum()+" ") || clumps.Any(c=>c.enabled||c.GetComponent<MeshFilter>().sharedMesh))throw new Exception("Bad harvest");
                foreach(var c in clumps){
                    var patch=c.GetComponent<IInteractable>();
                    var restore=patch.GetType().GetMethod("Restore",Flags);
                    restore.Invoke(patch,new object[]{15});
                    if(!c.enabled || !c.GetComponent<MeshFilter>().sharedMesh)throw new Exception("full");
                    restore.Invoke(patch,new object[]{0});
                    if(c.enabled || c.GetComponent<MeshFilter>().sharedMesh)throw new Exception("spent");
                }
            }
            if(n==30){
                Snap("After");
                if(Read(input,"current")?.GetType().Name=="GlowcapPatch")throw new Exception("Stale prompt");
                Debug.Log("HARVEST PASS");
                Done(0);
            }
            n++;
        }catch(Exception e){Debug.LogException(e);Done(1);}
    }
    static void Done(int result){
        SessionState.EraseBool(Key);EditorApplication.update-=Step;EditorApplication.Exit(result);
    }
}
