#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        // With -storyReview use the normal Test Dungeon selector. With
        // -travelReview use a disposable save on the temporary fourth landing.
        IEnumerator AdaReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            Time.timeScale=1;
            yield return new WaitForSecondsRealtime(1);
            if(RouteTest)
            {
                Check(Campaign.Begin(false),"isolated fourth landing");
                var r=Campaign.Run;
                r.depth=4;r.seed=13037;r.stage=Campaign.Stage.Expedition;
                r.secured=r.carried=new Campaign.Kit{weapon="Weapon_Sword_01"};
                r.health=100;r.mana=PlayerMana.Capacity;r.collapsed=true;
                r.gear=GearLedger.Begin(r);
                r.gear.highestLanding=4;
                r.gear.FinishRoute(1);
                r.gear.FinishRoute(2);
                Check(r.gear.Defeat(3),"Warden unlocks fourth landing");
                Check(Campaign.Save() && Campaign.Load()!=null,"D4 saved");
                FloorTransition.Enter("DungeonProc",.05f);
            }
            else
            {
                Object.FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
                Button("TEST DUNGEON").onClick.Invoke();
                // Going through the canvas catches a seed box that displays a
                // value but cannot be clicked, which assigning text bypasses.
                yield return null;
                var seed=Object.FindAnyObjectByType<UnityEngine.UI.InputField>();
                var events=EventSystem.current;
                var click=new PointerEventData(events) {position=RectTransformUtility.WorldToScreenPoint(null,seed.transform.position)};
                var hits=new System.Collections.Generic.List<RaycastResult>();
                events.RaycastAll(click,hits);
                Check(hits.Count>0 && hits[0].gameObject==seed.gameObject,"clickable seed box");
                click.pointerPressRaycast=hits[0];
                ExecuteEvents.Execute(seed.gameObject,click,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(seed.gameObject,click,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(seed.gameObject,click,ExecuteEvents.pointerClickHandler);
                yield return null;
                Check(seed.isFocused && Mathf.Abs(seed.selectionAnchorPosition-seed.selectionFocusPosition)==seed.text.Length,
                    "first click selects the random seed");
                foreach(char digit in "13037")
                    seed.ProcessEvent(new Event{type=EventType.KeyDown,character=digit});
                Check(seed.text=="13037" && Button("ENTER DUNGEON").interactable,"replace the seed by typing");
                Button("+").onClick.Invoke();
                Button("+").onClick.Invoke();
                Button("ENTER DUNGEON").onClick.Invoke();
            }
            while(FloorTransition.Active)yield return null;
            yield return new WaitForSecondsRealtime(.8f);
            var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
            var scene=Object.FindAnyObjectByType<AdaEncounter>();
            Check(vis && vis.config.depth==4 && vis.seed==13037 && vis.FailedPasses.Count==0 && scene && scene.Ready,"D4 seed 13037, list and call");
            foreach(var ai in Object.FindObjectsByType<NpcBrain>())ai.enabled=false;
            foreach(var rat in Object.FindObjectsByType<DungeonRat>())rat.enabled=false;
            var cam=Camera.main;
            var actor=cam.GetComponentInParent<FirstPersonController>();
            actor.enabled=false;
            var cc=actor.GetComponent<CharacterController>();
            var forward=-scene.transform.forward;
            var focus=scene.transform.position;
            var start=actor.transform.position;
            var folder=Path.Combine(Root,"Logs",RouteTest?"AdaLanding":"AdaPlay");
            Directory.CreateDirectory(folder);
            var rt=new RenderTexture(1440,810,24);
            cam.targetTexture=rt;
            void Look(Vector3 position,Vector3 point)
            {
                cc.enabled=false;
                actor.transform.position=position;
                cc.enabled=true;
                cam.transform.rotation=Quaternion.LookRotation(point-cam.transform.position);
                Physics.SyncTransforms();
            }
            var stand=focus-forward*1.8f-Vector3.up*.38f;
            Check(scene.Hall && vis.Generator.Provision.room==scene.Hall,"walk-in Provisioner’s Hall attached to the route");
            var hall=scene.Hall.transform;
            var entrance=hall.TransformPoint(0,.98f,-8.92f);
            Look(entrance,focus);
            for(int settle=0;settle<18;settle++)yield return null;
            Capture(cam,Path.Combine(folder,"Approach"));
            for(int i=0;i<106;i++)
            {
                cc.Move(forward*.10f-Vector3.up*.016f);
                if(i==52)
                {
                    for(int settle=0;settle<18;settle++)yield return null;
                    Capture(cam,Path.Combine(folder,"Doorway"));
                }
            }
            Check(Vector3.Distance(stand,actor.transform.position)<.31f,"walk from the dungeon through both arches to the counter");
            Debug.Log($"9E from spawn {start} to {stand} facing {forward}");
            Look(stand,focus-forward*5);
            Time.captureDeltaTime=1f/24;
            using var track=new StoryAudio(folder);
            bool called=false;
            for(int i=0;i<99;i++)
            {
                if(i==75)Look(stand,focus);
                yield return null;
                track.Frame();
                called|=scene.Speaking;
            }
            Check(called && !scene.Playing && !scene.Heard && !scene.Read && !Object.FindAnyObjectByType<AdaAtTheWall>(),
                "call out of view, looking alone does not start the memory");
            if(!RouteTest)Check(actor.VisitAda(),"visit the list from Test Dungeon");
            yield return null;
            Capture(cam,Path.Combine(folder,"Rations"));
            var interaction=actor.GetComponentInChildren<PlayerInteractor>();
            Check(typeof(PlayerInteractor).GetField("current",System.Reflection.BindingFlags.NonPublic|
                System.Reflection.BindingFlags.Instance).GetValue(interaction)==(object)scene,"aim at the ration list");
            scene.Interact(actor.transform);
            var first=Object.FindAnyObjectByType<MemorySession>();
            Check(first && scene.Playing && !scene.Heard && !scene.Read,"open without awarding either discovery");
            var before=cam.transform.localPosition;
            var rotation=cam.transform.localRotation;
            var fov=cam.fieldOfView;
            bool Restored()=>Vector3.Distance(cam.transform.localPosition,before)<.001f &&
                Quaternion.Angle(cam.transform.localRotation,rotation)<.12f && Mathf.Abs(cam.fieldOfView-fov)<.01f;
            for(int i=0;i<1100 && first && first.Step<8;i++)
            {
                first.RehearseAction();
                yield return null;
                track.Frame();
            }
            Check(first && first.Step==8 && scene.Read && !scene.Heard,"list first, count still pending");
            first.Skip();
            yield return null;
            Check(!scene.Playing && Restored() && !Hitstop.Paused && !AudioListener.pause && scene.Read && !scene.Heard,
                "leave with only the list and resume control");
            if(RouteTest)
            {
                var checkpoint=Campaign.Load();
                Check(checkpoint.Saw(StoryBeat.Rations) && !checkpoint.Saw(StoryBeat.AdaCounting),
                    "read first without receiving credit for the interrupted count");
            }
            scene.Interact(actor.transform);
            var memory=Object.FindAnyObjectByType<MemorySession>();
            Check(memory && scene.Playing,"return after interruption");
            bool film=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-adaWallFilm");
            int frame=0;
            bool fading=false;
            bool live=false,returned=false;
            for(int i=0;i<2400 && memory && scene.Playing;i++)
            {
                if(memory.Step==2 && memory.View.enabled && !live)
                {
                    var surface=memory.transform.Find("From the register").GetComponent<UnityEngine.UI.RawImage>().material;
                    Check(Vector3.Distance(cam.transform.position,hall.TransformPoint(memory.View.transform.localPosition))<.002f &&
                        surface.GetFloat("_Live")>0 && surface.GetFloat("_Bleed")>0,"registered to the real ration list");
                    live=true;
                }
                if(memory.Waiting && memory.Prompt=="Set the bowl upright")
                {
                    Check(scene.Heard && !memory.View.enabled && scene.Hall.Mate.up.y<-.99f,"real counter returns before the optional gesture");
                    returned=true;
                }
                memory.RehearseAction();
                yield return null;
                fading|=scene.Heard && scene.Playing;
                track.Frame();
                if(!memory || !memory.View || !memory.View.targetTexture)continue;
                if(film)Capture(memory.View,Path.Combine(folder,(frame++).ToString("D4")));
                if(i%60==0)Capture(memory.View,Path.Combine(folder,"Wall"+i));
            }
            Check(live && returned && Restored() && scene.Hall.Mate.up.y>.99f && fading && scene.Heard && scene.Read &&
                !scene.Playing && !Hitstop.Paused && !AudioListener.pause,
                "last words saved before departure, then back to the ration list");
            Capture(cam,Path.Combine(folder,"BothBowls"));
            cam.targetTexture=null;
            rt.Release();
            Time.captureDeltaTime=0;
            track.Dispose();
            if(RouteTest)
            {
                Check(Campaign.Load().Saw(StoryBeat.AdaCounting|StoryBeat.Rations|StoryBeat.PlaceSet),"both entries and optional bowl survive reload");
                Check(Campaign.Begin(true) && FloorTransition.Begin(4,4,Campaign.Run.seed,.05f),"continue");
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSecondsRealtime(.8f);
                var resumed=Object.FindAnyObjectByType<AdaEncounter>();
                Check(resumed && resumed.Read && resumed.Heard && !resumed.Playing && !resumed.Speaking &&
                    resumed.Hall && resumed.Hall.Mate.up.y>.99f,"bowl still upright without replay on Continue");
            }
            else
            {
                Check(actor.VisitAda() && !scene.Heard,"explicit preview replay");
                foreach(int seed in new[]{12345,13038,13064,1769125445,-69755,15984})
                {
                    Check(FloorTransition.Begin(4,4,seed,.05f),"new layout "+seed);
                    while(FloorTransition.Active)yield return null;
                    yield return new WaitForSecondsRealtime(.45f);
                    var other=Object.FindAnyObjectByType<DungeonVisualizer>();
                    var visitor=Camera.main.GetComponentInParent<FirstPersonController>();
                    Check(other.seed==seed && other.FailedPasses.Count==0 && visitor.VisitAda(),"visit on "+seed);
                }
                Check(!Campaign.Active && !File.Exists(SaveFile) && Campaign.Summit==DepthAtlas.Finale,"independent preview, cap 20");
            }
        }
    }
}
#endif
