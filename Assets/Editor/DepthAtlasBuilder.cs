using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using DungeonGen;
using H=DungeonGen.RegionDefinition.Habitat;
using S=DungeonGen.DepthAtlas.Seal;

// Initial authoring recipe. The checked-in assets remain the source of truth.
// Never run on import or overwrite an artist's edits.
public static class DepthAtlasBuilder
{
    const string Root="Assets/_Settings/PropSets/Regions/";
    const string File="Assets/Resources/DepthAtlas.asset";
    static T Get<T>(string path) where T:UnityEngine.Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception("Missing "+path);
    static Color Tint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    public static void FitDecor()
    {
        var atlas=Get<DepthAtlas>(File);
        var sets=new HashSet<PropSet>();
        foreach(var entry in atlas.depths)
        foreach(var rule in entry.regions)
        {
            var set=rule.definition.props;
            if(!sets.Add(set))continue;
            foreach(var prop in set.entries)
            {
                var source=prop.prefabs[0];
                if(source.name.StartsWith("Pocket_"))continue;
                string id=source.name;
                var root=new GameObject("Pocket_"+id);
                var child=(GameObject)PrefabUtility.InstantiatePrefab(source);
                child.transform.SetParent(root.transform,false);
                Bounds Measure()
                {
                    var parts=child.GetComponentsInChildren<Renderer>();
                    var b=parts[0].bounds;
                    foreach(var r in parts)b.Encapsulate(r.bounds);
                    return b;
                }
                bool canopy=prop.anchor==PropAnchor.CeilingHung;
                bool wall=prop.anchor==PropAnchor.WallMounted;
                if(wall || id=="Shield_round")child.transform.Rotate(Vector3.up,90,Space.World);
                var b=Measure();
                float width=id switch {
                    "Shield_round"=>.77f, "SpiderEgg_wWebs"=>.88f, "Cobweb_Wall"=>1.62f,
                    "Cobweb_Floor"=>1.02f, "Sacks" or "Sacks_rottenFood"=>1.02f,
                    "Skull" or "Skull_inBowl" or "bowl_small"=>.43f,
                    _=>canopy?1.86f:.92f
                };
                float scale=Mathf.Min(1,width/Mathf.Max(b.size.x,b.size.z),(canopy?1.85f:wall?1.6f:.81f)/b.size.y);
                child.transform.localScale*=scale;
                b=Measure();
                child.transform.localPosition-=new Vector3(b.center.x,canopy?b.max.y:wall?b.center.y:b.min.y,b.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.transform);
                prop.subCellJitter=canopy || wall?.28f:.48f;
                prop.facing=FacingRule.FaceAwayFromNearestWall;
                prop.yawRange=canopy || wall || id=="Shield_round"?Vector2.zero:new Vector2(-14,14);
                prop.wallGap=b.extents.z+(wall || canopy?.065f:.16f);
                if(wall)prop.mountHeight=1.92f;
                string path=Root+root.name+".prefab";
                prop.prefabs[0]=AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? PrefabUtility.SaveAsPrefabAsset(root,path);
                UnityEngine.Object.DestroyImmediate(root);
            }
            EditorUtility.SetDirty(set);
        }
        AssetDatabase.SaveAssets();
    }
    public static void Run()
    {
        if(AssetDatabase.LoadAssetAtPath<DepthAtlas>(File))throw new Exception("Atlas already authored");
        var atlas=ScriptableObject.CreateInstance<DepthAtlas>();
        var defs=new Dictionary<H,RegionDefinition>();
        PropSet.PropEntry Prop(string name,float chance,int cap,PropAnchor anchor=PropAnchor.FloorScatter)
        {
            var path="Assets/Art/Models/"+name+".fbx";
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? Get<GameObject>("Assets/Art/Models/Props/"+name+".fbx");
            return new PropSet.PropEntry{ label="Region "+name, prefabs=new[]{model},anchor=anchor,
                chancePerCell=chance,maxPerRoom=cap,avoidEntranceCell=true,wallGap=.18f,
                subCellJitter=.48f,snapToWall=anchor==PropAnchor.FloorScatter };
        }
        PropSet.PropEntry Vines(string n)
        {
            var p=Prop("Ivy_Vines_0"+n,.38f,4,PropAnchor.CeilingHung);
            p.wallGap=.05f;p.snapToCeilingWall=true;p.facing=FacingRule.FaceAwayFromNearestWall;
            return p;
        }
        PropSet.PropEntry Web()
        {
            var p=Prop("Cobweb_Wall",.44f,4,PropAnchor.WallMounted);
            p.wallGap=0;p.mountHeight=0;return p;
        }
        PropSet.PropEntry Bones()=>Prop("debris_bones_02",.24f,3);
        PropSet.PropEntry Rock()=>Prop("Rubble_01",.17f,2);
        const string bed="Dungeon_Ambient_Loop",crypt="Dungeon_Ambient_Torture_Loop",
            water="Cave_water_drips",spirit="Dungeon_Ambient_Shrine_Loop";
        void Region(H id,string name,int color,float radius,float density,string loop,float gain,params PropSet.PropEntry[] props)
        {
            var set=ScriptableObject.CreateInstance<PropSet>();
            set.entries.AddRange(props);
            var d=ScriptableObject.CreateInstance<RegionDefinition>();
            d.displayName=name;d.habitat=id;d.props=set;
            d.radiusRange=new Vector2(radius-1,radius+1);
            d.falloffPower=.82f;d.gizmoColor=d.lightTint=Tint(color);d.density=density;
            d.ambience=Get<AudioClip>("Assets/Audio/SoundFiles/ambient_beds/"+loop+".wav");
            d.gain=gain;defs.Add(id,d);
        }
        Region(H.Slime,"Slime colony",0x9bdb4c,8,1.06f,water,.14f,Rock());
        Region(H.Infestation,"Infestation",0xc9bc90,7,1.13f,crypt,.13f,Web(),Prop("SpiderEgg_wWebs",.32f,3),Prop("Cobweb_Floor",.25f,2));
        Region(H.Water,"Water damage",0x57aecb,9,1.15f,water,.29f,Rock(),Vines("2"));
        Region(H.Occupation,"Goblin occupation",0xff9a45,7,.94f,bed,.14f,Prop("Sacks_rottenFood",.18f,2),Prop("bowl_small",.16f,2));
        Region(H.Haunted,"Haunted quarter",0x7bbdef,9,1.17f,spirit,.19f,Web());
        Region(H.Garrison,"Abandoned garrison",0xefaf68,8,.96f,crypt,.18f,Prop("Shield_round",.18f,2),Prop("Sacks",.15f,2),Bones());
        Region(H.Desecration,"Desecrated ground",0xe58372,7,1.08f,crypt,.21f,Prop("Skull",.2f,2));
        Region(H.Corruption,"Corrupted shrine",0xbe86ec,8,1.14f,spirit,.22f,Prop("Skull_inBowl",.18f,2),Web());
        Region(H.Embers,"Ashfall",0xff783e,10,1.16f,crypt,.17f,Rock(),Prop("Rubble_02",.2f,2));
        Region(H.Dawn,"Pale garden",0xffdc92,10,.92f,spirit,.18f,Vines("1"),Vines("2"),Rock());
        void Chapter(string name,int color,float mix,float density)=>atlas.chapters.Add(
            new DepthAtlas.Chapter{title=name,haze=Tint(color),mix=mix,density=density});
        void Add(string title,int count,string objective,params H[] choices)
        {
            int id=atlas.depths.Count+1;
            var d=new DepthAtlas.Entry{title=title,id=id,chapter=atlas.chapters.Count-1,
                campaignReady=id<=3,count=count,objective=objective};
            foreach(var h in choices)d.regions.Add(new RegionRule{definition=defs[h],minDepth=id,
                maxPerRun=1,weight=d.regions.Count==0 && id>3 ? 3:1});
            atlas.depths.Add(d);
        }
        void Guard(string guardian,S seal)
        {
            var d=atlas.depths[^1];
            d.guardian=guardian;d.reward=seal;
        }
        Chapter("The Forgotten Prison",0x879fa9,.08f,1);
        Add("The Lower Cells",0,"Reach the Sanctuary arch");
        Add("The Gaolers’ Walk",1,"Descend to Depth 3",H.Slime,H.Infestation,H.Water,H.Occupation,H.Dawn);
        Add("The High Gallery",2,"Find the Warden’s register",H.Haunted,H.Garrison,H.Desecration,H.Corruption);
        Guard("Prison Warden",S.Warden);
        Chapter("The Buried Catacombs",0x9c9d80,.3f,1.05f);
        Add("The Burial Halls",2,"Cross the burial vaults",H.Desecration,H.Haunted,H.Infestation);
        Add("The Ossuary",2,"Pass the bone galleries",H.Infestation,H.Desecration,H.Garrison);
        Add("The Silent Crypts",2,"Reach the running water",H.Haunted,H.Corruption,H.Water);
        Chapter("The Sunken Depths",0x438eaa,.43f,1.09f);
        Add("The Weeping Stone",2,"Follow the underground streams",H.Water,H.Dawn,H.Infestation,H.Slime);
        Add("The Drowned Halls",3,"Cross the drowned halls",H.Water,H.Garrison,H.Dawn,H.Haunted,H.Slime);
        Add("The Crystal Deep",3,"Defeat the guardian of the roots",H.Slime,H.Water,H.Haunted,H.Dawn);
        Guard("Guardian of the flooded roots",S.Tree);
        Chapter("The Hollow Sanctum",0x997bb9,.36f,1.06f);
        Add("The Forsaken Abbey",2,"Cross the empty cloister",H.Haunted,H.Desecration,H.Dawn);
        Add("The Hollow Chapel",3,"Reach the sanctum",H.Corruption,H.Haunted,H.Desecration,H.Infestation);
        Add("The Black Sanctum",3,"Defeat the sanctum guardian",H.Corruption,H.Haunted,H.Desecration,H.Embers);
        Guard("Sanctum guardian",S.Moon);
        Chapter("The Buried Kingdom",0xc69058,.33f,.97f);
        Add("The Forgotten Court",3,"Enter the royal vaults",H.Garrison,H.Dawn,H.Occupation,H.Haunted);
        Add("The Gilded Vaults",3,"Cross the royal vaults",H.Dawn,H.Garrison,H.Occupation,H.Desecration);
        Add("The Fallen Citadel",3,"Reach the abyss",H.Garrison,H.Desecration,H.Embers,H.Corruption);
        Chapter("The Abyss",0x9c5148,.4f,1.11f);
        Add("The Ashen Descent",3,"Follow the ash",H.Embers,H.Garrison,H.Desecration,H.Haunted);
        Add("The Lightless Reach",3,"Find the bastion",H.Haunted,H.Infestation,H.Corruption,H.Embers);
        Add("The Inverted Bastion",4,"Defeat the last sentinel",H.Garrison,H.Embers,H.Corruption,H.Haunted,H.Desecration);
        Guard("Last sentinel",S.Flame);
        Chapter("The Forgotten Throne",0xebc382,.42f,1.02f);
        Add("The Last Dominion",4,"Reach the throne",H.Dawn,H.Slime,H.Haunted,H.Garrison,H.Desecration);
        Add("The Forgotten Throne",4,"Defeat the final guardian",H.Dawn,H.Haunted,H.Embers,H.Corruption,H.Garrison);
        Guard("Final guardian",S.Sun);
        foreach(var pair in defs)
        {
            AssetDatabase.CreateAsset(pair.Value.props,Root+"Props_"+pair.Key+".asset");
            AssetDatabase.CreateAsset(pair.Value,Root+"Region_"+pair.Key+".asset");
        }
        AssetDatabase.CreateAsset(atlas,File);
        var profile=Get<DepthProfile>("Assets/_Settings/DepthProfile.asset");
        profile.atlas=atlas;
        profile.regions.Clear();
        profile.regionMaxCount=0;
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        FitDecor();
        Debug.Log("7A authored "+atlas.depths.Count+" profiles and "+defs.Count+" habitats");
    }
}
