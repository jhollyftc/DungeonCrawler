using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;

namespace DungeonGen
{
    // Passive overlays share the same measurements and palette. All coordinates are
    // screen pixels, including the font rasterization, even in a small window.
    [DefaultExecutionOrder(1200)]
    internal sealed class FieldHUD : MonoBehaviour
    {
        internal static bool Hidden => Hitstop.Paused || CoopSession.Down || FloorTransition.Active ||
            Time.timeScale <= 0;
        internal static int Size => Mathf.Clamp(Mathf.RoundToInt(Screen.height*.024f+2),17,42);
        static readonly Color Paper=new(1,.939f,.792f);
        static readonly Color Brass=new(1,.751f,.385f);
        static readonly Color Jade=new(.57f,.934f,.837f);
        static readonly Color Dark=new(.045f,.035f,.03f,.93f);
        internal static float ReadingTime(string s)=>Mathf.Clamp(2.8f+(s?.Length??0)*.066f,3.8f,10.5f);

        // The objective card reports its actual lower edge before LateUpdate.
        static int reservedAt=-1;
        static float headerBottom;
        internal static void ReserveHeader(float y)
        {
            reservedAt=Time.frameCount;
            headerBottom=y;
        }

        static FieldHUD view;
        Font face;
        Texture2D wash,rule;
        float opacity;
        readonly TextGenerator measure=new();
        readonly List<RawImage> strokes=new();
        readonly List<Text> labels=new();
        int frame=-1,strokeCount,labelCount;
        Transform paper,lettering;

        static FieldHUD Begin(float alpha)
        {
            if(!view)
            {
                var root=new GameObject("Field guide",typeof(RectTransform),typeof(Canvas));
                var layer=root.GetComponent<Canvas>();
                layer.renderMode=RenderMode.ScreenSpaceOverlay;
                layer.sortingOrder=20;
                view=root.AddComponent<FieldHUD>();
                view.Prepare();
            }
            view.ResetFrame();
            view.opacity=alpha;
            return view;
        }

        void ResetFrame()
        {
            if(frame==Time.frameCount)return;
            frame=Time.frameCount;
            labelCount=strokeCount=0;
        }

        void LateUpdate()
        {
            ResetFrame();
            for(int i=strokeCount;i<strokes.Count;i++)strokes[i].enabled=false;
            for(int i=labelCount;i<labels.Count;i++)labels[i].enabled=false;
        }

        void OnDestroy()
        {
            if(wash)Destroy(wash);
            if(rule)Destroy(rule);
            if(face)Destroy(face);
            if(view==this)view=null;
        }

        void Prepare()
        {
            face=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","DejaVu Serif","Times New Roman","Arial"},24);
            RectTransform Plane(string name)
            {
                var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
                t.SetParent(transform,false);
                t.anchorMin=Vector2.zero;t.anchorMax=Vector2.one;
                t.offsetMin=t.offsetMax=Vector2.zero;
                return t;
            }
            paper=Plane("Bronze and ink");
            lettering=Plane("Lettering");
            // Feather the ends into the world. Leave the middle opaque enough for torchlight.
            wash=Brush(36);
            rule=Brush(1);
            Texture2D Brush(int h)
            {
                var brush=new Texture2D(160,h,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,
                    wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                for(int y=0;y<h;y++)for(int x=0;x<160;x++)
                {
                    float edge=Mathf.Min(x,159-x);
                    float a=Mathf.SmoothStep(0,1,edge/(h==1?57f:25f));
                    if(h>1)a*=Mathf.SmoothStep(0,1,Mathf.Min(y,h-1-y)/6f);
                    brush.SetPixel(x,y,new Color(1,1,1,a));
                }
                brush.Apply(false,true);
                return brush;
            }
        }

        // Grow only to the maximum number of visible elements. The layers are
        // passive, with no raycaster, so they cannot steal input from the game.
        T Element<T>(List<T> pool,int index,Transform parent,Rect rect,Color c,bool tilt=false) where T:Graphic
        {
            if(index==pool.Count)
            {
                var node=new GameObject(typeof(T).Name,typeof(RectTransform));
                node.transform.SetParent(parent,false);
                var graphic=node.AddComponent<T>();
                graphic.raycastTarget=false;
                graphic.rectTransform.anchorMin=graphic.rectTransform.anchorMax=Vector2.up;
                if(graphic is Text label)
                {
                    label.font=face;
                    label.supportRichText=false;
                    label.alignment=TextAnchor.MiddleCenter;
                    label.verticalOverflow=VerticalWrapMode.Overflow;
                    var shadow=node.AddComponent<UnityEngine.UI.Shadow>();
                    shadow.effectDistance=new Vector2(1,-1);
                    shadow.effectColor=new Color(0,0,0,.94f);
                }
                pool.Add(graphic);
            }
            var part=pool[index];
            var t=part.rectTransform;
            var pos=new Vector2(rect.center.x,-rect.center.y);
            if(t.anchoredPosition!=pos)t.anchoredPosition=pos;
            if(t.sizeDelta!=rect.size)t.sizeDelta=rect.size;
            var rot=tilt?Quaternion.Euler(0,0,45):Quaternion.identity;
            if(t.localRotation!=rot)t.localRotation=rot;
            c.a*=opacity;
            part.color=c;
            part.enabled=true;
            return part;
        }

        void Paint(Rect r,Color c,Texture2D brush=null,bool tilt=false)
        {
            var stroke=Element(strokes,strokeCount++,paper,r,c,tilt);
            stroke.texture=brush?brush:Texture2D.whiteTexture;
        }

        void Gem(float x,float y,float side,Color c) =>
            Paint(new Rect(x-side/2,y-side/2,side,side),c,null,true);

        Vector2 Measure(string s,int size,float max,FontStyle font=FontStyle.Normal)
        {
            var setup=new TextGenerationSettings
            {
                font=face,fontSize=size,fontStyle=font,scaleFactor=1,lineSpacing=1,
                textAnchor=TextAnchor.MiddleCenter,color=Color.white,verticalOverflow=VerticalWrapMode.Overflow
            };
            float w=Mathf.Min(max,Mathf.Ceil(measure.GetPreferredWidth(s,setup))+6);
            setup.generationExtents=new Vector2(w,0);
            return new Vector2(w,Mathf.Ceil(measure.GetPreferredHeight(s,setup))+4);
        }

        void Write(Rect rect,string s,int size,Color c,FontStyle font=FontStyle.Normal)
        {
            var label=Element(labels,labelCount++,lettering,rect,c);
            label.fontSize=size;
            label.fontStyle=font;
            label.text=s;
        }

        internal static void Caption(string s,float opacity,bool speech=false,int size=0,float y=.29f)
        {
            if(string.IsNullOrEmpty(s)||opacity<=0)return;
            Begin(opacity).DrawCaption(s,speech,size,y);
        }

        void DrawCaption(string s,bool speech,int size,float y)
        {
            int n=size>0?size:Size;
            var font=speech?FontStyle.Italic:FontStyle.Normal;
            float cx=Screen.width*.5f, cy=Screen.height*(speech?.868f:y);
            var m=Measure(s,n,Mathf.Min(n*30,Screen.width*.72f),font);
            float w=Mathf.Min(Screen.width,m.x*1.18f+n*4),h=m.y+n*1.06f;
            if(!speech && y<.5f && reservedAt==Time.frameCount)
                cy=Mathf.Min(Screen.height*.455f-h/2,Mathf.Max(cy,headerBottom+h/2+4));
            Paint(new Rect(cx-w/2,cy-h/2,w,h),new Color(.02f,.018f,.017f,.86f),wash);
            Write(new Rect(cx-m.x/2,cy-m.y/2,m.x,m.y),s,n,Paper,font);
            if(!speech)
            {
                float bottom=cy+h*.39f;
                Paint(new Rect(cx-w*.4f,bottom,w*.8f,1),Brass,rule);
                Gem(cx,bottom,n*.22f,Brass);
            }
        }

        internal static void Channel(string text,float fraction)
        {
            var panel=Begin(1);
            int n=Size;
            float cx=Screen.width*.5f,cy=Screen.height*.71f;
            var m=panel.Measure(text,n,Screen.width*.72f);
            float w=Mathf.Max(n*18f,m.x+n*6f);
            panel.Paint(new Rect(cx-w/2,cy-m.y/2-n*.65f,w,m.y+1.8f*n),Dark,panel.wash);
            panel.Write(new Rect(cx-m.x/2,cy-m.y/2,m.x,m.y),text,n,Paper);
            panel.Meter(cx,w*.62f,cy+m.y*.5f+n*.28f,fraction);
        }

        void Meter(float cx,float span,float y,float progress)
        {
            float left=cx-span*.5f;
            Paint(new Rect(left,y,span,3),new Color(.42f,.326f,.21f));
            Paint(new Rect(left,y,span*progress,3),Jade);
            Gem(left+span*progress,y+1,Size*.29f,Jade);
        }

        float Width(string key,int n)=>Mathf.Max(n*1.75f,Measure(key,n,300,FontStyle.Bold).x+n*.6f);
        void Key(float x,float y,float width,int n,string key,bool down)
        {
            float h=n*1.56f;
            var border=down?Jade:Brass;
            Paint(new Rect(x-1,y-h*.5f-1,width+2,h+3),Color.black);
            Paint(new Rect(x,y-h*.5f,width,h),border);
            Paint(new Rect(x+1,y-h*.5f+1,width-2,h-3),down?new Color(.065f,.23f,.2f):new Color(.15f,.095f,.05f));
            Write(new Rect(x,y-h*.5f-1,width,h),key,n,down?Jade:Paper,FontStyle.Bold);
        }

        // A single action strip, expanded for the first encounter. Progress is the
        // actual grip strain, so pushing in the wrong direction never fills the bar.
        internal static void Action(string key,string text,string lesson=null,string second=null,
            bool held=false,float progress=-1,float opacity=1)
        {
            if(string.IsNullOrWhiteSpace(text))return;
            Begin(opacity).DrawAction(key,text,lesson,second,held,progress);
        }

        void DrawAction(string key,string text,string lesson,string second,bool held,float progress)
        {
            int n=Size, small=Mathf.RoundToInt(n*.83f);
            float cx=Screen.width*.5f,cy=Screen.height*.666f;
            float a=Width(key,small), b=second==null?0:Width(second,small);
            float keys=a+(b>0?b+1.14f*n:0)+.63f*n;
            float limit=Mathf.Min(n*32f,Screen.width*.82f);
            var m=Measure(text,n,limit-keys);
            var head=lesson==null?Vector2.zero:Measure(lesson,small,limit,FontStyle.Bold);
            float row=Mathf.Max(m.y,n*1.62f),extra=lesson==null?0:head.y+.23f*n;
            float w=Mathf.Min(Screen.width,Mathf.Max(keys+m.x,head.x)*1.17f+n*5.1f);
            float h=row+extra+n*(progress<0?1.05f:1.6f);
            cy=Mathf.Min(cy,Screen.height*.8f-h*.5f);
            float y=cy-h*.5f+n*.51f;
            Paint(new Rect(cx-w/2,cy-h/2,w,h),Dark,wash);
            if(lesson!=null)
            {
                float edge=head.x*.5f+n*.5f;
                float l=Mathf.Min(3*n,Mathf.Max(0,w*.4f-edge));
                float mid=y+head.y*.5f;
                Paint(new Rect(cx-edge-l,mid,l,1),Brass,rule);
                Paint(new Rect(cx+edge,mid,l,1),Brass,rule);
                Gem(cx-edge,mid,n*.22f,Brass);
                Gem(cx+edge,mid,n*.22f,Brass);
                Write(new Rect(cx-head.x*.5f,y,head.x,head.y),lesson,small,Brass,FontStyle.Bold);
            }
            y+=extra+row*.5f;
            float x=cx-(keys+m.x)*.5f;
            Key(x,y,a,small,key,held);
            if(second!=null)
            {
                Write(new Rect(x+a,y-n,1.14f*n,2*n),"+",n,Brass);
                Key(x+a+n*1.14f,y,b,small,second,progress>0);
            }
            Write(new Rect(x+keys,y-m.y*.5f,m.x,m.y),text,n,Paper);
            if(progress>=0)Meter(cx,w*.56f,y+row*.5f+n*.33f,progress);
        }
    }
}
