using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        void KnockPair(Vector3 at,bool answer=false,bool opening=false)
        {
            var glow=Lamp(at,Ice,0,1.65f);
            int count=answer?3:2;
            for(int i=0;i<count;i++)
            {
                int n=i;
                float gap=opening?1.75f:answer?.39f:.64f;
                Scene(gap,(answer?"From beyond   ·   ":"")+(answer?"Three knocks":"Two knocks")+"   "+(i+1)+" / "+count,
                    ()=>Sound("Moss/Tap"+(answer?n+2:n),.88f,answer?.23f:0),
                    t=>glow.intensity=2.7f*Pow(Clamp01(1-t/gap),3));
            }
        }
        void Footsteps()
        {
            // Identical cadence across both doors. Keep the answer in the silence.
            for(int n=0;n<7;n++)
            {
                int i=n;
                Scene(.53f,i<4?"Footsteps recede.":null,()=>Sound("Boot"+(i%4+1),.94f*Pow(.71f,i),.16f+.1f*i));
            }
            Scene(2.12f);
        }
        // Shared masonry keeps the mortuary and the lower prison on the same
        // grid as the office. Leave one bay open for the stair or the cell.
        void Passage(int opening)
        {
            for(int x=-3;x<=3;x+=3)
            {
                for(int z=-3;z<=0;z+=3)
                {
                    Detail(stage,"HallFloor",x,-.079f,z);
                    Detail(stage,"HallCeiling",x,2.94f,z);
                    if(x!=0)At("Stone",Sign(x)*4.46f,0,z,-90*Sign(x));
                }
                At("Stone",x,0,-4.46f);
                if(x!=opening)At("Stone",x,0,1.49f,180);
            }
            foreach(int side in new[]{-1,1})
            {
                At("Stone",opening+side*1.47f,0,3,-90*side);
                At("Pier",side*4,0,-3.96f);
                At("Shelf",side*2,0,-4.09f);
            }
            Detail(stage,"HallCeiling",opening,2.94f,3);
            if(opening==0)At("Stone",opening,0,4.46f,180);
            Lamp(new(0,2.28f,-2.23f),Ice,2.35f,6);
            Dust();
        }

        void FirstPromise()
        {
            var root=stage;
            var mark=new Vector3(-.94f,1.38f,1.15f);
            var mouth=new Vector3(1.42f,1.34f,.404f);
            Transform Bay(bool past,out Transform lid)
            {
                stage=New(past?"The guard’s side":"The abandoned cells",root);
                if(past)stage.localPosition=Vector3.right*64;
                Passage(0);
                Detail(stage,"HallFloor",0,-.079f,3);
                Detail(stage,"PrisonGate",0,-.342f,1.49f,180);
                var pipe=New("Name collector");
                pipe.SetLocalPositionAndRotation(new(mouth.x,0,1.01f),Quaternion.Euler(0,180,0));
                lid=StolenVoice.FitBrass(pipe);
                SetLayer(pipe);
                foreach(int i in new[]{-1,1})
                    Box(ivory,mark+Vector3.right*i*.038f,new(.013f,.108f,.01f)).localRotation=Quaternion.Euler(0,0,-8);
                At("Table",-2.68f,0,.42f,0,.87f);
                Detail(stage,"MapTubes",-3.48f,.988f,.61f,-18,.76f);
                Detail(stage,"KitBox",-2.29f,.989f,.87f,1,.55f);
                Detail(stage,"DrawstringBag",-1.76f,.989f,.55f,-23,.68f);
                Detail(stage,"Rubble",.98f,0,3.88f,27,.41f);
                Lamp(new(0,1.55f,2.75f),Ice,past?1.1f:2.6f,3.95f);
                Lamp(new(-.38f,2,-.48f),past?Honey:Ice,past?2.5f:1.65f,4.6f);
                if(past)
                {
                    Detail(stage,"TallCandle",-3.17f,.989f,.16f);
                    Detail(stage,"ShortCandle",-3.36f,.989f,.23f);
                    Lamp(new(-3.11f,1.43f,.08f),Honey,2.3f,3.35f);
                    Detail(stage,"TallCandle",2.85f,0,.88f);
                    Lamp(new(2.81f,.51f,.77f),Honey,3.3f,3.82f);
                }
                else
                {
                    Detail(stage,"CornerWeb",-4.12f,2.83f,1.15f,180);
                    Detail(stage,"Rubble",-2.03f,0,-.31f,73,.67f);
                    Detail(stage,"Rubble",2.76f,0,.84f,21,.82f);
                }
                return stage;
            }
            var ruin=Bay(false,out _);
            var past=Bay(true,out var hinge);
            lens.transform.SetParent(ruin,false);
            past.gameObject.SetActive(false);
            startAt=new(-.12f,1.57f,-3.21f);
            startFocus=mark;
            walk=new Rect(-3.68f,-3.25f,7.32f,2.63f);
            Act("Knock twice",mark,null,2.27f);
            DriftTo(new(-.53f,1.54f,-.56f),new(-.3f,1.32f,1.4f),55,1.28f);
            Scene(.68f,"Two knocks   ·   1 / 2",()=>Sound("Moss/Tap0",.86f,-.18f));
            Scene(3.84f,"Two knocks   ·   2 / 2",()=>Sound("Moss/Tap1",.87f,-.18f),
                t=>ChangeRoom(past,mark,SmoothStep(0,1,t/3.84f),false));
            Scene(.78f);
            KnockPair(mark,true);
            Scene(.46f);
            Say("Ada","Tom?",1.79f,"PromiseTom",.18f);
            Say("Clerk","Your brother’s waiting for you.",2.67f,"PromiseWaiting");
            Say("Ada","Where is he?",1.98f,"Where",.18f);
            Say("Clerk","He’s just through here. But you have to tell us who you are first.",4.95f,"PromiseThrough");
            Say("Ada","He told me not to.",2.58f,"Warning",.18f);
            Say("Clerk","It’s all right. He asked me to come and get you.",4.08f,"PromiseTrust");
            Act("Open the speaking pipe",mouth,null,2.52f,start:()=>atCounter=false);
            DriftTo(new(.86f,1.51f,-.77f),new(.97f,1.34f,.71f),54,1.42f);
            var throat=Lamp(mouth+Vector3.back*.22f,Ice,0,1.48f);
            Scene(1.43f,null,()=>Sound("WorldFoley/LooseBolt1",.62f,.3f),t=>{
                hinge.localRotation=Quaternion.Euler(0,160*SmoothStep(0,1,t/1.15f),0);
                throat.intensity=SmoothStep(0,.64f,t/1.43f);
            });
            Say("Clerk","Ada Moss?",2.55f,"PromiseName");
            Scene(1.21f);
            Say("Ada","Yes.",1.4f,"Yes",-.34f);
            Scene(.38f,null,null,t=>{
                hinge.localRotation=Quaternion.Euler(0,160*(1-t/.38f),0);
                throat.intensity=.64f*(1-t/.38f);
            });
            Scene(1.28f,null,()=>Sound("WorldFoley/IronClose1",.69f,.31f));
            var at=new Vector3(-2.62f,1.036f,.2f);
            book=Sheet(at,0);
            Type("ORDER OF REMOVAL",new(0,.004f,.18f),.356f,Russet,book);
            Type("Ada Moss",new(0,.004f,.097f),.253f,Sepia,book,true,FontStyle.Italic);
            Type("Thomas Moss   ·   transferred to High Gallery",new(0,.004f,.03f),.392f,Sepia,book);
            Box(wine,new(0,.003f,-.117f),new(.385f,.001f,.0017f),book);
            Act("Examine the removal order",at,null,1.85f,start:()=>atCounter=false);
            DriftTo(at+new Vector3(0,.635f,-.397f),at,49,1.85f);
            Scene(1.22f);
            Act("Sign the order",at);
            DriftTo(at+new Vector3(.01f,.574f,-.314f),at+Vector3.back*.035f,48,.86f);
            var ink=Type("Elias Venn",new(0,.005f,-.075f),.316f,Sepia,book,true,FontStyle.Italic);
            var job=Type("Keeper of the Prison Roll",new(0,.005f,-.163f),.312f,Russet,book);
            var nib=Quill();
            var sign=Trace(ink);
            ink.gameObject.SetActive(false);job.gameObject.SetActive(false);nib.gameObject.SetActive(false);
            Scene(2.13f,null,()=>{
                Sound("Pen",.77f);
                ink.gameObject.SetActive(true);nib.gameObject.SetActive(true);
            },t=>{
                float u=SmoothStep(0,1,t/2.13f);
                nib.localPosition=new(-.158f+.316f*u,.006f,-.075f+.016f*Sin(62*u));
                sign(u);
            });
            Scene(3.32f,"Elias Venn, Keeper of the Prison Roll",()=>{
                nib.gameObject.SetActive(false);job.gameObject.SetActive(true);
            });
            DriftTo(new(-1.29f,1.57f,-1.14f),new(0,1.26f,1.49f),57,2);
            Scene(.54f,null,()=>{muted=true;Boot(.75f);});
            Say("Ada","Can I see him now?",2.35f,"Now",.21f);
            Scene(1.02f);
            Footsteps();
            Scene(3.68f,null,null,t=>ChangeRoom(ruin,mark,SmoothStep(0,1,t/3.68f),true));
            Scene(2.15f);
            stage=root;
        }
        void SecondPromise()
        {
            At("Bars",0,-.33f,1.52f,180);
            foreach(int i in new[]{-1,1})At("Stone",i*3,0,1.54f,180);
            var mouth=new Vector3(.92f,1.31f,1.04f);
            var pipe=Pipe(mouth);
            var bowl=Lamp(mouth+Vector3.back*.28f,Ice,0,2.54f);
            var mark=new Vector3(-.84f,1.29f,1.04f);
            for(int i=-1;i<=1;i+=2)
                Box(gold,mark+new Vector3(i*.036f,0,0),new(.014f,.098f,.013f));
            startAt=new(0,1.6f,-2.46f);
            startFocus=new(0,1.35f,1.44f);
            walk=new Rect(-.79f,-3.08f,1.58f,3.41f);
            At("Chair",-1.77f,0,-.11f,113);
            Taper(new(-1.44f,.01f,.26f),1.19f,true);
            Act("Listen through the iron door",mouth,null,1.86f);
            Scene(.84f,"The mouth of the pipe opens.",()=>{pipe.gameObject.SetActive(true);Sound("WorldFoley/LooseBolt1");});
            for(int i=0;i<2;i++)
                Scene(2.5f,"Eleanor’s voice   ·   Eli? I’m here.",()=>Sound("Inhale",.29f,.53f),t=>bowl.intensity=2*Sin(PI*t/2.5f));
            Say("Elias","Ellie?",1.76f);
            Say("Rusk","Your sister’s waiting for you.",2.67f);
            Say("Elias","Open the door.",1.75f);
            Say("Rusk","I will. But you have to tell us who you are first.",3.92f);
            Scene(1.95f,"The pipe is open.",null,t=>bowl.intensity=SmoothStep(0,1.45f,t));
            Say("Rusk","Elias Venn?",1.06f);
            Say("Elias","Yes.",1.32f);
            Scene(.87f,"The pipe snaps shut.",()=>{
                Sound("WorldFoley/IronClose1",.68f,.4f);
                pipe.gameObject.SetActive(false);
            },t=>bowl.intensity=3*Pow(1-t/.87f,2));
            Scene(4.69f,"On the other side, Rusk signs the order.",()=>Sound("Pen",.57f,-.62f));
            Scene(.54f,null,()=>{muted=true;Boot(.75f);});
            Say("Elias","Can I see her now?",2.21f);
            Footsteps();
        }
        void Brother()
        {
            Passage(-3);
            At("Arch",-3,-.34f,1.49f,180);
            // The service stair descends behind the arch. Continue the stone
            // below the upper floor so the vault stays enclosed when looking down.
            for(int j=0;j<8;j++)
            {
                float z=1.76f+j*.35f;
                var slab=At("Slab",-3,-.035f-.185f*j,z);
                slab.localScale=new(1,1,.118f);
                Box(iron,new(-3,-.16f-.185f*j,z),new(2.92f,.24f,.34f));
            }
            foreach(int side in new[]{-1,1})At("Stone",-3+side*1.47f,-3,3,-90*side);
            // Beyond the last tread the passage bends out of sight.
            At("Arch",-3,-1.635f,4.46f,180);
            At("Stone",-3,1.64f,4.46f,180);
            Detail(stage,"HallFloor",-3,-1.374f,6);
            Detail(stage,"HallCeiling",-3,1.645f,6);
            At("Stone",-3,-1.295f,7.46f,180);
            At("Stone",-4.46f,-1.295f,6,90);
            Detail(stage,"HallFloor",0,-1.374f,6);
            Detail(stage,"HallCeiling",0,1.645f,6);
            At("Stone",0,-1.295f,7.46f,180);
            At("Stone",0,-1.295f,4.52f);
            At("Stone",1.45f,-1.295f,6,-90);
            Lamp(new(-1.71f,.15f,6.34f),Ice,1.64f,3.34f);
            Detail(stage,"TallCandle",-3.53f,-1.295f,4.14f);
            var stairLight=Lamp(new(-3.42f,-.82f,3.84f),Honey,.13f,4.28f);
            At("Table",0,0,.45f,0,.87f);
            At("EleanorVenn",2.61f,1.08f,1.28f,180);
            At("Shelf",4.08f,0,-.02f,-90);
            Detail(stage,"MapTubes",-.79f,.988f,.88f,-9,.85f);
            Detail(stage,"KitBox",.62f,.989f,.89f,3,.69f);
            Detail(stage,"TallCandle",-.74f,.988f,.27f);
            Detail(stage,"ShortCandle",-.91f,.988f,.17f);
            Detail(stage,"DrawstringBag",.87f,.988f,.21f,-16,.82f);
            Lamp(new(-.68f,1.46f,.15f),Honey,2.54f,3.86f);
            Lamp(new(2.28f,1.98f,-.22f),Honey,1.57f,3.56f);
            Lamp(new(-2.93f,2.03f,.12f),Ice,1.58f,3.41f);
            Binding(true);
            startAt=new(-.48f,1.56f,-2.85f);
            startFocus=pageAt;
            walk=new Rect(-3.67f,-3.39f,6.87f,2.81f);
            Act("Turn Eleanor’s page",pageAt,null,1.84f);
            DriftTo(pageAt+new Vector3(.035f,.583f,-.49f),pageAt,47,1.87f);
            Scene(.85f);
            TurnPage();
            Film("MyLittleBrother","Eleanor raised Elias. She helped prisoners escape and was caught. Elias went to Rusk to beg for her life.");
            Scene(2.64f,null,()=>muted=true,t=>{
                threshold.SetFloat("_Black",1-SmoothStep(0,1,t/2.64f));
                stairLight.intensity=Lerp(.13f,3.54f,SmoothStep(0,1,t/2.64f));
            });
            var thresholdAt=new Vector3(-3,1.04f,1.46f);
            DriftTo(new(-1.13f,1.56f,-1.47f),thresholdAt,61,2.78f);
            Act("Look down the service stair",thresholdAt,null,1.65f,start:()=>{
                walk=new Rect(-3.59f,-3.39f,6.79f,4.36f);
                followCandle=true;
                atCounter=false;
            });
            DriftTo(new(-3,1.51f,1.24f),new(-3,-.78f,3.83f),53,2.44f);
            Scene(3.6f);
        }
    }
}
