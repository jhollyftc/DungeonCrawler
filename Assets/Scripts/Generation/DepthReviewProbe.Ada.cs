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
            Check(vis && vis.config.depth==4 && vis.seed==13037 && vis.FailedPasses.Count==0 && scene && scene.Ada && scene.Ada.Ready,"D4 seed 13037, wall and voice");
            foreach(var ai in Object.FindObjectsByType<NpcBrain>())ai.enabled=false;
            foreach(var rat in Object.FindObjectsByType<DungeonRat>())rat.enabled=false;
            var cam=Camera.main;
            var actor=cam.GetComponentInParent<FirstPersonController>();
            actor.enabled=false;
            var cc=actor.GetComponent<CharacterController>();
            var ghost=scene.Ada.transform;
            var forward=ghost.forward;
            var at=ghost.position;
            var focus=at+Vector3.up;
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
            var stand=at-forward*1.56f+Vector3.up*.98f+ghost.right*.33f;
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
                called|=scene.Ada.Speaking;
            }
            Check(called && !scene.Playing && !scene.Heard,"call out of view, brief glance earns nothing");
            for(int i=0;i<90;i++){yield return null;track.Frame();}
            Check(scene.Playing,"attention starts the game");
            Look(start+Vector3.up*45,focus);
            for(int i=0;i<5;i++){yield return null;track.Frame();}
            Check(!scene.Heard && !scene.Playing,"departure cancels performance");
            if(RouteTest)
            {
                Look(stand+ghost.right*.56f,scene.transform.position);
                yield return null;
                scene.Interact(actor.transform);
                var checkpoint=Campaign.Load();
                Check(checkpoint.Saw(StoryBeat.Rations) && !checkpoint.Saw(StoryBeat.AdaCounting),
                    "read first without receiving credit for the interrupted count");
                Look(stand,focus);
            }
            else Check(actor.VisitAda(),"visit Ada from Test Dungeon");
            bool film=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-adaWallFilm");
            int frame=0;
            bool fading=false;
            for(int i=0;i<880 && (!scene.Heard || scene.Playing);i++)
            {
                yield return null;
                fading|=scene.Heard && scene.Playing;
                track.Frame();
                if(film)Capture(cam,Path.Combine(folder,(frame++).ToString("D3")));
                if(i%60==0)Capture(cam,Path.Combine(folder,"Wall"+i));
            }
            Check(fading && scene.Heard && !scene.Playing && scene.Read==RouteTest,
                "last words saved before departure, independent of the ration list");
            Look(stand+ghost.right*.56f,scene.transform.position);
            yield return null;
            Capture(cam,Path.Combine(folder,"Rations"));
            var interaction=actor.GetComponentInChildren<PlayerInteractor>();
            Check(typeof(PlayerInteractor).GetField("current",System.Reflection.BindingFlags.NonPublic|
                System.Reflection.BindingFlags.Instance).GetValue(interaction)==(object)scene,"aim at the ration list");
            scene.Interact(actor.transform);
            Check(scene.Read,"examined ration list");
            cam.targetTexture=null;
            rt.Release();
            Time.captureDeltaTime=0;
            track.Dispose();
            if(RouteTest)
            {
                Check(Campaign.Load().Saw(StoryBeat.AdaCounting|StoryBeat.Rations),"both entries survive reload");
                Check(Campaign.Begin(true) && FloorTransition.Begin(4,4,Campaign.Run.seed,.05f),"continue");
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSecondsRealtime(.8f);
                var resumed=Object.FindAnyObjectByType<AdaEncounter>();
                Check(resumed && resumed.Read && resumed.Heard && !resumed.Ada,"no replay on Continue");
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
                Check(!Campaign.Active && !File.Exists(SaveFile) && Campaign.Summit==3,"independent preview, cap 3");
            }
        }
    }
}
#endif
