using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        // The two bridges use the same reserved outside face on different maps.
        // Only the post-binding passage has a vertical offset.
        void Approach(SanctuaryLink link)
        {
            const float lane=SanctuaryLink.Lane;
            bool cells=link.prison;
            int ramps=link.FlightCount;
            void Wall(Vector3 p,float angle,string piece="Wall_Basic_P")
            {
                Put(piece,p.x,p.y+1.5f,p.z,angle);
                Block("Passage masonry",p+Vector3.up*1.5f,angle%180==0?new Vector3(3,3,.24f):new Vector3(.24f,3,3));
            }
            void Bay(float x,float y,float z,bool floor)
            {
                var p=new Vector3(x,y,z);
                if(floor)
                {
                    Place(kit.floorPrefabs[0],p+kit.floorOffset+kit.globalVisualOffset);
                    Block("Passage floor",p-Vector3.up*.12f,new Vector3(3,.24f,3));
                }
                Place(kit.ceilingPrefabs[0],p+Vector3.up*3+kit.ceilingOffset+kit.globalVisualOffset);
                Block("Passage roof",p+Vector3.up*3.11f,new Vector3(3,.22f,3));
            }
            if(!cells)
            {
                PassageMasonry.Post(transform,art,22.5f,64.5f);
                PassageMasonry.Post(transform,art,19.68f,lane-1.5f);
                PassageMasonry.Post(transform,art,22.5f,lane+1.5f,outside:true);
                Bay(21,0,63,true);Bay(21,0,60,true);
                Wall(new Vector3(21,0,64.5f),180);
                Wall(new Vector3(22.5f,0,63),-90);
                Wall(new Vector3(22.5f,0,60),-90);
                Wall(new Vector3(19.68f,0,60),90);
                Wall(new Vector3(19.68f,0,lane),90);
                Put("Ivy_Vines_02",21.46f,3,64.16f,180);
                Put("Chain_P",22.04f,2.98f,62.32f);
                if(!link.legacy)FitStairGate();
                Sconce(21,lane-1.31f,0);
            }
            for(int j=0;j<link.length;j++)
            {
                float x=21+j*3,y=-3*Mathf.Min(j/3,ramps);
                bool flight=j<ramps*3 && j%3!=0;
                Bay(x,y,lane,!flight);
                // A long run of empty bays can separate the last flight from the
                // first room. Break up the dark spans halfway between torches.
                bool niche=j>ramps*3 && j%4==1 && j<link.length-1;
                bool candles=j%8==5;
                if(niche)
                {
                    Lamp(new Vector3(x,y+1.45f,lane+.84f),candles?Gold:Patina,1.41f,5.62f);
                    if(!candles)Put("Chain_P",x+.85f,y+2.98f,lane-1.12f);
                }
                for(int row=0;row<=(flight?1:0);row++)
                {
                    Wall(new Vector3(x,y-row*3,lane-1.5f),0);
                    if(j>0 || cells)Wall(new Vector3(x,y-row*3,lane+1.5f),180,
                        niche ? (candles ? "Wall_Candles_02_P" : "Wall_Shrine_Generic_P") : "Wall_Basic_P");
                }
                if(flight && j%3==1)
                {
                    // Same bottom-edge pivot, +Z ascent and step collider as DungeonKitPlacer.
                    var foot=new Vector3(x+4.5f,y-3,lane);
                    Place(kit.stairPrefabs[0],foot+kit.stairOffset+kit.globalVisualOffset,-90,true);
                    for(int k=0;k<2;k++)
                        Place(kit.floorPrefabs[0],new Vector3(x+3*k,y-3,lane)+kit.floorOffset+kit.globalVisualOffset);
                    // The ceiling steps down over the landing, with both faces dressed.
                    Wall(new Vector3(x+4.5f,y,lane),-90);
                    for(int sideWall=-1;sideWall<=1;sideWall+=2)
                        PassageMasonry.Post(transform,art,x+4.5f,lane+1.5f*sideWall,y,width:.63f);
                    Put("Archway_Stone_Doorway_P",x-1.46f,y+1.5f,lane,90);
                    Put("Chain_P",x+2.48f,y+2.98f,lane+1.04f);
                    float side=j==4?-1:1;
                    Lamp(new Vector3(x+.09f,y+.11f,lane+.91f*side),Patina,2.27f,4.7f);
                    Sconce(x+2.66f,lane-1.33f*side,side==1?0:180,y-2.06f);
                }
                if(flight)continue;
                if(j>0 && j<=ramps*3)
                {
                    Put("Ivy_Vines_01",x+.02f,y+2.98f,lane+1.29f,180);
                    Sconce(x,lane-1.32f,0,y);
                    Lamp(new Vector3(x+.71f,y+.48f,lane+.81f),Patina,1.43f,4);
                }
                else if(j%4==3 && j<link.length-2)
                {
                    Sconce(x,lane-1.31f,0,y);
                    Put("Archway_Stone_Doorway_P",x-1.5f,y+1.5f,lane,90);
                }
                if(!niche && j>ramps*3 && j%3==1)Put("Ivy_Vines_01",x,y+2.98f,lane+1.31f,180);
            }
            Put("Archway_Stone_Doorway_P",link.End-.18f,1.5f-link.Drop,lane,90);
            Sconce(link.End-1.5f,lane+1.3f,180,-link.Drop);
            Lamp(new Vector3(link.End+.72f,1.97f-link.Drop,lane),Gold,3.58f,6.1f);
            var light=Lamp(new Vector3(link.End+1.28f,2.52f-link.Drop,lane),Patina,5.7f,8.8f);
            light.type=LightType.Spot;
            light.spotAngle=79;
            light.innerSpotAngle=36;
            light.transform.localRotation=Quaternion.LookRotation(new Vector3(1,-.63f,0));
        }

        internal Portcullis stairGate;
        void FitStairGate()
        {
            // Keep the route open from either side, even when loading an expedition.
            var gate=Place(kit.portcullisPrefab,new Vector3(21,.006f,60)+kit.portcullisOffset,0,true);
            Lamp(new Vector3(20.24f,1.92f,61.08f),Patina,1.52f,3.22f);
            stairGate=gate.GetComponentInChildren<Portcullis>();
            Lamp(new Vector3(21.76f,1.6f,61.9f),Gold,1.11f,2.6f);
            var dir=Quaternion.LookRotation(Vector3.left);
            var p=new Vector3(22.5f-kit.leverWallGap,kit.leverMountHeight,61.39f);
            var lever=Instantiate(kit.leverPrefab,transform.position+p,dir*kit.leverPrefab.transform.rotation,transform).GetComponentInChildren<Lever>();
            lever.Link(stairGate);
            if(Campaign.Run.stairOpen || Campaign.Run.depth>=2)
            {
                stairGate.RestoreGate(true);
                lever.Latch(true);
            }
            else lever.OnPulled+=()=>{
                lever.Latch(false);
                Campaign.Run.stairOpen=true;
                Campaign.Save();
            };
        }

        void LowerCells(SanctuaryLink link)
        {
            Connected=link!=null;
            Put("Archway_Stone_Doorway_P",3,1.5f,46.5f,0);
            Put("Chain_P",2.15f,2.97f,47.28f);
            Put("Rubble_02",4.22f,.024f,50,180);
            Sconce(1.67f,50.88f,90);
            Put("Ivy_Vines_01",2.87f,2.98f,58.36f,180);
            Lamp(new Vector3(3,1.48f,56.49f),Patina,1.82f,6);
            Sconce(10.7f,55.68f,0);
            Lamp(new Vector3(7.38f,1.69f,57.63f),Patina,2.03f,4.4f);
            Put("Archway_Stone_Narrow_P",13.5f,1.5f,57,90);
            Lamp(new Vector3(17,1.5f,57.32f),Gold,1.77f,5.4f);
            if(link!=null)Approach(link);
            else Put("Arch_Basic_wBarsFull_P",19.5f,1.5f,57,90,true);
        }

        internal void Transfer(CharacterController body,Vector3 at)
        {
            body.enabled=false;
            body.transform.position=at;
            body.enabled=true;
            Physics.SyncTransforms();
        }

        readonly List<Transform> breach=new();
        GameObject stoppage;

        internal readonly List<Vector3> potionShelves=new();

        void Landing(int extra=0)
        {
            openingCells=new();
            int first=12-extra;
            for(int i=first;i<16;i++)
            {
                openingCells.Add(new Vector2Int(1,i));
                Vector3 p=new(3,0,3*i);
                Place(kit.floorPrefabs[0],p+kit.floorOffset+kit.globalVisualOffset);
                Place(kit.ceilingPrefabs[0],p+Vector3.up*3+kit.ceilingOffset+kit.globalVisualOffset);
                for(int s=-1;s<=1;s+=2)
                {
                    bool shelf=i==13 && !Campaign.Run.Bound;
                    var wall=Put(shelf?"Wall_Basic_Recessed_P":i==14?"Wall_Candles_02_P":"Wall_Basic_P",3+1.5f*s,1.5f,3*i,-s*90);
                    if(!shelf)continue;
                    float y=transform.InverseTransformPoint(wall.GetComponentInChildren<PropSocket>().transform.position).y;
                    potionShelves.Add(new Vector3(3+1.66f*s,y+.006f,39));
                    Lamp(new Vector3(3+1.06f*s,y+.54f,39),Gold,1.67f,2.72f);
                }
            }
            float length=12+extra*3,mid=46.5f-length*.5f;
            Block("Sanctuary approach",new Vector3(3,-.12f,mid),new Vector3(3,.24f,length));
            Block("Passage vault",new Vector3(3,3.12f,mid),new Vector3(3,.24f,length));
            for(int s=-1;s<=1;s+=2)
            {
                if(potionShelves.Count==0)
                    Block("Approach walls",new Vector3(3+s*1.5f,1.5f,mid),new Vector3(.23f,3,length));
                else{
                    // Keep a solid sill and jambs, but leave the pickup ray clear.
                    float x=3+s*1.5f,start=46.5f-length;
                    Block("Near wall",new(x,1.5f,(start+38.38f)/2),new(.23f,3,38.38f-start));
                    Block("Far wall",new(x,1.5f,43.06f),new(.23f,3,6.88f));
                    Block("Sill",new(x,.47f,39),new(.23f,.94f,1.24f));
                    Block("Lintel",new(x,2.53f,39),new(.23f,.94f,1.24f));
                    Block("Niche back",new(x+s*.44f,1.5f,39),new(.1f,1.24f,1.24f));
                }
                Put("Ivy_Vines_02",3+s*1.32f,2.97f,44.16f,-90*s);
            }
            if(arrivalWing)WardEntrance(46.5f-length);
            else
            {
                Put("Wall_Basic_P",3,1.5f,34.5f);
                PassageMasonry.Post(transform,art,1.5f,34.5f);
                PassageMasonry.Post(transform,art,4.5f,34.5f);
                Block("Back wall",new Vector3(3,1.5f,34.5f),new Vector3(3,3,.23f));
            }
            Lamp(new Vector3(3,1.81f,36.13f),Gold,1.37f,4);
            Lamp(new Vector3(2.24f,1.36f,41.94f),Gold,2.12f,5.5f);
            Lamp(new Vector3(3.11f,1.37f,45),Patina,1.93f,5.3f);
            var mat=Finish("Arcade");
            var rng=new System.Random(2640);
            float R()=>(float)rng.NextDouble();
            for(int j=0;j<6;j++)
            for(int k=0;k<4;k++)
            {
                var p=new Vector3(1.76f+k*.82f+R()*.18f,.19f+j*.51f+R()*.13f,45.35f+R()*.52f);
                var b=Artwork("FallenAshlar",p,R()*78-39,1,mat);
                b.localScale=new Vector3(1.01f+.34f*R(),1.44f,1.25f);
                b.localRotation*=Quaternion.Euler(R()*64-31,0,R()*86-43);
                breach.Add(b);
            }
            for(int j=0;j<21;j++)
            {
                var b=Artwork("FallenAshlar",new Vector3(1.78f+(j%4)*.74f+.29f*R(),.12f+(j/4)*.25f,46.89f-(j/4)*.224f+.19f*R()),
                    R()*174,.62f+R()*.43f,mat);
                b.localRotation*=Quaternion.Euler(34-R()*68,0,R()*82-41);
                breach.Add(b);
            }
            // The collapse still seals the arch. Small fragments taper out onto the floor.
            for(int i=0;i<3;i++)
            {
                var scree=Put("Rubble_02",1.95f+i*1.14f,.017f,i==1?47.49f:47.24f,84+i*139).transform;
                scree.localScale*=i==1?.75f:.89f;
                breach.Add(scree);
            }
            stoppage=Block("Buried passage",new Vector3(3,1.5f,46.25f),new Vector3(3,3,1.42f));
            Block("Stone spill",new Vector3(3,.36f,47.11f),new Vector3(2.47f,.72f,.61f)).transform.SetParent(stoppage.transform,true);
            stoppage.SetActive(Campaign.Run.collapsed);
            foreach(var b in breach)b.gameObject.SetActive(Campaign.Run.collapsed);
        }

        internal void Collapse(FirstPersonController actor)
        {
            if(!stoppage || Campaign.Run.collapsed)return;
            Campaign.Run.collapsed=true;
            stoppage.SetActive(true);
            Campaign.Save();
            StartCoroutine(CaveIn(actor));
        }

        IEnumerator CaveIn(FirstPersonController actor)
        {
            var at=transform.TransformPoint(3,.12f,46.78f);
            var fx=FindAnyObjectByType<DungeonEffects>();
            var kick=actor.GetComponentInChildren<CameraKick>();
            OneShotAudioPool.Play(Resources.Load<AudioClip>("Feedback/Collapse"),at+Vector3.up*2,.62f,.81f,null,AudioSpatial.Default);
            var rests=new Vector3[breach.Count];
            var tilts=new Quaternion[breach.Count];
            for(int i=0;i<breach.Count;i++)
            {
                rests[i]=breach[i].localPosition;
                tilts[i]=breach[i].localRotation;
            }
            if(fx)fx.Scree(at,false);
            int beat=0;
            for(float t=0;t<2.2f;t+=Time.deltaTime)
            {
                for(int i=0;i<breach.Count;i++)
                {
                    float age=t-i*.024f-.093f*(i%3);
                    if(age<0)continue;
                    var b=breach[i];
                    float f=Mathf.Clamp01(age/.48f);
                    b.gameObject.SetActive(true);
                    float bounce=Mathf.Sin(Mathf.Clamp01((age-.48f)/.21f)*Mathf.PI);
                    b.localPosition=rests[i]+Vector3.up*((3.56f-rests[i].y)*(1-f*f)+.067f*bounce);
                    b.localRotation=tilts[i]*Quaternion.Euler(0,0,(1-f)*(i%2==0?64:-49));
                }
                if(beat<3 && t>.44f+beat*.46f)
                {
                    if(fx)fx.Scree(at+transform.right*(beat-1)*.76f,true);
                    if(kick)kick.Kick(new Vector3(.85f,.17f,-.46f)/(beat+1),Vector3.down*.018f);
                    WorldCue.Scree.Play(at,.49f,.84f+.09f*beat);
                    beat++;
                }
                yield return null;
            }
            for(int i=0;i<breach.Count;i++)
            {
                breach[i].gameObject.SetActive(true);
                breach[i].localPosition=rests[i];
                breach[i].localRotation=tilts[i];
            }
            if(Campaign.Run.arrived)PlayerMessage.Show("The passage is buried   ·   Clear the nave");
        }
    }
}
