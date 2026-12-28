using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using DungeonGen;
using Object = UnityEngine.Object;
using Entry = DungeonGen.PropSet.PropEntry;

// Explicit re-bake only. Run ArtSource/Rooms/RoomKit.py with --organic first.
public static partial class OrganicRoomBuilder
{
    const string Kit="Assets/Art/RoomKit/";
    const string Sets="Assets/_Settings/PropSets/Furnishings/";
    static T Load<T>(string path) where T:Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException(path);

    public static void Import()
    {
        foreach(string id in new[]{"WatchBunkFrame","UniformLocker","HearthCrane","HangingPot","StoneBasin"})
            RoomKitBuilder.Dress(id,.0028f,1024);
        foreach(string id in new[]{"MarchingBoot","WatchGauntlet","Footlocker","WatchCloak","WatchBell",
            "GarlicBraid","CutWheel","ClayCrock","OliveCrock","WillowBasket","StoredRoots"})
            RoomKitBuilder.Dress(id,.0016f,512);
        Debug.Log("Organic room materials ready");
    }

    static GameObject Make(string name,Action<GameObject> fill,string original=null)
    {
        var root=original==null ? new GameObject(name) :
            (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(original));
        try
        {
            root.name=name;
            root.transform.position=Vector3.zero;
            fill(root);
            Physics.SyncTransforms();
            var result=PrefabUtility.SaveAsPrefabAsset(root,Kit+name+".prefab");
            if(!result)throw new InvalidOperationException(name);
            return result;
        }
        finally {Object.DestroyImmediate(root);}
    }

    static Transform Mesh(GameObject root,string key,float x=0,float y=0,float z=0,float yaw=0)
    {
        var mesh=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Kit+key+".fbx"),root.transform);
        mesh.transform.localPosition=new Vector3(x,y,z);
        mesh.transform.localRotation=Quaternion.Euler(0,yaw,0)*mesh.transform.localRotation;
        var renderer=mesh.GetComponentInChildren<MeshRenderer>();
        renderer.sharedMaterial=Load<Material>(Kit+key+".mat");
        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        PrefabUtility.RecordPrefabInstancePropertyModifications(mesh.transform);
        return mesh.transform;
    }

    static void Box(GameObject obj,Vector3 center, Vector3 size, SurfaceType type=SurfaceType.Wood)
    {
        var box=obj.AddComponent<BoxCollider>();
        box.center=center;
        box.size=size;
        if(!obj.TryGetComponent<Surface>(out var surface))surface=obj.AddComponent<Surface>();
        surface.type=type;
    }

    static PropSocket Socket(GameObject host,string id,GameObject item,Vector3 pos,float yaw,float chance,float jitter=0,float turn=0)
    {
        var t=new GameObject(id).transform;
        t.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
        t.SetParent(host.transform,true);
        var s=t.gameObject.AddComponent<PropSocket>();
        s.childPrefabs=new[]{item};
        s.fillChance=chance;
        s.childTier=PropTier.StaticDecor;
        s.yawJitter=turn;
        s.positionJitter=jitter;
        return s;
    }

    static GameObject Food(string key, Vector3 size) => Make(key+"Setting",r=>{
        Mesh(r,key);
        Box(r,Vector3.up*(size.y*.5f),size);
    });

    static GameObject MakePrep(GameObject cheese,GameObject jar)
    {
        // Reuse the breakable table and its independent, throwable bowl.
        // Loose contents receive TableContents bindings when placed in play.
        return Make("CooksBoard",r=>{
            foreach(var s in r.GetComponentsInChildren<PropSocket>())
            {
                bool dish=s.name=="Socket_Dishware (1)";
                bool light=s.name=="Socket_Candle";
                s.fillChance=dish?.89f:light?1:0;
                if(dish || light)
                {
                    s.transform.position=dish?new Vector3(-.36f,.898f,-.27f):new Vector3(-.465f,.898f,.405f);
                    s.tintToRoomPalette=false;
                    s.positionJitter=.024f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(s.transform);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            }
            Socket(r,"Supper",cheese,new Vector3(.265f,.898f,.19f),22,1,.073f,27);
            Socket(r,"Brine",jar,new Vector3(.41f,.898f,-.39f),-33,.84f,.053f,30);
        },Sets+"SmallPrepTable.prefab");
    }

    public static void Build()
    {
        var trunk=Make("KitBox",r=>Mesh(r,"Footlocker"));
        var boots=Make("OffDuty",r=>{
            Mesh(r,"MarchingBoot",-.105f,0,.015f,-75);
            Mesh(r,"MarchingBoot",.105f,0,-.014f,-98);
        });
        var glove=Make("LaidGauntlet",r=>Mesh(r,"WatchGauntlet"));
        GameObject Bunk(bool tidy)=>Make(tidy?"WatchBunk":"WatchBunkOpen",r=>{
            Mesh(r,"WatchBunkFrame");
            Box(r,new Vector3(0,1,0),new Vector3(2.11f,2,1.025f));
            // The ladder is on the negative X end. The normal lower rail is 35 cm off the floor.
            Socket(r,"Kit",trunk,new Vector3(.15f,.012f,tidy?.24f:.61f),tidy?0:-7,1,.045f,tidy?2:6);
            Socket(r,"Boots",boots,new Vector3(tidy?.59f:-.72f,.015f,tidy?.90f:1.05f),tidy?-16:30,tidy?.8f:.6f,.055f,13);
            if(tidy)Socket(r,"Glove",glove,new Vector3(-.49f,.015f,.77f),46,.6f,.062f,16);
        });
        var beds=new[]{Bunk(true),Bunk(false)};
        GameObject Locker(bool watch)=>Make(watch?"DutyBell":"WatchLocker",r=>{
            Mesh(r,"UniformLocker");
            Box(r,new Vector3(0,1.01f,0),new Vector3(1.1f,2.02f,.695f));
            Mesh(r,"WatchCloak",-.92f,.70f,-.269f);
            if(watch)Mesh(r,"WatchBell",.87f,1.33f,-.23f,90);
            Socket(r,"Spare boots",boots,new Vector3(-.87f,.015f,.047f),21,.74f,.06f,10);
            Socket(r,"Spare kit",trunk,new Vector3(.17f,.015f,.77f),-6,.51f,.05f,8);
        });
        var watchLocker=Locker(true);
        var uniformLocker=Locker(false);
        foreach(string name in new[]{"Bunkhouse","WatchRoom","MessHall"})
        {
            var s=Load<PropSet>(Sets+name+".asset");
            var row=s.entries.First(e=>e.label=="Bedrolls");
            row.prefabs=beds;
            row.varyModels=row.needsClearWall=true;
            row.count=row.maxPerRoom=name=="Bunkhouse"?3:2;
            row.wallGap=1.04f;
            row.subCellJitter=.075f;
            var lockers=s.entries.First(e=>e.label is "Cabinets" or "Uniforms");
            lockers.label="Uniforms";
            Link(lockers,"Bedrolls",name=="WatchRoom"?watchLocker:uniformLocker,.64f);
            foreach(var e in s.entries.Where(e=>e.label=="StrawBed"))e.count=e.maxPerRoom=1;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssetIfDirty(s);
        }

        var veg=Make("RootBasket",r=>{ Mesh(r,"WillowBasket");Mesh(r,"StoredRoots",0,.094f,0,-4); });
        var crock=Make("SuppliesCrock",r=>Mesh(r,"ClayCrock"));
        var hearth=Make("CraneHearth",r=>{
            Mesh(r,"HearthCrane",0,1.18f,-.37f,-90);
            Mesh(r,"HangingPot",0,.585f,.087f);
            Box(r,new Vector3(0,.81f,.09f),new Vector3(.62f,.45f,.61f),SurfaceType.Metal);
            var logs=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Art/Prefabs/Props/Fireplace_logs.prefab"),r.transform);
            var t=logs.transform;
            var wood=logs.GetComponentInChildren<MeshRenderer>();
            t.localScale*=1.08f/Mathf.Max(wood.bounds.size.x,wood.bounds.size.z);
            var b=wood.bounds;
            t.position+=new Vector3(-b.center.x,.02f-b.min.y,.09f-b.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            Box(r,new Vector3(0,.135f,.09f),new Vector3(.99f,.27f,.63f));
            Socket(r,"Stew supplies",crock,new Vector3(.90f,.015f,-.34f),27,.84f,.071f,16);
        });
        var basin=Make("WashStation",r=>{
            Mesh(r,"StoneBasin");
            Box(r,new Vector3(0,.414f,0),new Vector3(1.56f,.825f,.926f),SurfaceType.Stone);
            Mesh(r,"GarlicBraid",-.47f,1.28f,-.522f,-4);
            var hook=(GameObject)PrefabUtility.InstantiatePrefab(
                Load<GameObject>("Assets/Art/Models/Props/Caged_Skeleton_Chainlink.fbx"),r.transform);
            var iron=hook.GetComponentInChildren<MeshRenderer>();
            iron.sharedMaterial=Load<Material>("Assets/Art/Models/Materials/Caged_Skeleton_Material.mat");
            hook.transform.localScale*=.22f/iron.bounds.size.y;
            hook.transform.localRotation=Quaternion.Euler(90,0,0)*hook.transform.localRotation;
            hook.transform.position+=new Vector3(-.47f,1.95f,-.586f)-iron.bounds.center;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hook.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(iron);
            Socket(r,"Vegetables",veg,new Vector3(.67f,.015f,.91f),-9,1,.04f,9);
            Socket(r,"Pantry jar",crock,new Vector3(-.32f,.015f,.77f),6,.74f,.063f,16);
        });
        var cooking=Load<PropSet>(Sets+"Cookhouse.asset");
        var list=cooking.entries;
        list.RemoveAll(e=>e.label is "Pot fire" or "Washstand");
        var oven=list.First(e=>e.label=="Oven");
        var block=list.First(e=>e.label=="Butcher block");
        var table=list.First(e=>e.label=="Preparing meals");
        var crane=new Entry{label="Pot fire"};
        var wash=new Entry{label="Washstand"};
        Link(crane,"Oven",hearth,1.14f);
        crane.tier=PropTier.FullGameObject;
        Link(wash,"Oven",basin,.82f);
        Link(block,"Oven",Load<GameObject>("Assets/Art/Prefabs/Props/ButcherTable_prefab.prefab"),1.11f);
        block.tier=PropTier.FullGameObject;
        block.needsClearWall=false;
        Link(table,"Oven",MakePrep(Food("CutWheel",new Vector3(.29f,.108f,.29f)),
            Food("OliveCrock",new Vector3(.21f,.36f,.21f))),0);
        table.tier=PropTier.FullGameObject;
        table.companionLayout=CompanionLayout.WorkTable;
        table.needsClearWall=false;
        table.yawRange=new Vector2(-10,10);
        table.subCellJitter=.41f;
        list.Remove(table);
        list.Insert(list.IndexOf(oven)+1,crane);
        list.Insert(list.IndexOf(crane)+1,table);
        list.Insert(list.IndexOf(block)+1,wash);
        EditorUtility.SetDirty(cooking);
        AssetDatabase.SaveAssetIfDirty(cooking);
        Debug.Log("Organic furnishings built");
    }

    static void Link(Entry e,string host,GameObject model,float gap)
    {
        e.anchor=PropAnchor.NearPropAsset;
        e.hostLabel=host;
        e.companionLayout=CompanionLayout.WallStation;
        e.prefabs=new[]{model};
        e.tier=PropTier.StaticCollider;
        e.chancePerHost=1;
        e.guaranteed=e.needsClearWall=true;
        e.wallGap=gap;
        e.yawRange=Vector2.zero;
        e.subCellJitter=.09f;
        e.count=e.maxPerRoom=1;
    }
}
