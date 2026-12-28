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
public static class RoomAtmosphereProbe
{
    const string Key="RoomAtmos.Play";
    static readonly bool Landing=System.Environment.GetCommandLineArgs().Contains("-roomStair");
    static readonly bool Second=System.Environment.GetCommandLineArgs().Contains("-roomSetB");
    static readonly bool Organic=System.Environment.GetCommandLineArgs().Contains("-organicRooms");
    static readonly bool Before=System.Environment.GetCommandLineArgs().Contains("-roomBefore");
    static readonly bool Scholars=System.Environment.GetCommandLineArgs().Contains("-scholars");
    static readonly bool Tour=System.Environment.GetCommandLineArgs().Contains("-roomTour");
    static readonly bool InspectLocker=System.Environment.GetCommandLineArgs().Contains("-inspectLocker");
    static string Folder=>InspectLocker?"AssetReview/OrganicRooms/Footlocker/"+(Before?"Before/":"After/"):Tour?"AssetReview/OrganicRooms/Dungeon/"+(Before?"Before/":"After/")+(Second?"17247/":"14721/"):
        Organic||Scholars?"AssetReview/OrganicRooms/"+(Scholars?"Scholars/":"")+(Before?"Before/":"After/")+(Second?"17247/":"14721/"):
        "AssetReview/RoomAtmosphere/"+(Landing?"StairFinal":Second?"FinalB":"Final")+"/";
    static RoomAtmosphereProbe()
    {
        if(!Application.isBatchMode || !SessionState.GetBool(Key,false))return;
        SceneManager.sceneLoaded+=Pin;
        EditorApplication.update+=Step;
    }
    public static void Run()
    {
        if(!Application.isBatchMode)throw new System.InvalidOperationException();
        if(System.Environment.GetCommandLineArgs().Contains("-bakeWings"))OrganicRoomBuilder.BuildWings();
        if(System.Environment.GetCommandLineArgs().Contains("-bakeScholars"))OrganicRoomBuilder.BuildScholars();
        if(Organic && System.Environment.GetCommandLineArgs().Contains("-bakeOrganic")) OrganicRoomBuilder.Build();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void Pin(Scene scene,LoadSceneMode mode)
    {
        if(scene.name!="DungeonProc")return;
        DungeonVisualizer.PendingSeed=Landing?27351:Second?17247:14721;
        DungeonVisualizer.PendingDepth=6;
    }

    static int n,frame;
    static List<(string name, Vector3 pos, Vector3 aim)> views = new();
    static PlayerWeaponSlots slots;
    static RenderTexture rt;
    static Camera eye;
    static DungeonVisualizer vis;
    static Rigidbody food;
    static void CheckPrepTable()
    {
        var props=vis.transform.Find("DungeonProps").Cast<Transform>().ToList();
        var table=props.First(x=>x.name.StartsWith("CooksBoard"));
        food=props.Where(x=>x.name.StartsWith("CutWheelSetting"))
            .OrderBy(x=>(x.position-table.position).sqrMagnitude).First().GetComponent<Rigidbody>();
        if(!food || !food.isKinematic || (food.position-table.position).sqrMagnitude>2f)
            throw new System.Exception("Prep contents lost contact with the stationary table");
        var support=table.GetComponent<Rigidbody>();
        support.position+=Vector3.right*.12f;
        Physics.SyncTransforms();
    }
    static void Prepare()
    {
        Debug.Log("LOOK pipeline "+UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline);
        Directory.CreateDirectory(Folder);
        AudioListener.volume=0;
        // Clear the sight lines only for the optional furnishing inspection.
        if(System.Environment.GetCommandLineArgs().Contains("-quietRooms"))
            foreach(var npc in Object.FindObjectsByType<NpcBrain>(FindObjectsSortMode.None))
                npc.gameObject.SetActive(false);
        slots=Object.FindAnyObjectByType<PlayerWeaponSlots>();
        slots.GetComponent<FirstPersonController>().enabled=false;
        slots.GetComponent<CharacterController>().enabled=false;
        eye=Camera.main;
        rt=new RenderTexture(1120,630,24);
        eye.targetTexture=rt;
        var gen=vis.Generator;
        var props=vis.transform.Find("DungeonProps").Cast<Transform>().ToList();
        Vector3 origin=vis.transform.position;
        if(Tour && !Before)
        {
            var mist=Resources.Load<Shader>("DungeonMist");
            var effects=vis.GetComponentInChildren<DungeonEffects>(true);
            var layers=effects.transform.Find("Local effects").GetComponent<MeshRenderer>().sharedMaterials;
            if(layers[1].renderQueue>=mist.renderQueue || layers[0].renderQueue<=mist.renderQueue)
                throw new System.Exception("Roaches must render before the mist and sparks after it");
            Debug.Log($"LOOK render order roaches={layers[1].renderQueue} mist={mist.renderQueue} sparks={layers[0].renderQueue}");
            // Fixed viewpoints on The Vigil (14721) and The Commander (17247).
            // Both the paintings and the pike walls are GPU instanced.
            var portrait=origin+(Second ? new Vector3(40.5f,7.61f,66.27f) : new Vector3(49.5f,1.61f,72.27f));
            views.Add(("Barracks-Portrait",portrait+Vector3.forward*2.38f+Vector3.right*.38f,portrait+Vector3.up*.26f));
            var walls=new List<DungeonKitPlacer.SurfaceSite>();
            DungeonKitPlacer.Enumerate(gen,vis.kit,new HashSet<string>(),(p,v,q,o,c)=>{},vis.roomStyle,surfaceSites:walls);
            foreach(var w in walls.Where(w=>w.Prefab.name=="Wall_Pikes_P"))
            {
                if(!gen.Rooms.Any(r=>r.Type==RoomType.Barracks && r.Contains(w.Cell) && r.Bounds.yMin==w.Cell.y))continue;
                var target=origin+((Vector3)w.Cell+Vector3.one*.5f+(Vector3)w.FaceDir*.5f)*3;
                var camera=target-(Vector3)w.FaceDir*2.78f+Vector3.up*.11f;
                if(Physics.CheckSphere(camera,.25f,~0,QueryTriggerInteraction.Ignore))continue;
                views.Add(("Barracks-Pikes",camera,target));
                break;
            }
        }
        foreach(var room in gen.Rooms.OrderBy(r=>r.Type))
        {
            if(InspectLocker && room.Type!=RoomType.Barracks)continue;
            if(Tour ? room.Type is RoomType.Barracks or RoomType.Kitchen or RoomType.Library or RoomType.Study : Scholars ? room.Type is not (RoomType.Library or RoomType.Study) : room.Type is not (RoomType.ThroneRoom or RoomType.Merchant or RoomType.Barracks
                or RoomType.Kitchen or RoomType.Shrine or RoomType.Treasury or RoomType.Pantry))continue;
            if(Landing && room.Type!=RoomType.Merchant)continue;
            if(Organic && room.Type is not (RoomType.Barracks or RoomType.Kitchen))continue;
            var rz=RoomPropPlacer.ComputeZones(gen,room);
            var items=props.Where(x=>room.Cells.Contains(Vector3Int.FloorToInt((x.position+Vector3.up*.05f-origin)/3))).ToList();
            string id=room.Type.ToString();
            if(views.Any(v=>v.name==id))id+="2";
            Debug.Log("LOOK "+id+" "+room.Bounds+" items "+string.Join(" ",items.Select(x=>x.name.Replace("(Clone)","")+x.position.ToString("F1"))));
            if(InspectLocker)
            {
                // The watch locker has the exposed kit box. Look across the lid
                // and the clasp from both sides, with the real dungeon shader.
                var watch=items.FirstOrDefault(p=>p.name.StartsWith("DutyBell"));
                if(!watch)continue;
                // The prop is GPU instanced. Frame its socket on the host.
                var kit=watch.TransformPoint(.17f,.015f,.77f);
                foreach(var offset in new[]{.39f,-.39f})
                    views.Add((offset>0?"Clasp":"Straps",kit+watch.forward*.88f+watch.right*offset+Vector3.up*.77f,
                        kit+Vector3.up*.16f));
                continue;
            }
            var targets=new[]{"TradingDesk","VigilAltar","VigilCase","VigilChest","CrownJewels","WatchIssue","LarderShelf","LostShipment","BookWheel","SurveyTable","LibraryBay","StudyDesk_Prefab","WatchSwords","VotiveCase","WatchArmor","RoyalSeat","WeighHouse","Altar_P","RoyalCache","Oven","ProvisionShelf","WatchCot","Throne_P","MerchantCounter","Chest_Prefab","StrawBed","IronCot","LongMessTable","StudyDesk_Prefab","ButcherTable_prefab","CaskDelivery","TradeGoods","SupplyChests","Statue_King_P","Timbers","Fountain_Wall_P","Barrel_CarryObj"};
            var focus=items.FirstOrDefault(x=>x.name.StartsWith("WatchBunk") || x.name.StartsWith("CraneHearth")) ??
                targets.Select(t=>items.FirstOrDefault(x=>x.name==t+"(Clone)")).FirstOrDefault(x=>x);
            Vector3 center=origin+rz.Floor.Aggregate(Vector3.zero,(v,c)=>v+(Vector3)c+new Vector3(.5f,0,.5f))*3/rz.Floor.Count;
            var target=focus?focus.position:center;
            target.y=center.y+1.13f;
            var aim=Vector3.Lerp(target,center+Vector3.up*1.13f,.12f);
            var face=focus?(focus.name.StartsWith("Altar_P") || focus.name.StartsWith("Oven") ? -focus.up : focus.forward):Vector3.zero;
            if(id=="Treasury")face=rz.EnterDir*-1;
            if(Tour && focus)
            {
                if(Mathf.Abs(face.y)>.8f)face=-focus.up;
                if(focus.name.StartsWith("LostShipment") || focus.name.StartsWith("VigilAltar") || focus.name.StartsWith("CrownJewels") || focus.name.StartsWith("Statue_King_P"))
                    face=-focus.right;
            }
            if(id.StartsWith("Barracks") && (!focus || !focus.name.StartsWith("WatchBunk")))aim.y-=.25f;
            float best=-10000;
            Vector3 view=default;
            foreach(var cell in rz.Floor)
            foreach(float x in new[]{0,.76f,-.76f})
            foreach(float z in new[]{0,.76f,-.76f})
            {
                var pos=origin+(Vector3)cell*3+new Vector3(x+1.5f,1.61f,z+1.5f);
                var dir=target-pos;
                float score=-Mathf.Abs(dir.magnitude-4.4f)-.06f*Vector3.Distance(pos,origin+(Vector3)rz.Entrance*3+new Vector3(1.5f,1.61f,1.5f))-5*Vector3.Dot(face,dir.normalized);
                if(Physics.CheckSphere(pos,.42f,~0,QueryTriggerInteraction.Ignore))score-=20;
                if(Physics.Raycast(pos,dir,dir.magnitude-1.26f,~0,QueryTriggerInteraction.Ignore))score-=9;
                if(score>best){best=score; view=pos;}
            }
            if(Landing)aim.y+=1.05f;
            views.Add((id,view,aim));
            if(Organic || Scholars || Tour)
            {
                var door=origin+(Vector3)rz.Entrance*3+new Vector3(1.5f,1.61f,1.5f);
                views.Add((id+"-Door",door,center+Vector3.up*1.25f));
                if(Tour)
                {
                    foreach(var prop in items)
                    {
                        var title=prop.name.Split('(')[0];
                        if(title is not ("TradingDesk" or "VigilCase" or "GuardIssue" or "WatchIssue" or "CrownJewels"
                          or "LarderShelf" or "VigilAltar" or "PrayerNiche" or "RoyalSeat" or "LostShipment"))continue;
                        if(views.Any(v=>v.name==id+"-"+title))continue;
                        var axis=title=="TradingDesk"?-prop.up:title is "VigilAltar" or "CrownJewels" or "LostShipment" ?-prop.right:prop.forward;
                        float y=title=="RoyalSeat" ?1.34f : title is "LostShipment" or "CrownJewels"?.57f:
                            title is "VigilAltar" or "VigilCase" or "TradingDesk" ?1.26f:.92f;
                        var focusAt=prop.position+Vector3.up*y;
                        var cross=Vector3.Cross(Vector3.up,axis);
                        float distance=title=="RoyalSeat"?4.1f:title=="TradingDesk"?2.72f:2.45f;
                        if(title=="TradingDesk")
                        {
                            var lip=prop.position+axis*.704f+Vector3.up*1.112f;
                            views.Add((id+"-Side",lip+axis*.51f+cross*1.13f+Vector3.up*.37f,lip-Vector3.up*.045f));
                        }
                        foreach(float offset in new[]{.64f,-.64f,0f})
                        {
                            var at=prop.position+Vector3.up*1.61f+axis*distance+cross*offset;
                            if(!room.Contains(Vector3Int.FloorToInt((at-origin)/3)) ||
                                Physics.CheckSphere(at,.27f,~0,QueryTriggerInteraction.Ignore))continue;
                            views.Add((id+"-"+title,at,focusAt));
                            break;
                        }
                    }
                    continue;
                }
                if(Scholars)
                {
                    var desk=items.FirstOrDefault(p=>p.name.StartsWith("StudyDesk"));
                    if(desk && items.Any(p=>p.name.StartsWith("LibraryStacks")))
                    {
                        var lane=desk.position+Vector3.up*1.61f;
                        for(int length=4;length>0;--length)
                        {
                            var at=lane-desk.up*(3*length+.44f);
                            if(!room.Contains(Vector3Int.FloorToInt((at-origin)/3)) ||
                               Physics.Linecast(at,lane-desk.up*1.45f,~0,QueryTriggerInteraction.Ignore))continue;
                            views.Add((id+"-Aisle",at,lane-Vector3.up*.47f));
                            break;
                        }
                    }
                }
                foreach(var p in items.Where(t=>t.name.StartsWith("BookWheel") || t.name.StartsWith("LibraryBay") || t.name.StartsWith("SurveyTable") || t.name.StartsWith("StudyDesk") || t.name.StartsWith("CraneHearth") || t.name.StartsWith("WashStation")
                    || t.name.StartsWith("DutyBell") || t.name.StartsWith("WatchLocker") || t.name.StartsWith("CooksBoard")))
                {
                    bool bench=p.name.StartsWith("CooksBoard") || p.name.StartsWith("StudyDesk");
                    var front=bench?-p.up:p.forward;
                    bool pot=p.name.StartsWith("CraneHearth");
                    var pos=p.position+front*(bench?1.62f:pot?2.68f:2.35f)+Vector3.up*1.61f+p.right*(pot?1.05f:.57f);
                    bool bay=p.name.StartsWith("LibraryBay");
                    if(bay)pos+=front*.41f;
                    views.Add((id+"-"+p.name.Split('(')[0],pos,p.position+Vector3.up*(bay?1.35f:1.16f)));
                }
            }
        }
        Time.timeScale=1;
        Time.captureDeltaTime=1f/45;
    }
    static void Step()
    {
        if(!EditorApplication.isPlaying || !Application.isPlaying || Time.frameCount==frame)return;
        frame=Time.frameCount;
        try
        {
            if(frame<14)return;
            if(!eye)
            {
                vis=Object.FindAnyObjectByType<DungeonVisualizer>();
                if(!vis || vis.Generator==null || !Camera.main)
                {
                    if(frame>170)throw new System.Exception("No play camera");
                    return;
                }
                Prepare();
            }
            int Frames=Tour?30:55;
            if(n>=views.Count*Frames)
            {
                if(Organic && !Before)
                {
                    int elapsed=n++-views.Count*Frames;
                    if(elapsed==0)CheckPrepTable();
                    if(elapsed<10)return;
                    if(!food || food.isKinematic || !food.useGravity)
                        throw new System.Exception("Prep contents failed to release with moving table");
                    Debug.Log("LOOK confirmed table contents release");
                }
                Finish(views.Count>=(InspectLocker?2:Tour?12:Scholars?2:Landing?1:Organic?4:7)?0:1);
                return;
            }
            var v=views[n/Frames];
            if(n%Frames==0)
            {
                slots.transform.position=v.pos-Vector3.up*1.61f;
                eye.transform.SetPositionAndRotation(v.pos,Quaternion.LookRotation(v.aim-v.pos));
                Physics.SyncTransforms();
            }
            if(n%Frames==Frames-1)
            {
                var prev=RenderTexture.active;
                RenderTexture.active=rt;
                var shot=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                shot.Apply();
                File.WriteAllBytes(Folder+v.name+".jpg",shot.EncodeToJPG(94));
                RenderTexture.active=prev;
                Object.Destroy(shot);
                var lamps=vis.GetComponentsInChildren<Light>().Where(p=>p.name=="Reflected light" && p.isActiveAndEnabled);
                var dust=vis.GetComponentsInChildren<MeshFilter>().First(t=>t.name=="SuspendedDust");
                Debug.Log("LOOK captured "+v.name+" view "+v.pos+" to "+v.aim+" particles="+dust.sharedMesh.vertexCount/4+" visible="+dust.GetComponent<MeshRenderer>().enabled+" lights="+string.Join(" ",lamps.Select(s=>s.transform.position+"="+s.intensity.ToString("F1"))));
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
