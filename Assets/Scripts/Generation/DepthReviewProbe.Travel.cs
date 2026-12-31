#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    // -depthReview -travelReview uses a unique disposable save. Only this
    // session enables the fourth landing, without changing the authored atlas.
    internal sealed partial class DepthReviewProbe
    {
        IEnumerable DefeatAndLootRusk(CampaignPlayer actor,DungeonVisualizer vis)
        {
            var r=Campaign.Run;
            var ascent=actor.GetComponent<PrisonAscent>();
            var boss=ascent.Warden;
            Check(boss && !boss.IsDead && !r.gear.wardenSlain,"Warden present");
            foreach(var wait in EnterCourt(actor,vis))yield return wait;
            boss.TakeDamage(new DamageInfo{amount=10000,point=boss.transform.position+Vector3.up,direction=Vector3.back});
            yield return null;
            Check(boss.IsDead && r.gear.ruskFallen && !r.gear.OfficeKey && !r.gear.ruskSwordTaken &&
                !r.gear.stored.Any(p=>p.key=="Gatewarden" || p.key==RuskBlade.Key),"Warden's loot stays on the body");
            var controller=actor.GetComponent<CharacterController>();
            controller.enabled=false;
            actor.transform.position=boss.transform.position+Vector3.up*.98f;
            controller.enabled=true;
            Physics.SyncTransforms();
            Check(ascent.KeysAction && ascent.SwordAction,"both Warden pickups");
            ascent.KeysAction.Interact(actor.transform);
            yield return null;
            Check(r.gear.OfficeKey && r.gear.ruskKeysTaken && !r.gear.ruskSwordTaken,"keys collected independently");
            ascent.SwordAction.Interact(actor.transform);
            yield return null;
            Check(r.gear.ruskSwordTaken && r.gear.landing.All().Count(item=>item.key==RuskBlade.Key)==1,
                "one greatsword in the expedition kit");
        }

        IEnumerator TravelReview()
        {
            Application.runInBackground=true;
            Time.timeScale=1;
            AudioListener.volume=0;
            yield return new WaitForSecondsRealtime(1);
            Check(!DepthAtlas.Current.At(4).campaignReady && !DepthAtlas.Current.Playable(5),"normal cap intact");
            Check(Campaign.Begin(false),"isolated route save");
            var r=Campaign.Run;
            r.depth=2;r.seed=12345;r.stage=Campaign.Stage.Expedition;
            r.secured=r.carried=new Campaign.Kit{weapon="Weapon_Sword_01"};
            r.health=100;r.mana=PlayerMana.Capacity;r.collapsed=true;
            r.gear=GearLedger.Begin(r);r.gear.highestLanding=2;r.gear.FinishRoute(1);
            Check(Campaign.Save() && Campaign.Load()!=null,"load D2");
            FloorTransition.Enter("DungeonProc",.05f);
            while(FloorTransition.Active)yield return null;
            yield return new WaitForSecondsRealtime(1.12f);
            var actor=Object.FindAnyObjectByType<CampaignPlayer>();
            var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
            Check(actor && vis && vis.config.depth==2,"enter prison");
            var seeds=new int[5];
            var layouts=new string[5];
            Vector3 chestAt=default,doorAt=default;
            int spiders=0;
            var testLoot=Possession.New(GearBook.Thorn);
            foreach(int destination in new[]{3,4,3,2,0})
            {
                int here=r.depth;
                if(here==3 && destination==2)
                {
                    Check(Campaign.Begin(true),"Continue on middle landing");
                    r=Campaign.Run;
                    Check(FloorTransition.Begin(here,here,r.seed,.05f),"reload middle landing");
                    while(FloorTransition.Active)yield return null;
                    yield return new WaitForSeconds(.8f);
                    actor=Object.FindAnyObjectByType<CampaignPlayer>();
                    vis=Object.FindAnyObjectByType<DungeonVisualizer>();
                    var corpse=actor.GetComponent<PrisonAscent>().Warden;
                    Check(corpse && corpse.IsDead && r.gear.ruskFallen && r.gear.ruskKeysTaken && r.gear.ruskSwordTaken &&
                        r.CanTravel(4) && r.CanTravel(2) && r.gear.landing.All().Count(item=>item.key==RuskBlade.Key)==1 &&
                        !r.gear.stored.Any(item=>item.key=="Gatewarden"),"fallen Warden, one greatsword and both exits");
                    var armor=corpse.GetComponent<RuskMantle>();
                    Check(armor && armor.Hips.position.y-corpse.transform.position.y<.5f &&
                        !armor.Sword.gameObject.activeSelf && armor.keys.localScale==Vector3.zero &&
                        !corpse.GetComponent<NpcBrain>().enabled,"no respawn or duplicate gear on restored body");
                }
                var player=actor.GetComponent<SoulTravel>();
                var map=vis.GetComponent<DungeonMapper>();
                if(here==4)
                {
                    // Walk into a prepared recall portal at the start room, reload
                    // the suspended world from disk and use the paired gate back.
                    var start=vis.Generator.Rooms.First(room=>room.Type==RoomType.Start);
                    var at=vis.transform.position+((Vector3)start.InteriorFloorCell+new Vector3(.5f,0,.5f))*vis.cellSize;
                    var body=actor.GetComponent<CharacterController>();
                    body.enabled=false;
                    actor.transform.position=at+Vector3.up*.98f;
                    body.enabled=true;
                    Physics.SyncTransforms();
                    r.charge=100;
                    typeof(SoulTravel).GetMethod("Open",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                        .Invoke(player,new object[]{at+Vector3.forward,Vector3.forward});
                    player.Cross();
                    Check(r.linked && r.charge==0 && r.visited.Count==2,"recall with two saved depths");
                    while(FloorTransition.Active)yield return null;
                    yield return new WaitForSeconds(.65f);
                    Check(Campaign.Begin(true) && Campaign.Run.linked,"Continue suspended expedition");
                    r=Campaign.Run;
                    Check(FloorTransition.Begin(4,4,r.seed,.05f,true),"reload Sanctuary");
                    while(FloorTransition.Active)yield return null;
                    yield return new WaitForSeconds(.67f);
                    player=Object.FindAnyObjectByType<SoulTravel>();
                    Check(player.Linked && player.Gate,"paired portal survives reload");
                    player.Cross();
                    while(FloorTransition.Active)yield return null;
                    yield return new WaitForSeconds(.6f);
                    actor=Object.FindAnyObjectByType<CampaignPlayer>();
                    vis=Object.FindAnyObjectByType<DungeonVisualizer>();
                    player=actor.GetComponent<SoulTravel>();
                    map=vis.GetComponent<DungeonMapper>();
                    Check(!r.linked && r.stage==Campaign.Stage.Expedition && r.depth==4 &&
                        r.visited.Count==2 && r.charge==0 && vis.seed==r.seed,"resume D4");
                }
                var stairs=Object.FindObjectsByType<DepthCrossing>();
                Check(stairs.Length==(here==3?2:1) && vis.FailedPasses.Count==0,"stairs D"+here);
                if(layouts[here]==null)
                {
                    seeds[here]=vis.seed;
                    layouts[here]=vis.Generator.Regions.Describe();
                    map.ReceivePin(vis.Generator.Rooms[0].InteriorFloorCell,0,"D"+here,null);
                    if(here==2)
                    {
                        r.wellSpent=true;
                        var guard=Object.FindObjectsByType<GoblinBodyLanguage>().OrderBy(g=>(g.transform.position-actor.transform.position).sqrMagnitude).First(g=>g.GetComponent<NpcBrain>());
                        var mind=guard.GetComponent<NpcBrain>();
                        Check(Mathf.Approximately(mind.goblinFlightChance,.16f),"goblin courage "+mind.goblinFlightChance);
                        mind.enabled=true;
                        mind.goblinFlightChance=1;
                        var hp=guard.GetComponent<Health>();
                        hp.SyncLife(hp.max*.16f);
                        for(int i=0;i<12 && !mind.Disarmed;i++)yield return null;
                        Check(mind.Disarmed,"forced surrender");
                        var chest=Object.FindObjectsByType<ChestHinge>(FindObjectsInactive.Include)
                            .First(c=>!c.Stash && !c.GetComponentInParent<ChestMimic>() && !c.GetComponentInParent<CampaignWing>());
                        chestAt=chest.transform.position;
                        chest.RestoreLid(false,true,true);
                        var door=Object.FindObjectsByType<PhysicsDoor>().First(d=>!d.GetComponentInParent<CampaignWing>());
                        doorAt=door.transform.position;
                        door.Lock();
                        RelicPickup.Make(actor.transform.position+Vector3.forward,testLoot.key).identity=testLoot.id;
                        spiders=Object.FindObjectsByType<DungeonRat>(FindObjectsInactive.Include).Count(s=>s.IsSpider);
                        var spider=Object.FindObjectsByType<DungeonRat>().FirstOrDefault(s=>s.IsSpider);
                        if(spider)
                        {
                            var skin=spider.GetComponentInChildren<SkinnedMeshRenderer>();
                            Check(skin.sharedMaterial.IsKeywordEnabled("_SPIDER_EYES") &&
                                skin.sharedMaterial.GetFloat("_SpiderGlint")>0,"living spider glint");
                            spider.GetComponent<Health>().TakeDamage(new DamageInfo{amount=5000,point=spider.transform.position});
                            var props=new MaterialPropertyBlock();
                            skin.GetPropertyBlock(props);
                            Check(props.HasFloat("_SpiderGlint") && props.GetFloat("_SpiderGlint")==0,"spider death");
                        }
                    }
                }
                else
                {
                    Check(seeds[here]==vis.seed && layouts[here]==vis.Generator.Regions.Describe(),"same layout D"+here);
                    Check(map.CopySurvey().notes.Any(m=>m.note=="D"+here),"map pin D"+here);
                    Check(r.wellSpent==(here==2),"well D"+here);
                    if(here==2)
                    {
                        Check(Object.FindObjectsByType<ChestHinge>(FindObjectsInactive.Include).Any(c=>
                            c.Opened && !c.Locked && (c.transform.position-chestAt).sqrMagnitude<.04f),"open chest restored");
                        Check(Object.FindObjectsByType<PhysicsDoor>(FindObjectsInactive.Include).Any(d=>
                            d.IsLocked && (d.transform.position-doorAt).sqrMagnitude<.04f),"door restored");
                        Check(Object.FindObjectsByType<RelicPickup>().Count(item=>item.identity==testLoot.id)==1,"one copy of dropped relic");
                        var surrendered=Object.FindObjectsByType<NpcBrain>().FirstOrDefault(b=>b.Disarmed);
                        Check(surrendered && surrendered.CourageTested &&
                            !surrendered.GetComponent<RandomMeshSelector>().meshObjects.Any(item=>item && item.GetComponent<MeshRenderer>().enabled),
                            "surrender survives streaming");
                        int now=Object.FindObjectsByType<DungeonRat>(FindObjectsInactive.Include).Count(s=>s.IsSpider);
                        Check(now==spiders-1,"defeated spider stays dead "+spiders+" to "+now);
                    }
                }
                if(destination==0)break;
                var stair=stairs.Single(s=>s.Port.destination==destination);
                if(here==3 && destination==4)
                {
                    Check(!r.CanTravel(4) && !FloorTransition.Begin(3,4,12345) && r.CanTravel(2),"Warden blocks only descent");
                    foreach(var wait in DefeatAndLootRusk(actor,vis))yield return wait;
                    var record=Campaign.Load();
                    Check(record?.gear.recoveredSeals==8 && record.gear.completedDepths==7 &&
                        !record.CanTravel(4) && !record.CanStart(4) && record.NeedsRegister &&
                        !FloorTransition.Begin(3,4,12345),"victory persists but the first descent needs the office");
                    Check(vis.Generator.Office!=null && MossStory.Record(r,StoryBeat.WetInk),"record office memory");
                    yield return null;
                    yield return new WaitForSeconds(1.1f);
                    Check(r.CanTravel(4) && Campaign.Load().CanTravel(4),"witnessing the register releases the stair");
                }
                var cc=actor.GetComponent<CharacterController>();
                actor.GetComponent<FirstPersonController>().enabled=false;
                cc.enabled=false;
                actor.transform.position=stair.transform.TransformPoint(destination>here?4.1f:7.9f,.99f,r.OwesAnswer(destination)?-.74f:0);
                cc.enabled=true;Physics.SyncTransforms();
                for(int i=0;i<1500 && !stair.Prepared;i++)yield return null;
                yield return new WaitForSeconds(.6f);
                Check(stair.Prepared && stair.CanPull(stair.Control,actor.transform),"pull to D"+destination);
                bool rush=r.OwesAnswer(destination);
                if(rush)
                {
                    Check(stair.Control.Prompt=="Answer and pull lever","one input to answer");
                    stair.Toggle();
                    Check(!DepthCrossing.Streaming && !FloorTransition.Begin(2,3,123),"direct calls cannot skip the exchange");
                    // Give the initial arrival quiet period time to finish before using the lever.
                    yield return new WaitForSeconds(2.6f);
                }
                stair.Control.Interact(actor.transform);
                if(rush)
                {
                    Check(!r.Saw(StoryBeat.Answer),"answer not recorded on press");
                    var tom=actor.GetComponent<PrisonAscent>().story.GetComponentInChildren<MossEcho>();
                    Camera.main.transform.LookAt(tom.transform.position+Vector3.up*1.29f);
                    Check(tom.InView(Camera.main),"face Tom by the lever "+stair.transform.InverseTransformPoint(tom.transform.position));
                    // The reveal, two full spoken lines and five taps exceed 13 seconds.
                    float until=Time.time+24;
                    while(!DepthCrossing.Streaming && Time.time<until)yield return null;
                    Check(r.Saw(StoryBeat.MetTom|StoryBeat.Answer) && Campaign.Load().Saw(StoryBeat.Answer),"caught up before transfer ("+r.story+")");
                }
                Check(DepthCrossing.Streaming,"start transfer");
                for(int i=0;DepthCrossing.Streaming && i<12000;i++)yield return null;
                yield return new WaitForSeconds(1.28f);
                var saved=Campaign.Load();
                Check(!DepthCrossing.Streaming && r.depth==destination && saved?.depth==destination &&
                    saved.visited.Count==layouts.Count(s=>s!=null)-(layouts[destination]!=null?1:0) &&
                    saved.Landing(here)?.seed==seeds[here],"arrive D"+destination);
            }
            Check(r.gear.recoveredSeals==8 && r.gear.highestLanding==4 && r.charge==0 && actor.Walkable &&
                actor.GetComponent<SoulTravel>().WalkHome() && Campaign.Load()?.onFoot==true,"walk home with empty gem");
            Check(r.CanStart(4) && !r.CanStart(5),"shortcut respects cap");
            var dead=r.AfterDeath();
            Check(dead.charge==0 && dead.memory==null && dead.visited.Count==0 && dead.CanStart(4) &&
                dead.gear.recoveredSeals==8,"death clears only expedition progress");
            var legacy=Campaign.Load();
            legacy.version=22;
            legacy.adjacent=legacy.Landing(3);
            legacy.visited=null;
            legacy.gear.highestLanding=3;
            System.IO.File.WriteAllText(Campaign.FileName,JsonUtility.ToJson(legacy));
            var migrated=Campaign.Load();
            Check(migrated!=null && migrated.visited.Count==1 && migrated.Landing(3).seed==seeds[3] &&
                migrated.memory.seed==seeds[2] && migrated.onFoot,"version 22 adjacent landing migrated");
            Check(!DepthAtlas.Current.At(4).campaignReady,"atlas unchanged");
            Campaign.Depart(actor.gameObject,4,r.Landing(4).seed);
            var jumped=Campaign.Load();
            Check(jumped.depth==4 && jumped.memory.seed==seeds[4] &&
                jumped.Landing(2).wellSpent && jumped.Landing(3).seed==seeds[3] &&
                jumped.CanTravel(3),"earned shortcut retains the expedition");
            jumped.ClearDepth();
            Check(jumped.memory==null && jumped.visited.Count==0 && !jumped.linked &&
                jumped.gear.recoveredSeals==8,"retiring clears temporary records");
            int holes=0;
            for(int i=0;i<16;i++)
            {
                for(int id=2;id<=4;id++)
                {
                    int seed=12007+i*967;
                    var cfg=vis.config.Next(id);
                    cfg.recipeRooms=true;
                    var plan=new DungeonGenerator(cfg,seed);
                    plan.Generate();
                    DescentPort.Reserve(plan,id,null);
                    plan.Cavern=CavernBranch.Plan(plan);
                    if(id==3)
                    {
                        var port=OfficePort.Plan(plan);
                        Check(port!=null && port.cell==OfficePort.Plan(plan).cell &&
                            !plan.OutsidePassage(port.cell,port.direction),"office clear of both stairs "+seed);
                        for(int x=-2;x<=2;x++)
                        for(int z=-2;z<=2;z++)
                        {
                            var tile=port.centre+port.rotation*new Vector3(3*x,1,OfficePort.CourtZ+3*z);
                            var cell=Vector3Int.FloorToInt(tile/3);
                            if(!port.Contains(tile) || plan.StairAt(tile)!=null ||
                                plan.Grid.InBounds(cell) && plan.Grid[cell]!=CellType.Empty)
                                throw new System.Exception("Obstructed chamber at "+tile+" seed "+seed);
                        }
                        Debug.Log($"5x5 clear seed {seed}, exit {port.atExit}, tall {port.highVault}, extended {port.endCells}");
                    }
                    if(id==2)plan.Refuge=SanctuaryLink.Plan(plan);
                    plan.ProtectArrivals();
                    if(id>2 && plan.Ascent==null || id<4 && plan.Descent==null || id==2 && plan.Refuge==null)
                    {
                        holes++;
                        Debug.Log("7B missing stair on D"+id+" seed "+seed);
                    }
                }
                yield return null;
            }
            Check(holes==0,"48 generated plans with physical stairs");
        }
    }
}
#endif
