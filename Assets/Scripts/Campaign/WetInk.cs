using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        static readonly Color Sepia=new(.14f,.055f,.018f);
        static readonly Color Russet=new(.41f,.085f,.025f);
        readonly Vector3 pageAt=new(0,1.074f,.17f);
        Transform book;
        Action<float> turn;
        Material parchment;

        // One deforming sheet. The binding stays fixed as the free corner
        // rises, curls across the spine and settles on the opposite leaf.
        void Leaf(Transform binding)
        {
            var sheet=New("The lifted leaf",binding);
            var m=Own(new Mesh{name="Turning vellum"});
            sheet.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            sheet.gameObject.AddComponent<MeshRenderer>().sharedMaterial=parchment;
            var stamp=New("Office stamp",binding);
            Type("XVII",new(.208f,.016f,.034f),.142f,Russet,stamp);
            for(int i=-1;i<=1;i+=2)
                Box(wine,new(.209f,.015f,.034f+.049f*i),new(.224f,.001f,.002f),stamp);
            const int slices=28;
            var v=new Vector3[2*(slices+1)];
            var tex=new Vector2[v.Length];
            var faces=new int[slices*6];
            for(int j=0;j<=slices;j++)
            {
                int k=2*j;
                tex[k]=new((float)j/slices,0);tex[k+1]=new((float)j/slices,1);
                if(j==slices)break;
                int t=j*6;
                faces[t]=k;faces[t+1]=k+1;faces[t+2]=k+2;
                faces[t+3]=k+1;faces[t+4]=k+3;faces[t+5]=k+2;
            }
            m.vertices=v;m.uv=tex;m.triangles=faces;
            turn=u=>{
                stamp.gameObject.SetActive(u<.002f);
                float a=PI*SmoothStep(0,1,u);
                for(int j=0;j<=slices;j++)
                {
                    float s=(float)j/slices;
                    for(int row=0;row<2;row++)
                    {
                        float f=a+Sin(a)*(.49f*(1-s)+.12f*row);
                        v[j*2+row]=new(.417f*s*Cos(f),.013f+.417f*s*Sin(f),row==0?-.249f:.249f);
                    }
                }
                m.vertices=v;m.RecalculateNormals();m.RecalculateBounds();
                if(u>=1)sheet.gameObject.SetActive(false);
            };
            turn(0);
        }
        void Office(string portrait,bool burial=false)
        {
            startAt=new(0,1.52f,-.60f);startFocus=pageAt+Vector3.forward*.038f;
            walk=new Rect(-1.61f,-2.93f,3.22f,2.49f);
            if(!burial)At("Shelf",-3.08f,0,4.13f,180);
            At("Shelf",4.09f,0,2.17f,-90);
            At(portrait,2.86f,1.08f,4.32f,180);
            At("Map",-4.29f,1.1f,2.07f,90);
            At("Desk",-3.55f,0,-1.79f,90);
            At("Table",0,0,.45f,0,.87f);
            At("Chair",1.82f,0,1.19f,-121);
            Taper(new(-.64f,.985f,.25f),1.19f,true);
            Taper(new(-.814f,.985f,.41f),.72f);
            Taper(new(.94f,.985f,.79f),.79f);
            // Ink pot, brass rim and a corded packet of orders.
            Disc(brass,new(.603f,1.002f,.25f),.084f,.034f);
            Orb(iron,new(.603f,1.065f,.25f),new(.156f,.15f,.156f));
            Disc(brass,new(.603f,1.138f,.25f),.047f,.023f);
            Disc(black,new(.603f,1.151f,.25f),.038f,.005f);
            var bundle=New("Orders");
            bundle.localPosition=new(.34f,.987f,.784f);bundle.localRotation=Quaternion.Euler(0,-14,0);
            for(int i=0;i<8;i++)
                Box(ivory,new(0,.005f+i*.013f,0),new(.43f,.0128f,.28f),bundle).localRotation=Quaternion.Euler(0,Sin(i*2.34f)*3,0);
            Box(leather,new(0,.107f,0),new(.024f,.009f,.299f),bundle);
            Disc(red,new(0,.118f,0),.04f,.011f,bundle);
            book=New("Prison roll");book.localPosition=pageAt;
            book.localRotation=Quaternion.Euler(-6,0,0);
            parchment=Pigment("ffdc9c");
            Box(leather,new(0,-.069f,0),new(.939f,.032f,.571f),book);
            for(int side=-1;side<=1;side+=2)
            {
                var x=side*.217f;
                for(int j=0;j<5;j++)
                    Box(j==4?parchment:ivory,new(x,-.047f+j*.0104f,0),new(.425f,.011f,.51f),book);
                foreach(int end in new[]{-1,1})
                {
                    Box(brass,new(side*.44f,-.057f,end*.261f),new(.056f,.023f,.047f),book);
                    Box(red,new(x,.001f,end*.226f),new(.364f,.001f,.0018f),book);
                    Box(red,new(x+end*.182f,.001f,0),new(.0015f,.001f,.452f),book);
                }
            }
            Box(wine,new(0,.0005f,-.026f),new(.016f,.002f,.565f),book);
            Disc(red,new(-.222f,.005f,-.133f),.047f,.009f,book);
            Disc(brass,new(-.222f,.01f,-.133f),.032f,.002f,book);
            Type("XVII",new(-.222f,.012f,-.133f),.051f,Sepia,book);
            Type("THE  HIGH  GALLERY",new(-.218f,.004f,.166f),.302f,Russet,book);
            Type("Prison Roll",new(-.218f,.004f,.055f),.282f,Sepia,book,true,FontStyle.Italic);
            Type("Office of the Keeper",new(-.218f,.004f,-.008f),.241f,Sepia,book);
            if(burial)Names(book,.217f,"BURIAL  REGISTER");
            else
            {
                Type("CELL    XVII",new(.216f,.003f,.169f),.214f,Russet,book);
                Type("Matthias Grey",new(.217f,.003f,.069f),.318f,Sepia,book,true,FontStyle.Italic);
                Type("In custody",new(.217f,.003f,-.014f),.191f,Sepia,book);
            }
            Leaf(book);
            atmosphere+=_=>parchment.SetFloat("_Age",1-SmoothStep(0,1,phase));
        }
        void TurnPage()
        {
            Scene(1.36f,null,()=>Sound("Paper",.8f,0,.75f),t=>turn(t/1.36f));
        }
        Transform Quill()
        {
            var nib=New("The Keeper’s quill",book);
            Rod(brass,Vector3.zero,new(.035f,.061f,.032f),.0045f,nib);
            Rod(ivory,new(.035f,.061f,.032f),new(.193f,.33f,.172f),.0027f,nib);
            for(int j=0;j<44;j++)
            {
                float u=j/44f;
                var p=new Vector3(.052f,.09f,.047f)+new Vector3(.141f,.24f,.125f)*u;
                float size=.037f*Pow(Sin(u*PI),.63f);
                for(int sign=-1;sign<=1;sign+=2)
                    Rod(j%9==0?leather:iron,p,p+new Vector3(.023f+sign*size,.043f-sign*.42f*size,.022f),.0041f,nib);
            }
            return nib;
        }
        // Move the reveal through the font mesh as the nib travels across it.
        // This keeps the ink fixed to the paper even viewed from the other side.
        Action<float> Trace(Transform word)
        {
            var r=word.GetComponent<MeshRenderer>();
            var block=new MaterialPropertyBlock();
            var bounds=r.localBounds;
            void Draw(float amount)
            {
                block.SetFloat("_Nib",Lerp(bounds.min.x-.01f,bounds.max.x+.01f,amount));
                r.SetPropertyBlock(block);
            }
            Draw(0);
            return Draw;
        }
        void WriteVerdict()
        {
            var nib=Quill();
            nib.gameObject.SetActive(false);
            var start=new Vector3(.103f,.006f,-.021f);
            var end=new Vector3(.331f,.006f,-.015f);
            var strike=Box(black,start,new(.0048f,.002f,.0001f),book);
            strike.localRotation=Quaternion.LookRotation(end-start);
            strike.gameObject.SetActive(false);
            var dead=Type("Dead",new(.216f,.005f,-.123f),.27f,Sepia,book,true,FontStyle.Italic);
            dead.localRotation*=Quaternion.Euler(0,0,3);
            var draw=Trace(dead);
            Scene(4.73f,"Cell seventeen   ·   Matthias Grey",()=>{
                nib.gameObject.SetActive(true);strike.gameObject.SetActive(true);Sound("Pen",.98f);
            },t=>{
                var cut=Vector3.Lerp(start,end,SmoothStep(0,1,t));
                strike.localPosition=(start+cut)*.5f;
                strike.localScale=new(.0048f,.0017f,Max(.001f,(cut-start).magnitude));
                float u=InverseLerp(1.55f,4.24f,t);
                var x=Clamp01(u+.014f*Sin(31*u));
                var writing=new Vector3(.081f+.27f*x,.009f,-.121f+.016f*x+.032f*Sin(42*u));
                float jump=InverseLerp(1,1.55f,t);
                var lift=InverseLerp(4.24f,4.73f,t);
                nib.localPosition=Vector3.Lerp(cut,writing,jump)+Vector3.up*(Sin(jump*PI)*.048f)+new Vector3(.16f,.14f,.12f)*lift;
                nib.localRotation=Quaternion.Euler(3*Sin(t*12),0,-5*Sin(t*9));
                nib.localScale=Vector3.one*(1-lift*lift);
                draw(x);
                if(t>=4.17f)caption.text="Dead.";
            });
        }
        // The list rests on the closed case file, so the same binding stays
        // under the player's gaze as the ink gives way to the earlier entry.
        void SearchRoll()
        {
            var list=New("Warden Rusk’s register",book);
            var paper=Pigment("e1c098");
            paper.SetFloat("_Age",.38f);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*.213f;
                Box(paper,new(x,.021f,0),new(.425f,.009f,.505f),list);
                foreach(float z in new[]{.218f,.146f,.081f,-.011f,-.103f,-.195f})
                    Box(wine,new(x,.026f,z),new(.39f,.001f,.0016f),list);
            }
            void Print(string s,float x,float z,float size,bool header=false)=>
                Type(s,new(x,.0275f,z),size,header?Russet:Sepia,list);
            Print("PRISON  REGISTER",-.213f,.18f,.32f,true);
            Print("WARDEN  RUSK",.213f,.18f,.267f,true);
            Print("Prisoner",-.254f,.112f,.135f,true);
            Print("Age",-.067f,.112f,.063f,true);
            Print("Location",.118f,.112f,.132f,true);
            Print("Status",.321f,.112f,.094f,true);
            void Row(float z,string name,float width,string years,string place,float span)
            {
                Print(name,-.254f,z,width);
                Print(years,-.067f,z,years.Length*.022f);
                Print(place,.118f,z,span);
            }
            Row(.036f,"Thomas Moss",.248f,"13","High Gallery",.181f);
            Row(-.056f,"Ada Moss",.18f,"8","Lower Cells",.169f);
            Row(-.148f,"Matthias Grey",.257f,"46","Cell XVII",.142f);
            Print("Transferred",.321f,.036f,.179f);
            Print("Dead",.321f,-.148f,.099f);
            var ink=New("Ink over Ada’s entry",list);
            ink.localPosition=new(.32f,.027f,-.056f);
            Orb(black,Vector3.zero,new(.162f,.002f,.054f),ink);
            for(int i=0;i<23;i++)
            {
                float a=i*2.4f,d=i<17?.8f:1.19f,r=i<17?.016f+.013f*Sin(i*3.6f):.006f;
                Orb(black,new(.079f*d*Cos(a),0,.028f*d*Sin(a)),new(r,.002f,r),ink);
            }
            wick=.54f;
            threshold.SetFloat("_Present",1);
            Scene(2.25f,"The Warden’s register   ·   The High Gallery");
            Scene(1.69f,"Tom, in the distance   ·   Ada?",()=>Sound("Moss/Tom/Ada",.38f,.28f,1,true),
                t=>ink.localScale=new(1+.065f*Sin(t*PI/1.69f),1,1+.26f*Sin(t*PI/1.69f)));
            Act("Examine the ink stain",pageAt+Vector3.right*.29f,"Ada Moss   ·   Lower Cells",1.65f);
            Scene(2.58f,null,()=>Sound("Moss/VeilGather",.36f),t=>{
                float u=t/2.58f;
                ink.localScale=new(1+.26f*Sin(12*t)-.4f*u,1,1+.82f*Sin(t*4)*Sin(u*PI));
                wick=.54f+.46f*u+.27f*Sin(t*23)*Sin(u*PI);
                Fade(1-.61f*Sin(u*PI));
                if(u>=.5f && list.gameObject.activeSelf)
                {
                    list.gameObject.SetActive(false);
                    threshold.SetFloat("_Present",0);
                    Boot(.41f,-.55f);
                }
            });
        }

        void WetInk()
        {
            Office("WardensPromise");
            SearchRoll();
            Scene(.63f,"Years earlier   ·   The Warden’s desk",()=>Boot(.56f,-.42f));
            Scene(1.76f,"Years earlier   ·   The Warden’s desk",()=>Boot(.59f,-.31f));
            Say("Warden Rusk","Prisoner seventeen. Matthias Grey.",3.94f,"RuskSeventeen",-.28f);
            Scene(.91f,"A key turns in the lock.",()=>Sound("WorldFoley/Unlock1",.82f,.36f,.86f));
            Scene(.55f,null,()=>Sound("WorldFoley/IronStop1",.47f,.36f,.81f));
            Say("Warden Rusk","Strike him from the register.",3.11f,"RuskStrike",-.27f);
            Act("Turn the page",pageAt,"Cell XVII",1.55f);
            TurnPage();
            Scene(1.82f,"Matthias Grey   ·   Cell XVII   ·   In custody");
            Scene(.47f,null,()=>Sound("WorldFoley/LooseBolt1",.29f,.43f));
            var cell=Lamp(Door+Vector3.back*.34f,Ice,0,3.2f);
            void Locate()
            {
                var local=lens.transform.InverseTransformPoint(stage.TransformPoint(Door)).normalized;
                voice.panStereo=local.x*.85f;
            }
            Scene(5.22f,"Matthias Grey, from the cell   ·   Please… could I have some water?",
                ()=>Sound("Matthias",1,0,1,true),t=>{Locate();cell.intensity=Sin(t*PI/5.22f)*4;});
            Scene(.57f,null,()=>Boot(.32f,-.38f));
            Say("Clerk","He’s still alive.",3.2f,"Clerk");
            Scene(.84f);
            Say("Warden Rusk","I didn’t ask you if he was alive.",3.56f,"RuskAlive",-.31f);
            Scene(1.13f);
            Say("Warden Rusk","Write it down.",2.07f,"RuskWrite",-.31f);
            Act("Record the prisoner’s death",pageAt+Vector3.right*.22f,"Matthias Grey   ·   In custody",1.42f);
            WriteVerdict();
            Scene(.54f,"Dead.");
            Scene(2.92f,"Matthias coughs behind the bars.",()=>Sound("Cough",1,0,1,true),_=>Locate());
            Say("Warden Rusk","Bring me the Moss children.",3.6f,"RuskChildren",-.24f);
            Scene(1.52f,null,null,t=>wick=1-InverseLerp(.38f,1.21f,t));
        }
    }
}
