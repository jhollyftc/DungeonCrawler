using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        void Air(DungeonVisualizer dungeon)
        {
            var gen=dungeon.Generator;
            var port=gen.Refuge;
            if(!arrivalWing && port!=null)
            for(int row=0;row<port.pierRows;row++)
            {
                int tiers=gen.RoomAt(port.cell).Bounds.size.y;
                float x=port.End+4.5f+6*row, y=-port.Drop;
                for(int s=-1;s<=1;s+=2)
                {
                    float z=SanctuaryLink.Lane+s*3;
                    for(int k=0;k<tiers;k++)Put("Column_P",x,y+1.5f+k*3,z);
                    Block("Gaol pier",new Vector3(x,y+tiers*1.5f,z),new Vector3(1.42f,tiers*3,1.42f));
                    if(row==0)Sconce(x-.73f,z,-90,y);
                    else Sconce(x,z-.74f*s,s>0?180:0,y);
                    Put("Rubble_02",x+.22f,y+.022f,z+.82f*s,46*s);
                    Lamp(new Vector3(x+.88f,y+2.22f,z-.65f*s),Patina,4,6.6f);
                }
            }
            if(!arrivalWing && Campaign.Run.Prison)
            {
                // Keep the cells underground. Only the Sanctuary has daylight shafts.
                Lamp(new Vector3(3,1.6f,46.55f),Patina,1.13f,4.5f);
                return;
            }
            // Dust and grazing light just under the upper half of the rose.
            for(int s=-1;s<=1;s+=2)
            {
                dungeon.windowSites.Add((transform.position+new Vector3(3+s*1.39f,8.15f,69.01f),Vector3.back,"Dragon"));
                var beam=Lamp(new Vector3(3+s*1.73f,7.72f,68.75f),Patina,6.8f,10);
                beam.type=LightType.Spot;
                beam.innerSpotAngle=21;
                beam.spotAngle=46;
                beam.transform.localRotation=Quaternion.LookRotation(new Vector3(-s*.23f,-1,-.91f));
            }
            Lamp(new Vector3(-2.38f,1.46f,59.23f),Patina,1.33f,4.11f);
            Lamp(new Vector3(6.47f,2.31f,54.08f),Gold,1.55f,4.17f);
        }

    }
}
