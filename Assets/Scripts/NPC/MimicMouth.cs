using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Built once on waking. Two rigid dental arches follow the existing shell and
    // hinge. The tongue is a deforming chain of elliptical rings in jaw space.
    internal sealed class MimicMouth : MonoBehaviour
    {
        const int Rings=45, Sides=24;
        readonly Vector3[] skin=new Vector3[Rings*Sides], spine=new Vector3[Rings];
        readonly List<Mesh> meshes=new();
        readonly List<Material> paints=new();
        Mesh tongue;
        internal float wear;
        // Only remove side fangs. The front row carries the saliva anchors.
        readonly Mesh[] arches=new Mesh[2];
        // All mimics use the same dental topology. Never read back triangles during combat.
        static readonly int[][] ivory=new int[2][];
        static readonly List<int> keptTeeth=new();
        internal void Crack(int stage)
        {
            for(int jaw=0;jaw<arches.Length;jaw++)
            {
                var mesh=arches[jaw];
                if(!mesh)continue;
                var src=ivory[jaw];
                const int tooth=10*10*6;
                int front=src.Length-10*tooth;
                keptTeeth.Clear();
                for(int i=0;i<src.Length;i++)
                {
                    int fang=(i-front)/tooth;
                    if(i>=front && stage>=2 && (fang==jaw*5 || (stage>=3 && fang==6-jaw*5) ||
                        (stage>=4 && fang==jaw*5+2)))continue;
                    keptTeeth.Add(src[i]);
                }
                mesh.SetTriangles(keptTeeth,0,false);
            }
        }
        MimicSaliva saliva;
        Transform upper;
        readonly List<Renderer> mouthSurfaces=new();
        bool exposed=true;
        Texture2D grain;
        // Fine mottling plus lengthwise striations. The root darkens where
        // each fang meets the gums and where the tongue enters the throat.
        static Texture2D Tissue()
        {
            const int n=128;
            var map=new Texture2D(n,n,TextureFormat.RGBA32,true,true);
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=x/(float)n,v=y/(float)n;
                float root=Mathf.SmoothStep(0,1,v*3);
                float veins=Mathf.PerlinNoise(u*36+Mathf.Sin(v*14)*.4f,v*6);
                float grain=Mathf.PerlinNoise(u*74,v*92);
                float value=Mathf.Clamp01(.34f+.35f*veins+.43f*grain);
                pixels[y*n+x]=new Color(value*(.52f+.48f*root),value*(.29f+.71f*root),value*(.26f+.74f*root));
            }
            map.SetPixels32(pixels);
            map.wrapModeV=TextureWrapMode.Clamp;
            map.Apply(true,true);
            return map;
        }
        Material Paint(Material source, Color tint, float sheen, Texture2D albedo=null)
        {
            var m=new Material(source);
            paints.Add(m);
            foreach(string key in new[]{"_BaseMap","_MainTex"})
                if(m.HasProperty(key))m.SetTexture(key,albedo ? albedo : grain);
            foreach(string key in new[]{"_BaseColor","_Color"})
                if(m.HasProperty(key))m.SetColor(key,tint);
            if(m.HasProperty("_OutlineWidth"))m.SetFloat("_OutlineWidth",.0013f);
            // Do not inherit the chest's plank normal and metal strap mask.
            if(m.HasProperty("_BumpScale"))m.SetFloat("_BumpScale",0);
            if(m.HasProperty("_MaskMap"))m.SetTexture("_MaskMap",Texture2D.blackTexture);
            if(m.HasProperty("_SpecPower"))m.SetFloat("_SpecPower",Mathf.Lerp(17,48,sheen));
            if(m.HasProperty("_SpecColor"))m.SetColor("_SpecColor",Color.white*(sheen*.56f));
            return m;
        }

        Mesh Surface(Transform parent,string label,Material mat,bool hideWhenClosed=true)
        {
            var go=new GameObject(label);
            go.transform.SetParent(parent,false);
            go.layer=gameObject.layer;
            var mesh=new Mesh{name=label};
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            if(hideWhenClosed)mouthSurfaces.Add(renderer);
            return mesh;
        }

        static void Stitch(List<int> faces,int first,int count,int sides)
        {
            for(int j=0;j<count-1;j++)
            for(int k=0;k<sides;k++)
            {
                int a=first+j*sides+k, b=first+j*sides+(k+1)%sides;
                faces.Add(a);faces.Add(b);faces.Add(a+sides);
                faces.Add(b);faces.Add(b+sides);faces.Add(a+sides);
            }
        }

        internal void Build(ChestHinge chest)
        {
            grain=Tissue();
            var wood=chest.GetComponent<MeshRenderer>().sharedMaterial;
            var bone=Paint(wood,new Color(1f,.94f,.83f),.43f,Resources.Load<Texture2D>("Mimic/Fangs"));
            var gum=Paint(wood,new Color(.43f,.117f,.094f),.7f);
            var maw=Paint(wood,new Color(.22f,.032f,.04f),.32f);
            var flesh=Paint(wood,new Color(.87f,.255f,.31f),.81f,Resources.Load<Texture2D>("Mimic/Tongue"));
            upper=new GameObject("Maxilla").transform;
            upper.SetParent(chest.lid,false);
            upper.rotation=transform.rotation;
            upper.localScale=Vector3.one*.01f;
            var fluid=new Material(Resources.Load<Shader>("Mimic/Saliva"));
            paints.Add(fluid);
            saliva=new MimicSaliva(transform,upper,Surface(transform,"Saliva",fluid,false));
            var verts=new List<Vector3>();
            var faces=new List<int>();
            var uv=new List<Vector2>();
            void Finish(Transform jaw,string label,Material paint)
            {
                var mesh=Surface(jaw,label,paint);
                if(paint==bone)
                {
                    int row=jaw==upper?1:0;
                    arches[row]=mesh;
                    ivory[row]??=faces.ToArray();
                    if(keptTeeth.Capacity<faces.Count)keptTeeth.Capacity=faces.Count;
                }
                mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();
                verts.Clear();faces.Clear();uv.Clear();
            }
            void Tube(Vector3 start,Vector3 end,Vector3 bow,float radius,bool fang=false,float flat=1)
            {
                const int n=10;
                int first=verts.Count;
                var axis=(end-start).normalized;
                var right=Vector3.Cross(Mathf.Abs(axis.y)>.8f?Vector3.forward:Vector3.up,axis).normalized;
                var up=Vector3.Cross(axis,right);
                for(int j=0;j<=n;j++)
                {
                    float t=j/(float)n;
                    var p=Vector3.Lerp(start,end,t)+bow*(4*t*(1-t));
                    float r=radius*(fang?Mathf.Pow(1-t,.68f):Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.45f));
                    for(int k=0;k<n;k++)
                    {
                        float a=k*(Mathf.PI*2/n);
                        uv.Add(new Vector2(k/(float)n+(fang ? first*.00173f : 0),fang?t:.3f+.65f*t));
                        verts.Add(p+r*(right*Mathf.Cos(a)+up*(Mathf.Sin(a)*flat)));
                    }
                }
                Stitch(faces,first,n+1,n);
            }
            foreach(bool top in new[]{false,true})
            {
                Transform jaw=top?upper:transform;
                float sign=top?-1:1;
                Vector3 P(float x,float y,float z)=>new Vector3(x,(top?0:.445f)+sign*y,z+(top?.246f:0));
                Tube(P(-.39f,-.038f,.012f),P(.39f,-.038f,.012f),Vector3.zero,.276f,false,.42f);
                Finish(jaw,"Palate",maw);
                Tube(P(-.41f,.006f,.24f),P(.41f,.006f,.24f),Vector3.forward*.019f,.055f);
                for(int s=-1;s<=1;s+=2)
                    Tube(P(s*.352f,0,-.23f),P(s*.352f,0,.285f),Vector3.right*s*.009f,.047f);
                for(int i=-4;i<=4;i++)
                    Tube(P(i*.078f,-.01f,-.19f),P(i*.078f,.001f,.22f),Vector3.up*sign*.023f,.046f,false,.58f);
                for(int i=-5;i<=5;i++)
                {
                    float x=i*.067f;
                    Tube(P(x,-.011f,.248f-x*x*.16f),P(x,.063f,.248f-x*x*.16f),Vector3.zero,.043f);
                }
                Finish(jaw,"Gums and ridges",gum);
                for(int i=-5;i<=5;i++)
                {
                    int d=Mathf.Abs(i);
                    if(!top && d<2)continue;
                    float x=i*.067f,z=.256f-x*x*.17f;
                    bool longTooth=d==3 || d==5;
                    float length=(longTooth?.175f:.096f+.018f*Mathf.Cos(i*4))*(top?1:.74f);
                    var root=P(x,.018f,z);
                    var tip=P(x*.88f,length,z-.047f);
                    var curve=Vector3.forward*.035f;
                    Tube(root,tip,curve,longTooth?.041f:.031f,true);
                    const float u=.92f;
                    saliva.Anchor(top,i,Vector3.Lerp(root,tip,u)+curve*(4*u*(1-u)));
                }
                for(int s=-1;s<=1;s+=2)
                for(int i=0;i<5;i++)
                {
                    float z=.17f-i*.066f;
                    Tube(P(s*.352f,.018f,z),P(s*.302f,.121f-i*.014f,z-.018f),Vector3.right*s*.026f,.032f,true);
                }
                Finish(jaw,"Hooked ivory",bone);
            }
            tongue=Surface(transform,"Tongue",flesh);
            tongue.MarkDynamic();
            Stitch(faces,0,Rings,Sides);
            for(int i=0;i<Rings;i++)
            for(int j=0;j<Sides;j++)uv.Add(new Vector2(j/(float)Sides+(j>=Sides*3/4 ? -1 : 0),Mathf.Lerp(.006f,.994f,i/(Rings-1f))));
            tongue.vertices=skin;
            tongue.SetUVs(0,uv);
            tongue.SetTriangles(faces,0);
        }

        internal void Pose(float time,float reach,float lash,float bounce,float distance,float gape,float ground)
        {
            // The teeth must stay behind the wood during the initial closed crouch.
            if(exposed != (gape>8))
            {
                exposed=gape>8;
                foreach(var surface in mouthSurfaces)surface.enabled=exposed;
            }
            for(int i=0;i<Rings;i++)
            {
                float u=i/(Rings-1f), wave=time*7-u*5;
                float drop=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,1,u));
                spine[i]=new Vector3(.085f*u*Mathf.Sin(wave)*(1-lash),
                    .45f+reach*(.155f*Mathf.Sin(u*3.14f)+drop*(-.31f-.12f*wear*(1-lash)+.09f*Mathf.Cos(wave)+bounce*.1f)+lash*u*u*.56f),
                    -.16f+u*(.27f+reach*(.59f+lash*Mathf.Clamp(distance-1.04f,-.44f,1.18f)))-.12f*drop*(1-lash));
            }
            for(int i=0;i<Rings;i++)
            {
                float u=i/(Rings-1f);
                var axis=(spine[Mathf.Min(i+1,Rings-1)]-spine[Mathf.Max(i-1,0)]).normalized;
                var side=Vector3.Cross(Vector3.up,axis).normalized;
                var normal=Vector3.Cross(axis,side);
                float width=reach*.126f*Mathf.Pow(1-u,.42f)*(1-.22f*lash);
                for(int k=0;k<Sides;k++)
                {
                    float a=k*(2*Mathf.PI/Sides), h=Mathf.Sin(a);
                    float fold=Mathf.Sin(1.82f*i+2.4f*Mathf.Abs(Mathf.Cos(a)));
                    h*=1+.049f*fold;
                    if(k==Sides/4)h-=.27f;
                    else if(Mathf.Abs(k-Sides/4)==1)h+=.07f;
                    skin[i*Sides+k]=spine[i]+width*(side*Mathf.Cos(a)+normal*h*.66f);
                }
            }
            tongue.vertices=skin;
            tongue.RecalculateNormals();
            tongue.RecalculateBounds();
            saliva.Pose(time,gape,spine[Rings-1],reach,lash,ground);
        }

        void OnDestroy()
        {
            if(grain)Destroy(grain);
            if(upper)Destroy(upper.gameObject);
            foreach(var mesh in meshes)Destroy(mesh);
            foreach(var m in paints)Destroy(m);
        }
    }
}
