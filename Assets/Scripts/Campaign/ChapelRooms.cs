using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        internal static bool InWorkshop(Vector3 local) =>
            local.x>=-10.5f && local.x<=-4.5f && local.z>=49.5f && local.z<=67.5f;

        void HangBanner(float x,float z,float yaw,bool lion)
        {
            var banner=lion ? Resources.Load<GameObject>("Memories/ChapelLion") :
                Resources.Load<GameObject>("Memories/OfficeDetails").transform.Find("Standard/Crossed swords").gameObject;
            Place(banner,new Vector3(x,3,z),yaw);
        }

        void ChapelRooms()
        {
#if UNITY_EDITOR
            int first=transform.childCount;
#endif
            // Split the banks opposite the smithy, leaving the crossing and chancel free.
            var pew=Resources.Load<GameObject>("Memories/ChapelPew");
            // The memory keeps its ordered rows. In the present a few ends have
            // drifted out of line. Keep the same footprint for the seat and collision.
            void Bench(float x,float z,float yaw)
            {
                Place(pew,new Vector3(x,.014f,z),yaw);
                var block=Block("Choir pew",new Vector3(x,.51f,z),new Vector3(2.46f,1,.65f));
                block.transform.rotation=Quaternion.Euler(0,yaw,0);
            }
            Bench(.58f,50.72f,-5);   Bench(5.27f,50.89f,2);
            Bench(.81f,52.49f,3);    Bench(5.51f,52.6f,-8);
            Bench(.47f,55.84f,8);    Bench(5.18f,55.86f,-3);
            Bench(.73f,57.56f,1);    Bench(5.38f,57.52f,5);
            Bench(.86f,59.32f,-6);   Bench(5.53f,59.29f,-2);

            Block("Workshop paving",new Vector3(-7.5f,-.11f,58.5f),new Vector3(6,.22f,18));
            Block("Workshop roof",new Vector3(-7.5f,6.1f,58.5f),new Vector3(6,.2f,18));
            Block("West masonry",new Vector3(-10.5f,3,58.5f),new Vector3(.48f,6,18));
            foreach(float end in new[]{49.5f,58.5f,67.5f})
                Block("Workshop partition",new Vector3(-7.5f,3,end),new Vector3(6,6,.53f));

            foreach(int center in new[]{54,63})
            {
                bool smith=center==54;
                // The panel faces sit 21 cm either side of its pivot. Fit both to
                // the workshop (-4.798) and Chapel (-4.318) masonry planes.
                const float archX=(-4.798f-4.318f)*.5f;
                var arch=Put("Archway_Stone_Doorway_P",archX,1.5f,center,90).transform;
                arch.localScale=Vector3.Scale(arch.localScale,new Vector3(.48f/.42f,1,1));
                foreach(int side in new[]{-1,1})
                    Block("Workshop jamb",new Vector3(archX,1.5f,center+side*1.23f),new Vector3(.66f,3,.54f));
                for(int row=-1;row<=1;row++)
                {
                    float z=center+3*row;
                    for(int level=0;level<2;level++)
                    {
                        float y=1.5f+3*level;
                        Put("Wall_Basic_P",-10.5f,y,z,90);
                        if(level==1 && row==0)HangBanner(-10.5f,z,90,!smith);
                        // Give the shared wall its own dressed face on the workshop side.
                        // Local X is stone depth. Both courses clear the glass back at -4.662.
                        if(row!=0 || level!=0)
                        {
                            var face=Put("Wall_Basic_P",-4.731f,y,z,-90).transform;
                            face.localScale=Vector3.Scale(face.localScale,new Vector3(.37f,1,1));
                        }
                    }
                    foreach(float x in new[]{-9f,-6f})
                    {
                        var p=new Vector3(x,0,z)+kit.globalVisualOffset;
                        Place(kit.floorPrefabs[0],p+kit.floorOffset);
                        Place(kit.ceilingPrefabs[0],p+Vector3.up*6+kit.ceilingOffset);
                        if(row==0)continue;
                        for(int level=0;level<2;level++)
                        {
                            // Separate the backs of the niche and the forge wall at the partition.
                            if(level==0 && x==-6 && (smith ? row>0 : row<0))
                            {
                                var panel=Put(smith?"Wall_Basic_P":"Wall_Candles_02_P",x,1.5f,
                                    smith?58.37f:58.635f,smith?180:0).transform;
                                panel.localScale=Vector3.Scale(panel.localScale,new Vector3(smith?.65f:.47f,1,1));
                                continue;
                            }
                            Put(level==0 && row<0 && x==-6?"Wall_Candles_02_P":"Wall_Basic_P",
                                x,1.5f+level*3,center+4.45f*row,row>0?180:0);
                        }
                    }
                }
                Put("Chandelier_02",-7.4f,5.95f,center,smith?18:45);
                SkyLight(Lamp(new Vector3(-7.35f,3.68f,center),smith?Gold:Patina,3.55f,7));
                Lamp(new Vector3(-6,1.86f,center-3.68f),Gold,1.75f,4);
                Lamp(new Vector3(-4.94f,2.14f,center),smith?Gold:Patina,1.4f,4.2f);
            }
            var furnishings=Resources.Load<GameObject>("Memories/Furnishings").transform;
            var stock=Resources.Load<GameObject>("Memories/OfficeDetails").transform;
            void Detail(string key,float x,float y,float z,float yaw,float scale=1)
            {
                var prop=Instantiate(furnishings.Find(key)??stock.Find(key)??
                    Resources.Load<GameObject>("Memories/ProvisionKit").transform.Find(key),transform,false);
                prop.SetLocalPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,yaw,0));
                prop.localScale*=scale;
            }

            // Store the smith's supplies off the line between anvil and quench.
            Detail("Crate",-9.55f,.015f,57.39f,-7,.84f);
            Detail("Crate",-9.67f,.015f,56.44f,5,.64f);
            Block("Smith's stores",new Vector3(-9.56f,.42f,57),new Vector3(1,.84f,1.86f));
            Detail("Drawer",-5.42f,0,56.74f,-90,.91f);
            Block("Tool drawers",new Vector3(-5.42f,.8f,56.74f),new Vector3(.9f,1.6f,1.36f));
            Detail("Rubble",-9.63f,0,51.67f,18,.59f);
            Put("Chain_P",-9.66f,6,56.53f);
            Put("Chain_P",-9.34f,6,51.71f);
            Sconce(-10.23f,55.96f,90);
            Sconce(-10.23f,52.05f,90);
            Detail("LibraryBay",-8.6f,0,59.4f,0,.88f);
            Block("Library",new Vector3(-8.6f,1.2f,59.4f),new Vector3(1.89f,2.4f,1.02f));
            Detail("Shelf",-5.17f,0,60.5f,-90,.9f);
            Block("Scriptorium books",new Vector3(-5.17f,.9f,60.5f),new Vector3(.45f,1.8f,1.96f));
            Detail("LibraryStacks",-5.3f,0,65.59f,-90,.77f);
            Block("Manuscripts",new Vector3(-5.3f,.55f,65.59f),new Vector3(.66f,1.1f,1.7f));
            Detail("Map",-5.01f,1.56f,65.52f,-90,.7f);
            Lamp(new Vector3(-6.12f,1.93f,65.52f),Gold,1.85f,4.25f);
            Sconce(-4.24f,55.74f,90);
            Sconce(-4.24f,64.74f,90);
#if UNITY_EDITOR
            if(!Application.isPlaying)
            {
                var group=new GameObject("Chapel rooms").transform;
                group.SetParent(transform,false);
                while(transform.GetChild(first)!=group)transform.GetChild(first).SetParent(group,false);
            }
#endif
        }
    }
}
