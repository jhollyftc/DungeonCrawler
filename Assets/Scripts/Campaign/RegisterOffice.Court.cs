using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class RegisterOffice
    {
        internal WardenGate Gate {get;private set;}

        // Coordinates are relative to the records room. The two end arches
        // share the centre line of the desk, Rusk's watch and the prison door.
        void Court(OfficePort port)
        {
            const float mid=OfficePort.CourtZ, end=OfficePort.Threshold;
            int levels=(port?.highVault??true)?2:1;
            float roof=3*levels;
            var warm=new Color(1,.54f,.21f);
            var moon=new Color(.39f,.62f,1);
            for(int x=-2;x<=2;x++)
            for(int j=-2;j<=2;j++)
                Floor(3*x,mid+3*j,roof);

            Block(new(0,-.12f,mid),new(15,.24f,15),true);
            Block(new(0,roof+.12f,mid),new(15,.24f,15));
            if(physical)
            {
                Gate=Node("Warden's portcullis",new(0,0,end)).gameObject.AddComponent<WardenGate>();
                Gate.Build(GetComponentInParent<DungeonVisualizer>(true).kit);
            }
            else
            {
                // The flashback has the same gate but no controls or physics.
                Set("CourtGrille",0,0,end);
                Block(new(0,1.28f,end),new(2.05f,2.56f,.26f));
            }
            void Support(float x,float z,bool full)
            {
                var t=Set(full?"Column":"Pier",x,0,z);
                // A continuous shaft between the carved capital and plinth.
                t.localScale=new(1,roof/2.979f,1);
                Block(new(x,roof*.5f,z),new(full?1.48f:.98f,roof,full?1.48f:.98f));
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int level=0;level<levels;level++)
                {
                    for(int j=-2;j<=2;j++)
                    {
                        float z=mid+j*3;
                        bool banner=level==0 && Abs(j)==1;
                        Set(banner?"Standard":"Stone",side*7.45f,3*level,z,-90*side);
                    }
                    for(int j=1;j<=2;j++)
                    {
                        float x=side*3*j;
                        Set("Stone",x,level*3,end);
                        // The office already supplies a finished face either side of its door.
                        if(level!=0 || j==2)Set(level==1&&j==1?"Standard":"Stone",x,3*level,DoorZ,180);
                    }
                }
                Block(new(7.45f*side,roof*.5f,mid),new(.35f,roof,15));
                Block(new(4.235f*side,roof*.5f,end),new(6.53f,roof,.48f));
                Block(new(6*side,roof*.5f,DoorZ),new(3,roof,.38f));
                Support(3.03f*side,mid-.56f,true);
                Support(6.94f*side,mid,false);
                Support(6.94f*side,end+.54f,false);
                Support(6.94f*side,DoorZ-.54f,false);
                var sentinel=Set("Guard",4.85f*side,0,DoorZ-.72f,180+side*22,1.23f);
                // The gargoyle looks over one shoulder. Reflect the right
                // pedestal across the centre line as well as turning it in.
                if(side>0)sentinel.localScale=new(-1.23f,1.23f,1.23f);
                Block(new(4.85f*side,1.19f,DoorZ-.72f),new(1.03f,2.38f,1.04f));
                for(int j=-1;j<=1;j+=2)
                {
                    float z=mid+4.87f*j;
                    float x=side*5.89f;
                    Set("Lantern",x,roof-1.45f,z,30*side);
                    Pool(new(x,roof-1.22f,z),warm,levels==2?10.5f:4.4f,6.7f);
                }
                // The bowl was sculpted on a slant. Level only its rim, then
                // seat the three upright candles on the newly level tray.
                var tray=Set("Votive",side*2.23f,.013f,DoorZ-.73f,180).GetChild(0);
                foreach(Transform piece in tray)
                {
                    if(piece.name=="FireBowl")
                    {
                        piece.localRotation=Quaternion.Euler(-14.26f,0,0);
                        piece.localPosition=new(0,-.01626f,.09784f);
                    }
                    else piece.localPosition-=Vector3.up*.075f;
                }
                Block(new(side*2.23f,.35f,DoorZ-.73f),new(.62f,.70f,.61f));
                Pool(new(side*2.23f,1.01f,DoorZ-.78f),warm,4.75f,5.21f);
                Pool(new(side*5.68f,2.22f,mid),moon,6.7f,6.75f);
                Set("Rubble",side*6.62f,0,mid+1.58f*side,side*24,.93f,ruins);
                Set("Rubble",side*4.36f,0,end+.55f,side*31,.68f,ruins);
            }
            if(levels>1)
            {
                Set("Stone",0,3,DoorZ,180);
                Set("Stone",0,3,end);
                Set("Crest",0,3.36f,DoorZ-.24f,180,1.67f);
                Set("Crest",0,3.36f,end+.24f,0,1.67f);
                Pool(new(0,4.43f,DoorZ-1.65f),warm,6.42f,5.24f);
                Pool(new(0,4.43f,end+1.65f),moon,6.42f,5.24f);
            }
            Pool(new(0,2.56f,mid-.08f),moon,3.95f,6.86f);
            Pool(new(.1f,2.06f,-5.81f),new(1,.61f,.27f),4.62f,4.42f);
            // Beyond the far arch only the campaign connects to the live dungeon.
            // A real closed door terminates the small passage on the memory stage.
            int run=physical?port.halls:1;
            for(int j=0;j<run;j++)
            {
                float z=end-1.5f-3*j;
                Floor(0,z);
                Block(new(0,-.12f,z),new(3,.24f,3),true);
                Block(new(0,3.12f,z),new(3,.24f,3));
                for(int i=-1;i<=1;i+=2)
                {
                    Set("Stone",i*1.45f,0,z,-90*i);
                    Block(new(i*1.45f,1.5f,z),new(.34f,3,3));
                }
                if(j%2==0)Pool(new(-.82f,1.76f,z),warm,2.6f,4.25f);
            }
            float entry=end-run*3;
            Set(physical?"Vault":"OakDoor",0,0,entry);
            if(!physical)Block(new(0,1.5f,entry),new(3,3,.43f));
        }

        void Cobwebs()
        {
            // CornerWeb is centred by the kit. Its long point hangs from (+X,-Z).
            // Align that point to the actual corner, rotating both anchored edges.
            void Corner(float x,float y,float z,float angle,float scale)
            {
                var p=new Vector3(x,y,z)-Quaternion.Euler(0,angle,0)*new Vector3(.801f,1.50f,-.935f)*scale;
                Set("CornerWeb",p.x,p.y,p.z,angle,scale,ruins);
            }
            void Drapery(float x,float z,float scale)
                =>Set("Canopy",x,3.02f-.662f*scale,z,0,scale,ruins);
            Corner(4.25f,3,-4.32f,0,1.16f);
            Corner(-4.28f,3,-4.32f,90,1.04f);
            Corner(4.3f,3,2.37f,-90,1.18f);
            Corner(-4.31f,3,2.37f,180,1.1f);
            Corner(-1.32f,3,7.32f,180,.69f);
            Corner(4.32f,3,7.32f,-90,.82f);
            Corner(-4.33f,3,2.69f,90,.85f);
            Corner(4.26f,3,5.31f,-90,.84f);
            Drapery(-1.41f,.91f,.84f);
            Drapery(2.51f,-2.11f,.71f);
            Drapery(-2.16f,4.01f,.84f);
            Drapery(.82f,6.38f,.54f);
            // Leave the ladder clear. The canopy hangs from the vault above it.
            Drapery(-2.99f,-1.74f,.49f);
            // Fasten to the underside of the desk and the inner face of its front right leg.
            Corner(.984f,.846f,DeskShift+.015f,0,.35f);
            Set("Web",-3.38f,.54f,1.677f,0,.34f,ruins);
        }
    }
}
