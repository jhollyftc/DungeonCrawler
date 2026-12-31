using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class RegisterOffice
    {
        // Albedo only. All relief and highlights come from the dungeon lights.
        Texture2D Surface(bool pages)
        {
            const int w=256,h=128;
            var tex=Hold(new Texture2D(w,h,TextureFormat.RGBA32,true)
                {name=pages?"Vellum edges":"Worn pigment",filterMode=FilterMode.Trilinear,anisoLevel=4});
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float grain=PerlinNoise(.04f*x,.061f*y)*.19f+PerlinNoise(.31f*x,.31f*y)*.10f;
                float value=.79f+grain;
                if(pages)
                {
                    float line=y+PerlinNoise(x*.023f,y*.075f)*2.5f;
                    value*=.79f+.1f*Sin(line*1.23f)+.08f*Cos(line*3.07f);
                    value*=Lerp(.52f,1,Clamp01(Min(y,h-1-y)/13f));
                }
                pixels[x+w*y]=new Color(value,value,pages?value*.92f:value);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }

        internal Material Nib=>gilt;
        internal Material Shaft=>cream;
        internal Material Feather=>iron;
        internal Material Barbs=>brown;
        internal Transform WorkingDesk=>kept;

        internal void BindingEdges(Transform binding,float top,float width,float depth)
        {
            const float bottom=-.053f;
            Form(binding,brown,new(0,-.069f,0),new(.939f,.032f,.571f));
            Form(binding,oxblood,new(0,(bottom+top)*.5f,0),new(.027f,top-bottom-.0003f,depth+.002f));
            foreach(int side in new[]{-1,1})
            {
                foreach(int end in new[]{-1,1})
                    Form(binding,gilt,new(side*.44f,-.057f,end*.261f),new(.056f,.023f,.047f));
                // One mesh per stack. Each horizontal band follows a slightly
                // different fore-edge, finishing flush with the printed plate.
                const int rows=28,segments=12,stride=segments+1,strip=stride*(rows+1);
                var v=new Vector3[4*strip];
                var uv=new Vector2[v.Length];
                var tri=new int[4*rows*segments*6];
                int k=0;
                float lo=side<0?-width*.5f:.008f,hi=side<0?-.008f:width*.5f;
                for(int y=0;y<=rows;y++)
                {
                    float f=y/(float)rows;
                    float inset=(.0023f+.0013f*Sin(y*7.3f+side)+.002f*Sin(PI*f))*Clamp01((rows-y)*.5f);
                    float z=depth*.5f-inset;
                    var corners=new Vector2[]{new(lo+inset,-z),new(hi-inset,-z),new(hi-inset,z),new(lo+inset,z)};
                    for(int face=0;face<4;face++)for(int j=0;j<=segments;j++)
                    {
                        int i=strip*face+y*stride+j;
                        float u=j/(float)segments;
                        var p=Vector2.Lerp(corners[face],corners[(face+1)%4],u);
                        float ripple=.0016f*Sin(f*PI)*Sin(23*p.x+11*p.y+f*4);
                        v[i]=new(p.x,Lerp(bottom,top,f)+ripple,p.y);
                        uv[i]=new(u,f);
                        if(y==rows || j==segments)continue;
                        tri[k++]=i;tri[k++]=i+stride;tri[k++]=i+1;
                        tri[k++]=i+1;tri[k++]=i+stride;tri[k++]=i+stride+1;
                    }
                }
                var stack=Node("Bound signatures",Vector3.zero,binding);
                var mesh=Hold(new Mesh{name="Deckled vellum",vertices=v,uv=uv,triangles=tri});
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                stack.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                stack.gameObject.AddComponent<MeshRenderer>().sharedMaterial=edges;
            }
        }
    }
}
