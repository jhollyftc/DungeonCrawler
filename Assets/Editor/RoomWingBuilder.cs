using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using DungeonGen;
using Entry = DungeonGen.PropSet.PropEntry;

public static partial class OrganicRoomBuilder
{
    public static void ImportWings()
    {
        foreach(string key in new[]{"ShieldCradle","FoldedMail","StallShutter","AppraisalTray","CounterDrape","ScaleWeight","AltarDrape","HoodedWatcher","GuardArch","PrayerStand","Censer","RelicCanopy","ReliquaryTube","VotiveDesk","RelicCushion","Gargoyle","FireBowl","LionCloth","LionPlaque","FallenColors","SkullBase","Coronet","IronTray","StackedBars","StampedBar"})
        {
            bool small = key is "Coronet" or "ScaleWeight" or "StackedBars" or "StampedBar" or "FoldedMail"
                or "AppraisalTray" or "Censer" or "RelicCushion" or "ReliquaryTube" or "IronTray";
            RoomKitBuilder.Dress(key,small?.0014f:.0026f,small?512:1024);
        }
    }


    // Retain the imported axes and the material bindings of the original dungeon kit.
    static void Original(GameObject r,string key,Vector3 bottom,float height,float yaw=0)
    {
        var model=Load<GameObject>("Assets/Art/Models/Props/"+key+".fbx");
        var t=((GameObject)PrefabUtility.InstantiatePrefab(model,r.transform)).transform;
        t.localRotation=Quaternion.Euler(0,yaw,0)*t.localRotation;
        var renderer=t.GetComponentInChildren<MeshRenderer>();
        if(key=="Shield")
        {
            renderer.sharedMaterial=Load<Material>("Assets/Art/Models/Materials/Material_Shield.mat");
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        t.localScale*=height/renderer.bounds.size.y;
        var b=renderer.bounds;
        t.localPosition+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    }

    static Entry Station(string label,GameObject prefab,float gap)
    {
        return new Entry{label=label,prefabs=new[]{prefab},tier=PropTier.StaticCollider,
            anchor=PropAnchor.FloorScatter,preferredZones=RoomZoneMask.Perimeter|RoomZoneMask.Back,
            facing=FacingRule.FaceAwayFromNearestWall,snapToWall=true,wallGap=gap,
            wallRun=true,guaranteed=true,count=1,maxPerRoom=1,subCellJitter=.04f,yawRange=Vector2.zero};
    }

    static void ArmsRoom()
    {
        var inspection=Make("MailInspection",r=>{
            Original(r,"Crate",Vector3.zero,.538f);
            Mesh(r,"FoldedMail",0,.536f,-.04f,-7);
            Mesh(r,"WatchGauntlet",-.14f,.54f,.211f,11);
            Box(r,new Vector3(0,.27f,0),new Vector3(.59f,.54f,.59f));
        });
        var rack=Make("WatchIssue",r=>{
            Socket(r,"Returned mail",inspection,new Vector3(.986f,.004f,.69f),-12,1,.016f,4).childTier=PropTier.StaticCollider;
        },Kit+"WatchSwords.prefab");
        var dress=Make("GuardIssue",r=>{
            Mesh(r,"WatchArmor",-.77f,0,0,13);
            Box(r,new Vector3(-.77f,.8f,0),new Vector3(.82f,1.63f,.79f),SurfaceType.Metal);
            Mesh(r,"ShieldCradle",.46f,0,.06f);
            Box(r,new Vector3(.46f,.28f,.06f),new Vector3(1.44f,.56f,.74f));
            // One of the four slots is vacant. The shields face along the rack.
            Original(r,"Shield_round",new Vector3(-.019f,.119f,.06f),.726f);
            Original(r,"Shield",new Vector3(.294f,.119f,.06f),.83f);
            Original(r,"Shield_round",new Vector3(.94f,.119f,.06f),.712f);
        });
        UpdateSet("Quartermaster",list=>{
            list.RemoveAll(e=>e.label is "Watch swords" or "Watch armor" or "Cabinets");
            var swords=Station("Watch swords",rack,.77f);
            swords.tier=PropTier.FullGameObject;
            var armor=new Entry{label="Watch armor"};
            Link(armor,swords.label,dress,.93f);
            armor.needsClearWall=false;
            armor.subCellJitter=.025f;
            list.Insert(0,swords);
            list.Insert(1,armor);
            list.First(e=>e.label=="House colors").clearAboveFurniture=true;
        });
    }

    static void Storerooms()
    {
        var garlic=Make("DryingBraid",r=>Mesh(r,"GarlicBraid"));
        var stock=Make("LarderShelf",r=>{
            Socket(r,"Drying",garlic,new Vector3(-1.048f,.93f,.63f),-13,.84f,0,9);
            Socket(r,"Delivery",Load<GameObject>(Kit+"RootBasket.prefab"),new Vector3(.73f,.012f,1.02f),16,.76f,.07f,17);
            Socket(r,"Earthenware",Load<GameObject>(Kit+"SuppliesCrock.prefab"),new Vector3(-.72f,.01f,.93f),0,.83f,.05f,62);
            Socket(r,"Preserves",Load<GameObject>(Kit+"OliveCrockSetting.prefab"),new Vector3(-.38f,.01f,1.11f),0,.74f,.025f,30);
        },Kit+"ProvisionShelf.prefab");
        var dry=Make("DryStores",r=>{
            Mesh(r,"StallShutter");
            Mesh(r,"GarlicBraid",0,-.61f,.167f,-8);
        });
        foreach(string id in new[]{"Larder","ProvisionStore"})
            UpdateSet(id,list=>{
                list.RemoveAll(e=>e.label=="Dry stores");
                list.Add(new Entry{label="Dry stores",anchor=PropAnchor.WallMounted,tier=PropTier.StaticDecor,
                    prefabs=new[]{dry},guaranteed=true,count=1,mountHeight=1.36f,wallGap=.38f,
                    avoidEntranceCell=true,subCellJitter=0,yawRange=Vector2.zero});
                var ration=list.First(e=>e.label=="Rations");
                ration.prefabs=new[]{stock,Load<GameObject>(Kit+"ProvisionShelf.prefab")};
                ration.varyModels=true;
                ration.wallRun=true;
                var sacks=list.First(e=>e.label=="Provisions");
                Link(sacks,"Rations",sacks.prefabs[0],1.13f);
                sacks.needsClearWall=false;
                sacks.tier=PropTier.StaticDecor;
                sacks.yawRange=new Vector2(-7,7);
                list.Remove(sacks);
                list.Insert(1,sacks);
                foreach(var e in list.Where(e=>e.label=="Stores"))
                {
                    e.maxPerRoom=e.count=1;
                    e.subCellJitter=.04f;
                    e.yawRange=Vector2.zero;
                }
            });

        var coins=Make("Appraisal",r=>{
            Mesh(r,"AppraisalTray");
            Mesh(r,"ScaleWeight",-.165f,.02f,.095f,21);
            Mesh(r,"StampedBar",.15f,.022f,-.098f,90);
            Box(r,new Vector3(0,.025f,0),new Vector3(.509f,.05f,.39f));
        });
        // The exported fold is the pivot, aligned to the front board.
        var drape=Make("BalanceCloth",r=>Mesh(r,"CounterDrape"));
        var counter=Make("TradingDesk",r=>{
            foreach(var s in r.GetComponentsInChildren<PropSocket>())
            {
                if(s.name.Contains("Dishware") || s.name.Contains("Chair"))s.fillChance=0;
                if(s.name=="Counter scales")
                {
                    s.transform.position=new Vector3(0,1.125f,.166f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(s.transform);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            }
            Socket(r,"Appraising",coins,new Vector3(-.94f,1.123f,-.215f),-6,1,.036f,5);
            // The fastening belongs to the breakable counter. A loose rigidbody
            // for this L-shaped cloth would box in the table and fall through it.
            var cloth=((GameObject)PrefabUtility.InstantiatePrefab(drape)).transform;
            cloth.position=new Vector3(0,1.112f,.704f);
            cloth.SetParent(r.transform,true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cloth);
        },Kit+"WeighHouse.prefab");
        var shutter=Make("Shutter",r=>Mesh(r,"StallShutter"));
        UpdateSet("TradePost",list=>{
            list.RemoveAll(e=>e.label is "Closed stall" or "Stockroom");
            list[0].prefabs=new[]{counter};
            var goods=list.First(e=>e.label=="Cabinets");
            var display=new Entry{label="Stockroom"};
            Link(display,"Counter",Load<GameObject>("Assets/Art/Forgotten/MineralExchange.prefab"),.88f);
            display.companionLayout=CompanionLayout.Stockroom;
            goods.count=1;
            goods.prefabs=new[]{Load<GameObject>("Assets/Art/Forgotten/PotteryStock.prefab")};
            list.Insert(1,display);
            list.Insert(2,new Entry{label="Closed stall",hostLabel=display.label,anchor=PropAnchor.WallMounted,
                tier=PropTier.StaticDecor,prefabs=new[]{shutter},mountHeight=1.62f,wallGap=.372f,
                subCellJitter=0,yawRange=Vector2.zero,guaranteed=true,count=1});
        });
    }

    static void Chapel()
    {
        // The shrine mesh already includes its own cloth.
        var altar=Make("VigilAltar",_=>{},"Assets/Art/Models/Shrine/Altar_P.prefab");
        var monk=Make("Monk",r=>Mesh(r,"HoodedWatcher"));
        var prayer=Make("PrayerNiche",r=>{
            Mesh(r,"GuardArch",0,0,-.51f);
            Socket(r,"Watch",monk,new Vector3(0,.136f,-.08f),0,.86f,0,3);
            Box(r,new Vector3(0,1.24f,-.47f),new Vector3(1.22f,2.48f,.62f),SurfaceType.Stone);
            Mesh(r,"PrayerStand",.576f,0,.54f);
            Box(r,new Vector3(.576f,.52f,.54f),new Vector3(.52f,1.04f,.52f),SurfaceType.Stone);
            Original(r,"Candle_Single_01",new Vector3(.676f,1.04f,.58f),.257f);
            Original(r,"Candle_Single_01",new Vector3(.482f,1.04f,.465f),.376f);
        });
        foreach(var id in new[]{"Crypt","Sanctuary"})
            UpdateSet(id,list=>{
                list[0].prefabs=new[]{altar};
                var pair=list.First(e=>e.label=="Votives");
                pair.prefabs=new[]{prayer};
                pair.needsClearWall=true;
                pair.wallGap=1.00f;
                pair.subCellJitter=0;
                pair.yawRange=Vector2.zero;
            });

        var monument=Make("VigilCase",r=>{
            foreach(int sign in new[]{-1,1})
            {
                Stretch(Mesh(r,"PrayerStand",sign*.306f),1.13f,.8f,1.39f);
                Original(r,"Candle_Single_03",new Vector3(sign*.795f,0,.37f),sign>0?.87f:.69f);
            }
            Mesh(r,"RelicCanopy",0,.83f);
            Mesh(r,"RelicCushion",0,.989f);
            Mesh(r,"ReliquaryTube",0,1.094f,0,-4);
            Box(r,new Vector3(0,.824f,0),new Vector3(1.2f,1.648f,.78f),SurfaceType.Stone);
        });
        var casework=Make("OfferingCase",r=>{
            Mesh(r,"VotiveDesk");
            Original(r,"Candle_Single_03",new Vector3(-.89f,0,-.14f),1.03f);
            Original(r,"Candle_Single_01",new Vector3(-.81f,0,.17f),.32f);
            Box(r,new Vector3(0,.33f,0),new Vector3(1.31f,.65f,.86f));
        });
        var censer=Make("CenserStand",r=>{
            Mesh(r,"PrayerStand");
            Mesh(r,"Censer",0,1.04f);
            Box(r,new Vector3(0,.52f,0),new Vector3(.53f,1.04f,.53f),SurfaceType.Stone);
        });
        var vault=Make("VigilChest",r=>{
            Socket(r,"Incense",censer,new Vector3(.985f,.004f,-.29f),-5,1).childTier=PropTier.StaticCollider;
        },"Assets/Art/Prefabs/Props/Chest_Prefab.prefab");
        UpdateSet("VotiveVault",list=>{
            list[0].prefabs=new[]{vault};
            list[0].label="Vigil chest";
            list[0].featureYaw=0;
            var relic=list.First(e=>e.label=="Reliquary");
            relic.prefabs=new[]{monument};
            relic.wallRun=true;
            relic.wallGap=.96f;
            relic.subCellJitter=.075f;
            var side=list.First(e=>e.label=="Idol");
            Link(side,"Reliquary",casework,.99f);
            side.needsClearWall=false;
            list.RemoveAll(e=>e.label=="Remains");
        });
    }

    static void Court()
    {
        Make("CourtSentinel",r=>{
            Mesh(r,"SkullBase");
            Mesh(r,"Gargoyle",0,.775f);
            Box(r,new Vector3(0,.9f,0),new Vector3(.78f,1.8f,.81f),SurfaceType.Stone);
        });
        var rug=Make("Processional",r=>{
            var cloth=Mesh(r,"LionCloth",0,.046f,1.135f);
            cloth.Rotate(Vector3.right,-90,Space.World);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cloth);
        });
        var plaque=Make("Crest",r=>Mesh(r,"LionPlaque"));
        var remains=Make("DiscardedFlag",r=>Mesh(r,"FallenColors"));
        var bowl=Make("CourtLight",r=>{
            Mesh(r,"FireBowl");
            Original(r,"Candle_Single_01",new Vector3(-.086f,.353f,.02f),.339f);
            Original(r,"Candle_Single_01",new Vector3(.091f,.353f,.03f),.273f);
            Original(r,"Candle_Single_01",new Vector3(.034f,.353f,-.101f),.425f);
        });
        var sentry=Make("GargoyleVigil",r=>{
            Socket(r,"Vigil bowl",bowl,new Vector3(0,.01f,.93f),0,1);
        },Kit+"CourtSentinel.prefab");
        UpdateSet("RoyalCourt",list=>{
            list.RemoveAll(e=>e.label is "Lion carpet" or "Lost colors" or "Royal lion");
            var guards=list.First(e=>e.label=="Guardians");
            guards.prefabs=new[]{sentry};
            guards.subCellJitter=0;
            guards.yawRange=Vector2.zero;
            list.Insert(2,new Entry{label="Lion carpet",anchor=PropAnchor.NearPropAsset,hostLabel="Throne",
                companionLayout=CompanionLayout.Runner,guaranteed=true,chancePerHost=1,
                prefabs=new[]{rug},tier=PropTier.StaticDecor});
            list.Insert(3,new Entry{label="Royal lion",hostLabel="Throne",anchor=PropAnchor.WallMounted,
                tier=PropTier.StaticDecor,prefabs=new[]{plaque},mountHeight=3.14f,wallGap=.35f,
                subCellJitter=0,yawRange=Vector2.zero,guaranteed=true,count=1,minRoomHeightCells=2});
            list.Add(new Entry{label="Lost colors",anchor=PropAnchor.FloorScatter,
                prefabs=new[]{remains},tier=PropTier.StaticDecor,count=1,guaranteed=true,maxPerRoom=1,
                preferredZones=RoomZoneMask.Perimeter,subCellJitter=.17f,yawRange=new Vector2(-31,31)});
        });
        var bullion=Make("Bullion",r=>{
            Mesh(r,"IronTray");
            Mesh(r,"StackedBars",0,.037f);
        });
        var crown=Make("RoyalRegalia",r=>{
            Original(r,"Crate",Vector3.zero,.525f);
            Stretch(Mesh(r,"RelicCushion",0,.522f),.67f,.71f,1);
            Mesh(r,"Coronet",0,.596f,0,-13);
            Box(r,new Vector3(0,.268f,0),new Vector3(.58f,.53f,.58f));
        });
        var treasure=Make("CrownJewels",r=>{
            Socket(r,"Bullion",bullion,new Vector3(-.988f,.009f,.58f),-12,1,.033f,6);
            Socket(r,"Coronet",crown,new Vector3(1.018f,.003f,.59f),12,1,.02f,5).childTier=PropTier.StaticCollider;
        },Kit+"RoyalCache.prefab");
        UpdateSet("StrongRoom",list=>{
            list[0].prefabs=new[]{treasure};
            var stores=list.First(e=>e.label=="Stores");
            Link(stores,"Crown vault",Load<GameObject>(Sets+"SupplyChests.prefab"),1.28f);
            stores.needsClearWall=false;
            stores.tier=PropTier.FullGameObject;
            stores.chancePerHost=.8f;
        });
    }

    static void PassageRooms()
    {
        // Keep the actual chest and its lid sweep. The smaller cache reads as
        // an interrupted delivery rather than another royal or votive vault.
        var bag=Load<GameObject>(Kit+"WornBag.prefab");
        var cache=Make("LostShipment",r=>{
            Socket(r,"Discarded pouch",bag,new Vector3(.768f,.006f,.235f),19,.93f,.078f,22);
            Socket(r,"Parcel",Load<GameObject>(Kit+"KitBox.prefab"),new Vector3(-.928f,.009f,-.41f),
                -85,.82f,.055f,5).childTier=PropTier.StaticCollider;
        },"Assets/Art/Prefabs/Props/Chest_Prefab.prefab");
        UpdateSet("HiddenCache",list=>{
            list[0].label="Shipment";
            list[0].prefabs=new[]{cache};
            list[0].featureYaw=0;
        });
        UpdateSet("SupplyDepot",list=>{
            list[0].wallRun=true;
            list[0].varyModels=true;
            list[0].subCellJitter=.047f;
            list[0].yawRange=Vector2.zero;
            list[1].maxPerRoom=1;
            var sacks=list.First(e=>e.label=="Provisions");
            Link(sacks,"Stores",Load<GameObject>(Kit+"RootBasket.prefab"),.86f);
            sacks.chancePerHost=.87f;
            sacks.tier=PropTier.StaticDecor;
            sacks.needsClearWall=false;
        });
        foreach(var id in new[]{"AbandonedHall","RestStop"})
            UpdateSet(id,list=>{
                var cask=list.First(e=>e.label=="Cask");
                Link(cask,list[0].label,Load<GameObject>("Assets/Art/Prefabs/Props/Barrel_CarryObj.prefab"),.94f);
                cask.tier=PropTier.FullGameObject;
                cask.chancePerHost=id=="RestStop"?.9f:.61f;
                cask.needsClearWall=false;
                cask.subCellJitter=.28f;
                cask.yawRange=new Vector2(-23,23);
            });
        UpdateSet("MemorialHall",list=>{
            list.RemoveAll(e=>e.label=="Memorial");
            var memorial=new Entry{label="Memorial"};
            Link(memorial,"Guardian",Load<GameObject>(Kit+"CenserStand.prefab"),.78f);
            memorial.needsClearWall=false;
            list.Insert(1,memorial);
        });
        UpdateSet("ArrivalHall",list=>{
            // A heraldic mark in the arrival bay, with supplies along that wall.
            var marker=list.First(e=>e.label=="House colors");
            marker.clearAboveFurniture=true;
            marker.mountHeight=.76f;
            marker.mountHeightJitter=0;
            marker.subCellJitter=.08f;
            var supplies=list.First(e=>e.label=="Cask");
            supplies.wallRun=true;
            supplies.count=1;
            supplies.guaranteed=true;
            supplies.maxPerRoom=1;
            supplies.subCellJitter=.12f;
            supplies.yawRange=new Vector2(-14,14);
            supplies.wallGap=1.06f;
        });
        UpdateSet("Descent",list=>{
            var guards=list.First(e=>e.label=="Statue King");
            guards.wallRun=true;
            guards.wallGap=.943f;
            guards.minSpacing=0;
            guards.guaranteed=true;
            guards.count=guards.maxPerRoom=2;
            guards.subCellJitter=.035f;
            guards.yawRange=Vector2.zero;
        });
    }

    public static void BuildWings()
    {
        ArmsRoom();
        Storerooms();
        Chapel();
        Court();
        PassageRooms();
    }
}
