using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    // A single vertex-coloured batch per moving piece. Alpha controls inlaid light.
    internal sealed class PrisonBronze : MonoBehaviour
    {
        static readonly Color32 Iron=new(88,76,69,0), Gold=new(190,135,68,0), Edge=new(241,195,98,0),
            Spark=new(243,140,48,230), Filigree=new(207,161,67,66);
        Mesh mesh;
        Material alloy;
        void OnDestroy()
        {
            if(mesh)Destroy(mesh);
            if(alloy)Destroy(alloy);
        }

        sealed class Smith
        {
            readonly List<Vector3> vertices=new();
            readonly List<int> tris=new();
            readonly List<Color32> colors=new();
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 tint)
            {
                int i=vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for(int j=0;j<4;j++)colors.Add(tint);
                tris.Add(i); tris.Add(i+1); tris.Add(i+2);
                tris.Add(i); tris.Add(i+2); tris.Add(i+3);
            }
            internal void Bar(Vector3 a,Vector3 b,float width,float height,Color32 color)
            {
                Vector3 axis=(b-a).normalized;
                Vector3 u=Vector3.Cross(Mathf.Abs(axis.y)>.95f?Vector3.forward:Vector3.up,axis).normalized;
                Vector3 v=Vector3.Cross(axis,u)*(height*.5f);
                u*=width*.5f;
                Quad(a-u+v,b-u+v,b+u+v,a+u+v,color);
                Quad(a+u-v,b+u-v,b-u-v,a-u-v,color);
                Quad(a+u+v,b+u+v,b+u-v,a+u-v,color);
                Quad(a-u-v,b-u-v,b-u+v,a-u+v,color);
                Quad(a-u-v,a-u+v,a+u+v,a+u-v,color);
                Quad(b+u-v,b+u+v,b-u+v,b-u-v,color);
            }
            internal void Ring(float radius,float y,float width,Color32 tint,int count=40)
            {
                Vector3 p=Vector3.up*y;
                for(int i=0;i<count;i++)Bar(p+Dir(i,count)*radius,p+Dir(i+1,count)*radius,width,.009f,tint);
            }
            // Hollow alternating links. Shared section edges avoid end caps.
            internal void Chain(Vector3 p,float height,bool pendant=false)
            {
                for(int link=0;link*.205f<height;link++)
                {
                    Vector3 v=pendant?Vector3.back:Vector3.up;
                    Vector3 u=pendant?(link%2==0?Vector3.right:Vector3.up):Dir(link,4);
                    Vector3 n=Vector3.Cross(u,v)*.016f;
                    Vector3 node=p+v*(link*.205f+.1f);
                    Vector3 Point(int i,float s)
                    {
                        float a=i*Mathf.PI*.25f;
                        return node+(.061f+s)*Mathf.Sin(a)*u+(.136f+s)*Mathf.Cos(a)*v;
                    }
                    for(int j=0;j<8;j++)
                    {
                        Vector3 a=Point(j,.016f),b=Point(j+1,.016f),c=Point(j+1,-.016f),d=Point(j,-.016f);
                        Quad(a+n,b+n,c+n,d+n,link%6==0?Gold:Iron);
                        Quad(d-n,c-n,b-n,a-n,Iron);
                        Quad(a-n,b-n,b+n,a+n,j==0?Gold:Iron);
                        Quad(d+n,c+n,c-n,d-n,Iron);
                    }
                }
            }
            internal PrisonBronze Finish(Transform parent,string title,Vector3 world)
            {
                var go=new GameObject(title);
                go.transform.SetParent(parent,false);
                go.transform.position=world;
                var part=go.AddComponent<PrisonBronze>();
                var mesh=part.mesh=new Mesh{name=title};
                if(vertices.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris,0);
                mesh.RecalculateNormals();
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.alloy=new Material(Resources.Load<Shader>("PrisonBronze"));
                part.alloy.SetFloat("_Tide",0);
                go.AddComponent<MeshRenderer>().sharedMaterial=part.alloy;
                part.enabled=false;
                return part;
            }
        }

        static Vector3 Dir(int i,int n)=>Quaternion.Euler(0,360f*i/n,0)*Vector3.forward;

        // Float the sigil just above the crowns of the sculpted cobbles.
        internal static Transform Mark(Transform parent,Vector3 center)
        {
            var s=new Smith();
            s.Ring(.82f,.023f,.028f,Filigree);
            s.Ring(.885f,.023f,.016f,Gold);
            s.Ring(.28f,.024f,.018f,Spark,8);
            for(int i=0;i<8;i++)
            {
                var d=Dir(i,8);
                Vector3 p=Vector3.up*.026f,side=Vector3.Cross(d,Vector3.up)*.114f;
                s.Bar(p+d*.31f,p+d*.57f+side,.018f,.01f,Filigree);
                s.Bar(p+d*.31f,p+d*.57f-side,.018f,.01f,Filigree);
                s.Bar(p+d*.57f+side,p+d*.77f,.018f,.01f,Gold);
                s.Bar(p+d*.57f-side,p+d*.77f,.018f,.01f,Gold);
                s.Bar(p+d*.82f,p+d*.94f,.036f,.01f,Spark);
            }
            return s.Finish(parent,"Warden’s mark",center+Vector3.up*.063f).transform;
        }

        internal static Transform Crown(Transform parent,int seals)
        {
            var s=new Smith();
            s.Ring(.343f,0,.026f,Gold);
            s.Ring(.319f,0,.01f,Filigree);
            s.Ring(.385f,0,.009f,Edge);
            for(int i=-8;i<=8;i++)
            {
                var d=Dir(i,24);
                float len=(i%2==0?.535f:.44f)+.071f*Mathf.Cos(i*.29f);
                s.Bar(d*.355f,d*len,.026f,.03f,Gold);
                if(i%2==0)s.Bar(d*len,d*(len+.039f),.021f,.02f,Spark);
            }
            for(int i=0;i<seals;i++)s.Chain(new Vector3(i==0?-.372f:.372f,0,0),.61f,true);
            return s.Finish(parent,"Iron aureole",parent.position).transform;
        }

        internal static Transform Shackle(Transform parent)
        {
            var s=new Smith();
            s.Ring(1,0,.037f,Spark);
            s.Ring(.927f,0,.017f,Filigree);
            s.Ring(.35f,0,.017f,Filigree,4);
            for(int i=0;i<16;i++)
            {
                var d=Dir(i,16);
                s.Bar(d*.811f,d*.962f,.033f,.014f,Filigree);
                if(i%2==0)s.Chain(d*.95f,1.16f);
            }
            return s.Finish(parent,"Sentence",parent.position).transform;
        }
    }
}