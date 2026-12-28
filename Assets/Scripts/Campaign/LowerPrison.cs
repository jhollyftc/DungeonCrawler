using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        internal readonly List<Transform> prisonFloors=new();
        internal readonly List<Transform> drainPipes=new();
        internal DungeonEffects prisonEffects;
        internal Lever release;
        internal Portcullis grille;
        internal CrawlwayGrate drain,outlet;
        internal ArchiveSkull study;
        internal static bool PipeTile(Vector2Int tile)=>
            tile.y==12 && tile.x>=1 && tile.x<=2 || tile.y==11 && tile.x==1 ||
            tile.y==10 && tile.x>=-1 && tile.x<=1;
        internal HealingFlask medicine;
        internal Health lookout;
        internal readonly Health[] watchmen=new Health[2];
        internal DungeonRat vermin;

        // Wing coordinates are three-metre bays. The last bend and stair socket
        // stay fixed so generation can still reserve the entrance before baking.
        void Layout(RoomStyle style)
        {
            var squares=openingCells=new HashSet<Vector2Int>();
            void Strip(int z,int left,int right)
            {
                for(int x=left;x<=right;x++)squares.Add(new Vector2Int(x,z));
            }
            for(int z=0;z<8;z++)Strip(z,1,1);
            for(int z=0;z<=4;z+=2)Strip(z,0,2);
            Strip(8,1,5);
            Strip(9,5,5);Strip(10,5,5);
            for(int z=11;z<=13;z++){Strip(z,3,5);Strip(z,-3,-1);}
            Strip(14,5,5);
            Strip(15,5,5);
            Strip(16,5,7);
            Strip(17,7,7);
            // The apothecary shelf occupies the west wall and slides south into its pocket.
            Strip(12,-5,-4);
            Strip(11,-6,-5);Strip(12,-6,-6);Strip(13,-6,-5);
            Strip(14,-2,-2);
            Strip(15,-2,1);
            for(int z=16;z<=18;z++)Strip(z,1,1);
            Strip(19,1,6);
            var directions=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
            foreach(var tile in squares)
            {
                var p=new Vector3(3*tile.x,0,3*tile.y);
                prisonFloors.Add(Place(kit.floorPrefabs[0],p+kit.globalVisualOffset+kit.floorOffset).transform);
                Place(kit.ceilingPrefabs[0],p+Vector3.up*3+kit.globalVisualOffset+kit.ceilingOffset);
                Block("Flagstones",p+Vector3.down*.11f,new Vector3(3,.22f,3));
                Block("Vault",p+Vector3.up*3.1f,new Vector3(3,.2f,3));
                for(int i=0;i<4;i++)
                {
                    var d=directions[i];
                    if(squares.Contains(tile+d))continue;
                    if(tile.y==12 && tile.x==3 && i==3 || tile.y==11 && tile.x==-1 && i==2)continue;
                    if(tile.y==19 && tile.x==6 && i==1)continue;
                    var n=new Vector3(d.x,0,d.y);
                    var at=p+n*1.5f+Vector3.up*1.5f;
                    string wall="Wall_Basic_P";
                    if(tile==Vector2Int.zero && i==3 || tile.y<=4 && tile.y%2==0 &&
                       (tile.y==2?tile.x==0 && i==3:tile.x==2 && i==1))wall="Wall_Basic_WindowBarred";
                    if(tile.y==14 && tile.x==-2 && i%2==1 || tile.x==-3 && tile.y==11 && i==2)wall="Wall_Candles_02_P";
                    Place(art[wall],at,180+90*i);
                    Block("Masonry",at,i%2==0?new Vector3(3,3,.24f):new Vector3(.24f,3,3));
                }
            }
            PassageMasonry.Prison(transform,art,squares);
            Cell();
            Gaol();
            Barracks();
            Infirmary();
            HiddenStudy(style);
            OldWebs();
        }

        void Gaol()
        {
            Cot(6.46f,-.07f,90);
            Put("Chain_P",5.67f,2.98f,.82f);
            Scree(5.24f,6.88f,30);
            Put("debris_bones_02",6.04f,.052f,5.71f,13);
            Cot(-.75f,12.02f,-90);
            Put("Chain_P",.56f,3,10.84f);
            Put("Skull",.54f,.21f,11.85f,73);
            Put("debris_bones_01",5.96f,.035f,12.11f,-39);
            Lamp(new Vector3(2.9f,1.8f,4.7f),Patina,1.21f,5.6f);
            Sconce(1.63f,3.45f,90);
            Sconce(4.36f,8.69f,-90);
            Put("Ivy_Vines_02",1.62f,2.98f,9.02f,90);
            Put("Chain_P",3.98f,3,3.22f);
            Scree(2.05f,14.2f,88);
            Lamp(new Vector3(6,1.42f,6),Patina,1.37f,4.28f);
            // Soft fill on the scattered bones, away from the barred window.
            Lamp(new Vector3(6.29f,1.02f,12.41f),new Color(.51f,.67f,.81f),.92f,2.94f);
            Lamp(new Vector3(.3f,1.5f,11.93f),Gold,1.2f,4);
            Lamp(new Vector3(3,1.68f,16.82f),Patina,2.8f,5);
            Sconce(1.62f,15.64f,90);
            Lamp(new Vector3(3.78f,1.55f,14.62f),Gold,1.46f,2.72f);
            grille=Place(kit.portcullisPrefab,new Vector3(3,.006f,16.5f)+kit.portcullisOffset,0,true).GetComponentInChildren<Portcullis>();
            release=Place(kit.leverPrefab,new Vector3(4.5f-kit.leverWallGap,kit.leverMountHeight,15.06f),-90,true).GetComponentInChildren<Lever>();
            release.Link(grille);
            grille.RestoreGate(Campaign.Run.trial);
            if(Campaign.Run.trial)release.Latch(true);
            else release.OnPulled+=()=>release.Latch(false);
        }

        void Barracks()
        {
            Put("Chain_P",4.12f,2.97f,19.27f);
            Lamp(new Vector3(3.48f,1.53f,20.14f),Gold,2.14f,4.55f);
            Sconce(1.62f,22.31f,90);
            Remains(new Vector3(1.81f,.04f,21.15f),112,true);
            Put("Ivy_Vines_01",3,2.94f,25.36f,180);
            Lamp(new Vector3(4,1.66f,24.13f),Patina,1.6f,5.9f);
            Put("Archway_Stone_Narrow_P",7.5f,1.5f,24,90,true);
            Lamp(new Vector3(6.79f,2.15f,23.73f),Patina,1.51f,4.24f);
            Lamp(new Vector3(11.88f,1.76f,23.32f),Gold,3.37f,5.6f);
            Sconce(10.64f,25.36f,180);
            Put("Chain_P",12.23f,2.97f,22.81f);
            Lamp(new Vector3(15,1.8f,24),Patina,2.3f,5.7f);
            Sconce(16.36f,29.78f,-90);
            Put("Wall_Banner_P",9,1.56f,31.65f);
            Cot(8.41f,32.93f,-90);
            Cot(11.23f,32.34f,180);
            Scree(8.64f,39.72f,31);
            Table(10.9f,38.54f);
            Put("WoodenChair_P",9.83f,.04f,38.43f,76,true);
            Put("WoodenChair_P",11.76f,.04f,39.11f,-111,true);
            Put("cup_normal_p",11.27f,.94f,38.31f,-26,true);
            Put("bowl_small_p",10.63f,.94f,38.46f,9,true);
            Put("Candle_Single_03",10.78f,.94f,38.98f);
            Lamp(new Vector3(10.78f,1.45f,38.98f),Gold,1.39f,3.5f);
            Lamp(new Vector3(10.4f,1.86f,34.8f),Gold,2.71f,4.8f);
            Put("Chain_P",8.8f,3,38.41f);
            Lamp(new Vector3(8.48f,1.19f,36),Patina,2.47f,3.1f);
            Sconce(7.63f,34.05f,90);
            Sconce(13.11f,40.37f,180);
            Sconce(16.37f,34.24f,-90);
            Lamp(new Vector3(13.63f,1.84f,34.85f),Gold,3.96f,6.75f);
            Lamp(new Vector3(14.93f,1.5f,37.97f),new Color(.62f,.78f,.92f),1.71f,4.28f);
            Lamp(new Vector3(15,1.6f,42.34f),Patina,2.28f,4.8f);
            Put("Archway_Stone_Narrow_P",15,1.5f,46.5f,180,true);
            Sconce(13.64f,44.4f,90);
            Lamp(new Vector3(17.8f,1.46f,48),Patina,3,6);
            Put("Chain_P",16.06f,2.93f,47.62f);
            var mouth=System.Array.Find(kit.crawlwayMouthPrefabs,p=>p && p.GetComponentInChildren<CrawlwayGrate>(true));
            if(!mouth)foreach(var option in kit.crawlwayMouthVariants)
                if(option.prefab && option.prefab.GetComponentInChildren<CrawlwayGrate>(true)){mouth=option.prefab;break;}
            CrawlwayGrate Mouth(float x,float z,int yaw,bool push)
            {
                var turn=Quaternion.Euler(0,yaw,0);
                var bars=Place(mouth,new Vector3(x,0,z)+kit.globalVisualOffset+turn*kit.crawlwayMouthOffset,yaw,true)
                    .GetComponentInChildren<CrawlwayGrate>(true);
                bars.prompt=push?"Hold E and push forward":"Hold E and pull back";
                bars.strainPrompt="Keep holding E and back away";
                bars.strainPromptInside="Keep holding E and push forward";
                bars.requireStrain=true;
                bars.strainToBreak=push?1.02f:1.35f;
                if(!push)bars.watch=this;
                if(Campaign.Run.trial)bars.RemoveGrate();
                return bars;
            }
            drain=Mouth(7.5f,36,90,false);
            outlet=Mouth(-3,31.5f,0,true);
            drainPipes.Add(Put("Crawlspace_Pipe_Straight__01_P",6,0,36,90,true).transform);
            Put("Crawlspace_Pipe_Turn_P",3,0,36,0,true);
            drainPipes.Add(Put("Crawlspace_Pipe_Straight_02_P",3,0,33,0,true).transform);
            Put("Crawlspace_Pipe_Turn_P",3,0,30,180,true);
            drainPipes.Add(Put("Crawlspace_Pipe_Straight__03_P",0,0,30,90,true).transform);
            Put("Crawlspace_Pipe_Turn_P",-3,0,30,270,true);
            Lamp(new Vector3(5.91f,.94f,36),Patina,1.96f,4.1f);
            Lamp(new Vector3(3.1f,1.02f,34.7f),Patina,1.61f,4.4f);
            Lamp(new Vector3(2.76f,.93f,30),Gold,1.35f,4.1f);
            Lamp(new Vector3(-1.8f,.85f,30),Patina,1.63f,4.25f);
        }

        void Infirmary()
        {
            Put("AlchemyTable",-6.62f,.04f,32.49f,0);
            Block("Distilling bench",new Vector3(-6.62f,.75f,32.49f),new Vector3(2.84f,1.5f,1.46f));
            Put("Shelf_w_webs",-9,0,39.92f,180,true);
            Put("Shelf_w_webs",-2.06f,0,36,-90,true);
            Put("Ivy_Vines_02",-8.94f,2.97f,31.66f);
            Scree(-2.14f,39.71f,120);
            Put("Chain_P",-2.05f,2.92f,33.67f);
            Lamp(new Vector3(-8.21f,1.6f,36),Patina,3.78f,5.8f);
            Lamp(new Vector3(-8,1.55f,33.07f),Gold,1.68f,4.9f);
            Lamp(new Vector3(-5.29f,2.22f,37.74f),Gold,1.25f,5.63f);
            Sconce(-10.37f,38.35f,90);
            Sconce(-3.49f,40.37f,180);
            Table(-6.72f,36);
            Put("Candle_Single_03",-6.98f,.946f,36.41f);
            Put("cup_normal_p",-6.94f,.953f,35.66f,-12,true);
            Put("bowl_small_p",-7.13f,.95f,36.04f,22,true);
            Lamp(new Vector3(-6.75f,1.43f,36.28f),Gold,1.73f,2.9f);
            if(!Campaign.Run.trial)
                medicine=Place(Resources.Load<GameObject>("CombatProps/HealingFlask"),
                    new Vector3(-6.28f,.961f,36),0,true).GetComponent<HealingFlask>();
            Put("Archway_Stone_Doorway_P",-6,1.5f,40.5f,180,true);
            Sconce(-7.36f,44.57f,90);
            Put("Ivy_Vines_02",-2.24f,2.96f,46.35f,180);
            Lamp(new Vector3(.37f,1.49f,44.7f),Patina,1.81f,5.43f);
        }
    }
}
