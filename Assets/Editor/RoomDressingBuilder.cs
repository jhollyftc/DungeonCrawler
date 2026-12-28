using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DungeonGen;
using Object=UnityEngine.Object;
using Entry=DungeonGen.PropSet.PropEntry;

// Explicit authoring only. Reuse imported dungeon meshes and the original
// functional prefabs, including their hinges, sockets and breakable tables.
public static class RoomDressingBuilder
{
    const string Kit="Assets/Art/RoomKit/";
    const string Props="Assets/Art/Models/Props/";
    const string Old="Assets/Art/Prefabs/Props/";
    const string Sets="Assets/_Settings/PropSets/Furnishings/";
    const string Forgotten="Assets/Art/Forgotten/";

    static T Load<T>(string path) where T:Object
    {
        var obj=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!obj)throw new InvalidOperationException(path);
        return obj;
    }
    static GameObject Make(string id,Action<GameObject> dress,string source=null)
    {
        var root=source==null ? new GameObject(id) : (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(source));
        try
        {
            root.name=id;
            root.transform.position=Vector3.zero;
            dress(root);
            var asset=PrefabUtility.SaveAsPrefabAsset(root,Kit+id+".prefab");
            if(!asset)throw new InvalidOperationException(id);
            return asset;
        }
        finally { Object.DestroyImmediate(root); }
    }
    static Transform Add(GameObject parent,string path,float x=0,float y=0,float z=0,float height=0,float yaw=0)
    {
        var child=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path),parent.transform);
        var t=child.transform;
        t.localPosition=new Vector3(x,y,z);
        t.localRotation=Quaternion.Euler(0,yaw,0)*t.localRotation;
        if(height>0)t.localScale*=height/child.GetComponentInChildren<MeshRenderer>().bounds.size.y;
        return t;
    }
    static void Box(GameObject root,Vector3 center,Vector3 size,SurfaceType surface)
    {
        var box=root.AddComponent<BoxCollider>();
        box.center=center;
        box.size=size;
        if(!root.TryGetComponent<Surface>(out var finish))finish=root.AddComponent<Surface>();
        finish.type=surface;
    }
    static void Candle(GameObject root,float x,float y,float z,float h)
        => Add(root,Props+(h<.52f?"Candle_Single_01.fbx":"Candle_Single_03.fbx"),x,y,z,h);

    static void Socket(GameObject root,GameObject item,Vector3 point,PropTier tier,string id)
    {
        // Make the marker upright even on a Blender root with -90 X and scale 100.
        var mount=new GameObject(id);
        mount.transform.position=point;
        mount.transform.SetParent(root.transform,true);
        var s=mount.AddComponent<PropSocket>();
        s.fillChance=1;
        s.positionJitter=s.yawJitter=0;
        s.childPrefabs=new[]{item};
        s.childTier=tier;
    }
    static Entry Row(string label,GameObject asset,float gap,int count)
        => new Entry { label=label,prefabs=new[]{asset},tier=PropTier.StaticCollider,
            count=count,guaranteed=true,maxPerRoom=count,snapToWall=true,wallRun=true,
            preferredZones=RoomZoneMask.Perimeter,avoidEntranceCell=true,
            facing=FacingRule.FaceAwayFromNearestWall,wallGap=gap,yawRange=Vector2.zero,subCellJitter=0 };

    static void Set(string name,Action<System.Collections.Generic.List<Entry>> edit)
    {
        var set=Load<PropSet>(Sets+name+".asset");
        edit(set.entries);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(set);
    }

    static GameObject MakeCounter()
    {
        string path=Kit+"ScalesBrass.mat";
        var brass=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!brass)
        {
            brass=new Material(Load<Shader>("Assets/Resources/Undercroft/Relief.shader"));
            brass.SetFloat("_Inlay",1);
            AssetDatabase.CreateAsset(brass,path);
        }
        var scales=Make("WeighingScales",r=>{
            Add(r,"Assets/Resources/Undercroft/TrueBalance.fbx",height:.88f)
                .GetComponentInChildren<MeshRenderer>().sharedMaterial=brass;
            Box(r,new Vector3(0,.44f,0),new Vector3(.94f,.88f,.35f),SurfaceType.Metal);
        });
        return Make("WeighHouse",r=>{
            // Leave one usable chalice and bowl at the far end. The balance
            // and candlestick are independent so the table can still break.
            foreach(var s in r.GetComponentsInChildren<PropSocket>())
            {
                if(s.name.Contains("Chair"))continue;
                s.fillChance=s.name switch {
                    "Socket_Cup (7)" => 1, "Socket_Dishware (1)" => .72f, "Socket_Candle" => 1, _ => 0 };
                if(s.name=="Socket_Candle")
                {
                    s.transform.position=new Vector3(.88f,1.118f,.09f);
                    s.positionJitter=0;
                    s.tintToRoomPalette=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(s.transform);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            }
            Socket(r,scales,new Vector3(-.035f,1.12f,-.03f),PropTier.FullGameObject,"Counter scales");
        },Sets+"MerchantCounter.prefab");
    }

    public static void Build()
    {
        var counter=MakeCounter();
        // A narrow stair landing may have no floor available for a counter.
        // Keep the paired trade lamps visible there as well.
        var tradeLamps=Make("TradeLanterns",r=>{
            Add(r,Props+"Lantern_hanging.fbx",-.29f,0,0,.81f);
            Add(r,Props+"Lantern_hanging.fbx",.29f,0,0,.68f,35);
        });
        var suspension=Make("TradeChains",r=>{
            var iron=Load<Material>("Assets/Art/Models/Materials/Caged_Skeleton_Material.mat");
            foreach(int side in new[]{-1,1})
            for(int i=0;i<4;i++)
                Add(r,Props+"Caged_Skeleton_Chainlink.fbx",side*.29f,-.1875f*(i+.5f),0,.24f,90*(i%2))
                    .GetComponentInChildren<MeshRenderer>().sharedMaterial=iron;
        });
        Set("TradePost",list=>{
            list[0].prefabs=new[]{counter};
            list.RemoveAll(e=>e.label=="House colors" || e.anchor==PropAnchor.CeilingHung);
            list.Add(new Entry {label="Trade lamps",prefabs=new[]{tradeLamps},
                suspension=suspension,
                anchor=PropAnchor.CeilingHung,tier=PropTier.StaticDecor,
                guaranteed=true,count=2,preferredZones=RoomZoneMask.Perimeter,
                subCellJitter=0,facing=FacingRule.FaceAwayFromNearestWall,yawRange=Vector2.zero});
            list.Single(e=>e.label=="Cabinets").count=2;
            list.Single(e=>e.label=="Cabinets").varyModels=true;
        });

        var shelf=Make("ProvisionShelf",r=>{
            Add(r,Props+"Shelf_rottenFood.fbx");
            Box(r,new Vector3(0,.85f,.24f),new Vector3(2.32f,1.7f,.72f),SurfaceType.Wood);
        });
        if(!AssetDatabase.LoadAssetAtPath<PropSet>(Sets+"ProvisionStore.asset"))
            AssetDatabase.CopyAsset(Sets+"SupplyDepot.asset",Sets+"ProvisionStore.asset");
        foreach(string pantry in new[]{"Larder","ProvisionStore"})
            Set(pantry,list=>{
                list.RemoveAll(e=>e.label is "Rations" or "Prep" or "Spoilage" || e.anchor==PropAnchor.WallMounted);
                list.Insert(0,Row("Rations",shelf,.52f,pantry=="Larder"?2:1));
                foreach(var e in list.Where(x=>x.label=="Provisions"))
                    e.prefabs=new[]{Load<GameObject>(Props+"Sacks_rottenFood.fbx")};
            });

        Set("Cookhouse",list=>{
            list[0].wallGap=.34f;
            var prep=list.FirstOrDefault(e=>e.label=="Butcher block") ?? list.First(e=>e.hostLabel=="Oven");
            prep.label="Butcher block";
            prep.subCellJitter=0;
            var rack=list.First(e=>e.anchor==PropAnchor.WallMounted);
            rack.label="Copper pans";
            rack.count=2; rack.guaranteed=true; rack.clearAboveFurniture=true;
            rack.mountHeight=2.18f; rack.mountHeightJitter=0;
            rack.avoidEntranceCell=true;
        });

        var bed=Make("WatchCot",r=>{
            Add(r,Forgotten+"StrawBed.prefab");
            Add(r,Props+"Crate.fbx",.81f,0,1.01f,.54f);
            Box(r,new Vector3(.81f,.27f,1.01f),new Vector3(.53f,.54f,.53f),SurfaceType.Wood);
            Candle(r,.82f,.54f,1.01f,.56f);
        });
        foreach(string barracks in new[]{"Bunkhouse","MessHall","WatchRoom","Infirmary"})
            Set(barracks,list=>{
                list.RemoveAll(e=>e.label=="Bedrolls");
                var beds=Row("Bedrolls",bed,1.04f,barracks=="Infirmary"?1:2);
                list.Insert(0,beds);
                foreach(var e in list.Where(e=>e.label is "StrawBed" or "IronCot"))
                    e.count=e.maxPerRoom=2;
            });

        var niche=Make("VotiveNiche",r=>{
            Add(r,Props+"Shrine.fbx",height:2.46f);
            Box(r,new Vector3(0,1.23f,0),new Vector3(1.53f,2.46f,1.06f),SurfaceType.Stone);
        });
        foreach(string shrine in new[]{"Sanctuary","Crypt"})
            Set(shrine,list=>{
                list.RemoveAll(e=>e.label is "Votives" or "Icons");
                var altar=list[0];
                altar.guaranteed=true;
                altar.featurePositionMode=FeaturePositionMode.WallSide;
                altar.featureWallSide=FeatureWallSide.Back;
                altar.featureFacing=FeatureFacing.Outward;
                altar.tintToRoomPalette=false;
                var pair=Row("Votives",niche,1.08f,2);
                pair.anchor=PropAnchor.NearPropAsset;
                pair.hostLabel=altar.label;
                pair.chancePerHost=1; pair.flankHost=true;
                list.Insert(1,pair);
            });

        var throne=Make("RoyalSeat",r=>{
            Add(r,"Assets/Art/Models/Throne/Throne_P.prefab");
            foreach(int side in new[]{-1,1})
            {
                Candle(r,side*1.08f,0,1.035f,1.32f);
                Candle(r,side*.78f,0,1.1f,.73f);
                Candle(r,side*1.25f,0,1.25f,.4f);
            }
        });
        Set("RoyalCourt",list=>{
            list[0].prefabs=new[]{throne};
            list.First(e=>e.label=="Guardians").guaranteed=true;
        });

        var effigy=Make("CrownGuard",r=>{
            Add(r,Old+"Statue_King_P.prefab",height:1.62f);
            Candle(r,0,0,.65f,.99f);
            Candle(r,.24f,0,.56f,.38f);
        });
        var chest=Make("RoyalCache",r=>{
            foreach(int side in new[]{-1,1})
                Socket(r,effigy,new Vector3(side*.9f,0,-.47f),PropTier.StaticCollider,"Crown "+side);
        },Old+"Chest_Prefab.prefab");
        Set("StrongRoom",list=>{
            list[0].label="Crown vault";
            list[0].prefabs=new[]{chest};
            list[0].featureYaw=0;
        });
        // Reapply the linked sets after their base furnishings are rebuilt.
        OrganicRoomBuilder.Build();
        OrganicRoomBuilder.BuildScholars();
        OrganicRoomBuilder.BuildWings();
    }
}
