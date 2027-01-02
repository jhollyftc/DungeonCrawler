using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        void Cell()
        {
            // Same mesh, pose, jewellery-free wrist and cut as the lock pick.
            var body=New("What stayed behind").gameObject.AddComponent<CampaignWing>();
            var hand=body.RememberBody(new(-.12f,.04f,1.01f));
            SetLayer(body.transform);
            body.gameObject.SetActive(false);
            for(int i=-1;i<=1;i++)At("Stone",i*3,0,1.54f,180);
            var cup=Relic("Moss/TinCup",new(.23f,.105f,-1.02f),.22f);
            for(int j=0;j<17;j++)
            {
                var link=New("Chain link");
                link.localPosition=new(-.52f+.042f*Sin(.8f*j),.054f,.89f-.083f*j);
                if(j%2==0)link.localRotation=Quaternion.Euler(0,0,90);
                for(int k=0;k<10;k++)
                {
                    Vector3 Loop(float a)=>new(.039f*Cos(a),0,.061f*Sin(a));
                    Rod(iron,Loop(k*PI/5),Loop((k+1)*PI/5),.009f,link);
                }
            }
            Taper(new(.87f,0,.69f),.74f,true);
            startAt=new(0,.92f,.52f);startFocus=cup.localPosition;
            walk=new Rect(-.15f,.35f,.35f,.19f);
            Act("Reach for the water",cup.localPosition);
            Scene(1.61f,"The chain pulls tight.",()=>Sound("WorldFoley/LockedGate2",.67f,-.35f),t=>{
                height=.92f-.24f*Sin(PI*t/1.61f);
            });
            Scene(2.72f,"A cup, just out of reach.",()=>Sound("Inhale",.54f,0,.73f));
            Say("Merrit, the turnkey","He asked me for water. I was told to leave it there.",4.2f);
            Say("Elias","I’ve forgotten my name.",3.14f);
            var years=New("Dust of years");
            years.gameObject.SetActive(false);
            Detail(years,"Rubble",.53f,0,-1.35f,34,.68f);
            Detail(years,"Rubble",-.75f,0,.46f,-29,.6f);
            Detail(years,"CornerWeb",.55f,.04f,1.18f,180,.52f);
            Scene(6.4f,"His last breath.",()=>Sound("Inhale",.37f,0,.7f),t=>{
                threshold.SetFloat("_Black",SmoothStep(0,1,InverseLerp(.6f,2.5f,t))*(1-SmoothStep(0,1,InverseLerp(3.9f,6.4f,t))));
                if(t>=3 && !years.gameObject.activeSelf){
                    years.gameObject.SetActive(true);
                    foreach(var glow in stage.GetComponentsInChildren<Light>()){
                        glow.color=Ice;glow.intensity*=.44f;
                    }
                    wick=0;
                    caption.text="Years later   ·   The Lower Cells";
                }
            });
            Act("Stand",cup.localPosition);
            Scene(2.27f,null,()=>Sound("Moss/VeilGather",.41f),t=>{
                float u=SmoothStep(0,1,t/2.27f);
                height=Lerp(.92f,1.58f,u);
                lens.transform.localPosition=new(0,height,Lerp(.52f,-.84f,u));
                if(u>.74f)body.gameObject.SetActive(true);
            });
            Scene(.94f,null,()=>walk=new Rect(-1.23f,-2.84f,2.46f,2.31f));
            Act("Look back at the prisoner",new(-.12f,.71f,1));
            var hint=Lamp(hand+new Vector3(.09f,.16f,-.15f),Ice,0,.76f);
            Scene(2.31f,null,null,t=>hint.intensity=1.77f*SmoothStep(0,1,t/2.31f));
            Act("Examine the missing finger",hand,null,1.94f);
            Scene(2.19f,"The scratch of a quill.",()=>Sound("Pen",.43f));
            Say("Elias","That was my hand.",3.35f);
            Scene(1.44f);
        }
        void OtherSide()
        {
            At("Window",0,0,1.5f,180);
            foreach(float side in new[]{-1,1})At("Stone",3*side,0,1.49f,180);
            startAt=new(0,1.33f,-1.71f);
            var mark=new Vector3(-.53f,1.09f,.995f);
            var girl=Child(new(.64f,0,.71f),mark);
            Taper(new(-1.78f,0,.67f),1.25f,true);
            Act("Listen through the stone",mark);
            Scene(2.7f,"A tremor opens a passage through the stone.",()=>Sound("WorldFoley/LooseBolt2",.65f,-.4f,.54f),
                t=>lens.transform.localRotation=Quaternion.Euler(pitch+.52f*Sin(32*t)*Exp(-t),yaw,.36f*Sin(44*t)*Exp(-t)));
            Scene(2.56f,"A man is crying on the other side.",()=>{Sound("Inhale",.42f,-.52f,.76f);childVisible=true;});

            Scene(1.15f,null,()=>Sound("WorldFoley/LooseBolt2",.23f,-.36f));
            Scene(3.16f,"Ada remembers the clerk’s voice   ·   Ada Moss?",()=>Sound("Inhale",.27f,-.32f));
            Scene(2.15f,"The same voice. Ada waits.");
            Act("Wait with Ada",new(.64f,1,.71f));
            Scene(1.92f,null,()=>{muted=true;wick=0;});
            int first=beats.Count;
            KnockPair(mark,false,true);
            beats[first].start+=()=>girl.Knock(false,0);
            beats[first+1].start+=()=>girl.Knock(false,1);
            Scene(1.94f,null,()=>childVisible=false);
        }
        void Audience()
        {
            Portrait("KingsVigil",-2.52f);
            At("Seat",0,0,2.53f,180);
            At("Guard",-1.95f,0,1.52f,157);
            At("Guard",1.95f,0,1.52f,203);
            var listening=Pipe(new(.89f,1.53f,1.49f),4.7f);
            var left=Pipe(new(-1.39f,1.41f,.38f),4.38f);
            var right=Pipe(new(1.39f,1.41f,.38f),4.38f);
            var king=New("The king").gameObject.AddComponent<CampaignWing>();
            king.RememberBody(new(0,.65f,2.19f),false);
            SetLayer(king.transform);
            var crown=At("Crown",0,1.20f,2.13f,180,.89f);
            crown.Find("RoyalRegalia/Crate").gameObject.SetActive(false);
            crown.Find("RoyalRegalia/RelicCushion").gameObject.SetActive(false);
            var cup=New("The King’s chased goblet");
            Disc(gold,new(0,-.104f,0),.061f,.014f,cup);
            Disc(brass,new(0,-.055f,0),.017f,.098f,cup);
            Orb(gold,new(0,-.051f,0),Vector3.one*.052f,cup);
            Orb(brass,new(0,.048f,0),new(.172f,.138f,.172f),cup);
            Disc(gold,new(0,.092f,0),.084f,.019f,cup);
            Disc(black,new(0,.102f,0),.074f,.003f,cup);
            for(int i=0;i<12;i++)Orb(gold,Quaternion.Euler(0,i*30,0)*new Vector3(.085f,.05f,0),new(.014f,.036f,.014f),cup);
            var light=Lamp(new(.24f,1.52f,1.05f),Honey,2,3.15f);
            float since=0;
            bool heardCup=false,repeat=true;
            void Request()
            {
                since=0;heardCup=false;
                caption.text="A girl   ·   One more minute, Father?";
                Sound("RoyalCall",.82f,.57f);
                listening.gameObject.SetActive(true);
            }
            Scene(4.52f,null,Request);
            atmosphere+=dt=>{
                if(index<0 || !repeat)return;
                since+=dt;
                if(since>=60)Request();
                crown.localRotation=Quaternion.Euler(0,180,-5*Sin(PI*Clamp01(since/2.56f)));
                light.intensity=1+2*Sin(PI*Clamp01(since/2.56f));
                var f=Clamp01((since-2.19f)/.37f);
                cup.localPosition=new(-.88f-.11f*f,.68f-.583f*f*f,1.37f);
                cup.localRotation=Quaternion.Euler(0,0,90*f);
                if(since>=2.56f && !heardCup)
                {
                    heardCup=true;Sound("WorldFoley/Cup1",.81f,.58f);
                    caption.text="A cup falls.";
                }
                if(since>=4.52f)caption.text="";
            };
            Act("Approach the throne",new(.89f,1.53f,1.49f),null,2.28f);
            Scene(.8f,null,()=>{
                repeat=false;left.gameObject.SetActive(true);right.gameObject.SetActive(true);
                Sound("WorldFoley/GateRelease1");
            });
            Say("Left pipe","Please… could I have some water?",4.97f,"Matthias",-.77f);
            Act("Close the left pipe",left.localPosition);
            Scene(.82f,null,()=>{left.gameObject.SetActive(false);Sound("WorldFoley/IronClose1",.76f,-.55f);});
            Say("Right pipe","Yes.",1.86f,"Yes",.77f);
            Act("Close the right pipe",right.localPosition);
            Scene(.82f,null,()=>{right.gameObject.SetActive(false);Sound("WorldFoley/IronClose1",.76f,.55f);});
            Act("Silence the last voice",listening.localPosition);
            Scene(.73f,"Elias’s voice   ·   Ye—",()=>Sound("Inhale",.34f));
            Scene(4.3f,null,()=>{
                foreach(var s in channels)s.Stop();
                muted=true;listening.gameObject.SetActive(false);
            },t=>light.intensity=1-SmoothStep(0,1,t));
        }
        void Dawn()
        {
            Rose(4.43f);
            Portrait("FirstLight",2.75f);
            var day=Own(new Material(Resources.Load<Shader>("Memories/Daybreak")));
            Box(day,new(0,1.56f,5.38f),new(10,6.7f,.07f));
            var door=New("Sun doors");
            door.localPosition=new(0,1.48f,4.69f);
            for(int n=-5;n<=5;n++)
                Box(wood,new(n*.25f,0,0),new(.246f,3.15f,.19f),door);
            foreach(float y in new[]{-1.19f,-.61f,.53f,1.15f})
            {
                Box(iron,new(0,y,-.1f),new(2.81f,.089f,.04f),door);
                for(int i=-4;i<=4;i++)Orb(brass,new(.25f*i,y,-.124f),Vector3.one*.038f,door);
            }
            var sun=Lamp(new(0,1.64f,3.85f),Honey,0,6);
            var seal=Rod(brass,new(0,1.37f,4.53f),new(0,1.37f,4.61f),.29f);
            var disk=Rod(gold,new(0,1.37f,4.51f),new(0,1.37f,4.54f),.205f);
            foreach(float side in new[]{-1,1})
            {
                At("Guard",side*1.73f,0,3.41f,180);
                for(int i=0;i<3;i++)Taper(new(side*(1.47f+.22f*i),0,2.47f+.22f*i),1.57f-.32f*i);
            }
            walk=new Rect(-1,-2.76f,2,5.93f);
            startAt=new(0,1.62f,.25f);
            startFocus=Door;
            Act("Place the Sun seal",Door,"Rehearsal   ·   The gate can be opened safely.");
            Scene(3.91f,"The Gate of Dawn opens.",()=>Sound("WorldFoley/GateRelease1"),t=>{
                var up=Vector3.up*(SmoothStep(0,1,t/3.91f)*3.24f);
                door.localPosition=new Vector3(0,1.48f,4.69f)+up;
                disk.localPosition=new Vector3(0,1.37f,4.525f)+up;
                seal.localPosition=new Vector3(0,1.37f,4.57f)+up;
                sun.intensity=8*SmoothStep(0,1,t/3.91f);
            });
            Scene(5.76f,"A shade can cross into sunlight once. Beyond this gate, the binding stone cannot bring you back.",
                ()=>muted=true);
            Act("Come to the threshold",Door,null,1.52f);
            KnockPair(Door,false,true);
            KnockPair(Door,true);
            Scene(.68f);
            Say("Ada","You took too long.",3.21f,"Dawn",.24f);
            Say("Tom laughs","You counted too fast.",3.33f,"Ending",-.27f);
            Scene(2.88f);
            Scene(.1f,null,()=>walk=new Rect(-.63f,-2.76f,1.26f,5.93f));
            Act("Cross",new(0,1.61f,4.27f),null,1,true);
            Scene(.73f,null,null,t=>threshold.SetFloat("_Flare",SmoothStep(0,1,t/.73f)));
            Film("Meadow","");
        }
    }
}
