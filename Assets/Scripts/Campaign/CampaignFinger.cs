using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        internal Mesh Finger { get; private set; }
        internal Material Ivory { get; private set; }

        // Same pivot as the steel pick. Split shaft at the end of the last joint.
        void BuildFinger()
        {
            Ivory = new Material(Resources.Load<Shader>("RecallCrystal"));
            finishes.Add(Ivory);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            void Ring(float x,float y,float radius,bool first=false)
            {
                int n = vertices.Count;
                for (int i=0;i<10;i++)
                {
                    float a = i*Mathf.PI*.2f;
                    float r = radius*(1+.14f*Mathf.Cos(3*a+x*21));
                    vertices.Add(new Vector3(x,.025f+y+r*Mathf.Cos(a),.025f+.87f*r*Mathf.Sin(a)));
                    float shade = (.77f+.18f*Mathf.Cos(a)+.05f*Mathf.Sin(i*7+x*80))*(radius<.006f?.65f:1);
                    colors.Add(new Color(.65f,.535f,.39f)*shade);
                    if (first) continue;
                    int k=n+i, l=n+(i+1)%10;
                    indices.Add(k-10); indices.Add(l-10); indices.Add(k);
                    indices.Add(k); indices.Add(l-10); indices.Add(l);
                }
            }
            Ring(-.128f,0,0,true);
            Ring(-.125f,0,.02f);
            Ring(-.111f,0,.027f);
            Ring(-.094f,0,.024f);
            Ring(-.071f,-.005f,.015f);
            Ring(-.027f,-.008f,.012f);
            Ring(.014f,-.005f,.015f);
            Ring(.034f,0,.022f);
            Ring(.044f,0,.019f);
            Ring(.049f,0,.004f);
            Ring(.055f,0,.018f);
            Ring(.066f,0,.02f);
            Ring(.082f,-.002f,.014f);
            Ring(.121f,-.003f,.009f);
            Ring(.15f,.001f,.006f);
            Ring(.168f,.011f,0);
            Finger = new Mesh { name="Prisoner's finger" };
            Finger.SetVertices(vertices);
            Finger.SetColors(colors);
            Finger.SetTriangles(indices,0);
            Finger.RecalculateNormals();
            remains.Add(Finger);
        }
    }
}
