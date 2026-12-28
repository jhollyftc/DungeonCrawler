using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        void Cot(float x,float z,int angle)
        {
            var cot=Put("StrawBed",x,.035f,z,angle,true);
            var props=new MaterialPropertyBlock();
            foreach(var r in cot.GetComponentsInChildren<MeshRenderer>())
            {
                r.GetPropertyBlock(props);
                props.SetColor("_BaseColor",new Color(.54f,.51f,.46f));
                props.SetColor("_RimColor",new Color(.14f,.12f,.1f));
                r.SetPropertyBlock(props);
            }
        }

        void Table(float x,float z)
        {
            var table=Put("Table_square_prefab",x,.04f,z);
            foreach(var rb in table.GetComponentsInChildren<Rigidbody>())rb.isKinematic=true;
            Block("Oak table",new Vector3(x,.47f,z),new Vector3(1.48f,.94f,1.48f));
        }

        void Scree(float x,float z,int angle)
        {
            var rubble=Put("Rubble_02",x,.025f,z,angle);
            rubble.transform.localScale*=.74f;
        }

        void HiddenStudy(RoomStyle style)
        {
            study=ArchiveSkull.BuildShelf(null,style,transform,transform.position+new Vector3(-10.5f,0,36),Quaternion.Euler(0,90,0));
            Put("Archway_Stone_Narrow_P",-13.5f,1.5f,36,90,true);
            Sconce(-12.19f,37.36f,180);
            Lamp(new Vector3(-16.32f,1.9f,35.72f),Patina,2.67f,6.3f);
            Put("Shelf_w_webs",-18.91f,0,38.37f,90,true);
            Put("Shelf_w_webs",-18.91f,0,33.38f,90,true);
            Put("Wall_Banner_P",-19.36f,1.57f,36,90);
            Put("WoodenChair_P",-17.11f,.04f,37.13f,157,true);
            Scree(-14.56f,32.41f,103);
            Put("Chain_P",-18.72f,2.97f,39.71f);
            Table(-17.35f,36);
            Put("Skull",-17.65f,1.11f,35.88f,69);
            Put("Candle_Single_03",-17.66f,.94f,36.39f);
            Lamp(new Vector3(-17.45f,1.48f,36.34f),Gold,1.91f,3.85f);
            if(Campaign.Run.trial)return;
            Place(Resources.Load<GameObject>("CombatProps/ManaFlask"),new Vector3(-17.12f,.966f,36.32f),0,true);
            Place(Resources.Load<GameObject>("CombatProps/Lockpick"),new Vector3(-16.97f,1.01f,35.83f),-32,true);
        }

        void OldWebs()
        {
            // The corner mesh runs along local -X and +Z from the ceiling junction.
            void Web(float x,float z,float yaw,float size)
            {
                var strand=Put("Cobweb",x,2.93f,z,-yaw);
                strand.transform.localScale*=size;
            }
            Web(1.31f,-1.34f,0,.59f);
            Web(7.33f,1.34f,90,.84f);
            Web(7.33f,4.66f,0,.69f);
            Web(-1.34f,7.32f,180,.86f);
            Web(7.34f,13.32f,90,.64f);
            Web(4.35f,16.29f,90,.74f);
            Web(1.65f,25.36f,180,.97f);
            Web(16.33f,22.63f,0,.78f);
            Web(7.69f,40.32f,180,1.12f);
            Web(16.32f,40.33f,90,.63f);
            Web(-10.32f,40.32f,180,.87f);
            Web(-19.34f,31.66f,270,1.05f);
            Web(-4.66f,43.66f,0,.72f);
            Web(4.32f,43.66f,0,.89f);
            Web(1.67f,58.31f,180,.98f);
            foreach(var bay in new[]{new Vector2(3,7.12f),new Vector2(6.05f,24),new Vector2(15,28),
                new Vector2(-15.46f,38),new Vector2(3,51),new Vector2(12,57)})
                Put("Cobweb_ceiling",bay.x,2.95f,bay.y).transform.localScale*=.76f;
        }
    }
}
