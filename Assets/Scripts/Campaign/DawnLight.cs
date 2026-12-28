using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        void Sunlight(Vector3 offset)
        {
            var vertices=new List<Vector3>();
            var colors=new List<Color>();
            var uv=new List<Vector2>();
            var triangles=new List<int>();
            var rng=new System.Random(9238);
            float F()=> (float)rng.NextDouble();
            void Strip(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
            {
                int i=vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                for(int j=0;j<4;j++)colors.Add(color);
                uv.Add(new Vector2(-1,color.g>0?-1:0));uv.Add(new Vector2(1,color.g>0?-1:0));
                uv.Add(new Vector2(-1,1));uv.Add(new Vector2(1,1));
                triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
                triangles.Add(i+2);triangles.Add(i+1);triangles.Add(i+3);
            }
            Material Draw(string name,Material mat)
            {
                var mesh=new Mesh {name=name};
                mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
                var o=new GameObject(name);
                o.transform.SetParent(transform,false);
                o.transform.localPosition=offset;
                o.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                remains.Add(mesh);
                vertices.Clear();colors.Clear();triangles.Clear();uv.Clear();
                return mat;
            }
            var right=Vector3.right;
            var up=Vector3.up;
            var back=Vector3.back;
            var amber=new Color(1.7f,0,1);
            // The central gap is 34 mm. Run the shaft inside the real gap,
            // slightly behind the shallowest carving, so it occludes at an angle.
            Strip(new Vector3(-.028f,.008f,-.09f),new Vector3(.028f,.008f,-.09f),
                  new Vector3(-.028f,6.58f,-.09f),new Vector3(.028f,6.58f,-.09f),amber);
            for(int j=0;j<11;j++)
            {
                float h=1.4f+j*.47f;
                var p=up*h+back*.196f;
                var q=p+new Vector3(-2.08f,-5.18f,-9);
                Vector3 w=Quaternion.AngleAxis(32*j,Vector3.forward)*right;
                Strip(p-w*.055f,p+w*.055f,q-w*2.05f,q+w*2.05f,new Color(.273f,0,0));
            }
            for(int i=0;i<242;i++)
            {
                float t=F();
                var pt=new Vector3((F()-.5f)*(1+4*t)-1.66f*t,.24f+F()*(6-2*t),-.53f-7*t);
                float r=.004f+.011f*F();
                Strip(pt-r*(right+up),pt+r*(right-up),pt+r*(up-right),pt+r*(up+right),new Color(.45f+F(),1,0));
            }
            // A few copper beech leaves drift down the draft between the stones.
            for(int i=0;i<17;i++)
            {
                var p=new Vector3((F()-.5f)*1.7f,0,-.84f-F()*2.54f);
                var w=(.027f+.023f*F())*right;
                var h=up*(.042f+.031f*F());
                Strip(p-w-h,p+w-h,p-w+h,p+w+h,new Color(.52f+F()*.65f,1,1,F()));
            }
            finishes.Add(daybreak=Draw("A breath of daylight",new Material(Resources.Load<Shader>("Undercroft/Dawn"))));


            Lamp(offset+new Vector3(-.68f,.94f,-4.38f),new Color(1,.79f,.46f),3.8f,6);
            Lamp(offset+new Vector3(.74f,-.14f,-9.58f),Gold,3.5f,5.53f);
            var air=new GameObject("Beyond the stone").AddComponent<AudioSource>();
            air.transform.SetParent(transform,false);
            air.transform.localPosition=offset+new Vector3(0,1.43f,-.15f);
            air.playOnAwake=false;
            air.clip=Resources.Load<AudioClip>("Undercroft/Orchard");
            air.loop=true;
            air.spread=88;
            air.volume=.19f;
            air.rolloffMode=AudioRolloffMode.Linear;
            air.minDistance=1.7f;
            air.maxDistance=9.5f;
            air.spatialBlend=1;
            var pool=FindAnyObjectByType<TorchAudioPool>();
            if(pool)AudioBus.Route(air,pool.settings.mixerGroup);
            air.Play();
        }
    }
}
