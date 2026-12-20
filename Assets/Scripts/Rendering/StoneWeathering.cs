using UnityEngine;

namespace DungeonGen
{
    // Shared by instanced and ordinary masonry. Samples lie on half-cell
    // intersections, so a wall, its floor and the next tile agree at the seam.
    public sealed class StoneWeathering : MonoBehaviour
    {
        static readonly int Field = Shader.PropertyToID("_StoneField");
        static readonly int Origin = Shader.PropertyToID("_StoneOrigin");
        static readonly int Scale = Shader.PropertyToID("_StoneScale");
        Texture3D volume;
        float density;

        public void Build(DungeonGenerator gen, float size, Transform sconces)
        {
            density=2f/size;
            var grid = gen.Grid;
            int w=2*grid.Width+1, h=2*grid.Height+1, d=2*grid.Depth+1;
            if (!SystemInfo.supports3DTextures || (long)w*h*d > 4000000 ||
                Mathf.Max(w,Mathf.Max(h,d)) > SystemInfo.maxTexture3DSize) return;
            var pixels = new Color32[w*h*d];
            int Index(int x,int y,int z) => x+w*(y+h*z);

            // Red accumulates at exposed floor edges. Green tracks damp areas,
            // including the wet perimeter of open pits. Alpha identifies floor level.
            bool Edge(Vector3Int c) => !grid.InBounds(c) || grid[c]==CellType.Empty;
            for (int y=0;y<grid.Height;y++)
            for (int z=0;z<grid.Depth;z++)
            for (int x=0;x<grid.Width;x++)
            {
                var kind=grid[x,y,z];
                if (kind!=CellType.Room && kind!=CellType.Hallway && kind!=CellType.Prison) continue;
                var c=new Vector3Int(x,y,z);
                var room=kind==CellType.Room ? gen.RoomAt(c) : null;
                if (room!=null && room.Bounds.yMin!=y) continue;
                bool wet=gen.IsChamberCell(c) || gen.PitAt(c)!=null;
                bool west=Edge(c+Vector3Int.left), east=Edge(c+Vector3Int.right);
                bool north=Edge(c+Vector3Int.forward), south=Edge(c+Vector3Int.back);
                for (int i=0;i<=2;i++)
                for (int j=0;j<=2;j++)
                {
                    int k=Index(x*2+i,y*2,z*2+j);
                    if ((i==0 && west) || (i==2 && east) || (j==0 && south) || (j==2 && north))
                        pixels[k].r=255;
                    if (wet) pixels[k].g=255;
                    pixels[k].a=255;
                }
            }

            // Blue is the smoke plume above each fixed light. Include lights
            // disabled by distance culling, never the moving player torch.
            if (sconces)
            foreach (var light in sconces.GetComponentsInChildren<Light>(true))
            {
                Vector3 p=(light.transform.position-transform.position)*(2f/size);
                int cx=Mathf.RoundToInt(p.x), cz=Mathf.RoundToInt(p.z);
                for(int y=Mathf.Max(0,Mathf.CeilToInt(p.y));y<h && y<p.y+2.6f;y++)
                for(int x=Mathf.Max(0,cx-1);x<=Mathf.Min(w-1,cx+1);x++)
                for(int z=Mathf.Max(0,cz-1);z<=Mathf.Min(d-1,cz+1);z++)
                {
                    float dist=(x-p.x)*(x-p.x)+(z-p.z)*(z-p.z);
                    float smoke=Mathf.Clamp01(1.3f-dist*1.35f)*Mathf.Clamp01(1.5f-(y-p.y)*.58f);
                    int k=Index(x,y,z);
                    pixels[k].b=(byte)Mathf.Max(pixels[k].b,Mathf.RoundToInt(smoke*255));
                }
            }
            volume=new Texture3D(w,h,d,TextureFormat.RGBA32,false) {
                name="Masonry exposure",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            volume.SetPixels32(pixels);
            volume.Apply(false,true);
            Bind();
        }

        void OnEnable() { if (volume) Bind(); }

        void Bind()
        {
            var p=transform.position;
            Shader.SetGlobalVector(Origin,new Vector4(p.x,p.y,p.z,density));
            Shader.SetGlobalVector(Scale,new Vector4(1f/volume.width,1f/volume.height,1f/volume.depth,1));
            Shader.SetGlobalTexture(Field,volume);
        }

        void OnDisable()
        {
            if (volume && Shader.GetGlobalTexture(Field)==volume)
            {
                Shader.SetGlobalVector(Scale,Vector4.zero);
                Shader.SetGlobalTexture(Field,null);
            }
        }

        void OnDestroy() { if (volume) Destroy(volume); }
    }
}