using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        static readonly Vector3Int[] CompassEdges={Vector3Int.forward,Vector3Int.back,Vector3Int.left,Vector3Int.right};
        readonly List<(Vector3Int cell,Vector3Int direction)> edges=new();

        // Soft, round nib. Accumulate ink over washes without erasing the underlying colour.
        static void Pen(Color32[] paper,int width,Vector2 a,Vector2 b,float radius,Color32 tint)
        {
            Vector2 delta=b-a;
            float inverse=1f/Mathf.Max(.001f,delta.sqrMagnitude);
            int left=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,b.x)-radius-1));
            int bottom=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.y,b.y)-radius-1));
            int right=Mathf.Min(width-1,Mathf.CeilToInt(Mathf.Max(a.x,b.x)+radius));
            int top=Mathf.Min(paper.Length/width-1,Mathf.CeilToInt(Mathf.Max(a.y,b.y)+radius));
            for(int y=bottom;y<=top;y++)
            for(int x=left;x<=right;x++)
            {
                Vector2 p=new Vector2(x+.5f,y+.5f)-a;
                float distance=(p-delta*Mathf.Clamp01(Vector2.Dot(delta,p)*inverse)).magnitude;
                float alpha=Mathf.Clamp01(radius+.5f-distance)*tint.a;
                if(alpha<1) continue;
                int k=y*width+x;
                float opacity=alpha+paper[k].a*(1-alpha/255);
                var c=Color32.Lerp(paper[k],tint,alpha/opacity);
                c.a=(byte)opacity;
                paper[k]=c;
            }
        }

        void SketchWalls()
        {
            float n=rasterStep;
            // Use a stable seed per edge so strokes never swim as the player explores.
            foreach(var (cell,d) in edges)
            {
                Vector2 normal=new Vector2(d.x,d.z), along=new Vector2(-d.z,d.x);
                Vector2 start=(new Vector2(cell.x+.5f,cell.z+.5f)+(normal-along)*.5f)*n;
                uint seed=unchecked((uint)(cell.x*73856093 ^ cell.z*19349663 ^ d.z*113 ^ d.x*997));
                float Noise()
                {
                    seed=unchecked(seed*1664525u+1013904223u);
                    return (seed>>8)/16777216f;
                }
                // Scumbled outer shadow and uneven hatch lengths on the rock side.
                for(int i=0;i<6;i++)
                {
                    var p=start+along*((i+.6f*Noise())*n/6);
                    var v=(normal+along*(.57f+.25f*Noise()))*n*(.18f+Noise()*.24f);
                    Pen(pixels,texW,p,p+v,Mathf.Max(.34f,n*.012f),new Color32(77,37,15,132));
                }
                float weight=Mathf.Max(.67f,n*.039f)*wallThickness/2f;
                for(int pass=0;pass<3;pass++)
                {
                    float offset=pass==0?.08f:pass==1?-.094f:0;
                    var prev=start+normal*n*offset-along*n*.055f;
                    for(int j=1;j<=5;j++)
                    {
                        var next=start+n*(along*(j*.21f)+normal*(offset+(Noise()-.5f)*.067f));
                        var color=pass==0?new Color32(88,44,16,59):pass==1?new Color32(82,39,15,150):(Color32)wallColor;
                        float size=pass==0?weight*2.4f:pass==1?Mathf.Max(.35f,weight*.33f):weight*(.72f+.56f*Noise());
                        Pen(pixels,texW,prev,next,size,color);
                        prev=next;
                    }
                }
            }
        }

        bool SketchSymbol(Vector3Int cell,string[] glyph,Color32 color)
        {
            bool up=glyph==GlyphStairUp;
            if(!up && glyph!=GlyphStairDown && glyph!=GlyphOneWayDrop && glyph!=GlyphLadder) return false;
            float n=rasterStep;
            Vector2 origin=new Vector2(cell.x+.5f,cell.z+.5f)*n;
            void Line(float x,float y,float u,float v)
            {
                float sign=up?1:-1;
                Pen(pixels,texW,origin+new Vector2(x,sign*y)*n,origin+new Vector2(u,sign*v)*n,Mathf.Max(.6f,n*.048f),color);
            }
            if(glyph==GlyphLadder)
            {
                Line(-.23f,-.38f,-.19f,.4f); Line(.21f,-.38f,.23f,.4f);
                for(int j=-1;j<=1;j++) Line(-.22f,j*.25f,.22f,j*.25f+.02f);
            }
            else
            {
                Line(-.03f,-.36f,.02f,.36f);
                Line(-.26f,.06f,.02f,.36f); Line(.02f,.36f,.27f,.08f);
                if(glyph==GlyphOneWayDrop) Line(-.3f,.44f,.31f,.44f);
            }
            return true;
        }

        // Small hand-inked silhouettes shared by the palette and all placed marks.
        static Texture2D Symbol(int type)
        {
            var image=new Texture2D(64,64,TextureFormat.RGBA32,true);
            var buffer=new Color32[64*64];
            void Trace(params int[] points)
            {
                for(int j=2;j<points.Length;j+=2)
                    Pen(buffer,64,new Vector2(points[j-2],points[j-1]),new Vector2(points[j],points[j+1]),2.8f,Color.white);
            }
            switch(type)
            {
                case 0: Trace(11,9,31,34,51,54);Trace(10,51,28,36,50,10);break;
                case 1: Trace(6,10,31,56,57,11,6,10);Trace(31,38,32,26);Trace(32,19,32,18);break;
                case 2: Trace(5,39,18,53,45,53,59,39,32,7,5,39,59,39);Trace(18,52,22,39,32,8,42,39,45,53);break;
                case 3: Trace(18,33,9,38,6,49,14,57,25,56,31,48,29,39,18,33,45,7,56,18,51,23,43,16);break;
                case 4: Trace(14,6,17,55,32,51,52,52,43,41,53,30,34,28,16,33);Trace(6,6,23,6);break;
                case 5: Trace(13,43,18,53,31,57,44,53,49,45,46,35,33,27,31,20);Trace(31,10,30,7);break;
            }
            image.SetPixels32(buffer);
            image.Apply(true,true);
            return image;
        }
    }
}
