using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using DungeonGen;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Object = UnityEngine.Object;

// Batch-only probe of the live dungeon scene, independent of campaign saves.
[InitializeOnLoad]
public static class RoomKitPlay
{
    const string Key="RoomKit.PlayCheck";
    const string Folder="AssetReview/RoomIntegration/";
    static RoomKitPlay()
    {
        if(!Application.isBatchMode || !SessionState.GetBool(Key,false))return;
        SceneManager.sceneLoaded+=Pin;
        EditorApplication.update+=Step;
    }
    public static void Run()
    {
        if(!Application.isBatchMode)throw new System.InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void Pin(Scene scene,LoadSceneMode mode)
    {
        if(scene.name!="DungeonProc")return;
        DungeonVisualizer.PendingSeed=15142;
        DungeonVisualizer.PendingDepth=7;
    }
    static int n,frame;
    static Transform[] targets;
    static PlayerWeaponSlots slots;
    static RenderTexture rt;
    static Camera eye;
    static Transform rack;
    static WeaponPickup[] swords;
    static int equipped;
    static void Step()
    {
        if(!EditorApplication.isPlaying || !Application.isPlaying || Time.frameCount==frame)return;
        frame=Time.frameCount;
        try
        {
            if(frame<14)return;
            if(targets==null)
            {
                var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
                if(!vis || vis.Generator==null || !Camera.main)
                {
                    if(frame>170)throw new System.Exception("No play camera");
                    return;
                }
                slots=Object.FindAnyObjectByType<PlayerWeaponSlots>();
                var controller=slots.GetComponent<FirstPersonController>();
                if(controller)controller.enabled=false;
                var cc=slots.GetComponent<CharacterController>();
                if(cc)cc.enabled=false;
                eye=Camera.main;
                rt=new RenderTexture(1088,612,24);
                eye.targetTexture=rt;
                const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                foreach(var ir in vis.GetComponentsInChildren<InstancedDungeonRenderer>())
                foreach(var batch in (System.Collections.IEnumerable)typeof(InstancedDungeonRenderer).GetField("batches",flags).GetValue(ir))
                {
                    var mesh=(Mesh)batch.GetType().GetField("Mesh").GetValue(batch);
                    if(!mesh || mesh.name!="AbbeyMap")continue;
                    foreach(var m in (List<Matrix4x4>)batch.GetType().GetField("All").GetValue(batch))
                    {
                        var sight=new GameObject("AbbeyMap(Clone)").transform;
                        sight.SetParent(vis.transform);
                        sight.SetPositionAndRotation(m.GetPosition()-Vector3.up*1.53f,m.rotation);
                    }
                }
                var names=new[]{"BookWheel","LibraryStacks","ScholarsShelf","LibraryArmillary","SurveyTable","StudyArmillary","AbbeyMap","VigilCase","Stockade_Skeleton_P","Stockade_P","GuardIssue","WatchIssue"};
                var children=vis.GetComponentsInChildren<Transform>();
                targets=names.Select(id=>children.FirstOrDefault(t=>t.name==id+"(Clone)")).Where(t=>t).ToArray();
                Debug.Log("KITPLAY found "+string.Join(",",targets.Select(t=>t.name)));
                rack=targets.FirstOrDefault(t=>t.name.StartsWith("WatchIssue"));
                if(!rack)throw new System.Exception("No rack");
                swords=rack.GetComponentsInChildren<WeaponPickup>();
                if(swords.Length!=2)throw new System.Exception("Missing sword");
                Time.timeScale=1;
            }
            const int Frames=20;
            if(n<targets.Length*Frames)
            {
                var target=targets[n/Frames];
                string id=target.name.Replace("(Clone)","");
                if(n%Frames==0)
                {
                    float dist=id=="BookWheel"?2.68f:id=="SurveyTable"?1.82f:id=="WatchIssue"?1.63f:id=="GuardIssue"?1.65f:2.05f;
                    float height=id=="BookWheel"?1.2f:id=="WatchIssue"?.68f:id=="AbbeyMap"?2.04f:1f;
                    Vector3 floor=target.position;
                    var forward=target.forward;
                    if(id.StartsWith("Stockade"))forward=target.up*-1;
                    var position=floor+forward*dist+Vector3.up*1.61f;
                    var shift=Vector3.Cross(forward,Vector3.up);
                    if(id!="WatchIssue")position+=shift*.24f;
                    var others=Physics.OverlapSphere(position,.22f,~0,QueryTriggerInteraction.Ignore);
                    Debug.Log("KITPLAY "+id+" viewpoint "+position+" at "+target.position+" nearby "+string.Join(" ",others.Select(c=>c.name)));
                    slots.transform.position=position-Vector3.up*1.61f;
                    eye.transform.SetPositionAndRotation(position,Quaternion.LookRotation(floor+Vector3.up*height-position));
                    Physics.SyncTransforms();
                }
                if(n%Frames==Frames-1)
                {
                    var prev=RenderTexture.active;
                    RenderTexture.active=rt;
                    var shot=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    shot.Apply();
                    File.WriteAllBytes(Folder+id+".png",shot.EncodeToPNG());
                    RenderTexture.active=prev;
                    Object.Destroy(shot);
                    Debug.Log("KITPLAY captured "+id);
                }
                n++;
                return;
            }
            Time.timeScale=1;
            int action=n-targets.Length*Frames;
            if(action==0 || action==25)
                eye.transform.LookAt(swords[action==0?0:1].transform.position-Vector3.up*.33f);
            if(action==5 || action==30)
            {
                int index=action==5?0:1;
                var p=swords[index];
                Debug.Log("KITPLAY prior "+rack.GetComponentsInChildren<WeaponPickup>().Length+" taking "+p.name);
                var weapon=p.weapon;
                Vector3 point=p.transform.position-Vector3.up*.33f;
                var hits=Physics.RaycastAll(eye.transform.position,point-eye.transform.position,2.35f,~0,QueryTriggerInteraction.Ignore);
                Debug.Log("KITPLAY target list "+string.Join(" ",hits.OrderBy(h=>h.distance).Select(h=>h.collider.name+" "+h.distance)));
                var input=slots.GetComponentInChildren<PlayerInteractor>();
                var focus=typeof(PlayerInteractor).GetField("current",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(input);
                Debug.Log("KITPLAY interactor focused "+focus);
                if(!object.ReferenceEquals(focus,p))throw new System.Exception("Wrong sword targeted");
                p.Interact(slots.transform);
                if(slots.CurrentMelee==weapon && (!p || !p.enabled))equipped++;
            }
            if(action>=32)
            {
                var remaining=rack.GetComponentsInChildren<WeaponPickup>().Length;
                Debug.Log("KITPLAY equipped="+equipped+" remaining="+remaining+" rack="+rack.name);
                Finish(equipped==2 && remaining==0?0:1);
            }
            n++;
        }
        catch(System.Exception ex){ Debug.LogException(ex); Finish(1); }
    }
    static void Finish(int result)
    {
        SessionState.EraseBool(Key);
        EditorApplication.update-=Step;
        EditorApplication.Exit(result);
    }
}
