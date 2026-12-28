using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        // Bundle the ashlar, roots and undergrowth in one static mesh. The loose
        // voussoirs follow two circular arcs with distinct centres at each arch.
        void BuildVault()
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var faces = new List<int>();
            var rng = new System.Random(421);
            float Roll() => (float)rng.NextDouble();
            void Quad(int a,int b,int c,int d)
            {
                faces.Add(a); faces.Add(b); faces.Add(c);
                faces.Add(a); faces.Add(c); faces.Add(d);
            }
            void Tube(Vector3 a,Vector3 b,float ra,float rb, Color tint,int sides)
            {
                var direction = (b-a).normalized;
                var normal = Vector3.Cross(direction,Mathf.Abs(direction.y)>.97f ? Vector3.right:Vector3.up).normalized;
                int n = verts.Count;
                for (int i=0;i<sides;i++)
                {
                    var v=Quaternion.AngleAxis(360f*i/sides,direction)*normal;
                    verts.Add(a+v*ra); verts.Add(b+v*rb);
                    colors.Add(tint); colors.Add(tint);
                    int k=n+2*i, l=n+2*((i+1)%sides);
                    Quad(k,l,l+1,k+1);
                    if (i<2) continue;
                    faces.Add(n); faces.Add(k-2); faces.Add(k);
                    faces.Add(n+1); faces.Add(k+1); faces.Add(k-1);
                }
            }
            void Trail(Vector3 a, float length)
            {
                var b=a;
                var stem=new Color(.047f,.098f,.036f);
                for(int i=0;i<12;i++)
                {
                    var c=b+new Vector3(.064f*Mathf.Cos(i*.58f+a.z),-length/12,.036f*Mathf.Sin(i*.82f));
                    Tube(b,c,.014f,.011f,stem,4);
                    var tip = b+new Vector3((i%2==0?1:-1)*(.1f+.15f*Roll()),-.19f,-.03f);
                    var mid = (b+tip)*.5f;
                    var width=new Vector3(.034f,i%2==0?.057f:-.057f,.018f);
                    int n=verts.Count;
                    verts.Add(b); verts.Add(mid+width); verts.Add(tip); verts.Add(mid-width);
                    colors.Add(stem); colors.Add(stem*1.37f); colors.Add(stem*1.76f); colors.Add(stem*.81f);
                    Quad(n,n+1,n+2,n+3);
                    b=c;
                }
            }
            // The central iron drops run from ceiling bosses to the hanging lamps.
            var iron = new Color(.086f,.059f,.038f);
            for (int j=0;j<2;j++)
            {
                var seat = new Vector3(3,7.04f,52.5f+6*j);
                Tube(seat,seat+Vector3.up*5,.037f,.037f,iron,6);
                for(int k=0;k<20;k++)
                    Tube(seat+Vector3.up*(k*.25f),seat+Vector3.up*(k*.25f+.076f),.06f,.06f,iron,6);
            }

            var rose = new Vector3(3,7.14f,69.16f);
            for(int i=0;i<48;i++)
            {
                Vector3 Rim(float j) => Quaternion.AngleAxis(j*7.5f,Vector3.forward)*Vector3.up;
                var a=Rim(i);
                var b=Rim(i+1);
                var ashlar=new Color(.17f,.175f,.17f)*(.65f+.32f*Roll());
                var rim = rose+Vector3.forward*.46f;
                Tube(rim+a*3.35f,rim+b*3.35f,.46f,.46f,ashlar,8);
                Tube(rose+a*3.61f,rose+b*3.61f,.177f,.177f,ashlar,7);
                Tube(rose+a*3.48f,rose+b*3.48f,.06f,.06f,iron,7);
                if(i%4==0) Tube(rose+a*3.59f,rose+a*4.04f,.22f,.111f,ashlar,6);
            }

            for(int side=-1;side<=1;side+=2)
            for(int j=0;j<4;j++)
            {
                var p=new Vector3(3+4.5f*side,5.93f,49.5f+6*j);
                if(side==1 && j==2)continue;
                for (int t=0;t<4;t++)
                {
                    var baseAt=p+new Vector3(-side*(.23f+.46f*Roll()),.18f+Roll()*.09f,-.78f-.069f*Roll());
                    Trail(baseAt,1.1f+2.43f*Roll());
                }
            }
            for(int i=0;i<13;i++)
            {
                float x=2.67f*Roll()+.42f;
                Trail(new Vector3(x,9.45f+Roll()*.87f,68.72f),.69f+Roll()*1.84f);
            }
            // Fallen ochre leaves in the lee of the piers and stair buttresses.
            for(int i=0;i<248;i++)
            {
                bool stair=i<95;
                float side=i%2==0?1:-1;
                var p=stair?new Vector3(15+side*(.28f+Roll()*2.9f),3.064f,73.3f+3.7f*Roll()):
                    new Vector3(3+side*(.74f+Roll()*2.85f),.063f,48+12*Roll());
                var a=Quaternion.AngleAxis(Roll()*360,Vector3.up)*Vector3.right*(.052f+.067f*Roll());
                var w=Vector3.Cross(a,Vector3.up)*.41f;
                var b=p+Vector3.up*.022f;
                int n=verts.Count;
                verts.Add(p+a);verts.Add(b+w);verts.Add(b-a);verts.Add(p-w);
                var tint=Color.Lerp(new Color(.13f,.064f,.016f),new Color(.66f,.35f,.061f),Roll());
                colors.Add(tint*.36f);colors.Add(tint);colors.Add(tint*.41f);colors.Add(tint*.78f);
                Quad(n,n+1,n+2,n+3);
            }
            var mesh=new Mesh {name="Sanctuary ribs and growth"};
            // DungeonRendererCulling measures from the object's origin.
            var centre = new Vector3(3,5,58.5f);
            for (int i=0;i<verts.Count;i++) verts[i]-=centre;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateBounds();
            remains.Add(mesh);
            var vault=new GameObject(mesh.name);
            vault.transform.SetParent(transform,false);
            vault.transform.localPosition=centre;
            vault.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer = vault.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=stone;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
