using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class DepthCrossing
    {
        DungeonKit kit;
        CampaignKit art;
        Material masonry,iron,wallStone;
        Transform tail;
        readonly Transform[] seals=new Transform[2];
        readonly Collider[] stops=new Collider[2];
        readonly Lever[] handles=new Lever[2];
        Portcullis bars;

        GameObject Place(GameObject prefab,Vector3 p,float yaw=0,bool collision=false,Transform group=null)
        {
            var item=Instantiate(prefab,group?group:transform,false);
            item.transform.localPosition=p;
            item.transform.localRotation=Quaternion.AngleAxis(yaw,Vector3.up)*prefab.transform.rotation;
            if(!collision)foreach(var c in item.GetComponentsInChildren<Collider>())c.enabled=false;
            return item;
        }

        Transform Group(string label)
        {
            var node=new GameObject(label).transform;
            node.SetParent(transform,false);
            return node;
        }

        BoxCollider Solid(Vector3 p,Vector3 size,Transform group=null)
        {
            var block=(group?group:transform).gameObject.AddComponent<BoxCollider>();
            block.center=p;
            block.size=size;
            return block;
        }

        void Wall(Vector3 p,float yaw,Transform group=null)
        {
            Place(art["Wall_Basic_P"],p+Vector3.up*1.5f,yaw,false,group);
            Solid(p+Vector3.up*1.5f,Mathf.Abs(yaw)==90?new Vector3(.21f,3,3):new Vector3(3,3,.21f),group);
        }

        void Bay(Vector3 p,bool flat=true,Transform group=null)
        {
            if(flat)
            {
                Place(kit.floorPrefabs[0],p+kit.floorOffset+kit.globalVisualOffset,0,false,group);
                Solid(p-Vector3.up*.12f,new Vector3(3,.24f,3),group);
            }
            Place(kit.ceilingPrefabs[0],p+Vector3.up*3+kit.ceilingOffset+kit.globalVisualOffset,0,false,group);
            Solid(p+Vector3.up*3.12f,new Vector3(3,.24f,3),group);
        }

        Light Lantern(Vector3 p,Color colour,float intensity,float range,Transform group=null)
        {
            var lamp=new GameObject("Landing light").AddComponent<Light>();
            lamp.transform.SetParent(group?group:transform,false);
            lamp.transform.localPosition=p;
            lamp.color=colour;
            lamp.intensity=intensity;
            lamp.range=range;
            lamp.shadows=LightShadows.None;
            return lamp;
        }
        static readonly Color Cold=new(.29f,.79f,.93f), Warm=new(1,.48f,.172f);
        void Torch(Vector3 p,float yaw,Transform group=null)
        {
            var item=Place(art["Torch_Wall_Prefab"],p,yaw,false,group);
            var light=item.GetComponentInChildren<Light>();
            if(!light)light=Lantern(p+Quaternion.Euler(0,yaw,0)*Vector3.forward*.38f,Warm,7.2f,6,group);
            light.color=Warm; light.intensity=7.2f;light.range=6;
            var flame=item.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
            if(flame && flame.HasVector4("Color"))flame.SetVector4("Color",new Vector4(4.6f,1.85f,.31f,1));
        }

        Material Finish(string key)
        {
            var m=new Material(Resources.Load<Shader>("Undercroft/Relief"));
            m.SetTexture("_BaseMap",Resources.Load<Texture2D>("Undercroft/"+key));
            m.SetFloat("_Stone",1);
            return m;
        }

        void Carving(string key,Material finish,Vector3 p,float yaw,Vector3 size,Transform group=null)
        {
            var item=Instantiate(Resources.Load<GameObject>("Undercroft/"+key),group?group:transform,false);
            item.transform.localPosition=p;
            item.transform.localRotation=Quaternion.Euler(0,yaw,0);
            item.transform.localScale=Vector3.Scale(item.transform.localScale,size);
            foreach(var r in item.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=finish;
        }

        void BuildCore()
        {
            kit=vis.kit;
            art=Resources.Load<CampaignKit>("CampaignKit");
            wallStone=art["Wall_Basic_P"].GetComponentInChildren<MeshRenderer>().sharedMaterial;
            masonry=new Material(wallStone){name="Carved slate"};
            masonry.SetTexture("_BaseMap",Resources.Load<Texture2D>("Undercroft/FrettedSlate"));
            // The wall's brick normal map belongs only to its original UVs.
            masonry.SetTexture("_BumpMap",null);
            masonry.SetFloat("_BumpScale",0);
            masonry.SetFloat("_OutlineWidth",.0065f);
            iron=Finish("Shutter");
            for(int j=0;j<=4;j++)
            {
                var p=Vector3.right*(j*3);
                Bay(p);
                if(j!=0)Wall(p-Vector3.forward*1.5f,0);
                if(j!=4)Wall(p+Vector3.forward*1.5f,180);
            }
            Wall(Vector3.left*1.5f,90);
            Wall(Vector3.right*13.5f,-90);
            PassageMasonry.Post(transform,art,-1.5f,1.5f);
            PassageMasonry.Post(transform,art,13.5f,-1.5f);
            var frame=Place(kit.portcullisPrefab,new Vector3(6,.006f,0)+kit.portcullisOffset,90,true);
            bars=frame.GetComponentInChildren<Portcullis>();
            bars.RestoreGate(false);
            Lantern(new Vector3(6,2.38f,.11f),Cold,5,4.45f);

            for(int side=0;side<2;side++)
            {
                int sign=side==0?1:-1;
                float x=6-sign*4.5f;
                var p=Vector3.right*x;
                var panel=seals[side]=Group(side==0?"Upper counterweight":"Lower counterweight");
                Place(art["Archway_Stone_Doorway_P"],p+Vector3.up*1.5f,90);
                Carving("Shutter",iron,p-Vector3.up*.23f,sign*90,new Vector3(5.4f,3.67f,3.2f),panel);
                Place(art["Wall_Basic_P"],p+new Vector3(-.26f*sign,1.5f,0),90*sign,false,panel);
                stops[side]=Solid(p+Vector3.up*1.5f,new Vector3(.52f,3,3));
                for(int n=-1;n<=1;n+=2)
                    Solid(p+new Vector3(0,1.5f,n*1.12f),new Vector3(.82f,3,.76f));
                var control=Place(kit.leverPrefab,new Vector3(6-1.54f*sign,kit.leverMountHeight,
                    (1.5f-kit.leverWallGap)*sign),sign==1?180:0,true);
                handles[side]=control.GetComponentInChildren<Lever>();
                handles[side].Link(this);
                Torch(new Vector3(6-2.74f*sign,1.68f,-1.31f*sign),sign==1?0:180);
                Lantern(new Vector3(6-1.6f*sign,1.56f,.91f*sign),Warm,3.5f,3.3f);
                Place(art["Chain_P"],new Vector3(6-3.3f*sign,2.98f,1.15f*sign));
                Place(art["Ivy_Vines_02"],new Vector3(6-5.64f*sign,2.94f,1.25f*sign),side==0?180:0);
                Lantern(new Vector3(6-sign*6,1.82f,0),Cold,5.4f,5);
                SetPanel(side,side==Side?1:0);
            }
            SetHandles();
        }

        void SetPanel(int side,float open)
        {
            seals[side].localPosition=Vector3.up*(open*3.4f);
            stops[side].enabled=open<.96f;
        }
        void SetHandles()
        {
            for(int i=0;i<2;i++)handles[i].SetAvailable(Side==i);
        }

        // Only the connected flight exists. The solid inner doors hide the join
        // while this root and the player move together to the next grid.
        void BuildFlight()
        {
            tail=Group("Processional flight");
            bool top=port.Upper;
            int s=top?-1:1;
            float x=top?0:12;
            float high=top?3:0;
            for(int j=1;j<=2;j++)
            {
                var p=new Vector3(x,high,j*3*s);
                Bay(p,false,tail);
                Place(kit.floorPrefabs[0],p-3*Vector3.up+kit.floorOffset+kit.globalVisualOffset,0,false,tail);
                for(int i=0;i<=1;i++)
                {
                    Wall(p-new Vector3(1.5f,3*i,0),90,tail);
                    Wall(p+new Vector3(1.5f,-3*i,0),-90,tail);
                }
            }
            float foot=top?-1.5f:7.5f;
            Place(kit.stairPrefabs[0],new Vector3(x,high-3,foot)+kit.globalVisualOffset+kit.stairOffset,180,true,tail);
            Wall(new Vector3(x,high,foot),180,tail);
            PassageMasonry.Post(tail,art,x-1.5f,foot,high,width:.63f);
            PassageMasonry.Post(tail,art,x+1.5f,foot,high,width:.63f);
            Lantern(new Vector3(x+.76f,high+.15f,foot-4),Cold,6,5,tail);
            Torch(new Vector3(x-1.29f,high-.55f,foot-2.9f),90,tail);
            Place(art["Chain_P"],new Vector3(x+1.04f,high+2.98f,foot-2.05f),0,false,tail);
            for(int i=0;i<=port.extra;i++)
            {
                var p=new Vector3(x,top?3:-3,(9+3*i)*s);
                Bay(p,true,tail);
                Wall(p-Vector3.right*1.5f,90,tail);
                Wall(p+Vector3.right*1.5f,-90,tail);
                if(i%3==0)Torch(p+new Vector3(1.3f,1.54f,0),-90,tail);
                if(i%4==2)Place(art["Archway_Stone_Doorway_P"],p+Vector3.up*1.5f,0,false,tail);
            }
            var entry=port.Door;
            // Both carved faces share a welded throat. Their UVs differ from
            // the surrounding masonry cut from the stock 3 m wall in Blender.
            var gateway=Place(Resources.Load<GameObject>("Undercroft/Crossing"),entry,top?180:0,false,tail);
            foreach(var r in gateway.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterial=r.name=="Spandrels"?wallStone:masonry;
            for(int i=-1;i<=1;i+=2)
                Solid(entry+new Vector3(i*1.24f,1.5f,0),new Vector3(.52f,3,.77f),tail);
            Lantern(entry+new Vector3(0,2.02f,s*1.62f),new Color(.43f,.72f,.81f),6.45f,5.25f,tail);
            Lantern(entry+new Vector3(-.56f,1.68f,-s*1.28f),Warm,4.2f,5,tail);
        }
    }
}
