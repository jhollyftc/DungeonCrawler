using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        bool dressedPortal;

        // A 3m Wall_04 cut around the arch, with its own blocks turned into
        // voussoirs. Submesh 1 is the hallway's cobblestone_tiled broken off
        // in staggered courses. Both retain the original atlas UVs.
        void FitMasonry(Stonework kit)
        {
            if(kit==null || !kit.originalWall || !kit.originalFloor)return;
            var mesh=Resources.Load<Mesh>("CavernMasonry");
            if(!mesh)return;
            var frame=new GameObject("Cavern masonry");
            frame.transform.SetParent(transform,false);
            frame.transform.localPosition=new Vector3(0,3,-run);
            frame.AddComponent<MeshFilter>().sharedMesh=mesh;
            frame.AddComponent<MeshRenderer>().sharedMaterials=new[]{kit.originalWall,kit.originalFloor};
            // Set before carving starts. The worker only reads this flag.
            dressedPortal=true;
        }

        // Stitch the actual open boundary of the surface net to the arch.
        // Keep the floor level and tuck the outside lip under the adjacent kit.
        void LinePortal(List<Vector3> points,List<int> faces)
        {
            var rings=new Dictionary<int,int>();
            int Ring(int index){
                if(rings.TryGetValue(index,out int found))return found;
                var v=points[index];
                var dir=new Vector2(v.x,v.y-4.62f).normalized;
                float side=1.095f/Max(.001f,Abs(dir.x));
                float radius=dir.y>0?1.095f:Min(side,-1.62f/Min(-.001f,dir.y));
                var inner=new Vector3(dir.x*radius,4.62f+dir.y*radius,-run);
                // The outer edge overlaps the wall by a hand's breadth, even
                // along diagonals where a chord cuts across a square corner.
                float outside=Min(1.68f/Max(.001f,Abs(dir.x)),
                    dir.y>0?1.55f/dir.y:1.71f/Max(.001f,-dir.y));
                int start=points.Count;
                rings.Add(index,start);
                points.Add(inner+Vector3.forward*Lerp(-.05f,.29f,Clamp01((inner.y-3)*4)));
                // Recess the continuous stone backing behind the cut blocks.
                points.Add(inner-Vector3.forward*(dressedPortal ? .091f : .176f));
                points.Add(new Vector3(dir.x*outside,4.62f+dir.y*outside,-run+(dressedPortal ? .056f : -.126f)));
                return start;
            }
            void Stitch(int a,int b,int c,int d){
                faces.Add(a);faces.Add(b);faces.Add(c);
                faces.Add(a);faces.Add(c);faces.Add(d);
            }
            int count=faces.Count;
            for(int i=0;i<count;i+=3)
            for(int j=0;j<3;j++){
                int a=faces[i+j],b=faces[i+(j+1)%3];
                if(Abs(points[a].z+run)>.0001f||Abs(points[b].z+run)>.0001f)continue;
                int l=Ring(a),r=Ring(b);
                Stitch(b,a,l,r);
                Stitch(r,l,l+1,r+1);
                Stitch(r+1,l+1,l+2,r+2);
            }
        }

        // Chipped jambs, a partial vault, then courses giving way to bare rock.
        // Batch the stones together. Only the standing stonework needs collision.
        void Threshold(List<Vector3> verts,List<int> faces,List<int> solid,System.Random rng)
        {
            float Range(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            Vector3 At(float x,float y,float z)=>new(x,3+y,z-run);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int i=verts.Count;
                verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
                faces.Add(i);faces.Add(i+1);faces.Add(i+2);
                faces.Add(i);faces.Add(i+2);faces.Add(i+3);
            }

            var rings=new Vector3[32];
            void Stone(Vector3 center,Vector3 size,Quaternion turn,float taper=0)
            {
                var half=size*.5f;
                float bevel=Min(.038f,Min(half.x,Min(half.y,half.z))*.36f);
                for(int z=0;z<4;z++){
                    float end=z==0||z==3?bevel:0;
                    float depth=(z<2?-1:1)*(half.z-bevel+end);
                    for(int j=0;j<8;j++){
                        float sx=j<2||j>=6?1:-1, sy=j<4?1:-1;
                        float x=half.x-end-((j+1)%4<2?0:bevel);
                        float y=half.y-end-((j+1)%4<2?bevel:0);
                        x*=1+taper*sy;
                        rings[z*8+j]=center+turn*new Vector3(x*sx,y*sy,depth+Range(-.14f,.14f)*bevel);
                    }
                }
                for(int j=0;j<8;j++){
                    int k=(j+1)%8;
                    for(int offset=0;offset<24;offset+=8)
                        Quad(rings[offset+j],rings[offset+k],rings[offset+k+8],rings[offset+j+8]);
                }
                for(int j=1;j<7;j++){
                    int n=verts.Count;
                    verts.Add(rings[0]);verts.Add(rings[j+1]);verts.Add(rings[j]);
                    verts.Add(rings[24]);verts.Add(rings[24+j]);verts.Add(rings[24+j+1]);
                    for(int k=0;k<6;k++)faces.Add(n+k);
                }
            }

            int first=faces.Count;
            // Keep the inside of the vault solid. The exposed stone faces
            // project in front of this lining without narrowing the opening.
            float inset=dressedPortal ? .077f : 0;
            for(int side=-1;side<=1;side+=2){
                for(int j=0;j<4;j++)
                    Stone(At(side*(1.29f-inset),.184f+j*.367f,.06f+inset),new Vector3(Range(.4f,.49f)-inset,.36f,.66f-2*inset),
                        Quaternion.Euler(0,Range(-4,4),Range(-2,2)));
                Stone(At(side*(1.24f-inset*.5f),1.54f,.065f+inset),new Vector3(.51f-inset,.16f,.73f-2*inset),Quaternion.identity);
                for(int j=0;j<5;j++){
                    int courses=Max(0,RoundToInt(Range(4,6)-j*1.1f));
                    for(int row=0;row<courses;row++)
                        Stone(At(side*1.28f,.19f+row*.38f,.71f+j*.63f),
                            new Vector3(.39f,.37f,.62f),Quaternion.Euler(Range(-4,4),0,Range(-3,3)));
                }
            }
            for(int j=-5;j<=5;j++){
                float angle=j*PI/11;
                float r=j==0?1.14f:Range(1.14f,1.19f);
                Stone(At(Sin(angle)*r,1.62f+Cos(angle)*r,.06f+inset),
                    new Vector3(.329f,(j==0?.47f:.44f)-inset,Range(.56f,.73f)-2*inset),
                    Quaternion.Euler(0,0,-angle*Rad2Deg),.18f);
            }
            for(int i=first;i<faces.Count;i++)solid.Add(faces[i]);

            for(int row=dressedPortal?6:0;row<7;row++)
            for(int col=-2;col<=2;col++){
                if(row>1 && Range(0,7)<row)continue;
                Stone(At(col*.47f,-.041f,.21f+row*.43f),new Vector3(.458f,.135f,.42f),
                    Quaternion.Euler(Range(-2,2),Range(-row,row),Range(-2,2)));
            }
            for(int j=0;j<88;j++){
                float w=Range(.046f,.27f);
                Stone(At((j%2==0?1:-1)*Range(.79f,1.24f),w*.095f,Range(-.42f,Min(run+1,5))),
                    new Vector3(w,w*.66f,w*1.21f),Quaternion.Euler(Range(-35,35),Range(0,180),Range(-30,30)));
            }
        }
    }
}
