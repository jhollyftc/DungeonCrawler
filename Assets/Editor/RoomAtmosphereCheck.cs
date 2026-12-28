using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DungeonGen;
using Object = UnityEngine.Object;
public static class RoomAtmosphereCheck
{
    static readonly Dictionary<RoomType,string[]> features=new()
    {
        {RoomType.Library,new[]{"StudyDesk_Prefab","AlchemyTable"}},
        {RoomType.Study,new[]{"StudyDesk_Prefab"}},
        {RoomType.ThroneRoom,new[]{"Throne_P","RoyalSeat"}},
        {RoomType.Barracks,new[]{"WatchBunk","WatchBunkOpen","WatchCot","StrawBed","IronCot"}},
        {RoomType.Shrine,new[]{"VigilAltar"}},
        {RoomType.Armory,new[]{"WatchIssue"}},
        {RoomType.ChestVault,new[]{"LostShipment"}},
        {RoomType.Reliquary,new[]{"VigilChest"}},
        {RoomType.Kitchen,new[]{"Oven"}},
        {RoomType.Pantry,new[]{"ProvisionShelf","LarderShelf","DryStores"}},
        {RoomType.Treasury,new[]{"CrownJewels"}},
        {RoomType.Merchant,new[]{"TradingDesk"}}
    };
    static readonly Dictionary<RoomType,int> total=new(),ok=new();
    static int errors, lampOnly;
    static readonly HashSet<string> scanned=new();
    static readonly HashSet<string> organic=new(){
        "WatchBunk","WatchBunkOpen","WatchLocker","DutyBell","KitBox","LaidGauntlet","OffDuty",
        "WatchIssue","GuardIssue","MailInspection","VigilAltar","PrayerNiche","Monk",
        "VigilCase","OfferingCase","CenserStand","VigilChest","LarderShelf","DryingBraid","Appraisal",
        "TradingDesk","Shutter","GargoyleVigil","CourtLight","Processional","Crest","DiscardedFlag",
        "Bullion","RoyalRegalia","CrownJewels","LostShipment",
        "LibraryBay","LibraryStacks","BookWheel","SurveyTable","StudyArmillary","LibraryArmillary","ScholarsShelf",
        "CooksBoard","CutWheelSetting","OliveCrockSetting","CraneHearth","WashStation","RootBasket","SuppliesCrock"
    };
    static readonly Dictionary<string,int> counts=new();

    static void Validate(GameObject obj,Vector3Int cell,int seed, BoundsInt? ceilingRoom=null)
    {
        var tile=new Bounds((Vector3)cell*3+Vector3.one*1.5f,Vector3.one*3.04f);
        // A chain can span several storeys, but cannot cross the edge of
        // the column, intersect the ceiling or dip into walking space.
        if(ceilingRoom.HasValue)
        {
            var b=ceilingRoom.Value;
            tile.SetMinMax(new Vector3(tile.min.x,b.yMin*3+2.16f,tile.min.z),
                new Vector3(tile.max.x,b.yMax*3+.03f,tile.max.z));
        }
        foreach(var r in obj.GetComponentsInChildren<MeshRenderer>())
        {
            if (!tile.Contains(r.bounds.min) || !tile.Contains(r.bounds.max))
            {
                Debug.LogError("ROOMTEST outside "+seed+" "+obj.name+" "+r.name+" "+r.bounds+" tile "+tile);
                errors++;
            }
            foreach(var m in r.sharedMaterials)
                if(!m || m.name=="Default-Material" || !m.shader.isSupported ||
                   !m.shader.name.StartsWith("Dungeon/") && m.shader.name!="Forgotten/Dawn relief")
                {
                    Debug.LogError("ROOMTEST material "+obj.name+" "+m);
                    errors++;
                }
        }
        scanned.Add(obj.name.Replace("(Clone)",""));
    }

    static int paintings,pikeWalls;

    static void CheckCounter(Transform desk,int seed)
    {
        var drape=desk.GetComponentsInChildren<MeshFilter>().Single(r=>r.name=="CounterDrape");
        // Measure the hanging face against the actual board in the centre
        // of the table. A frontal view alone cannot show a detached fold.
        Vector3 Local(Vector3 world)
        {
            var v=world-desk.position;
            return new Vector3(Vector3.Dot(desk.right,v),v.y,Vector3.Dot(-desk.up,v));
        }
        var board=desk.GetComponent<MeshFilter>();
        float edge=board.sharedMesh.vertices.Select(v=>Local(desk.TransformPoint(v)))
            .Where(v=>Mathf.Abs(v.x)<.34f && v.y>1f).Max(v=>v.z);
        var fabric=drape.sharedMesh.vertices.Select(v=>Local(drape.transform.TransformPoint(v))).ToArray();
        var lip=fabric.Where(v=>v.y>1.0f && v.y<1.08f).ToArray();
        if(lip.Length==0 || lip.Any(v=>v.z<edge-.014f || v.z>edge+.05f) ||
           fabric.Max(v=>v.y)>1.135f || fabric.Min(v=>v.y)>.55f ||
           Mathf.Abs(fabric.Max(v=>v.x)+fabric.Min(v=>v.x))>.01f)
        {Debug.LogError("ROOMTEST misaligned counter cloth "+seed+" edge "+edge);errors++;}
    }

    static void Check(DungeonVisualizer vis,int seed,int depth)
    {
        vis.config.depth=depth;
        var gen=new DungeonGenerator(vis.config,seed);
        gen.Generate();
        var root=new GameObject("Room test");
        var faces=new WallFaceRegistry();
        var packing=new DecorPacking();
        vis.roomStyle.InvalidateWallCache();
        var walls=new List<DungeonKitPlacer.SurfaceSite>();
        DungeonKitPlacer.Enumerate(gen,vis.kit,new HashSet<string>(),(prefab,pos,rot,offset,cell)=>{},vis.roomStyle,null,faces,surfaceSites:walls);
        foreach(var wall in walls.Where(w=>w.Prefab.name=="Wall_Pikes_P"))
        {
            pikeWalls++;
            if(faces.WallPropsAllowed(gen.Grid.Index(wall.Cell),wall.FaceDir))
            {Debug.LogError("ROOMTEST exposed weapon wall "+seed);errors++;}
        }
        if(Environment.GetCommandLineArgs().Contains("-organicRooms"))
            TorchPlacer.Build(gen,vis.torches,3,root.transform,null,vis.roomStyle,faces);
        var decor=RoomPropPlacer.Build(gen,vis.kit,vis.roomStyle,3,root.transform,null,faces,packing);
        foreach(var room in gen.Rooms)
        {
            bool required=features.TryGetValue(room.Type,out var anchors);
            anchors ??= Array.Empty<string>();
            var zone=RoomPropPlacer.ComputeZones(gen,room);
            var contents=new List<string>();
            var bunks=new HashSet<Vector3Int>();
            var trunks=new List<Vector3Int>();
            foreach(Transform prop in decor.transform)
            {
                string name=prop.name.Replace("(Clone)","");
                bool lamps=name is "TradeLanterns" or "TradeChains";
                var cell=Vector3Int.FloorToInt((prop.position+Vector3.up*(lamps?-.03f:.03f))/3);
                if(!room.Contains(cell))continue;
                contents.Add(name);
                if(name=="TradingDesk")CheckCounter(prop,seed);
                bool painting=room.Type==RoomType.Barracks && name is ("TheVigil" or "TheCommander" or "Homecoming" or "ArmsOfTheWatch");
                if(name=="PrayerNiche" || painting)
                {
                    if(painting)paintings++;
                    var fromCentre=prop.position-((Vector3)cell+Vector3.one*.5f)*3;
                    fromCentre.y=0;
                    var d=Vector3Int.RoundToInt(fromCentre.normalized);
                    int index=gen.Grid.Index(cell);
                    var backing=walls.Find(w=>w.Cell==cell && w.FaceDir==d).Prefab;
                    if(!backing || !faces.IsClaimed(index,d) || !faces.WallPropsAllowed(index,d)
                        || !faces.PropsAllowed(index,d) || backing.name=="Wall_Pikes_P" ||
                        (!painting && (Vector3.Dot(prop.forward,d)>-.999f || Mathf.Abs(fromCentre.magnitude-.5f)>.025f)))
                    {Debug.LogError("ROOMTEST bad wall "+seed+" "+name+" "+cell+" "+d+" "+backing);errors++;}
                }
                if(name is "VigilChest" or "LostShipment" or "CrownJewels")
                {
                    var chest=prop.GetComponent<ChestHinge>();
                    if(!chest || !chest.treasure || !chest.lid || chest.lid.GetComponentInParent<ChestHinge>()!=chest)
                    {Debug.LogError("ROOMTEST chest hinge "+seed+" "+name);errors++;}
                }
                if(lamps)
                {
                    Validate(prop.gameObject,cell,seed,room.Bounds);
                    continue;
                }
                if(organic.Contains(name))
                {
                    if(name is "WatchBunk" or "WatchBunkOpen")bunks.Add(cell);
                    if(name=="KitBox")trunks.Add(cell);
                    counts.TryGetValue(name,out int placed);
                    counts[name]=placed+1;
                }
                else if(!anchors.Contains(name) && name!="VotiveNiche" && name!="WeighingScales" && name!="CrownGuard") continue;
                Validate(prop.gameObject,cell,seed);
                if(zone.Reserved.Contains(cell)||gen.Grid[cell]!=CellType.Room||PropSnap.NearStair(gen.Grid,cell))
                {Debug.LogError("ROOMTEST unsafe "+name+" in "+seed); errors++;}
            }
            total.TryGetValue(room.Type,out int t);
            if(!required)
            {
                total[room.Type]=t+1;
                if(contents.Count>0)ok[room.Type]=ok.GetValueOrDefault(room.Type)+1;
                else Debug.Log("ROOMEMPTY "+seed+" "+room.Type+" "+room.Bounds+" floor="+zone.Floor.Count+" thresholds="+zone.Reserved.Count);
                continue;
            }
            if(room.Type is RoomType.Library or RoomType.Study)
            {
                var chart=decor.transform.Cast<Transform>().FirstOrDefault(p=>p.name.StartsWith("SurveyTable") &&
                    room.Contains(Vector3Int.FloorToInt((p.position+Vector3.up*.03f)/3)));
                if(chart && !decor.transform.Cast<Transform>().Any(p=>p.name.StartsWith("AbbeyMap") &&
                    Vector3.Distance(p.position,chart.position+Vector3.up*1.53f-chart.forward*.545f)<.18f))
                {
                    Debug.LogError("ROOMTEST orphan chart "+seed);
                    errors++;
                }
                Debug.Log("BOOKGROUP "+seed+" "+room.Type+" "+string.Join(" ",contents));
            }
            if(room.Type is RoomType.Kitchen or RoomType.Barracks or RoomType.Armory or RoomType.Merchant or
                RoomType.Treasury or RoomType.ThroneRoom or RoomType.Shrine or RoomType.ChestVault or RoomType.Reliquary)
            {
                int Count(string key)=>contents.Count(n=>n==key);
                if(bunks.Any(b=>trunks.Count(t=>t==b)!=1) || room.Type==RoomType.Barracks && trunks.Count>bunks.Count+Count("WatchLocker")+Count("DutyBell") ||
                   Count("CooksBoard")!=Count("CutWheelSetting") ||
                   Count("WashStation")!=Count("RootBasket") || Count("CraneHearth")>1 ||
                   Count("WatchLocker")+Count("DutyBell")>1 ||
                   Count("WatchIssue")!=Count("MailInspection") ||
                   Count("TradingDesk")!=Count("Appraisal") ||
                   Count("BrokenCircle")!=0 || Count("GargoyleVigil")!=Count("CourtLight") ||
                   Count("CrownJewels")!=Count("Bullion") || Count("CrownJewels")!=Count("RoyalRegalia") ||
                   Count("VigilChest")!=Count("CenserStand"))
                {
                    Debug.LogError("ROOMTEST orphan "+seed+" "+room.Type+" "+string.Join(" ",contents));
                    errors++;
                }
                Debug.Log("ROOMGROUP "+seed+" "+room.Type+" "+room.Bounds+" "+string.Join(" ",contents));
            }
            total[room.Type]=t+1;
            ok.TryGetValue(room.Type,out int o);
            bool found=contents.Any(anchors.Contains);
            if(!found && room.Type==RoomType.Merchant && contents.Contains("TradeLanterns"))
                lampOnly++;
            else if(!found)
            {
                errors++;
                string map="";
                for(int z=room.Bounds.zMin;z<room.Bounds.zMax;z++)
                {
                    for(int x=room.Bounds.xMin;x<room.Bounds.xMax;x++){
                        var c=new Vector3Int(x,room.Bounds.yMin,z);
                        bool free=new[]{Vector3Int.left,Vector3Int.right,Vector3Int.forward,Vector3Int.back}.Any(d=>
                            (!gen.Grid.InBounds(c+d)||gen.Grid[c+d]==CellType.Empty)&&faces.PropsAllowed(gen.Grid.Index(c),d));
                        map+=!zone.Floor.Contains(c)?" ":zone.Reserved.Contains(c)?"#":gen.Grid[c]!=CellType.Room?"?":PropSnap.NearStair(gen.Grid,c)?"-":free?"W":".";
                    }
                    map+="/";
                }
                Debug.Log("ROOMMAP "+seed+" "+room.Type+" "+zone.EnterDir+" "+map);
            }
            ok[room.Type]=o+(found?1:0);
            if(found && (room.Type==RoomType.Merchant && contents.Count(n=>n=="WeighingScales")!=1 ||
                room.Type==RoomType.Treasury && (contents.Count(n=>n=="CrownGuard")!=2 || contents.Count(n=>n=="CrownJewels")!=1)))
            {
                Debug.LogError("ROOMTEST sockets "+seed+" "+room.Type);
                errors++;
            }
            if(!found)Debug.Log("ROOMTEST "+seed+" "+room.Type+" "+room.Bounds+" floor="+zone.Floor.Count+" reserved="+zone.Reserved.Count+" "+string.Join(" ",contents));
        }
        Object.DestroyImmediate(root);
    }
    public static void Run()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException();
        if(Environment.GetCommandLineArgs().Contains("-bakeWings"))OrganicRoomBuilder.BuildWings();
        if(Environment.GetCommandLineArgs().Contains("-bakeScholars"))OrganicRoomBuilder.BuildScholars();
        if(Environment.GetCommandLineArgs().Contains("-dressRooms"))RoomDressingBuilder.Build();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
        Debug.Log("ROOMTEST spill "+vis.fog.spillStrength+" dust "+vis.fog.dustStrength);
        typeof(DungeonConfig).GetField("recipeRooms",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.SetValue(vis.config,true);
        for(int i=0;i<48;i++)Check(vis,13037+i*421,2+i%6);
        if(Environment.GetCommandLineArgs().Contains("-allProfiles"))
            for(int i=1;i<=20;i++)Check(vis,37107+i*337,i);
        Debug.Log("ROOMTEST scanned "+string.Join(", ",scanned));
        foreach(var k in total.Keys)Debug.Log("ROOMTOTAL "+k+" "+ok.GetValueOrDefault(k)+"/"+total[k]);
        Debug.Log("ROOMTOTAL wall checks paintings="+paintings+" pike walls="+pikeWalls);
        if(paintings==0 || pikeWalls==0)errors++;
        Debug.Log("ROOMTOTAL Merchant lantern-only landings "+lampOnly);
        Debug.Log("ROOMTOTAL organic "+string.Join(", ",counts.Select(pair=>pair.Key+"="+pair.Value)));
        foreach(var id in organic)if(!counts.ContainsKey(id)){Debug.LogError("ROOMTEST missed "+id);errors++;}
        if(errors>0)throw new Exception("Placement issues "+errors);
    }
}
