using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        void Names(Transform paper,float x,string heading)
        {
            Type(heading,new(x,.004f,.168f),.31f,Russet,paper);
            Type("Thomas Moss, 13",new(x,.004f,.074f),.298f,Sepia,paper,true,FontStyle.Italic);
            Type("Ada Moss, 8",new(x,.004f,-.017f),.233f,Sepia,paper,true,FontStyle.Italic);
            if(chapter==1)
                foreach(var z in new[]{.074f,-.017f})
                    Box(black,new(x,.007f,z),new(.314f,.001f,.006f),paper).localRotation=Quaternion.Euler(0,-3,0);
            Type(chapter==1?"Rations stopped":"No bodies received",new(x,.004f,-.14f),.28f,Russet,paper);
        }
        Transform Sheet(Vector3 at,float tilt)
        {
            var paper=New("Orders on the oak board");
            paper.localPosition=at;
            paper.localRotation=Quaternion.Euler(-tilt,0,0);
            Box(leather,new(0,-.029f,0),new(.516f,.04f,.622f),paper);
            Box(ivory,new(0,-.005f,0),new(.472f,.01f,.574f),paper);
            foreach(var z in new[]{.226f,-.223f})
                Box(wine,new(0,.001f,z),new(.408f,.001f,.002f),paper);
            return paper;
        }
        void Portrait(string name,float x,float y=1.13f)=>At(name,x,y,4.32f,180);
        Transform Rose(float y)
        {
            var material=Own(new Material(Resources.Load<Material>("Undercroft/RoseWindow")));
            material.SetFloat("_Lit",1);
            return Relic("Undercroft/SanctuaryRose",new(0,y,4.04f),2.84f,180,material);
        }
        MossEcho Child(Vector3 pos,Vector3 mark)
        {
            var echo=New("Ada Moss").gameObject.AddComponent<MossEcho>();
            echo.Prepare(null,true);
            echo.Show(stage.TransformPoint(pos),stage.TransformPoint(mark),stage.TransformPoint(mark),Vector3.forward,4,false);
            SetLayer(echo.transform);
            foreach(var l in echo.GetComponentsInChildren<Light>())l.cullingMask=1<<StageLayer;
            atmosphere+=dt=>{
                echo.rehearsalDelta=dt;
                echo.Render(lens.transform.position,childVisible,AnsweringKnock.Part.Away,age,voice,true);
            };
            return echo;
        }
        bool childVisible;
        void SecondPlace()
        {
            At("Shelf",-3.97f,0,1.38f,90);
            At("Table",-1.26f,0,.54f,0,.84f);
            var list=new Vector3(-1.01f,1.137f,.185f);
            var child=new Vector3(1.14f,1.14f,.97f);
            Names(Sheet(list,31),0,"THE  KITCHEN  ROLL");
            Taper(new(-1.50f,.95f,.19f),1.2f,true);
            Relic("Moss/EveningBread",new(-2.05f,1.028f,.76f),.4f);
            Relic("Moss/PottersBowl",new(-.52f,1.01f,.66f),.32f);
            var bowl=Relic("Moss/PottersBowl",new(-.49f,1.014f,.21f),.32f);
            bowl.localRotation=Quaternion.Euler(0,0,180);
            At("Window",1.56f,0,1.57f,180);
            At("Pier",3.23f,0,1.54f);
            var ada=Child(new(1.18f,0,.93f),new(.62f,1.03f,1.16f));
            startAt=new(0,1.59f,-1.75f);startFocus=new(0,1.12f,.55f);
            Scene(1.36f,"From the hatch   ·   Tom?",()=>Sound("Moss/AdaVoice/Search",.91f,.66f,1,true));
            // Allow either discovery first. Reorder the two self-contained
            // sequences at focus time, before either has played.
            int choice=beats.Count;
            Act("Read the kitchen roll",list,"Two bowls by the hatch. A voice by the wall.");
            Scene(3.75f,"Thomas Moss, thirteen. Ada Moss, eight. Both struck off.",()=>Sound("Paper"));
            Act("Set the bowl upright",new(-.49f,1,.21f));
            Scene(1.17f,null,()=>Sound("WorldFoley/Bowl2"),t=>{
                var u=SmoothStep(0,1,t/1.17f);
                bowl.localRotation=Quaternion.Euler(0,0,180*(1-u));
                bowl.localPosition=new(-.49f,1.014f+.18f*Sin(u*PI),.21f);
            });
            int wall=beats.Count;
            Act("Listen at the wall",child);
            Scene(.7f,"Two knocks.",()=>{childVisible=true;Sound("Moss/Tap0",.76f,.45f);ada.Knock(false,0);});
            Scene(1.24f,null,()=>{Sound("Moss/Tap1",.73f,.45f);ada.Knock(false,1);});
            Say("Ada","Tom? Are you still there?",2.86f,"Moss/AdaVoice/Listen",.26f);
            Say("Ada","One… two… three… four… five… six… seven… eight… nine…",9.8f,"Moss/AdaVoice/Count",.26f);
            Say("Ada","It’s all right. I’ll start again.",3.41f,"Moss/AdaVoice/Again",.26f);
            Scene(1.35f,null,()=>childVisible=false);
            var kitchen=beats.GetRange(choice,wall-choice);
            var hatch=beats.GetRange(wall,beats.Count-wall);
            bool wallFirst=false;
            atmosphere+=_=>{
                if(index!=choice)return;
                float Focus(Vector3 p)=>Vector3.Dot(lens.transform.forward,(stage.TransformPoint(p)-lens.transform.position).normalized);
                bool right=Focus(child)>Focus(list);
                if(right==wallFirst)return;
                wallFirst=right;
                beats.RemoveRange(choice,kitchen.Count+hatch.Count);
                beats.InsertRange(choice,right?hatch:kitchen);
                beats.InsertRange(choice+(right?hatch:kitchen).Count,right?kitchen:hatch);
            };
        }
        // Brass trunk with a flared mouth. The lit throat shows which pipe
        // owns a sound and when a name can be taken.
        Transform Pipe(Vector3 p,float top=2.64f)
        {
            float x=p.x,y=p.y,z=p.z+.4f;
            Rod(brass,new(x,y,z),new(x,top,z),.074f);
            Rod(brass,new(x,top,z),new(x,top,4.42f),.074f);
            Rod(brass,new(x,y,z),p,.077f);
            foreach(float h in new[]{y,top})
                Orb(brass,new(x,h,z),Vector3.one*.188f);
            for(int j=0;j<7;j++)
            {
                var a=p+Vector3.forward*(.032f*j);
                Rod(j==1?iron:brass,a,a+Vector3.forward*.033f,.084f+.0036f*(6-j)*(6-j));
            }
            Rod(iron,p,p-Vector3.forward*.009f,.195f);
            var open=Rod(cold,p-Vector3.forward*.01f,p-Vector3.forward*.012f,.124f);
            for(int i=-2;i<=2;i++)
                Rod(brass,p+new Vector3(.048f*i,-.14f,-.016f),p+new Vector3(.048f*i,.14f,-.016f),.009f);
            open.gameObject.SetActive(false);
            return open;
        }
        void Channel()
        {
            Portrait("ChapelOfTheUnnamed",0);
            var water=Pigment("25525c",.74f,.085f);
            Box(water,new(0,.061f,1.39f),new(8.74f,.111f,1.9f));
            for(int x=-4;x<=4;x++)
                foreach(float z in new[]{.32f,2.48f})
                    Box(iron,new(x,.121f,z),new(.991f,.26f,.27f));
            var wheel=Relic("Undercroft/SluiceWheel",new(0,1.07f,.083f),1.01f,180);
            Rod(iron,new(0,0,.38f),new(0,1.07f,.38f),.102f);
            Rod(brass,new(0,1.07f,.37f),new(0,1.07f,.053f),.084f);
            startAt=new(0,1.56f,-1.78f);
            var left=Pipe(new(-1.47f,1.37f,.33f));
            var right=Pipe(new(1.47f,1.37f,.33f));
            var glow=Lamp(new(-1.47f,.72f,.8f),Ice,2,3);
            for(int j=0;j<18;j++)
            {
                var wave=Box(cold,new(0,.122f,.58f+.089f*j),new(.03f+.067f*(j%5),.003f,.009f));
                float n=j*8.7f;
                atmosphere+=_=>wave.localPosition=new(Repeat(n+.47f*clock,8)-4,.119f+.006f*Sin(n+clock*3),wave.localPosition.z);
            }
            void RepeatRequest(Transform pipe,float pan)
            {
                Scene(4.66f,"Through the "+(pan<0?"left":"right")+" pipe   ·   Please… could I have some water?",
                    ()=>{pipe.gameObject.SetActive(true);Sound("Matthias",.95f,pan,1,true);});
                Scene(.71f,null,()=>pipe.gameObject.SetActive(false));
            }
            Act("Listen to the left pipe",new(-1.47f,1.37f,.33f));
            RepeatRequest(left,-.69f);
            Act("Turn the sluice wheel",wheel.localPosition);
            Scene(2.15f,null,()=>Sound("WorldFoley/DragBars1",.57f,0,.64f),t=>{
                float u=SmoothStep(0,1,t/2.15f);
                wheel.localRotation=Quaternion.Euler(0,180,260*u);
                glow.transform.localPosition=new(Lerp(-1.47f,1.47f,u),.72f,.8f);
            });
            RepeatRequest(right,.69f);
            Act("Listen toward the chapel",right.localPosition);
            Say("A woman above","Everyone deserves a name.",3.15f);
        }
        void Chapel()
        {
            Rose(4.32f);
            Portrait("EleanorVenn",-2.61f);
            Portrait("KingsVigil",2.61f);
            At("Chair",1.57f,0,1.28f,180,.83f);
            At("Table",-.58f,0,1.39f,0,.77f);
            var altar=new Vector3(-.57f,.88f,1);
            Taper(altar,1.37f,true);
            for(int i=0;i<5;i++)Taper(new(-1.5f+.22f*i,.88f,1.64f),.7f+.17f*(i%3));
            Relic("Moss/TinCup",new(1.41f,.101f,.67f),.22f);
            var pipe=Pipe(new(.84f,1.39f,1.61f));
            walk=new Rect(-2.4f,-2.95f,4.8f,3.28f);
            Act("Stand beside the mourner’s candle",altar+Vector3.up*.37f);
            Say("Brother","Who answers for the dead?",2.6f);
            Say("Mourner","I do. I speak his name because he cannot.",3.55f);
            Scene(1.64f,"The candle goes out.",()=>Sound("Inhale",.36f),t=>wick=1-SmoothStep(0,1,t/.81f));
            Act("Listen by the empty chair",new(1.57f,.77f,1.28f));
            Scene(2.56f,"A girl   ·   One more minute, Father?",()=>{Sound("Inhale",.23f,.57f);pipe.gameObject.SetActive(true);});
            Scene(1.75f,"A cup falls.",()=>Sound("WorldFoley/Cup1",.81f,.58f));
            Say("Royal decree","Open the pipes. Call each prisoner by their full name.",3.86f);
            Say("Royal decree","The living must now answer for themselves.",3.47f);
            Act("Find the woman with the candle",new(-2.61f,1.84f,4.32f),null,5.1f);
            Say("Eleanor","Have you seen my little brother? I raised him here.",3.6f);
            Say("Eleanor","He keeps the prison roll now.",2.63f);
        }
    }
}
