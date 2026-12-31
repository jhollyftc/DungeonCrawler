using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        // One trail in book space. The nib follows the centreline of the same
        // strokes the ink shader reveals. Pen-up intervals leave no geometry.
        void WriteVerdict()
        {
            var nib=Quill();
            nib.gameObject.SetActive(false);
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new List<int>();
            var keys=new List<(float t,Vector3 p)>();
            var stroke=New("The false entry",book);
            var wet=Own(new Material(Resources.Load<Shader>(InkPath+"Stroke")));
            var mesh=Own(new Mesh{name="The clerk's hand"});
            stroke.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            stroke.gameObject.AddComponent<MeshRenderer>().sharedMaterial=wet;
            wet.SetFloat("_Written",-1);
            // Coordinates in thousandths of the binding's local scale.
            Vector3 AtNib(Vector2 p)=>new(.071f+p.x*.001f,.0052f,-.171f+p.y*.00107f+p.x*.00004f);
            void Line(float start,float stop,params Vector2[] knots)
            {
                var count=points.Count;
                const int steps=22;
                int total=steps*(knots.Length-1)/3;
                for(int i=0;i<=total;i++)
                {
                    int span=Min(i/steps, total/steps-1);
                    int a=span*3;
                    float f=(i-span*steps)/(float)steps,g=1-f;
                    Vector2 p=g*g*g*knots[a]+3*g*g*f*knots[a+1]+3*g*f*f*knots[a+2]+f*f*f*knots[a+3];
                    Vector2 tangent=(g*g*(knots[a+1]-knots[a])+2*g*f*(knots[a+2]-knots[a+1])+f*f*(knots[a+3]-knots[a+2])).normalized;
                    var normal=new Vector3(-tangent.y,0,tangent.x);
                    float u=i/(float)total;
                    float time=Lerp(start,stop,u);
                    float width=.0013f+.0031f*Abs(tangent.y-.29f*tangent.x);
                    if(start==0)width=.0026f;
                    width*=.24f+.76f*SmoothStep(0,1,Min(u,1-u)*14);
                    int v=points.Count;
                    var centre=AtNib(p);
                    keys.Add((time,centre));
                    points.Add(centre-normal*width);points.Add(centre+normal*width);
                    uv.Add(new Vector2(time,-1));uv.Add(new Vector2(time,1));
                    if(v>count)triangles.AddRange(new[]{v-2,v-1,v,v,v-1,v+1});
                }
            }
            Line(0,1,new(35,171),new(86,167),new(165,169),new(247,172));
            // Capital D, downstroke then bowl.
            Line(1.48f,1.87f,new(48,106),new(34,78),new(28,24),new(10,12));
            Line(1.98f,2.59f,new(4,76),new(3,109),new(109,134),new(96,74),
                new(86,22),new(20,2),new(4,17));
            // Joined e and a.
            Line(2.68f,3.29f,new(81,31),new(128,32),new(141,83),new(107,56),
                new(75,22),new(99,-10),new(142,41),
                new(184,91),new(189,40),new(153,17),
                new(125,0),new(128,39),new(166,60));
            Line(3.34f,3.54f,new(181,61),new(156,2),new(172,8),new(200,34));
            // The final d returns to a thin exit stroke.
            Line(3.58f,4.31f,new(231,49),new(231,79),new(192,51),new(190,21),
                new(188,1),new(222,16),new(251,104),
                new(243,80),new(221,27),new(225,18),
                new(228,6),new(251,26),new(270,34));
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            int cursor=0;
            Vector3 from=default;
            float startPitch=0,startYaw=0;
            Scene(4.83f,"Cell seventeen   ·   Matthias Grey",()=>{
                directing=true;
                voice.loop=false;
                from=lens.transform.localPosition;startPitch=pitch;startYaw=yaw;
                nib.gameObject.SetActive(true);Sound("Pen",.98f);
            },t=>{
                float ease=SmoothStep(0,1,t/1.3f);
                voice.volume=1-SmoothStep(0,1,t/.46f);
                if(t>=.46f && voice.isPlaying)voice.Stop();
                // Keep the writing legible even if the player stepped away.
                Look(Vector3.Lerp(from,new Vector3(.079f,1.516f,pageAt.z-.589f),ease),
                    pageAt+new Vector3(.116f,0,-.022f));
                yaw=LerpAngle(startYaw,yaw,ease);pitch=LerpAngle(startPitch,pitch,ease);Pose();
                wet.SetFloat("_Written",t);
                while(cursor<keys.Count-2 && keys[cursor+1].t<t)cursor++;
                var (ta,a)=keys[cursor];
                var (tb,b)=keys[cursor+1];
                float part=InverseLerp(ta,tb,t);
                float up=tb-ta>.04f?Sin(part*PI)*Min(.049f,(tb-ta)*.16f):0;
                float lift=SmoothStep(0,1,InverseLerp(4.31f,4.83f,t));
                nib.localPosition=Vector3.Lerp(a,b,part)+Vector3.up*up+new Vector3(.16f,.14f,.12f)*lift;
                nib.localRotation=Quaternion.Euler(3*Sin(t*12),0,-5*Sin(t*9));
                nib.localScale=Vector3.one*(1-lift*lift);
                if(t>=4.31f)caption.text="Dead.";
            });
        }
    }
}
