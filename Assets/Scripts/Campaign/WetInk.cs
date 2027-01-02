using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        static readonly Color Sepia=new(.14f,.055f,.018f);
        static readonly Color Russet=new(.41f,.085f,.025f);
        RegisterOffice office;
        Vector3 pageAt=>office ? RegisterOffice.Page : RegisterOffice.OriginalPage;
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
            Type(chapter==4?"Eleanor Venn":"XVII",new(.208f,.016f,.034f),chapter==4?.294f:.142f,Russet,stamp);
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
            startAt=new(0,1.52f,pageAt.z-.77f);startFocus=pageAt+Vector3.forward*.038f;
            walk=new Rect(-1.61f,-2.93f,3.22f,2.49f);
            if(office)walk=new Rect(-6.96f,-21.94f,13.92f,26.96f);
            else OfficeFurniture(portrait);
            Binding(burial);
        }

        void OfficeFurniture(string portrait)
        {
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
        }
        void Binding(bool burial)
        {
            book=New("Prison roll");book.localPosition=pageAt;
            book.localRotation=Quaternion.Euler(-6,0,0);
            if(office && !burial)
            {
                // Share the binding between eras, with just one layer visible at a time.
                book.SetParent(office.WorkingDesk,false);
                office.BindingEdges(book,.003f,.86f,.51f);
                PaintedRegister();
                SetLayer(book);
                return;
            }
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
            Type(chapter==4?"EV":"XVII",new(-.222f,.012f,-.133f),.051f,Sepia,book);
            Type(chapter==4?"CHAPEL  RECORDS":"THE  HIGH  GALLERY",new(-.218f,.004f,.166f),.302f,Russet,book);
            Type(chapter==4?"Service Roll":"Prison Roll",new(-.218f,.004f,.055f),.282f,Sepia,book,true,FontStyle.Italic);
            Type(chapter==4?"The service stair":"Office of the Keeper",new(-.218f,.004f,-.008f),.241f,Sepia,book);
            if(chapter==4)
            {
                Type("Eleanor Venn",new(.217f,.004f,.112f),.298f,Sepia,book,true,FontStyle.Italic);
                Type("Taken into custody",new(.217f,.004f,.013f),.29f,Russet,book);
                Type("Aiding the escape of prisoners",new(.217f,.004f,-.067f),.331f,Sepia,book);
            }
            else Names(book,.217f,"BURIAL  REGISTER");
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
            Rod(office?office.Nib:brass,Vector3.zero,new(.035f,.061f,.032f),.0045f,nib);
            Rod(office?office.Shaft:ivory,new(.035f,.061f,.032f),new(.193f,.33f,.172f),.0027f,nib);
            for(int j=0;j<44;j++)
            {
                float u=j/44f;
                var p=new Vector3(.052f,.09f,.047f)+new Vector3(.141f,.24f,.125f)*u;
                float size=.037f*Pow(Sin(u*PI),.63f);
                for(int sign=-1;sign<=1;sign+=2)
                    Rod(j%9==0?(office?office.Barbs:leather):(office?office.Feather:iron),p,p+new Vector3(.023f+sign*size,.043f-sign*.42f*size,.022f),.0041f,nib);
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
        // The list rests on the earlier account, so the same binding stays
        // under the player's gaze as the ink gives way to the earlier entry.
        void SearchRoll()
        {
            var ink=liveOffice?liveOffice.Blot:office.Blot;
            wick=.54f;
            threshold.SetFloat("_Present",1);
            Scene(2.25f,"The Warden’s register   ·   The High Gallery");
            Scene(1.69f,"Tom, in the distance   ·   Ada?",()=>Sound("Moss/Tom/Ada",.38f,.28f,1,true),
                t=>ink.localScale=new(1+.065f*Sin(t*PI/1.69f),1,1+.26f*Sin(t*PI/1.69f)));
            Act("Examine the ink stain",pageAt+Vector3.right*.29f,"Ada Moss   ·   Lower Cells",1.65f);
            DeskDissolve(ink);
        }

        void WetInk(GameObject visitor,RegisterOffice original)
        {
            Office("WardensPromise");
            ArriveAtDesk(visitor,original);
            SearchRoll();
            Inquiry();
            Act("Record the prisoner’s death",pageAt+Vector3.right*.22f,"Matthias Grey   ·   In custody",1.42f,start:WaitAtRegister);
            WriteVerdict();
            Summons();
            ReturnFromDesk();
        }
    }
}
