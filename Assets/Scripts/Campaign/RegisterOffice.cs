using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // One floor plan, seen from the same side of the writing desk in both eras.
    // The dungeon supplies its own world transform. The rehearsal uses a local stage.
    internal sealed partial class RegisterOffice : MonoBehaviour
    {
        internal const string RootName="Office of the Keeper";
        Transform kit,details,ruins,kept;
        readonly List<Object> owned=new();
        readonly List<Rect> barriers=new();
        bool physical;
        Material gilt,iron,brown,cream,oxblood,soot;
        Light deskLight,cellLight;
        Transform barredWindow;
        Font face;
        Material letters;
        internal Transform Blot {get;private set;}
        internal const float DeskShift=-1.30f;
        internal static readonly Vector3 OriginalPage=new(0,1.074f,.17f);
        internal static readonly Vector3 Page=OriginalPage+Vector3.forward*DeskShift;
        internal static readonly Vector3 Manacles=new(.24f,.037f,7.33f);

        internal static RegisterOffice Make(Transform parent,OfficePort port=null,bool memory=false)
        {
            var room=new GameObject(RootName).AddComponent<RegisterOffice>();
            var t=room.transform;
            t.SetParent(parent,false);
            if(port!=null && !memory)
            {
                room.physical=true;
                t.localPosition=port.centre;
                t.localRotation=port.rotation;
            }
            room.Build(port);
            return room;
        }
        T Hold<T>(T item) where T:Object {owned.Add(item);return item;}
        void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
        Transform Node(string label,Vector3 local,Transform parent=null)
        {
            var t=new GameObject(label).transform;
            t.SetParent(parent?parent:transform,false);
            t.localPosition=local;
            return t;
        }
        Transform Set(string key,float x,float y,float z,float angle=0,float scale=1,Transform era=null)
        {
            var src=kit.Find(key)??details.Find(key);
            var t=Instantiate(src,era?era:transform,false);
            t.localPosition=new(x,y,z);
            t.localRotation=Quaternion.Euler(0,angle,0);
            t.localScale*=scale;
            return t;
        }
        void Block(Vector3 p,Vector3 size,bool floor=false)
        {
            if(physical)
            {
                var t=Node(floor?"Flagstones":"Solid",p);
                t.gameObject.AddComponent<BoxCollider>().size=size;
            }
            else if(!floor && p.y-size.y*.5f<1.58f)
                barriers.Add(new Rect(p.x-size.x/2-.245f,p.z-size.z/2-.245f,size.x+.49f,size.z+.49f));
        }
        internal Vector3 Move(Vector3 from,Vector3 to)
        {
            // Keep the wider court accessible through the leaf without
            // allowing a diagonal step through it or around the office shell.
            if(to.z>DoorZ && from.z>DoorZ)to.x=Clamp(to.x,-3.98f,3.98f);
            if(to.z<OfficePort.Threshold)to.x=Clamp(to.x,-.98f,.98f);
            foreach(var r in barriers)
            {
                if(r.Contains(new Vector2(to.x,from.z)))to.x=from.x;
                if(r.Contains(new Vector2(to.x,to.z)))to.z=from.z;
            }
            return to;
        }
        Light Pool(Vector3 p,Color tint,float strength,float radius)
        {
            var l=Node("Reflected light",p).gameObject.AddComponent<Light>();
            l.type=LightType.Point;l.color=tint;l.range=radius;l.intensity=strength;
            if(!physical)l.cullingMask=1<<30;
            return l;
        }
        void Floor(float x,float z,float height=3)
        {
            // The memory kit is base-centred. Restore the hall's surface pivots.
            Set("HallFloor",x,-.079f,z);
            Set("HallCeiling",x,height-.06f,z);
        }
        void Masonry(OfficePort port)
        {
            const float wall=4.46f;
            // The dungeon kit has relief on only one face. Pair thin, opposing
            // pieces at shared partitions so neither room sees the flat backing.
            void Partition(float x,float z,float yaw,float width)
            {
                var normal=Quaternion.Euler(0,yaw,0)*Vector3.forward*(z==DoorZ?.055f:.083f);
                for(int i=-1;i<=1;i+=2)
                {
                    var t=Set("Stone",x+i*normal.x,0,z+i*normal.z,yaw+(i>0?0:180));
                    t.localScale=new(width/3,1,.68f);
                }
            }
            bool ends=port?.endCells ?? true;
            for(int i=-1;i<=1;i++)
            {
                float a=i*3;
                for(int j=-1;j<=2;j++)Floor(a,3*j);
                Set("Stone",a,0,7.46f,180);
                if(i==0)barredWindow=Set("Window",-4.74f,0,a,90);
                else if(i<0)Set("Stone",-wall,0,a,90);
                if(i<1)Set("Stone",wall,0,a,-90);
                if(i==0)continue;

                Partition(a,DoorZ,0,3);
                Partition(a,2.53f,0,3);
                Block(new(a,1.5f,2.53f),new(3,3,.40f));
                // Start behind the arch face, with a short return buried in each jamb.
                Partition(i*1.50f,6.67f,90,1.92f);
                Block(new(i*1.5f,1.5f,6.47f),new(.4f,3,2.05f));
                Set("Pier",i*1.51f,0,2.46f,90*i,.97f);
                Set("Pier",i*4.01f,0,-4,90*i);
                float corner=i<0?-4.22f:4.01f;
                var pier=Set("Pier",corner,0,2.09f,90*i);
                if(i<0)pier.localScale=new(.91f,1,.8f);
                Block(new(i*1.54f,1.48f,2.46f),new(.91f,2.96f,.93f));
                Block(new(i*wall,1.5f,1.5f),new(.42f,3,12));
                Block(new(a,1.5f,-4.5f),new(3,3,.4f));
                Block(new(i*1.19f,1.5f,DoorZ),new(.72f,3,.38f));
                Block(new(i*1.14f,1.5f,5.53f),new(.79f,3,.69f));

                ClosedCell(new(a,0,5.53f),0,i<0?"XVI":"XVIII");
                Block(new(a,1.5f,5.53f),new(3,3,.47f));
                // Return the side walls into the stone jambs and the rear corners.
                Set("Stone",i*wall,0,1.99f,-90*i).localScale=new(.36f,1,1);
                Set("Stone",i*wall,0,6.66f,-90*i).localScale=new(.64f,1,1);
                if(ends)
                {
                    ClosedCell(new(i*wall,0,4.03f),90*i,i<0?"XV":"XIX");
                    Floor(6*i,3);
                    Floor(6*i,6);
                    Set("Stone",i*6,0,2.53f);
                    Set("Stone",i*6,0,5.53f,180);
                    Set("Stone",i*7.4f,0,4.03f,-90*i);
                }
                else Set("Stone",i*wall,0,4.03f,-90*i);
            }
            Block(new(0,-.12f,1.5f),new(9,.24f,12),true);
            Block(new(0,3.12f,1.5f),new(9,.24f,12));
            Block(new(0,1.5f,7.46f),new(9,3,.38f));
            Set("Vault",0,0,2.53f,180);
            Entrance();
            Court(port);
        }
        void Build(OfficePort port)
        {
            kit=Resources.Load<GameObject>("Memories/Furnishings").transform;
            details=Resources.Load<GameObject>("Memories/OfficeDetails").transform;
            ruins=Node("After the fall",Vector3.zero);
            if(!physical)kept=Node("The working prison",Vector3.zero);
            Materials();
            Masonry(port);
            CellDoor();
            CellNumber("XVII",new(0,0,5.53f),0);
            Set("Table",0,0,.45f+DeskShift,0,.87f);
            Block(new(0,.49f,.45f+DeskShift),new(2.53f,.98f,1.27f));
            var fallen=new Vector3(2.14f,.28f,-.32f);
            var tipped=Quaternion.Euler(0,-126,88);
            if(physical)
            {
                // Use the dungeon chair's own seat and back colliders. Its
                // rigidbody wakes on a push, pickup or strike.
                var chair=Resources.Load<CampaignKit>("CampaignKit")["WoodenChair_P"];
                Instantiate(chair,ruins.TransformPoint(fallen),ruins.rotation*tipped*chair.transform.localRotation,ruins);
            }
            else
            {
                Set("Chair",1.8f,0,-.47f,-108,1,kept);
                Set("Chair",fallen.x,fallen.y,fallen.z,0,1,ruins).localRotation=tipped;
                Block(new(2.17f,.44f,-.29f),new(.84f,.88f,.84f));
            }

            Set("LibraryBay",-3.54f,0,-1.75f,90,.94f);
            var shelf=Set("Shelf",-2.38f,0,-3.96f);
            Set("Map",4.21f,1.34f,-.22f,-90);
            Set("Drawer",3.76f,0,-2.63f,-90);
            Set("SurveyTable",3.69f,0,-.36f,-90,.92f);
            var portrait=Set("WardensPromise",2.54f,1.3f,-4.2f);
            var chest=Set("VigilChest",2.54f,0,-3.49f,4,.96f);
            Set("LibraryStacks",-2.86f,0,1.98f,180,.73f);
            Neglect(shelf,portrait,chest);
            Block(new(-3.54f,1.3f,-1.75f),new(1.22f,2.6f,2.07f));
            Block(new(-2.38f,1,-3.96f),new(2.2f,2,.46f));
            Block(new(3.76f,.88f,-2.63f),new(.97f,1.76f,1.49f));
            Block(new(3.69f,.55f,-.36f),new(.95f,1.1f,1.81f));
            Block(new(2.54f,.38f,-3.49f),new(.91f,.76f,.68f));
            Block(new(-2.86f,.53f,1.98f),new(1.61f,1.06f,.61f));
            Set("MapTubes",-.79f,.988f,.88f+DeskShift,-9,.85f);
            Set("DrawstringBag",1.038f,.988f,.76f+DeskShift,5,.82f);
            Set("KitBox",.24f,.989f,.89f+DeskShift,3,.69f);
            Cobwebs();
            Set("Rubble",-2.76f,0,.49f,-8,1,ruins);
            Set("Rubble",3.41f,0,-3.59f,42,.73f,ruins);
            Set("Rubble",-1.09f,0,6.46f,-3,.40f,ruins);
            Set("Rubble",-3.84f,0,-.52f,12,.84f,ruins);
            Set("Rubble",1.36f,0,-3.97f,-76,.71f,ruins);
            if(!physical)
            {
                var body=Instantiate(Resources.Load<GameObject>("Moss/Merrit"),ruins,false).transform;
                body.localPosition=Manacles;
                // Same wall fixing and cup in both periods. Only the old room
                // owns the remains or offers an interaction with the vessel.
                var living=Node("Matthias Grey",Manacles,kept);
                living.localRotation=Quaternion.Euler(0,180,0);
                Set("Matthias",0,0,0,0,1,living);
                var tether=Set("IronTether",0,0,0,0,1,living);
                tether.GetComponent<MeshRenderer>().sharedMaterial=iron;
                Instantiate(body.Find("Cup"),kept,true);
            }
            WritingTools();
            FinishRoom();
            deskLight=Pool(new(-.62f,1.38f,.18f+DeskShift),new(1,.57f,.25f),2.42f,3.3f);
            Pool(new(-3.67f,2.19f,.12f),new(.32f,.61f,1),5.23f,6.4f);
            cellLight=Pool(new(-.16f,1.3f,6.29f),new(.46f,.73f,.97f),5.85f,4.8f);
            Pool(new(-1.92f,2.24f,4.11f),new(.92f,.52f,.23f),3.48f,5.25f);
            Pool(new(2.97f,1.75f,1.62f),new(1,.57f,.28f),3.15f,4.25f);
            Pool(new(-2.35f,1.67f,-1.91f),new(.98f,.54f,.21f),2.31f,4.45f);
            Pool(new(2.7f,2.13f,-2.47f),new(1,.58f,.25f),2.45f,5.3f);
            Pool(new(-1.82f,2.23f,-3.17f),new(1,.57f,.25f),1.9f,5.12f);
            OnLocationBook();
            if(!physical)
            {
                foreach(var part in GetComponentsInChildren<Transform>(true))part.gameObject.layer=30;
                foreach(var lamp in GetComponentsInChildren<Light>())lamp.cullingMask=1<<30;
                kept.gameObject.SetActive(false);
            }
        }
        internal void Past()
        {
            RestoreOffice();
            cellLight.color=new Color(1,.78f,.53f);
            cellLight.intensity=4.4f;
            ruins.gameObject.SetActive(false);
            kept.gameObject.SetActive(true);
        }
        void LateUpdate()
        {
            float t=physical?Time.time:Time.unscaledTime;
            float f=1+.047f*Sin(13*t)+.054f*Cos(27*t);
            deskLight.intensity=(ruins.gameObject.activeSelf?1.78f:2.66f)*f;
            if(letters && face)letters.mainTexture=face.material.mainTexture;
        }
    }
}
