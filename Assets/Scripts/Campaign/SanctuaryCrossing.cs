using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        internal HashSet<Vector2Int> openingCells;
        internal bool Connected {get;private set;}
        readonly List<Material> finishes=new();
        GameObject barrier;
        Collider veil,innerWard;
        internal void AllowPassage(CharacterController player)
        {
            if(innerWard && player && player.enabled && !Physics.GetIgnoreCollision(innerWard,player))
                Physics.IgnoreCollision(innerWard,player,true);
            if(veil && player && player.enabled && !Physics.GetIgnoreCollision(veil,player))
                Physics.IgnoreCollision(veil,player,true);
        }
        GameObject bars;
        internal ForgeStation Smithy {get;private set;}

        Material Finish(string name,float gold=0)
        {
            var m=new Material(Resources.Load<Shader>("Undercroft/Relief"));
            m.SetTexture("_BaseMap",Resources.Load<Texture2D>("Undercroft/"+name));
            m.SetFloat("_Awake",gold);
            if(name=="Lamplighter" || name=="Oathguard" || name=="Crown" || name=="Arcade" || name=="Piers" || name=="Flight")m.SetFloat("_Stone",1);
            finishes.Add(m);
            return m;
        }

        Transform Artwork(string key,Vector3 at,float yaw,float size,Material surface)
        {
            var o=Instantiate(Resources.Load<GameObject>("Undercroft/"+key),transform,false);
            o.transform.localPosition=at;
            o.transform.localRotation=Quaternion.Euler(0,yaw,0);
            o.transform.localScale*=size;
            foreach(var r in o.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=surface;
            return o.transform;
        }

        CampaignAction Target(string name,Vector3 at,Vector3 size,CampaignAction.Kind kind,string message=null)
        {
            var o=Block(name,at,size);
            var act=o.AddComponent<CampaignAction>();
            act.kind=kind;act.label=name;act.detail=message;
            return act;
        }

        internal void RecallWard(bool locked)
        {
            if(bars && Connected)bars.SetActive(locked);
        }

        void Unseal()
        {
            if(barrier)barrier.SetActive(false);
            if(bars && !Campaign.Run.linked && Connected)bars.SetActive(false);
        }

        void Crossing(SanctuaryLink link)
        {
            Connected=link!=null;
            void Tile(float x,float z,float y,float roof)
            {
                Place(kit.floorPrefabs[0],new Vector3(x,y,z)+kit.floorOffset+kit.globalVisualOffset);
                Place(kit.ceilingPrefabs[0],new Vector3(x,roof,z)+kit.ceilingOffset+kit.globalVisualOffset);
            }
            void Side(float x,float z,float yaw,float y=0)
            {
                Put("Wall_Basic_P",x,y+1.5f,z,yaw);
                Block("Gatehouse masonry",new Vector3(x,y+1.5f,z),yaw%180==0?new Vector3(3,3,.36f):new Vector3(.36f,3,3));
            }
            for(int j=0;j<9;j++)
            {
                float z=60+j*3;
                for(int k=-1;k<=1;k++)
                {
                    float x=15+3*k;
                    if(j!=5)Tile(x,z,j>5?3:0,12);
                    else
                    {
                        // The flight includes its own landing through z=73.103.
                        // Scale the first paving row in the hall's frame, since
                        // the cobble FBX has a rotated up axis.
                        var course=new GameObject("Upper paving").transform;
                        course.SetParent(transform,false);
                        course.localPosition=new Vector3(x,2.962f,74.79f);
                        var tile=Place(kit.floorPrefabs[0],course.localPosition+kit.floorOffset+kit.globalVisualOffset);
                        tile.transform.SetParent(course,true);
                        course.localScale=new Vector3(1,1,3.42f/3);
                        Place(kit.ceilingPrefabs[0],new Vector3(x,12,z)+kit.ceilingOffset+kit.globalVisualOffset);
                    }
                    for(int h=0;h<4;h++)
                    {
                        if(j==0)Side(x,58.5f,0,h*3);
                        if(j==8)Side(x,85.5f,180,h*3);
                    }
                }
                for(int s=-1;s<=1;s+=2)
                for(int h=0;h<4;h++)
                {
                    if(j==1 && h==0)continue;
                    // Give both spaces a dressed face. The tall windows protrude
                    // 31 cm beyond the nave, so leave a cavity for their backs.
                    Side(s<0?10.96f:19.5f,z,-90*s,h*3);
                }
            }
            foreach(float corner in new[]{10.96f,19.5f})
            {
                PassageMasonry.Post(transform,art,corner,58.5f,courses:4);
                PassageMasonry.Post(transform,art,corner,85.5f,3,courses:3);
            }
            Block("Transept",new Vector3(15,-.15f,63),new Vector3(9,.3f,9));
            Block("Doorstep",new Vector3(15,2.85f,78.75f),new Vector3(9,.3f,13.5f));
            Artwork("Flight",new Vector3(15,.025f,66),180,1,Finish("Flight"));
            var ramp=Block("Processional stair",new Vector3(15,1.405f,69.1f),new Vector3(9,.36f,6.79f));
            ramp.transform.localRotation=Quaternion.Euler(-26.565f,0,0);
            var guard=Finish("Oathguard");
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<3;i++)
                {
                    float z=65.4f+i*5.38f;
                    float baseY=i==0?0:i==1?2.32f:3;
                    float x=15+s*3.43f;
                    for(int j=0;j<3;j++)Put("Column_P",x,baseY+j*3+1.5f,z);
                    Block("Processional pier",new Vector3(x,baseY+3,z),new Vector3(1.42f,6.3f,1.48f));
                    Put("Ivy_Vines_02",x,baseY+5.84f,z-.64f,180);
                    if(i!=1)Put("Rubble_02",x-s*.9f,baseY+.035f,z-.24f,s*70);

                }
                var watcher=Artwork("Oathguard",new Vector3(15+s*2.44f,3.047f,73.78f),180+s*14,3.26f,guard);
                if(s<0)watcher.localScale=Vector3.Scale(watcher.localScale,new Vector3(-1,1,1));
                Block("Sentinel",new Vector3(15+s*2.44f,4.57f,73.78f),new Vector3(1.44f,3.08f,1.24f));
                Lamp(new Vector3(15+s*2.23f,4.98f,72.31f),Patina,3.76f,5.1f);
                Put("Ivy_Vines_01",15+s*3.28f,10.6f,78.42f,180);
                for(int k=-1;k<=1;k+=2)
                {
                    var at=new Vector3(15+s*4.5f,1.5f,63+k*1.24f);
                    Block("Threshold jamb",at,new Vector3(.63f,3,.53f));
                }
            }
            Put("Archway_magical_P",19.5f,1.5f,63,90);
            Lamp(new Vector3(18.45f,2.16f,63),Patina,4,5.8f);
            Lamp(new Vector3(15,4.6f,64),Gold,3.4f,7);
            Lamp(new Vector3(12.96f,5.21f,68.09f),Patina,1.76f,5.6f);
            Target("Prison routes",new Vector3(15,.93f,59.52f),new Vector3(2.24f,1.86f,1.21f),CampaignAction.Kind.Stairs);
            Put("Altar_P",15,.03f,59.52f);
            Disc("Route seal",new Vector3(15,2.75f,58.92f),2.37f,Quaternion.Euler(0,180,0),seal);
            Lamp(new Vector3(15,2.1f,60.69f),Patina,3,5.6f);

            barrier=Target("Sanctuary ward",new Vector3(10.5f,1.45f,63),new Vector3(.36f,2.9f,2.2f),CampaignAction.Kind.Ruin,"Bind at the shrine first").gameObject;
            bars=Target("Prison ward",new Vector3(19.5f,1.45f,63),new Vector3(.51f,2.9f,2.2f),CampaignAction.Kind.Stairs).gameObject;
            void SealGate(GameObject gate,float x)
            {
                var grill=Put("Arch_Basic_wBarsFull_P",x,1.5f,63,90);
                grill.transform.SetParent(gate.transform,true);
            }
            SealGate(barrier,10.5f);
            SealGate(bars,19.5f);
            // Keep the threshold solid for monsters, projectiles and navmesh baking.
            veil=Block("Outer ward",new Vector3(19.5f,1.5f,63),new Vector3(.35f,3.28f,3)).GetComponent<Collider>();
            if(Campaign.Run.Bound)Unseal();
            Surface();
            if(link==null){Side(21,63,-90);return;}
            Approach(link);
        }

    }
}
