#if UNITY_EDITOR
using System;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DungeonGen
{
    public static class StoryChecks
    {
        public static void Play()
        {
            Run();
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            UnityEditor.EditorApplication.EnterPlaymode();
        }

        static void Require(bool ok,string detail)
        {
            if(!ok)throw new Exception("Story progression failed "+detail);
        }

        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException();
            EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
            var vis=UnityEngine.Object.FindAnyObjectByType<DungeonVisualizer>();
            Require(!Campaign.Active && Campaign.Summit==DepthAtlas.Finale,"isolated atlas");
            var r=new Campaign.Record{depth=2,stage=Campaign.Stage.Expedition,gear=new GearLedger{highestLanding=2}};
            Require(r.OwesAnswer(3) && !r.OwesAnswer(1) && !r.OwesAnswer(2),"new landing only");
            r.story=StoryBeat.MetTom;
            Require(r.OwesAnswer(3) && !r.Saw(StoryBeat.Transfer|StoryBeat.Promise),"intro is not an answer");
            r.story|=StoryBeat.Answer;
            Require(!r.OwesAnswer(3) && r.AfterDeath().Saw(StoryBeat.MetTom|StoryBeat.Answer),"death");
            r.story=StoryBeat.None;
            r.gear.highestLanding=3;
            Require(!r.OwesAnswer(3) && !r.Saw(StoryBeat.Transfer),"old unlocked landing");
            for(int i=0;i<5;i++)Require(MossStory.Tap(i)?.length>.3f,"knock "+i);
            Require(Resources.Load<Texture2D>("Moss/Thomas") && Resources.Load<Shader>("Moss/Remembrance"),"art");
            int cells=0,pairs=0,stairs=0,paths=0;
            for(int d=1;d<=3;d++)
            for(int i=0;i<12;i++)
            {
                var cfg=vis.config.Next(d);
                cfg.recipeRooms=true;
                var g=new DungeonGenerator(cfg,12345+i*967);
                g.Generate();
                if(d==1)g.Road=SanctuaryRoad.Plan(g);
                else DescentPort.Reserve(g,d,null);
                g.ProtectArrivals();
                var chosen=MossStory.Cell(g,d,out var pair);
                Require(chosen==MossStory.Cell(g,d,out var repeat) && pair==repeat,"repeatability");
                if(chosen!=null)
                {
                    cells++;
                    Require(!g.IsManholeOpening(chosen.HallCell) && !g.NearStair(chosen.HallCell,0),"clear approach");
                    if(pair!=null)
                    {
                        Require(d==2 && pair.Direction==chosen.Direction && (pair.HallCell-chosen.HallCell).sqrMagnitude==4,"adjacency");
                        pairs++;
                    }
                }
                bool exit=g.Rooms.Exists(room=>room.Type==RoomType.Exit);
                if(d==2 && g.Descent!=null)stairs++;
                if(d==1 && g.Road!=null)paths++;
                Require(exit || d==1 && g.Road!=null,"fallback");
                g.Prisons.Clear();
                Require(MossStory.Cell(g,d,out _)==null,"empty layout");
            }
            Debug.Log($"9A PASS 36 layouts, {cells} preferred cell sites, {pairs} adjacent pairs, {paths} Sanctuary roads, {stairs} descent levers, 36 fallback checks");
        }
    }
}
#endif
