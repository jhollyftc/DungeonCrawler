using System;
using System.Collections.Generic;
using System.Linq;
using DungeonGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class SanctuaryProps
{
    internal sealed class Entry
    {
        internal string category,label,path;
        internal bool solid;
        GameObject asset;
        internal GameObject Asset=>asset?asset:asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // Prefer dressed prefabs for scaled furniture and FBX models for individual details.
    // Use the actual imported meshes and materials, without activating dungeon behaviour.
    internal static readonly List<Entry> All=Catalog();
    static List<Entry> Catalog()
    {
        var items=new List<Entry>();
        void Group(string category,bool solid,string folder,string extension,params string[] names)
        {
            foreach(var name in names){
                var parts=name.Split('|');
                items.Add(new Entry{category=category,solid=solid,
                    path=folder+parts[0]+extension,
                    label=parts.Length==2?parts[1]:ObjectNames.NicifyVariableName(parts[0])});
            }
        }
        const string kit="Assets/Art/Prefabs/Props/",models="Assets/Art/Models/",props=models+"Props/";
        const string forgotten="Assets/Art/Forgotten/",prefab=".prefab",fbx=".fbx";
        Group("Furniture",true,kit,prefab,"WoodenTable_P|Wooden table","Table_square_prefab|Square table",
            "ButcherTable_prefab|Butcher table","WoodenChair_P|Wooden chair","WoodenChair_02_P|Chair 2",
            "Dresser_01_P|Dresser 1","Dresser_02_P|Dresser 2","Dresser_03_P|Dresser 3","Dresser_04_P|Dresser 4","Oven");
        Group("Furniture",true,props,prefab,"StudyDesk_Prefab|Study desk");
        Group("Furniture",true,models+"Library/",prefab,"Shelf|Bookshelf","Shelf_w_webs|Webbed shelf","Shelf_w_webs2|Webbed shelf 2");
        const string rooms="Assets/Art/RoomKit/";
        Group("Furniture",true,rooms,prefab,"BookWheel","LibraryStacks|Two-sided bookcase","ScholarsShelf|Bookcase with bust",
            "LibraryArmillary|Armillary 1","StudyArmillary|Armillary 2","SurveyTable","SwordRack|Empty sword rack","WatchArmor|Watch armor stand");
        Group("Tabletop",false,rooms,prefab,"SurveyChart","MapTubes");
        Group("Paintings",false,rooms,prefab,"AbbeyMap|Abbey wall map");
        Group("Tabletop",false,rooms,prefab,"DrawstringBag|Drawstring bag","WornBag|Worn drawstring bag");
        Group("Statues & shrine",true,rooms,prefab,"VotiveCase|Reliquary");
        Group("Furniture",true,forgotten,prefab,"StrawBed","IronCot");
        Group("Furniture",true,models+"Shrine/",prefab,"AlchemyTable");
        Group("Furniture",false,models+"Walls/",fbx,"WallShelves");
        Group("Furniture",false,props,fbx,"Pot_rack|Pot rack");
        Group("Statues & shrine",true,kit,prefab,"Statue_King_P|King statue","Well_P|Stone well");
        Group("Statues & shrine",true,forgotten,prefab,"Knight|Knight statue");
        Group("Statues & shrine",true,props,fbx,"Dragon_Statue|Dragon statue","Shrine","Bust_01|Stone bust","Fountain_Wall|Wall fountain");
        Group("Statues & shrine",true,models+"Throne/",prefab,"Throne_P|Throne");
        Group("Statues & shrine",true,models+"Shrine/",prefab,"Coffin_Prefab|Coffin","Altar_P|Altar");
        Group("Statues & shrine",false,forgotten,prefab,"Standard|Banner");
        Group("Provisions",true,kit,prefab,"Crate_CarryObj|Crate","Barrel_CarryObj|Barrel","Chest_Prefab|Chest");
        Group("Provisions",true,props,fbx,"Sacks","Sacks_rottenFood|Spoiled sacks","Shelf_rottenFood|Spoiled shelf","Crate_rottenFood|Spoiled crate");
        Group("Provisions",true,"Assets/_Settings/PropSets/Furnishings/",prefab,"CaskDelivery","SupplyChests","TradeGoods");
        Group("Provisions",true,forgotten,prefab,"Urn");
        Group("Tabletop",false,props,fbx,"bowl_large|Large bowl","bowl_small|Small bowl","cup_chalise_large|Large chalice",
            "cup_chalise_small|Small chalice","cup_normal|Cup","cup_pint|Tankard","Globe","Skull_inBowl|Skull bowl","Hammer");
        Group("Tabletop",false,forgotten,prefab,"LostTome","Sapphire");
        Group("Lights",false,props,fbx,"Candle_Single_01|Candle 1","Candle_Single_02|Candle 2","Candle_Single_03|Candle 3",
            "Chandelier","Chandelier_02|Chandelier 2");
        Group("Lights",false,props,prefab,"Lantern_hanging_Prefab|Lantern");
        Group("Ruins & growth",true,models+"Walls/",prefab,"Pillar_Broken_P|Broken pillar","Column_Broken_P|Broken column");
        Group("Ruins & growth",true,kit,prefab,"Boulder_Prefab|Boulder");
        Group("Ruins & growth",false,props,fbx,"Rubble_01|Rubble 1","Rubble_02|Rubble 2","Rubble_03|Rubble 3","Rubble_04|Rubble 4",
            "Ivy_Vines_01|Ivy vines 1","Ivy_Vines_02|Ivy vines 2","Cobweb_Floor|Floor web","SpiderEgg","SpiderEgg_wWebs|Webbed eggs");
        Group("Ruins & growth",false,forgotten,prefab,"Timbers","Glowcaps","Azurite");
        Group("Ruins & growth",false,kit,prefab,"Fireplace_logs_noFire|Firewood","Skull_P|Skull");
        Group("Gaol",true,props,fbx,"Stockade","Stockade_Skeleton|Pillory");
        Group("Gaol",false,props,prefab,"Caged_Empty_Linked_Prefab|Empty cage","Caged_Skeleton_Linked_Prefab|Caged bones");
        Group("Gaol",false,props,fbx,"debris_bones_01|Bones 1","debris_bones_02|Bones 2","debris_bones_03|Bones 3");
        Group("Scenes",false,forgotten,prefab,"Story_ColdCamp|Cold camp","Story_InterruptedMeal|Interrupted meal",
            "Story_LastExpedition|Last expedition","Story_Offering|Offering","Story_OgresFeast|Ogre feast",
            "Story_Ransacked|Ransacked","Story_ScoutsCache|Scout cache","Story_SpoiledStores|Spoiled stores");
        Group("Scenes",false,"Assets/Art/WallStories/",prefab,"AbandonedBivouac","BrokenVigil","BuriedDelver",
            "FallenGuard","LastRation","LastStand","MasonsFall","SporeHarvest");
        Group("Paintings",false,"Assets/Art/Paintings/",prefab,"TheCommander","Homecoming","TheVigil","ArmsOfTheWatch",
            "TheArchivist","TheRuinedAbbey","Candlebearer","TheAstronomer");
        Group("Paintings",false,"Assets/Resources/Undercroft/",prefab,"HoodedFlame|The Hooded Flame (large)");
        Group("Paintings",false,"Assets/Art/Paintings/",prefab,
            "ThomasMoss|Thomas Moss","AdaMoss|Ada Moss","EleanorVenn|Eleanor Venn","EliasVenn|Elias Venn",
            "KingsVigil|The King's Vigil","ChapelOfTheUnnamed|Chapel of the Unnamed",
            "WardensPromise|The Warden's Promise","FirstLight|First Light");
        return items;
    }

    internal static GameObject Place(Entry entry,Vector3 position)
    {
        if(!SanctuaryLayoutEditor.Editing || !entry.Asset)return null;
        var scene=SanctuaryLayoutEditor.Current;
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        const string action="Add Sanctuary prop";
        var root=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Dungeon props" && !g.GetComponent<SanctuaryPlacement>());
        if(!root){
            root=new GameObject("Dungeon props");
            SceneManager.MoveGameObjectToScene(root,scene);
            Undo.RegisterCreatedObjectUndo(root,action);
        }
        var t=SanctuaryLayout.CreateProp(entry.Asset,entry.solid);
        SceneManager.MoveGameObjectToScene(t.gameObject,scene);
        t.name=GameObjectUtility.GetUniqueNameForSibling(root.transform,entry.label);
        t.SetParent(root.transform,false);
        t.localPosition=position;
        t.gameObject.AddComponent<SanctuaryPlacement>().InitializeProp(entry.Asset);
        Undo.RegisterCreatedObjectUndo(t.gameObject,action);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject=t.gameObject;
        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();
        return t.gameObject;
    }
}
