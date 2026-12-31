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
        void Promise(bool inside)
        {
            At("Bars",0,-.33f,1.52f,inside?180:0);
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
            if(!inside)
            {
                At("Table",-1.99f,0,.22f,90,.57f);
                Taper(new(-1.91f,.645f,.67f),1.55f,true);
                Act("Knock twice",mark,null,1.86f);
                KnockPair(mark);
                KnockPair(mark,true);
                Say("Ada","Tom?",1.72f,"PromiseTom",.18f);
                Say("Elias","Your brother’s waiting for you.",2.67f);
                Say("Ada","Where is he?",1.98f,"Where",.18f);
                Say("Elias","He’s just through here. But you have to tell us who you are first.",4.74f);
                Say("Ada","He told me not to.",2.58f,"Warning",.18f);
                Say("Elias","It’s all right. He asked me to come and get you.",3.9f);
                Act("Open the speaking pipe",mouth);
            }
            else
            {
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
            }

            Scene(1.95f,"The pipe is open.",()=>{
                pipe.gameObject.SetActive(true);
                if(!inside)Sound("WorldFoley/LooseBolt1");
            },t=>bowl.intensity=SmoothStep(0,1.45f,t));
            if(inside)
            {
                Say("Rusk","Elias Venn?",1.06f);
                Say("Elias","Yes.",1.32f);
            }
            else
            {
                Say("Elias","Ada Moss?",1.53f);
                Scene(1.82f);
                Say("Ada","Yes.",1.39f,"Yes",.22f);
            }
            Scene(.87f,"The pipe snaps shut.",()=>{
                Sound("WorldFoley/IronClose1",.68f,.4f);
                pipe.gameObject.SetActive(false);
            },t=>bowl.intensity=3*Pow(1-t/.87f,2));
            if(!inside)
            {
                var at=new Vector3(-1.81f,.916f,-.14f);
                book=Sheet(at,58);
                book.localRotation=Quaternion.Euler(0,-87,0)*book.localRotation;
                Type("ORDER  OF  REMOVAL",new(0,.004f,.17f),.361f,Russet,book);
                Type("Ada Moss",new(0,.004f,.079f),.26f,Sepia,book,true,FontStyle.Italic);
                Act("Sign the order",at);
                var ink=Type("Elias Venn",new(0,.005f,-.057f),.331f,Sepia,book,true,FontStyle.Italic);
                var job=Type("Keeper of the Prison Roll",new(0,.005f,-.15f),.345f,Russet,book);
                var nib=Quill();
                ink.gameObject.SetActive(false);job.gameObject.SetActive(false);nib.gameObject.SetActive(false);
                var sign=Trace(ink);
                Scene(2.13f,null,()=>{
                    Sound("Pen",.77f);
                    ink.gameObject.SetActive(true);nib.gameObject.SetActive(true);
                },t=>{
                    float u=SmoothStep(0,1,t/2.13f);
                    nib.localPosition=new(-.18f+.36f*u,.018f,-.057f+.027f*Sin(62*u));
                    sign(u);
                });
                Scene(3.32f,"Elias Venn, Keeper of the Prison Roll",()=>{
                    nib.gameObject.SetActive(false);job.gameObject.SetActive(true);
                });
            }
            else Scene(4.69f,"On the other side, Rusk signs the order.",()=>Sound("Pen",.57f,-.62f));
            Scene(.54f,null,()=>{muted=true;Boot(.75f);});
            if(inside)Say("Elias","Can I see her now?",2.21f);
            else Say("Ada","Can I see him now?",2.21f,"Now",.48f);
            Footsteps();
        }
        void Brother()
        {
            Office("EleanorVenn",true);
            var taper=Taper(new(-1.72f,1.09f,1.31f),1.06f);
            var flame=Lamp(new(-1.72f,1.55f,1.3f),Honey,1.75f,2.72f);
            var toward=new Vector3(-2.62f,1.83f,3.51f);
            float nextFoot=0;
            Box(black,new(-2.62f,1.61f,4.24f),new(1.44f,2,.09f));
            var service=New("Service door");
            service.localPosition=new(-3.25f,1.55f,4.08f);
            for(int i=0;i<7;i++)Box(wood,new(.09f+i*.18f,0,0),new(.17f,1.71f,.07f),service);
            for(int i=-1;i<=1;i+=2)Box(iron,new(.63f,.47f*i,-.04f),new(1.27f,.066f,.02f),service);
            Orb(brass,new(1.13f,-.1f,-.096f),Vector3.one*.093f,service);
            for(int j=0;j<6;j++)
            {
                var step=At("Slab",-2.62f,.15f*(j+1)-.035f,2.03f+.34f*j);
                step.localScale=new(.44f,1,.115f);
                Box(iron,new(-2.62f,.075f*(j+1)-.019f,2.03f+.34f*j),new(1.3f,.15f*(j+1)-.035f,.336f));
            }
            At("Arch",-2.62f,.64f,3.88f,180,.69f);
            Say("Eleanor","There were two children on today’s register.",3.36f);
            Say("Elias","You shouldn’t be here.",1.99f);
            Say("Eleanor","Where are they?",1.85f);
            Say("Elias","I only keep the records.",2.47f);
            Say("Eleanor","They’re eight and thirteen, Elias.",3.18f);
            Say("Elias","I don’t decide what happens to them.",2.79f);
            Say("Eleanor","Then tell me what happens to them.",3.01f);
            Scene(1.93f,null,()=>Sound("Paper",.61f));
            Act("Turn Eleanor’s page",pageAt);
            TurnPage();
            Scene(3.44f,"Burial register   ·   Neither body received.");
            Say("Eleanor","When you were frightened, do you remember what you used to do?",4.4f);
            Say("Elias","Eleanor…",1.95f);
            Say("Eleanor","You’d come looking for me.",3.02f);
            Scene(3.91f,null,()=>{walk=new Rect(-2.97f,-2.88f,4.58f,4.63f);followCandle=true;},t=>{
                var u=SmoothStep(0,1,t/3.91f);
                var p=Vector3.Lerp(new(-1.72f,1.09f,1.31f),new(-2.62f,1.98f,3.51f),u);
                taper.localPosition=p+Vector3.up*(.052f*Sin(t*10));
                flame.transform.localPosition=p+Vector3.up*.47f;
            });
            Act("Follow her candle to the stair",toward,null,2.44f);
            Scene(1.58f,"The service passage opens.",()=>Sound("WorldFoley/OakHinge1"),
                t=>service.localRotation=Quaternion.Euler(0,SmoothStep(0,84,t/1.58f),0));
            Scene(2.74f,"Prisoners hurry up the stair.",()=>Boot(),t=>{
                if(t>nextFoot){Boot(.6f,-.36f);nextFoot=t+.34f;}
            });
            Scene(2.08f,"A guard’s key turns.",()=>Sound("WorldFoley/Unlock2"),t=>{
                flame.intensity=1.75f*(1-SmoothStep(0,1,t));
                if(t>.52f)taper.gameObject.SetActive(false);
            });
            Scene(2.76f,"The last time I saw my sister alive.");
        }
    }
}
