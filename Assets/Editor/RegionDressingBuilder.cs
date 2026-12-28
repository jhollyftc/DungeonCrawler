using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DungeonGen;
using H = DungeonGen.RegionDefinition.Habitat;
using Object = UnityEngine.Object;

// Explicit authoring pass. All pieces reference existing meshes and finishes.
// There is no import callback: hand edits survive an ordinary rebuild.
public static class RegionDressingBuilder
{
    const string Root = "Assets/_Settings/PropSets/Regions/";
    const string Garden = "Assets/Resources/Undercroft/";
    const string Art = "Assets/Art/";
    static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception(path);

    static Material Living()
    {
        const string path = Root+"Understory.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Load<Shader>(Garden+"Relief.shader")) {enableInstancing=true};
        m.SetTexture("_BaseMap", Load<Texture2D>(Garden+"Garden.jpg"));
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    // Fit about the visible footprint, including the original import axis.
    static void Place(GameObject group,string key,float x,float z,float width,float yaw=0,
        float tilt=0,float y=.003f,bool hang=false)
    {
        bool plant = key is "Sedge" or "Grass" or "Bracken" or "Shoot" or "Sprig" or "Ivy";
        string path = key switch
        {
            "HangingPot" => Art+"RoomKit/HangingPot.fbx",
            "SpiderEgg" or "Candle_Single_01" or "Shield" or "debris_bones_01" or "debris_bones_02" or "debris_bones_03" => Art+"Models/Props/"+key+".fbx",
            "Fireplace_logs_noFire" => Art+"Prefabs/Props/"+key+".prefab",
            _ => plant ? Garden+key+".fbx" : Root+"Pocket_"+key+".prefab"
        };
        var source = Load<GameObject>(path);
        var t = ((GameObject)PrefabUtility.InstantiatePrefab(source,group.transform)).transform;
        if(key=="HangingPot")
        {
            var pot=t.GetComponentInChildren<MeshRenderer>();
            pot.sharedMaterial=Load<Material>(Art+"RoomKit/HangingPot.mat");
            PrefabUtility.RecordPrefabInstancePropertyModifications(pot);
        }
        if (plant)
        {
            // The base of Shoot is on the +Z end. Sprig grows from the top right.
            t.localRotation=key switch {
                "Shoot"=>Quaternion.Euler(90,0,0),
                "Sprig"=>Quaternion.Euler(0,0,-130),
                _=>Quaternion.identity
            };
            foreach (var mr in t.GetComponentsInChildren<MeshRenderer>())
            {
                mr.sharedMaterial=Living();
                PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
            }
        }
        // The exported debris has a tilted local box, much taller than the
        // geometry. Its authored pivot already places the bones at ground level.
        if(key.StartsWith("debris_bones_"))
        {
            t.localScale*=width;
            t.localRotation=Quaternion.Euler(0,yaw,0)*t.localRotation;
            t.localPosition=new Vector3(x,0,z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            return;
        }
        var parts=t.GetComponentsInChildren<MeshRenderer>();
        Bounds Measure()
        {
            // The rotated local box includes empty space below tilted leaves and jaws.
            if(plant || key=="Skull")
            {
                var tight=new Bounds();
                bool first=true;
                foreach(var part in parts)
                foreach(var vertex in part.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    var p=part.transform.TransformPoint(vertex);
                    if(first){tight=new Bounds(p,Vector3.zero);first=false;}
                    else tight.Encapsulate(p);
                }
                return tight;
            }
            var b=parts[0].bounds;
            foreach(var r in parts)b.Encapsulate(r.bounds);
            return b;
        }
        var size=Measure().size;
        t.localScale*=width/Mathf.Max(size.x,size.y,size.z);
        t.localRotation=Quaternion.Euler(tilt,yaw,0)*t.localRotation;
        var bounds=Measure();
        t.localPosition+=new Vector3(x-bounds.center.x,y-(hang?bounds.max.y:bounds.min.y),z-bounds.center.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    }

    static GameObject Group(string key,Action<GameObject> fill)
    {
        var g=new GameObject("Pocket_"+key);
        try
        {
            fill(g);
            if(g.GetComponentInChildren<Collider>(true) || g.GetComponentInChildren<MonoBehaviour>(true))
                throw new Exception("Decoration must be visual only "+key);
            var parts=g.GetComponentsInChildren<MeshRenderer>();
            var b=parts[0].bounds;
            foreach(var r in parts)b.Encapsulate(r.bounds);
            Debug.Log("Regional group "+key+" "+b);
            return PrefabUtility.SaveAsPrefabAsset(g,Root+g.name+".prefab");
        }
        finally { Object.DestroyImmediate(g); }
    }

    // Upgrade the existing atlas in place. Keep both depth order and the
    // asset identifiers used by saved layouts and custom profiles.
    static void UpdateAtlas()
    {
        var atlas=Load<DepthAtlas>("Assets/Resources/DepthAtlas.asset");
        var dawn=Load<RegionDefinition>(Root+"Region_Dawn.asset");
        var old=Load<RegionDefinition>(Root+"Region_Overgrowth.asset");
        var slime=AssetDatabase.LoadAssetAtPath<RegionDefinition>(Root+"Region_Slime.asset");
        if(!slime)
        {
            slime=Object.Instantiate(old);
            slime.displayName="Slime colony";
            slime.habitat=H.Slime;
            slime.props=Object.Instantiate(old.props);
            slime.props.entries.RemoveAll(e=>e.label!="Region Rubble_01");
            AssetDatabase.CreateAsset(slime.props,Root+"Props_Slime.asset");
            AssetDatabase.CreateAsset(slime,Root+"Region_Slime.asset");
        }
        foreach(var e in old.props.entries.Where(x=>x.label=="Region Ivy_Vines_02"))
            if(!dawn.props.entries.Any(x=>x.label==e.label))dawn.props.entries.Add(e);
        foreach(var entry in atlas.depths)
        {
            var list=entry.regions;
            for(int i=0;i<list.Count;i++)
            {
                var rule=list[i];
                if(rule.definition!=old)continue;
                rule.definition=entry.id is 2 or 9 or 19 ? slime : dawn;
                list[i]=rule;
            }
            if(entry.id is 2 or 7 or 8)
            {
                var extra=entry.id==2?dawn:slime;
                if(!list.Any(x=>x.definition==extra))
                    list.Add(new RegionRule{definition=extra,minDepth=entry.id,weight=1,maxPerRun=1});
            }
        }
        EditorUtility.SetDirty(atlas);
        AssetDatabase.SaveAssetIfDirty(atlas);
    }

    public static void Build()
    {
        UpdateAtlas();
        var brood=Group("Brood",g=>{
            Place(g,"SpiderEgg_wWebs",-.15f,.1f,1.02f,-23);
            Place(g,"SpiderEgg",.4f,-.18f,.59f,38,-11);
            Place(g,"SpiderEgg",-.49f,-.28f,.4f,-7,13);
            Place(g,"Cobweb_Floor",.1f,-.06f,1.48f,12,y:.05f);
        });
        var clutch=Group("Clutch",g=>{
            Place(g,"SpiderEgg_wWebs",.17f,-.09f,1.25f,24);
            Place(g,"SpiderEgg",-.41f,.22f,.5f,14,17);
            Place(g,"SpiderEgg",-.35f,-.27f,.39f,-12);
        });
        var silk=Group("Silk",g=>{
            Place(g,"Cobweb_Wall",-.21f,0,1.89f,6,0,.07f,true);
            Place(g,"Cobweb_Wall",.44f,.14f,1.21f,-16,16,.1f,true);
        });
        var ferns=Group("Ferns",g=>{
            Place(g,"Bracken",0,-.12f,1.27f,16,y:-.05f);
            Place(g,"Sedge",.4f,.18f,.75f,92,y:-.03f);
            Place(g,"Grass",-.42f,.26f,.68f,17,y:-.03f);
        });
        var shoots=Group("Shoots",g=>{
            Place(g,"Sprig",-.22f,-.03f,1.06f,31,y:-.04f);
            Place(g,"Shoot",.31f,.09f,.87f,72,y:-.068f);
            Place(g,"Grass",-.16f,.27f,.56f,196,y:-.02f);
        });
        var ivy=Group("Tendrils",g=>{
            Place(g,"Ivy_Vines_01",-.22f,0,1.98f,0,0,.08f,true);
            Place(g,"Ivy_Vines_02",.48f,.1f,1.17f,-7,0,.08f,true);
        });
        var stores=Group("Scraps",g=>{
            Place(g,"Sacks_rottenFood",-.21f,-.09f,1.1f,20);
            Place(g,"bowl_small",.42f,.21f,.31f,-35);
            Place(g,"bowl_small",.45f,-.28f,.24f,61);
        });
        var camp=Group("Cookfire",g=>{
            Place(g,"Fireplace_logs_noFire",0,0,.89f);
            Place(g,"bowl_small",-.5f,.32f,.29f,15);
            Place(g,"bowl_small",.49f,-.27f,.32f,-20,72);
        });
        var stew=Group("Stew",g=>{
            Place(g,"Fireplace_logs_noFire",0,0,1.06f);
            Place(g,"HangingPot",0,0,.55f,22,y:.21f);
        });
        var watch=Group("LostWatch",g=>{
            Place(g,"Sacks",-.07f,-.18f,1.07f);
            Place(g,"Shield_round",.06f,.21f,.86f,-12,-26);
            Place(g,"Shield_round",-.49f,.19f,.62f,25,-35);
        });
        var fallen=Group("FallenGuard",g=>{
            Place(g,"debris_bones_01",.14f,-.06f,.90f,11);
            Place(g,"Shield",-.29f,.14f,1.07f,24,-72);
            Place(g,"Skull",.39f,.32f,.30f,-29);
        });
        var sentry=Group("Sentry",g=>{
            Place(g,"Sacks",.14f,-.13f,.94f,10);
            Place(g,"Shield_round",-.36f,.26f,.79f,17,-64);
        });
        var rest=Group("Remains",g=>{
            Place(g,"debris_bones_01",0,0,.98f,-20);
            Place(g,"Skull",.48f,.27f,.299f,17,6);
        });
        var cairn=Group("Ossuary",g=>{
            Place(g,"debris_bones_02",0,0,1,20);
            Place(g,"Skull",.5f,.35f,.30f,-10,7);
            Place(g,"Skull",-.54f,.32f,.298f,36,18);
        });
        var rite=Group("Rite",g=>{
            Place(g,"Skull_inBowl",0,0,.415f);
            for(int i=0;i<3;i++)
            {
                float a=i*Mathf.PI*2/3;
                Place(g,"Candle_Single_01",.4f*Mathf.Sin(a),.4f*Mathf.Cos(a),.19f+.051f*i,i*40);
            }
        });
        var candle=Group("Votive",g=>Place(g,"Candle_Single_01",0,0,.32f,y:0));
        var ash=Group("Scorched",g=>{
            Place(g,"Rubble_02",0,-.04f,1.29f,-9);
            Place(g,"Rubble_01",-.31f,.29f,.64f,56);
        });
        void Set(H h,int rgb,GameObject fringe,params GameObject[] items)
        {
            var d=Load<RegionDefinition>(Root+"Region_"+h+".asset");
            d.floorGroups=items;
            d.fringe=fringe;
            d.floatingCandle=h==H.Corruption?candle:null;
            d.props.entries.RemoveAll(e=>e.label.Contains("debris_bones"));
            if(h==H.Corruption)d.props.entries.RemoveAll(e=>e.label=="Region Skull_inBowl");
            d.gizmoColor=d.lightTint=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            foreach(var p in d.props.entries)
            {
                (p.chancePerCell,p.maxPerRoom)=p.label switch
                {
                    "Region SpiderEgg_wWebs" => (.68f,7),
                    "Region Cobweb_Wall" when h==H.Infestation => (.87f,12),
                    "Region Cobweb_Floor" => (.6f,6),
                    "Region Shield_round" => (.47f,6),
                    "Region Ivy_Vines_01" or "Region Ivy_Vines_02" => (h==H.Overgrowth?.66f:.48f,8),
                    _ => (.31f,4)
                };
            }
            EditorUtility.SetDirty(d.props);
            AssetDatabase.SaveAssetIfDirty(d.props);
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssetIfDirty(d);
        }
        Set(H.Infestation,0xcdd274,silk,brood,clutch);
        Set(H.Overgrowth,0x55dc73,ivy,ferns,shoots);
        Set(H.Dawn,0xffe993,ivy,shoots,ferns);
        Set(H.Slime,0xa9e450,null);
        Set(H.Water,0x32d6e4,null);
        Set(H.Garrison,0xa2b9d4,null,watch,fallen,sentry);
        Set(H.Occupation,0xff982e,null,camp,stew,stores,Load<GameObject>(Root+"Pocket_Sacks_rottenFood.prefab"));
        Set(H.Haunted,0x67a5db,null);
        Set(H.Desecration,0xf2463f,null,cairn,rest);
        Set(H.Corruption,0xb77aec,null,rite);
        Set(H.Embers,0xff5b1b,null,ash,Load<GameObject>(Root+"Pocket_Rubble_02.prefab"));
    }
}
