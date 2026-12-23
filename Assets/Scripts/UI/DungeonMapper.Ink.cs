using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        struct Stroke { public int index; public float start; }
        readonly List<Stroke> strokes=new();
        Color32[] paperInk;
        int inkFloor=int.MinValue;
        float inkDelta;

        // Only animate pixels already drawn by the exploration pass. Time on
        // the scroll stops when closed, preserving discoveries for next open.
        void QueueInk(int floor)
        {
            if(paperInk==null || paperInk.Length!=pixels.Length)
            {
                paperInk=new Color32[pixels.Length];
                inkFloor=int.MinValue;
            }
            bool fresh=inkFloor!=floor;
            inkFloor=floor;
            strokes.Clear();
            int n=pixelsPerCell;
            int left=texW,right=0,bottom=texH,top=0;
            for(int i=0;i<pixels.Length;i++)
            {
                Color32 color=pixels[i];
                if(color.a<=32 || (!fresh && paperInk[i].a>32))
                {
                    paperInk[i]=color;continue;
                }
                int x=i%texW,y=i/texW;
                left=Mathf.Min(left,x);right=Mathf.Max(right,x);
                bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y);
                strokes.Add(new Stroke{index=i});
                paperInk[i]=default;
            }
            float span=Mathf.Clamp((right-left+top-bottom)*.084f/n,.47f,1.15f);
            // Follow the perimeter clockwise, then lay a wash across the interior.
            float cx=(left+right)*.5f,cy=(bottom+top)*.5f;
            for(int j=0;j<strokes.Count;j++)
            {
                var s=strokes[j];
                int x=s.index%texW,y=s.index/texW;
                float arc=Mathf.Repeat(Mathf.Atan2(x-cx,y-cy)/(Mathf.PI*2)+.125f,1);
                float wash=.34f+.64f*(x-left+top-y)/Mathf.Max(1,right-left+top-bottom);
                s.start=span*(pixels[s.index].a>=180?arc:wash);
                strokes[j]=s;
            }
            tex.SetPixels32(paperInk);
        }

        void AdvanceInk()
        {
            if(strokes.Count==0 || open<.54f)return;
            inkDelta+=Mathf.Min(.1f,Time.unscaledDeltaTime);
            if(inkDelta<.025f)return;
            for(int j=strokes.Count-1;j>=0;j--)
            {
                var stroke=strokes[j];
                stroke.start-=inkDelta;
                int i=stroke.index;
                if(stroke.start<=-.18f)
                {
                    paperInk[i]=pixels[i];
                    strokes[j]=strokes[^1];strokes.RemoveAt(strokes.Count-1);
                }
                else
                {
                    strokes[j]=stroke;
                    if(stroke.start>0)continue;
                    Color32 ink=pixels[i];
                    var wet=Color32.Lerp(new Color32(32,14,8,255),ink,-stroke.start/.18f);
                    wet.a=(byte)(Mathf.SmoothStep(0,1,-stroke.start/.058f)*Mathf.Lerp(Mathf.Min(255,ink.a*1.25f),ink.a,-stroke.start/.18f));
                    paperInk[i]=wet;
                }
            }
            inkDelta=0;
            tex.SetPixels32(paperInk);
            tex.Apply(false);
        }
    }
}
