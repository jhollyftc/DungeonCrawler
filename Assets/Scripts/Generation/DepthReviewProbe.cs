#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    // Opt-in local QA only. Never read or write the player's actual campaign.
    internal sealed partial class DepthReviewProbe : MonoBehaviour
    {
        internal static readonly bool Active=Environment.GetCommandLineArgs().Contains("-depthReview");
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"..":"../../.."));
        internal static readonly bool RouteTest=Active && Environment.GetCommandLineArgs().Contains("-travelReview");
        static readonly bool StoryTest=Active && Environment.GetCommandLineArgs().Contains("-storyReview");
        static readonly bool Tour=Environment.GetCommandLineArgs().Contains("-regionTour");
        static readonly bool Ecology=Environment.GetCommandLineArgs().Contains("-ecology");
        static readonly bool Clips=Ecology && Application.isEditor && Environment.GetCommandLineArgs().Contains("-ecologyFilm");
        static readonly bool Film=Tour && Environment.GetCommandLineArgs().Contains("-regionFilm");
        // A hidden Windows player can return a black render target. Keep its QA
        // output separate so a route test never overwrites the Play Mode gallery.
        static string Frames=>Path.Combine(Root,Application.isEditor?"Logs/RegionFilm":"Logs/PlayerRegionFilm");
        static string Folder=>Clips?Path.Combine(Root,"Logs/EcologyFilm"):Path.Combine(Root,Application.isEditor?"AssetReview/DepthProfiles":"Logs/PlayerRegions",Ecology?"Ecology":Tour?"Tour":"");
        static readonly string TestName=Guid.NewGuid().ToString("N")+".json";
        internal static string SaveFile=>Path.Combine(Root,"Library/DepthReview",RouteTest || StoryTest?TestName:Application.isEditor && !Application.isPlaying?
            TestName:Application.isEditor?"Editor.json":"Standalone.json");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if(!Active)return;
            var probe=new GameObject("Depth review");
            DontDestroyOnLoad(probe);
            probe.AddComponent<DepthReviewProbe>();
        }
        static void Check(bool ok,string label)
        {
            if(!ok)throw new Exception("Depth review failed "+label);
            Debug.Log((StoryTest?"9A OK ":RouteTest?"7B OK ":"7A OK ")+label);
        }
        static Button Button(string text)=>Object.FindObjectsByType<Button>().First(b=>b.GetComponent<Text>()?.text==text);
        static void Finish(int result)
        {
            Debug.Log((StoryTest?"9A review exit ":RouteTest?"7B review exit ":"7A review exit ")+result);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(result);
#else
            Application.Quit(result);
#endif
        }
        IEnumerator Start()
        {
            var test=StoryTest?StoryReview():RouteTest?TravelReview():Test();
            if((StoryTest || RouteTest) && Environment.GetCommandLineArgs().Contains("-adaWallReview"))test=AdaReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-ironReview"))test=IronReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-pipeReview"))test=PipeReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-chapelReview"))test=ChapelReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-memoryReview"))test=MemoriesReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-economyReview"))test=EconomyReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-balanceReview"))test=BalanceReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-clothFilm"))test=ClothReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-goblinFalls"))test=FallReview();
            if(StoryTest && Environment.GetCommandLineArgs().Contains("-bashHud"))test=BashHudReview();
            while(true)
            {
                try{if(!test.MoveNext())break;}
                catch(Exception e){Debug.LogException(e);Finish(1);yield break;}
                yield return test.Current;
            }
            Finish(0);
        }
        static void Capture(Camera cam,string title)
        {
            var rt=cam.targetTexture;
            var old=RenderTexture.active;
            RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Folder,title+".jpg"),tex.EncodeToJPG(93));
            RenderTexture.active=old;
            Object.Destroy(tex);
        }
        IEnumerator Test()
        {
            Directory.CreateDirectory(Folder);
            if(Film)Directory.CreateDirectory(Frames);
            Time.timeScale=1;
            AudioListener.volume=0;
            Application.runInBackground=true;
            yield return new WaitForSecondsRealtime(1.1f);
            var menu=Object.FindAnyObjectByType<MainMenuController>();
            menu.playButton.onClick.Invoke();
            Button("TEST DUNGEON").onClick.Invoke();
            var seed=Object.FindAnyObjectByType<InputField>();
            seed.text="13037";
            for(int i=0;i<7;i++)Button("+").onClick.Invoke();
            Check(Object.FindObjectsByType<Text>().Any(t=>t.text=="The Crystal Deep"),"selector D9");
            Button("REROLL").onClick.Invoke();
            Check(seed.text!="13037","reroll");
            seed.text="13037";
            yield return new WaitForSecondsRealtime(.55f);
            // A hidden player window has no readable swap chain. Render its actual
            // canvas through a camera so the labels and spacing can still be inspected.
            var panel=menu.foreground.GetComponentInParent<Canvas>().rootCanvas;
            var ui=new GameObject("Selector preview").AddComponent<Camera>();
            ui.targetTexture=new RenderTexture(1280,720,24);
            ui.clearFlags=CameraClearFlags.SolidColor;
            ui.backgroundColor=Color.black;
            panel.renderMode=RenderMode.ScreenSpaceCamera;
            panel.worldCamera=ui;
            panel.planeDistance=1;
            for(int k=0;k<8;k++)yield return null;
            Capture(ui,"Selector");
            panel.renderMode=RenderMode.ScreenSpaceOverlay;
            var surface=ui.targetTexture;
            ui.targetTexture=null;
            surface.Release();
            Destroy(ui.gameObject);
            Button("ENTER DUNGEON").onClick.Invoke();
            if(Application.isEditor || Tour)Time.captureDeltaTime=1f/36;
            var target=new RenderTexture(1120,630,24);
            var views=new List<(int,int)>{(9,13037),(2,15563),(3,13458),(20,13037)};
            if(Application.isEditor || Tour)views.AddRange(new[]{(2,13037),(2,20615),(2,28193),(3,15984),(3,26088),(16,13037)});
            if(Ecology)
            {
                while(FloorTransition.Active)yield return null;
                for(int tick=0;tick<12;tick++)yield return null;
                views.Add((2,13038));
                views.Add((2,13064)); // Low nest.
                views.Add((13,13053)); // Goblins occupying a shrine.
            }
            foreach(var pair in views)
            {
                int depth=pair.Item1;
                if(depth!=9)Check(FloorTransition.Begin(9,depth,pair.Item2,.05f),"preview transition "+depth);
                while(FloorTransition.Active)yield return null;
                for(int k=0;k<12;k++)yield return null;
                var map=Object.FindAnyObjectByType<DungeonVisualizer>();
                Check(!Campaign.Active && map.config.depth==depth && map.seed==pair.Item2 && map.FailedPasses.Count==0,"preview "+depth);
                var player=Object.FindAnyObjectByType<FirstPersonController>();
                var body=player.GetComponent<CharacterController>();
                var cam=Camera.main;
                cam.targetTexture=target;
                Check(map.Generator.Regions.Sites.Count==DepthAtlas.Current.At(depth).count,"pockets "+map.Generator.Regions.Describe());
                var site=map.Generator.Regions.Sites[0];
                player.PreviewRegion();
                var at=map.transform.position+((Vector3)site.Cell+new Vector3(.5f,0,.5f))*map.cellSize;
                Check(Vector3.Distance(player.transform.position,at)<17,"F11 "+depth);
                player.enabled=false;
                body.enabled=false;
                if(Application.isEditor || Tour)
                foreach(var s in map.Generator.Regions.Sites)
                {
                    var room=map.Generator.Rooms.First(r=>r.Contains(s.Cell));
                    Vector3 Mid(Vector3Int cell)=>map.transform.position+((Vector3)cell+new Vector3(.5f,0,.5f))*map.cellSize;
                    var center=Mid(s.Cell)+Vector3.up*1.24f;
                    string title="D"+depth.ToString("00")+"-"+s.Definition.habitat;
                    if(Ecology)title+="-"+pair.Item2;
                    if(Tour)
                    {
                        if(s.Cell!=site.Cell)
                        {
                            body.enabled=true;
                            player.PreviewRegion();
                            body.enabled=false;
                        }
                        Check(Vector3.Distance(player.transform.position,center)<17,"F11 "+title);
                        Debug.Log("Tour "+title+" "+room.Type+" "+room.Bounds);
                        for(int k=0;k<48;k++)yield return null;
                        Capture(cam,title+"-arrival");
                    }
                    float best=-100;
                    var view=center-Vector3.forward;
                    foreach(var c in room.Bounds.allPositionsWithin)
                    {
                        if(c.y!=s.Cell.y || !room.Contains(c) || room.Holes.Contains(c))continue;
                        var point=Mid(c)+Vector3.up*1.61f;
                        var dir=center-point;
                        float score=-Mathf.Abs(dir.magnitude-5.7f)+Mathf.Min(Mathf.Abs(dir.x),Mathf.Abs(dir.z))*.34f;
                        if(Physics.CheckSphere(point,.38f,~0,QueryTriggerInteraction.Ignore))score-=20;
                        if(Physics.Raycast(point,dir,dir.magnitude-.7f,~0,QueryTriggerInteraction.Ignore))score-=9;
                        if(score>best){best=score;view=point;}
                    }
                    player.transform.position=view-Vector3.up*.63f;
                    cam.transform.SetPositionAndRotation(view,Quaternion.LookRotation(center-view));
                    Physics.SyncTransforms();
                    bool walk=Tour && depth==2 && (s.Definition.habitat is RegionDefinition.Habitat.Infestation or RegionDefinition.Habitat.Water);
                    void Frame(int frame)=>Capture(cam,Path.Combine(Frames,title+"-"+frame.ToString("000")));
                    for(int k=1;k<=72;k++)
                    {
                        yield return null;
                        if(Film && walk && k>36)Frame(k-36);
                    }
                    Capture(cam,title);
                    if(Ecology)
                    {
                        var aim=center-Vector3.up*.99f;
                        var closePose=new Pose(view,cam.transform.rotation);
                        if(s.Definition.habitat==RegionDefinition.Habitat.Infestation)
                            aim.y=Mid(s.Cell).y+room.Bounds.size.y*map.cellSize-.35f;
                        cam.transform.rotation=Quaternion.LookRotation(aim-view);
                        for(int f=0;f<13;f++)yield return null;
                        Capture(cam,title+"-detail");
                        var effect=map.GetComponentsInChildren<RegionalEffects>(true)
                            .FirstOrDefault(e=>e.name=="Region "+s.Definition.habitat);
                        bool brood=s.Definition.habitat==RegionDefinition.Habitat.Infestation;
                        var spider=brood ? map.GetComponentsInChildren<DungeonRat>(true)
                            .Where(r=>r.name=="Brood Spider" && room.Contains(Vector3Int.FloorToInt((r.transform.position-map.transform.position)/map.cellSize)))
                            .OrderByDescending(r=>r.transform.position.y).ThenBy(r=>(r.transform.position-center).sqrMagnitude).FirstOrDefault():null;
                        if(effect || spider)
                        {
                            var focus=effect?effect.Focus:spider.transform.position;
                            var toCenter=Vector3.ProjectOnPlane(center-focus,Vector3.up);
                            if(toCenter.sqrMagnitude<1)toCenter=Vector3.ProjectOnPlane(view-focus,Vector3.up);
                            var eye=focus+toCenter.normalized*(brood?1.55f:2.4f);
                            eye.y=brood?focus.y-1.4f:Mid(s.Cell).y+1.51f;
                            if(!brood)focus.y+=.22f;
                            else if(focus.y<Mid(s.Cell).y+2)eye.y=Mid(s.Cell).y+1.55f;
                            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                            for(int f=0;f<(brood?19:5);f++)yield return null;
                            if(effect && effect.TryGetComponent<MeshRenderer>(out var marks))
                                Check(marks.enabled && marks.sharedMaterial.shader.isSupported,"floor effects "+title);
                            if(effect && s.Definition.habitat==RegionDefinition.Habitat.Occupation)
                                Check(effect.GetComponentsInChildren<HeldTorchFire>().All(f=>f.isActiveAndEnabled) &&
                                    effect.GetComponentsInChildren<MeshRenderer>().Length>=4,"fire volume "+title);
                            closePose=new Pose(eye,cam.transform.rotation);
                            Capture(cam,title+"-focus");
                        }
                        if(s.Definition.habitat==RegionDefinition.Habitat.Embers)
                        {
                            var ash=map.GetComponentInChildren<AshElemental>();
                            Check(ash && ash.GetComponentsInChildren<HeldTorchFire>().Length==3,"living flame");
                            var coal=ash.transform.position+Vector3.up;
                            var close=Vector3.MoveTowards(coal,view,2.9f);
                            cam.transform.SetPositionAndRotation(close,Quaternion.LookRotation(coal-close));
                            for(int k=0;k<6;k++)yield return null;
                            closePose=new Pose(close,cam.transform.rotation);
                            Capture(cam,title+"-focus");
                        }
                        if(Clips)
                        {
                            bool tight=title is "D02-Infestation-13064" or "D02-Occupation-28193" or "D03-Desecration-15984" or "D16-Embers-13037";
                            if(tight || title is "D02-Slime-15563" or "D20-Corruption-13037" or "D03-Haunted-26088" or "D02-Dawn-13037")
                            {
                                if(tight)cam.transform.SetPositionAndRotation(closePose.position,closePose.rotation);
                                else cam.transform.SetPositionAndRotation(view,Quaternion.LookRotation(aim-view));
                                for(int k=1;k<=144;k++)
                                {
                                    if(brood && spider)
                                        cam.transform.rotation=Quaternion.LookRotation(spider.transform.position-closePose.position);
                                    yield return null;
                                    Capture(cam,title+"-"+k.ToString("000"));
                                }
                                Debug.Log("Ecology clip "+title);
                            }
                        }
                        cam.transform.SetPositionAndRotation(view,Quaternion.LookRotation(center-view));
                    }
                    if(walk)
                    {
                        var into=Vector3.ProjectOnPlane(center-view,Vector3.up);
                        var end=view+into;
                        if(Physics.SphereCast(view,.28f,into.normalized,out var stop,into.magnitude,~0,QueryTriggerInteraction.Ignore))
                            end=view+into.normalized*Mathf.Max(0,stop.distance-.2f);
                        for(int k=1;k<=84;k++)
                        {
                            player.transform.position=Vector3.Lerp(view,end,k/84f)-Vector3.up*.63f;
                            yield return null;
                            if(Film)Frame(36+k);
                            if(k%21==0)Capture(cam,title+"-walk"+k);
                        }
                    }
                }
                cam.targetTexture=null;
            }
            Time.captureDeltaTime=0;
            target.Release();
            Check(Campaign.Begin(false),"isolated save");
            var r=Campaign.Run;
            r.depth=2;r.seed=12345;r.stage=Campaign.Stage.Expedition;
            r.story=StoryBeat.MetTom|StoryBeat.Answer; // measure an ordinary, already answered lever
            r.secured=r.carried=new Campaign.Kit{weapon="Weapon_Sword_01"};
            r.health=100;r.mana=PlayerMana.Capacity;r.collapsed=true;
            r.gear=GearLedger.Begin(r);r.gear.highestLanding=2;r.gear.FinishRoute(1);
            Check(Campaign.Save() && Campaign.Load()!=null,"campaign D2");
            Check(FloorTransition.Begin(2,2,r.seed,.05f),"load prison");
            while(FloorTransition.Active)yield return null;
            yield return new WaitForSecondsRealtime(1.15f);
            var actor=Object.FindAnyObjectByType<CampaignPlayer>();
            var cc=actor.GetComponent<CharacterController>();
            var motor=actor.GetComponent<FirstPersonController>();
            var stair=Object.FindAnyObjectByType<DepthCrossing>();
            var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
            var original=vis.Generator.Regions.Describe();
            Check(stair && Object.FindObjectsByType<DawnSeals>().Length==0,"stair, no loose seals");
            for(int trip=0;trip<2;trip++)
            {
                bool down=trip==0;
                motor.enabled=false;cc.enabled=false;
                actor.transform.position=stair.transform.TransformPoint(down?4.1f:7.9f,.99f,0);
                cc.enabled=true;Physics.SyncTransforms();
                for(int i=0;i<700 && !stair.Prepared;i++)yield return null;
                yield return new WaitForSecondsRealtime(.55f);
                Check(stair.Prepared && stair.CanPull(stair.Control,actor.transform),"lever "+trip);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                var times=new List<double>(900);
                double previous=0;
                stair.Control.Interact(actor.transform);
                Check(DepthCrossing.Streaming,"stream "+trip);
                string phase="";
                double peak=0;
                while(DepthCrossing.Streaming && times.Count<12000)
                {
                    string name=stair.Phase;
                    yield return null;
                    double now=watch.Elapsed.TotalMilliseconds,ms=now-previous;
                    times.Add(ms);
                    if(ms>peak){peak=ms;phase=name;}
                    previous=now;
                }
                Check(!DepthCrossing.Streaming,"handoff completed");
                times.Sort();
                Debug.Log($"7A crossing {trip} frames={times.Count} elapsed={previous:F1}ms p50={times[times.Count/2]:F1}ms p95={times[times.Count*95/100]:F1}ms peak={peak:F1}ms in {phase}");
                yield return new WaitForSecondsRealtime(1.36f);
                Check(r.depth==(down?3:2) && Campaign.Load()?.depth==r.depth && vis.FailedPasses.Count==0,"stream destination "+r.depth);
                if(down)
                {
                    Check(!FloorTransition.Begin(3,4,12345),"D4 blocked");
                    Check(!r.gear.wardenSlain && r.gear.recoveredSeals==0 && r.gear.completedDepths==3,"warden guarding");
                    foreach(var wait in DefeatAndLootRusk(actor,vis))yield return wait;
                    var recorded=Campaign.Load();
                    Check(recorded?.gear.recoveredSeals==8 && recorded.gear.completedDepths==7 && recorded.gear.placedSeals==0 &&
                        !FloorTransition.Begin(3,4,12345) && Object.FindObjectsByType<DawnSeals>().Length==0,"automatic seal and locked cap");
                    Check(MossStory.Record(r,StoryBeat.WetInk),"record register to reopen the court");
                    yield return null;
                    yield return new WaitForSeconds(1.1f);
                }
                else Check(original==vis.Generator.Regions.Describe() && Campaign.Load()?.gear.recoveredSeals==8,"same D2 and retained seal");
            }
        }
    }
}
#endif
