using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Offsets are measured in the furnishing's placement frame (+Z faces
    // the aisle), before any model-specific Blender axis correction.
    internal readonly struct RoomAccent
    {
        public readonly Vector3 light, source;
        public readonly Color color;
        public readonly float range, power;
        public readonly Drift motion;
        public readonly float height;
        // Numeric values double as the motion channel in SuspendedDust.
        public enum Drift { Dust=1, Ash=2, Incense=3, Gnats=4, Glints=5, Cinders=6, Wick=7, Drips=8,
            Pollen=9, Apparition=10, Swarm=11, Blight=12, Ashfall=13, Blood=14, Dawn=15,
            Camp=16, Steel=17, Steam=18, Slime=19 }

        RoomAccent(Vector3 light, Color tint, float range, float power, Vector3 source, Drift motion, float height=0)
        {
            this.light=light;
            color=tint;
            this.range=range;
            this.power=power;
            this.source=source;
            this.motion=motion;
            this.height=height;
        }

        // The flame is already in the cage mesh. Share the dungeon's flickering
        // light pool and put just a few motes in the warm air underneath.
        public static RoomAccent StairLantern(PropPlacement lamp) =>
            new(lamp.position+lamp.rotation*new Vector3(.12f,.5f,.32f),
                new Color(1,.58f,.26f), 4.5f, 3.3f, lamp.position-Vector3.up*.4f, Drift.Dust);

        public static RoomAccent Regional(RegionSite site,Vector3 floor,float height,bool lit,bool primary,bool air=false)
        {
            var motion=site.Definition.habitat switch
            {
                RegionDefinition.Habitat.Water=>Drift.Drips,
                RegionDefinition.Habitat.Slime=>Drift.Slime,
                RegionDefinition.Habitat.Haunted=>Drift.Apparition,
                RegionDefinition.Habitat.Corruption=>Drift.Blight,
                RegionDefinition.Habitat.Overgrowth=>Drift.Pollen,
                RegionDefinition.Habitat.Dawn=>Drift.Dawn,
                RegionDefinition.Habitat.Infestation=>Drift.Swarm,
                RegionDefinition.Habitat.Occupation=>primary?Drift.Camp:Drift.Gnats,
                RegionDefinition.Habitat.Embers=>Drift.Ashfall,
                RegionDefinition.Habitat.Desecration=>Drift.Blood,
                RegionDefinition.Habitat.Garrison=>air?Drift.Dust:Drift.Steel,
                _=>Drift.Dust
            };
            float y=motion switch {
                Drift.Swarm=>air?1.55f:1.22f, Drift.Drips=>height, Drift.Blood=>.24f,
                Drift.Ashfall=>.18f, Drift.Camp=>.28f, Drift.Steel=>.52f,
                Drift.Blight=>.37f, Drift.Slime=>.096f, _=>1.18f };
            bool low=motion is Drift.Blood or Drift.Camp or Drift.Ashfall or Drift.Blight or Drift.Slime;
            // Grazing light beneath the nest silhouettes the legs against the stone.
            if(motion==Drift.Swarm && air)
                return new RoomAccent(floor+Vector3.up*(height-1.32f),new Color(.78f,.87f,.49f),
                    8.6f,23f,floor+Vector3.up*y,motion,height);
            return new RoomAccent(floor+Vector3.up*(low?.89f:1.6f),site.Definition.lightTint,
                low?5.4f:7.4f,lit?(motion==Drift.Drips?10f:low?12f:19f):0,floor+Vector3.up*y,motion,height);
        }

        public static void Record(List<RoomAccent> sites, int first, RoomType type,
            string label, Vector3 origin, Quaternion rotation)
        {
            Vector3 Point(float x,float y,float z) => origin + rotation * new Vector3(x,y,z);
            var honey = new Color(1,.69f,.38f);
            int count = sites.Count-first;
            switch (type)
            {
                // Restrained edge light keeps the route legible through the denser landing fog.
                case RoomType.Start when label=="Fountain Wall":
                    sites.Add(new RoomAccent(Point(.32f,1.74f,1.79f),new Color(.44f,.83f,.93f),
                        4.8f,6.8f,Point(.08f,1.14f,1.13f),Drift.Dust));
                    break;
                case RoomType.Exit when label=="Statue King":
                    sites.Add(new RoomAccent(Point(.31f,1.21f,1.27f),new Color(.97f,.46f,.34f),
                        4.1f,7.3f,Point(.32f,1.49f,.55f),Drift.Dust));
                    break;
                case RoomType.Generic when count==0 && label is "Timbers" or "Stores" or "Guardian" or "Mess":
                    sites.Add(new RoomAccent(Point(.17f,1.83f,1.37f),new Color(.84f,.78f,.65f),
                        4.6f,5.5f,Point(.54f,1.46f,.73f),Drift.Dust));
                    break;
                case RoomType.Library or RoomType.Study when label is "Writing desk" or "Notes":
                    sites.Add(new RoomAccent(Point(.31f,1.78f,.81f),honey,
                        4.6f,8.8f,Point(.21f,1.59f,.34f),Drift.Dust));
                    break;
                case RoomType.Library when label is "Book wheel" or "Workbench":
                    sites.Add(new RoomAccent(Point(-.49f,1.66f,1.33f),
                        label=="Book wheel"?honey:new Color(.57f,.91f,.79f),
                        4.7f,8.3f,Point(-.46f,1.58f,.79f),Drift.Dust));
                    break;
                case RoomType.Library when label=="Archive ladder":
                    sites.Add(new RoomAccent(Point(.14f,2.07f,1.63f),new Color(.76f,.81f,1),
                        4.9f,8.4f,Point(.46f,1.81f,.89f),Drift.Dust));
                    break;
                case RoomType.Library when label=="Open stacks" && count<5:
                    sites.Add(new RoomAccent(Point(.44f,1.76f,.97f),new Color(.72f,.8f,1),
                        4.3f,4.9f,Point(.19f,1.59f,.14f),Drift.Dust));
                    break;
                case RoomType.Study when label=="Survey table":
                    sites.Add(new RoomAccent(Point(-.31f,1.86f,1.02f),new Color(1,.83f,.62f),
                        4.8f,6.9f,Point(.47f,1.43f,.18f),Drift.Dust));
                    break;
                case RoomType.Kitchen when label=="Oven":
                    sites.Add(new RoomAccent(Point(.57f,.57f,1.82f),new Color(1,.47f,.16f),
                        4.2f,8.2f,Point(.635f,.27f,1.21f),Drift.Cinders));
                    break;
                case RoomType.Kitchen when label=="Pot fire":
                    // The fire itself already supplies light. The pot only needs steam.
                    sites.Add(new RoomAccent(origin,honey,0,0,Point(0,.97f,.09f),Drift.Steam));
                    break;
                case RoomType.Kitchen when label=="Preparing meals":
                    sites.Add(new RoomAccent(Point(-.32f,1.53f,.31f),honey,
                        3.8f,5.2f,Point(.18f,1.22f,.05f),Drift.Dust));
                    break;
                case RoomType.Kitchen when label=="Washstand":
                    sites.Add(new RoomAccent(Point(.02f,1.54f,1.27f),new Color(.68f,.79f,.88f),
                        3.7f,4.9f,Point(.23f,1.25f,.51f),Drift.Dust));
                    break;
                case RoomType.Barracks when label=="Uniforms":
                    sites.Add(new RoomAccent(Point(.18f,1.46f,1.56f),new Color(.86f,.81f,.73f),
                        4.1f,6.3f,Point(.51f,1.29f,.74f),Drift.Dust));
                    break;
                case RoomType.Armory when label=="Watch swords":
                    sites.Add(new RoomAccent(Point(.36f,1.86f,1.06f),new Color(.92f,.82f,.68f),
                        4.5f,9f,Point(.04f,1.21f,.23f),Drift.Steel));
                    break;
                case RoomType.Armory when label=="Watch armor":
                    sites.Add(new RoomAccent(Point(-.48f,1.69f,1.31f),new Color(.62f,.76f,1),
                        4.6f,7.4f,Point(-.26f,1.48f,.35f),Drift.Dust));
                    break;
                case RoomType.Reliquary when label=="Reliquary":
                    sites.Add(new RoomAccent(Point(.28f,1.52f,.92f),honey,
                        4.5f,7.3f,Point(0,1.29f,.35f),Drift.Glints));
                    break;
                case RoomType.Reliquary when label=="Vigil chest":
                    sites.Add(new RoomAccent(Point(.72f,1.83f,.49f),new Color(1,.73f,.52f),
                        4.2f,5.3f,Point(.985f,1.43f,-.29f),Drift.Incense));
                    break;
                case RoomType.ChestVault when label=="Shipment":
                    sites.Add(new RoomAccent(Point(-.44f,1.18f,.85f),new Color(.8f,.85f,1),
                        3.7f,4.5f,Point(.33f,.82f,.28f),Drift.Dust));
                    break;
                case RoomType.Merchant when label=="Stockroom":
                    sites.Add(new RoomAccent(Point(.47f,1.89f,1.12f),honey,
                        4.6f,6.2f,Point(.57f,1.62f,.28f),Drift.Dust));
                    break;
                case RoomType.Pantry when label=="Rations" && count==0:
                    sites.Add(new RoomAccent(Point(-.54f,1.4f,1.55f),new Color(1,.8f,.47f),
                        4.1f,5.6f,Point(.52f,1.13f,.8f),Drift.Gnats));
                    break;
                case RoomType.Barracks when label=="Bedrolls" && count<2:
                    sites.Add(new RoomAccent(Point(.85f,1.24f,1.02f),honey,
                        4.1f,4.5f,Point(.68f,1.11f,.77f),Drift.Dust));
                    break;
                case RoomType.Merchant when label=="Counter":
                    sites.Add(new RoomAccent(Point(.58f,2.07f,.62f),honey,
                        5.5f,10f,Point(.57f,1.92f,.18f),Drift.Dust));
                    break;
                case RoomType.Merchant when label=="Trade lamps":
                    // One light at the midpoint between the two suspended wicks.
                    sites.Add(new RoomAccent(Point(0,-.52f,0),new Color(1,.68f,.36f),
                        4.5f,6.5f,Point(-.29f,-.57f,0),Drift.Wick));
                    break;
                case RoomType.Shrine when label=="Feature":
                    sites.Add(new RoomAccent(Point(.18f,1.98f,1.34f),new Color(1,.81f,.62f),
                        4.65f,11f,Point(0,1.75f,0),Drift.Incense));
                    break;
                case RoomType.Shrine when label=="Votives" && count<3:
                    sites.Add(new RoomAccent(Point(0,1.22f,.91f),new Color(1,.71f,.49f),
                        2.9f,2.5f,Point(0,1.2f,.57f),Drift.Ash));
                    break;
                case RoomType.ThroneRoom when label=="Guardians":
                    sites.Add(new RoomAccent(Point(0,1.11f,1.04f),new Color(1,.55f,.24f),
                        3.9f,6.6f,Point(0,.83f,.93f),Drift.Ash));
                    break;
                case RoomType.ThroneRoom when label=="Throne":
                    for(int side=-1;side<=1;side+=2)
                        sites.Add(new RoomAccent(Point(side*.96f,1.64f,1.29f),honey,
                            5.1f,9.4f,Point(side*1.04f,1.31f,1.07f),Drift.Ash));
                    break;
                case RoomType.Treasury when label=="Crown vault":
                    for(int side=-1;side<=1;side+=2)
                        sites.Add(new RoomAccent(Point(side*.8f,1.2f,.51f),new Color(1,.75f,.31f),
                            3.5f,4.3f,Point(side*.89f,1.01f,.21f),Drift.Glints));
                    break;
            }
        }
    }
}
