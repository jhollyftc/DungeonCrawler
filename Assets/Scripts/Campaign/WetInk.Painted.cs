using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        // Keep the live room beneath the paintings. A camera move over the actual
        // book returns control, so the verdict never runs on the film clock.
        const string InkPath="Memories/Ink/";
        RawImage painting;
        Material paint,roll;
        Texture2D Plate(string name)=>Resources.Load<Texture2D>(InkPath+name);

        void PaintedRegister()
        {
            var page=New("Matthias Grey  ·  Cell XVII",book);
            var mesh=Own(new Mesh{name="Prison register"});
            mesh.vertices=new[]{new Vector3(-.43f,.003f,-.255f),new Vector3(-.43f,.003f,.255f),
                new Vector3(.43f,.003f,.255f),new Vector3(.43f,.003f,-.255f)};
            mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            mesh.triangles=new[]{0,1,2,0,2,3};
            page.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            roll=Own(new Material(Resources.Load<Shader>(InkPath+"Ledger")));
            roll.mainTexture=Plate("Roll");
            page.gameObject.AddComponent<MeshRenderer>().sharedMaterial=roll;
            atmosphere+=_=>roll.SetFloat("_Seconds",clock);

            var panel=new GameObject("The earlier prison",typeof(RectTransform),typeof(RawImage));
            painting=panel.GetComponent<RawImage>();
            var rect=painting.rectTransform;
            rect.SetParent(transform,false);
            rect.SetSiblingIndex(caption.transform.GetSiblingIndex());
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            painting.raycastTarget=false;
            paint=Own(new Material(Resources.Load<Shader>(InkPath+"Painting")));
            painting.material=paint;
            paint.SetTexture("_Doorway",Plate("Enter"));
            painting.enabled=false;
        }

        // Cues in seconds, measured from the beginning of the relevant recording.
        static readonly (float start,float end,string line)[] InquiryLines={
            (.74f,3.91f,"Years before the prison fell silent,"),
            (4f,7.98f,"its records had already begun to lie."),
            (8.81f,10.79f,"Warden Rusk   ·   Prisoner seventeen."),
            (10.82f,12.63f,"Warden Rusk   ·   Matthias Grey."),
            (12.71f,14.11f,"A key turns in the lock."),
            (14.29f,17.14f,"Warden Rusk   ·   Strike him from the register."),
            (18.33f,19.98f,"Matthias Grey   ·   Please…"),
            (20.12f,22.84f,"Matthias Grey   ·   Could I have some water?"),
            (24.48f,26.86f,"Clerk   ·   He’s still alive."),
            (28.12f,31.76f,"Warden Rusk   ·   I didn’t ask you if he was alive."),
            (33.52f,35.64f,"Warden Rusk   ·   Write it down.")
        };
        static readonly (float start,float end,string line)[] SummonsLines={
            (.4f,2.87f,"Matthias coughs behind the bars."),
            (3.87f,6.93f,"Warden Rusk   ·   Bring me the Moss children.")
        };

        void Shot(Texture2D image,int kind,float u,float time,float opacity=1)
        {
            if(painting.texture!=image)painting.texture=image;
            painting.enabled=opacity>0;
            paint.SetFloat("_Shot",kind);
            paint.SetFloat("_Travel",Clamp01(u));
            paint.SetFloat("_Seconds",time);
            paint.SetFloat("_Opacity",opacity);
            var size=painting.rectTransform.rect.size;
            var aspect=size.x/Max(1,size.y);
            paint.SetFloat("_Aspect",aspect);
            // Centre a line in the lower matte when there's room. On a wide
            // screen keep the outlined caption inside the picture instead.
            float bar=(1-aspect*811f/1939f)*.5f;
            caption.rectTransform.anchoredPosition=Vector2.up*(bar>=.118f ? (.026f+bar*.5f-.126f)*size.y : 0);
        }

        void Film(string clip,(float start,float end,string line)[] lines,System.Action<float> frame)
        {
            var sound=Clip(InkPath+clip);
            Scene(sound.length,null,()=>{
                directing=true;
                voice.loop=false;
                Sound(InkPath+clip,1,0,1,true);
            },t=>{
                // A slow frame must not leave a spoken line ahead of its painting.
                // The fixed-step review renders its sound separately each frame.
                if(Time.captureDeltaTime<=0 && voice.isPlaying && t>0 && t<sound.length && voice.time>0)
                    age=t=voice.time;
                string line="";
                foreach(var c in lines)
                    if(t>=c.start && t<c.end){line=c.line;break;}
                caption.text=line;
                frame(t);
            });
        }

        void Inquiry()
        {
            var desk=Plate("Desk");
            var order=Plate("Order");
            var cell=Plate("Cell");
            var water=Plate("Water");
            var warden=Plate("Warden");
            var paper=Plate("Roll");
            Clip(InkPath+"Wait");
            Film("Inquiry",InquiryLines,t=>{
                if(t<8.42f)Shot(desk,0,t/8.42f,t,SmoothStep(0,1,t/.87f));
                else if(t<10.76f)Shot(order,1,(t-8.42f)/2.34f,t);
                else if(t<14.16f)Shot(paper,2,(t-10.76f)/3.4f,t);
                else if(t<19.75f)Shot(cell,3,(t-14.16f)/5.59f,t);
                else if(t<23.84f)Shot(water,4,(t-19.75f)/4.09f,t);
                else if(t<27.86f)Shot(order,5,(t-23.84f)/4.02f,t);
                else if(t<32.92f)Shot(warden,6,(t-27.86f)/5.06f,t);
                else if(t<35.78f)Shot(order,7,(t-32.92f)/2.86f,t);
                else
                {
                    // Track the page from a near overhead insert to the clerk's seat.
                    // One continuous shot with the same ink and seal in both views.
                    threshold.SetFloat("_Black",0);
                    float w=SmoothStep(0,1,InverseLerp(35.78f,39.96f,t));
                    Shot(paper,10,w,t);
                    var target=Vector3.Lerp(pageAt+new Vector3(.17f,0,.06f),startFocus,w);
                    var at=Vector3.Lerp(pageAt+new Vector3(.17f,.32f,-.008f),startAt,w);
                    Look(at,target);Pose();
                }
            });
        }

        void WaitAtRegister()
        {
            painting.enabled=false;
            caption.rectTransform.anchoredPosition=Vector2.zero;
            atCounter=true; // Elias can turn in his chair while the register waits.
            directing=false;
            voice.loop=true;
            Sound(InkPath+"Wait",1,0,1,true);
        }

        void Summons()
        {
            var water=Plate("Water");
            var corridor=Plate("Corridor");
            Scene(.72f,"Dead.");
            Film("Summons",SummonsLines,t=>{
                if(t<3.14f)Shot(water,8,t/3.14f,t);
                else Shot(corridor,9,(t-3.14f)/5.86f,t);
            });
        }
    }
}
