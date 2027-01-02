#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using DungeonGen;
using UnityEngine;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class DepthAtlasChecks
{
    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception("7A failed "+label);
    }
    public static void Run()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        var v=Object.FindAnyObjectByType<DungeonVisualizer>();
        var atlas=DepthAtlas.Current;
        Check(atlas==v.config.depthProfile.atlas && atlas.depths.Count==20,"scene atlas");
        var assets=new HashSet<GameObject>();
        var groups=new HashSet<GameObject>();
        var seenDecor=new HashSet<string>();
        var rewards=new List<int>();
        int tested=0;
        foreach(var d in atlas.depths)
        {
            Check(d.id==atlas.depths.IndexOf(d)+1 && atlas.For(d)!=null && atlas.Playable(d.id) && d.campaignReady==(d.id<=3),"id "+d.id);
            if(d.reward!=0)rewards.Add(d.id);
            Check(d.regions.Where(x=>x.definition && x.weight>0 && x.minDepth<=d.id)
                .Select(x=>x.definition).Distinct().Count()>=d.count,"pool "+d.id);
            foreach(var r in d.regions)
            {
                var zone=r.definition;
                Check(zone.props && zone.ambience && zone.props.entries.Count>0,"regional art");
                Check(zone.floorGroups!=null && (zone.floorGroups.Length>0 ||
                    zone.habitat is RegionDefinition.Habitat.Water or RegionDefinition.Habitat.Haunted or RegionDefinition.Habitat.Slime),"regional groups "+zone.Label);
                foreach(var p in zone.fringe?zone.floorGroups.Append(zone.fringe):zone.floorGroups)
                {
                    Check(p && !p.GetComponentInChildren<Collider>(true) && !p.GetComponentInChildren<MonoBehaviour>(true),
                        "visual only "+zone.Label);
                    if(!groups.Add(p))continue;
                    var parts=p.GetComponentsInChildren<MeshRenderer>(true);
                    Check(parts.Length>0 && parts.All(m=>m.sharedMaterials.All(mat=>mat && mat.shader && mat.shader.isSupported)),
                        "group art "+p.name);
                    var box=parts[0].bounds;
                    foreach(var mr in parts)box.Encapsulate(mr.bounds);
                    Check(box.size.x<2.6f && box.size.z<2.6f && box.size.y<2.2f,"group bounds "+p.name);
                }
                foreach(var e in zone.props.entries)
                {
                    Check(!e.guaranteed && e.tier==PropTier.StaticDecor && e.prefabs.Length>0,"safety");
                    foreach(var p in e.prefabs)
                    {
                        Check(p && p.name.StartsWith("Pocket_") && p.GetComponentsInChildren<Collider>(true).Length==0,"non-blocking model "+p?.name);
                        if(assets.Add(p))
                        {
                            var renderers=p.GetComponentsInChildren<Renderer>(true);
                            Check(renderers.Length>0,p.name);
                            var b=renderers[0].bounds;
                            foreach(var mr in renderers)b.Encapsulate(mr.bounds);
                            Check(b.size.x<2.2f && b.size.y<2 && b.size.z<2.2f,"tile fit "+p.name+" "+b);
                            Check(renderers.All(m=>m.sharedMaterials.All(mat=>mat && mat.shader && mat.shader.isSupported)),"shader "+p.name);
                            Debug.Log("7A art "+p.name+" "+renderers[0].bounds.size+" "+string.Join(",",renderers.SelectMany(x=>x.sharedMaterials).Select(m=>m?m.shader.name:"missing")));
                        }
                    }
                }
            }
            for(int n=0;n<(d.id<=3?6:2);n++)
            {
                int seed=13037+n*421;
                var config=v.config.Next(d.id);
                config.debugRegions=false;
                config.recipeRooms=n%2==1 && d.id<=3;
                var g=new DungeonGenerator(config,seed);
                g.Generate();
                var control=v.config.Next(d.id);
                control.recipeRooms=config.recipeRooms;
                control.legacyRegions=true;
                var old=new DungeonGenerator(control,seed);
                old.Generate();
                string label=$"D{d.id} / {seed}";
                var field=g.Regions;
                var draw=DungeonGenerator.DrawRegions(d.count,config.depthProfile.RegionsAt(d.id),new System.Random(seed ^ RegionField.SeedSalt));
                Check(old.Regions.Sites.Count==0 && field.Sites.Count==d.count && field.Sites.Select(s=>s.Definition)
                    .SequenceEqual(draw.Select(s=>s.Definition)),"draw "+label);
                Check(field.Sites.Select(s=>s.Cell).Distinct().Count()==d.count && field.Sites.Select(s=>s.Definition).Distinct().Count()==d.count,"duplicates "+label);
                for(int i=0;i<d.count;i++)
                {
                    var site=field.Sites[i];
                    Check(g.Rooms.Any(r=>RegionField.CanHost(r.Type) && r.Contains(site.Cell) && !r.Holes.Contains(site.Cell)),"site "+label);
                    var mid=(Vector3)site.Cell+Vector3.right*site.Radius*.5f;
                    Check(field.Influence(i,site.Cell)>field.Influence(i,mid) && field.Influence(i,mid)>0 &&
                        field.Influence(i,mid+Vector3.right*site.Radius)==0,"blend "+label);
                }
                Check(g.Rooms.Select(r=>(r.Bounds,r.Type)).SequenceEqual(old.Rooms.Select(r=>(r.Bounds,r.Type))) &&
                    g.Doors.Select(b=>(b.HallwayCell,b.Direction,b.HasDoor)).SequenceEqual(old.Doors.Select(b=>(b.HallwayCell,b.Direction,b.HasDoor))) &&
                    g.Stairs.Keys.SequenceEqual(old.Stairs.Keys) && g.FailedEdges==old.FailedEdges,"routes "+label);
                for(int i=0;i<g.Grid.Width*g.Grid.Height*g.Grid.Depth;i++)if(g.Grid[i]!=old.Grid[i])Check(false,"grid "+label);
                if(d.id<=3 || d.id==20 || n==0)
                {
                    var root=new GameObject("Pocket test");
                    var faces=new WallFaceRegistry();
                    DungeonKitPlacer.Enumerate(g,v.kit,new HashSet<string>(),(prefab,pos,rot,offset,cell)=>{},v.roomStyle,null,faces);
                    var props=RoomPropPlacer.Build(g,v.kit,v.roomStyle,3,root.transform,null,faces,new DecorPacking());
                    foreach(Transform child in props.transform)
                    {
                        if(!child.name.StartsWith("Pocket_"))continue;
                        Check(d.id!=1,"baseline");
                        seenDecor.Add(child.name);
                        Check(!child.GetComponentInChildren<Collider>(true),"unexpected collision "+child.name);
                        var prefab=groups.FirstOrDefault(p=>child.name==p.name+"(Clone)");
                        if(!prefab)continue;
                        // Wall fringe is attached just above the first course of
                        // masonry. Inspect the footprint directly below its pivot.
                        bool hanging=field.Sites.Any(site=>site.Definition.fringe==prefab);
                        var cell=Vector3Int.FloorToInt((child.position+Vector3.up*(hanging?-3:.03f))/3);
                        var host=g.RoomAt(cell);
                        Check(host!=null && !host.Holes.Contains(cell) && !g.IsManholeOpening(cell) &&
                            !RoomPropPlacer.ComputeZones(g,host).Reserved.Contains(cell),"threshold "+label+" "+child.name);
                    }
                    Object.DestroyImmediate(root);
                }
                tested++;
                if(n==0)Debug.Log("7A "+label+" "+g.Rooms.Count+" rooms "+field.Describe());
            }
        }
        var habitats=atlas.depths.SelectMany(d=>d.regions).Select(r=>r.definition.habitat).Distinct().ToList();
        Check(habitats.Count==10 && !habitats.Contains(RegionDefinition.Habitat.Overgrowth) &&
            habitats.Contains(RegionDefinition.Habitat.Slime),"ten merged habitats");
        Check(seenDecor.Count>0,"room dressing");
        Debug.Log("7A decor "+string.Join(", ",seenDecor));
        Check(rewards.SequenceEqual(new[]{3,9,12,18,20}),"mandatory guards");
        var gear=new GearLedger{highestLanding=3};
        gear.FinishRoute(1);gear.FinishRoute(2);gear.FinishRoute(3);
        Check(gear.completedDepths==3 && !gear.RouteClear(4) && !gear.Defeat(9),"cap");
        Check(gear.Defeat(3) && !gear.Defeat(3) && gear.wardenSlain && gear.recoveredSeals==8 && gear.completedDepths==7 && gear.RouteClear(4) && gear.RouteClear(20) && !gear.Defeat(9) && !gear.RouteClear(21) && DawnSeals.Valid(gear),"first victory");
        var run=new Campaign.Record{gear=gear,depth=3,stage=Campaign.Stage.Expedition};
        var saved=JsonUtility.FromJson<Campaign.Record>(JsonUtility.ToJson(run.AfterDeath()));
        Check(saved.gear.completedDepths==7 && saved.gear.recoveredSeals==8 && saved.CanStart(3) && !saved.CanStart(4),"death and reload");
        gear.recoveredSeals=gear.placedSeals=31;
        Check(!DawnSeals.Valid(gear),"prototype bypass");
        gear.MigratePrison(true);
        Check(gear.recoveredSeals==8 && gear.placedSeals==8 && DawnSeals.Valid(gear),"old gate");
        gear.recoveredSeals=gear.placedSeals=0;
        gear.MigratePrison(true);
        Check(gear.recoveredSeals==8 && gear.placedSeals==0 && DawnSeals.Valid(gear),"missed seal");
        gear.wardenSlain=false;
        gear.MigratePrison(true);
        Check(gear.recoveredSeals==0 && gear.completedDepths==3 && DawnSeals.Valid(gear),"old landing");
        if(DepthReviewProbe.Active)
        {
            var path=Campaign.FileName;
            var state=new Campaign.Record{version=21,stage=Campaign.Stage.Sanctuary,depth=1,collapsed=true,seed=72};
            state.gear=GearLedger.Begin(state);
            state.gear.highestLanding=3;
            state.gear.wardenSlain=true;
            state.gear.recoveredSeals=state.gear.placedSeals=DawnSeals.All;
            var json=JsonUtility.ToJson(state,true);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllText(path,json);
            Check(Campaign.Begin(true) && Campaign.Run.gear.placedSeals==8 && Campaign.Save(),"v21 disk migration");
            Check(System.IO.File.ReadAllText(path+".pre-regions")==json && Campaign.Load().gear.recoveredSeals==8 && !DawnSeals.Open,"legacy backup");
            state.depth=4;
            json=JsonUtility.ToJson(state,true);
            System.IO.File.WriteAllText(path,json);
            Check(Campaign.Load()==null && Campaign.LaterSave && !Campaign.Begin(false) &&
                System.IO.File.ReadAllText(path)==json,"future save protected");
            System.IO.File.WriteAllText(path,JsonUtility.ToJson(new Campaign.Record{version=22,depth=1}));
            Debug.Log("7A PASS isolated v21 disk backup, prototype gate migration, deeper save protection");
        }
        Debug.Log($"7A PASS {tested} on/off pairs, {assets.Count} models, {groups.Count} regional decorations, 20 profiles, victory, cap and migration");
    }
}
#endif
