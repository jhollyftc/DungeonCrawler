using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DungeonGen
{
    // One static batch of box proxies. The shader integrates only the visible
    // portion of each ellipsoid, including where steps and props cut through it.
    internal sealed class DungeonMist
    {
        static readonly int[] Faces = {
            0,2,1, 1,2,3, 4,5,6, 5,7,6,
            0,4,2, 2,4,6, 1,3,5, 3,7,5,
            0,1,4, 1,5,4, 2,6,3, 3,6,7
        };
        readonly Mesh mesh;
        readonly Material material;
        MeshRenderer renderer;
        static readonly int Strength = Shader.PropertyToID("_Strength");

        internal static Shader BankShader => Resources.Load<Shader>("DungeonMist");

        public DungeonMist(DungeonGenerator gen, RoomStyle style, float size, Vector3 origin, CampaignFog wing)
        {
            var shader = BankShader;
            if (!shader || !shader.isSupported) return;
            var positions = new List<Vector3>();
            var centers = new List<Vector3>();
            var radii = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            var random = new System.Random(gen.DecorSalt(12731));
            float Roll() => (float)random.NextDouble();
            void Bank(Vector3 center,Vector3 radius,Color tint,float opacity)
            {
                int start = positions.Count;
                tint.a = opacity;
                for (int i=0; i<8; i++)
                {
                    Vector3 sign = new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    positions.Add(center + Vector3.Scale(sign,radius));
                    centers.Add(center);
                    radii.Add(radius);
                    colors.Add(tint);
                }
                foreach (int i in Faces) indices.Add(start+i);
            }

            Vector3 Center(Vector3Int cell) => origin + (cell + new Vector3(.5f,0,.5f))*size;
            foreach (Room room in gen.Rooms)
            {
                Color tint = DungeonFogController.FogColorFor(style,room.Type);
                bool dry = room.Type == RoomType.Merchant || room.Type == RoomType.Kitchen ||
                           room.Type == RoomType.Pantry || room.Type == RoomType.Study;
                // Sample in grid order, so footprint hash-set order cannot change the mist.
                var bounds = room.Bounds;
                for (int x=bounds.xMin; x<bounds.xMax; x++)
                for (int z=bounds.zMin; z<bounds.zMax; z++)
                {
                    var cell = new Vector3Int(x,bounds.yMin,z);
                    if (!room.Contains(cell) || room.Holes.Contains(cell) || Roll() > (dry ? .065f:.21f)) continue;
                    Vector3 center = Center(cell) + new Vector3(Roll()-.5f,.07f,Roll()-.5f)*size;
                    var radius = new Vector3(.73f+Roll()*.65f,.14f+Roll()*.17f,.56f+Roll()*.5f)*size;
                    Bank(center,radius,tint,dry ? .44f:.78f);
                }
            }
            // Low fingers of air spill through thresholds in the direction of the corridor.
            foreach (var door in gen.Doors)
            {
                if (Roll() > .78f) continue;
                var tint = DungeonFogController.FogColorFor(style,gen.Rooms[door.RoomIndex].Type);
                var center = Center(door.HallwayCell) + (Vector3)door.Direction*size*.49f;
                var radius = door.Direction.x==0 ? new Vector3(.49f,.28f,1.05f) : new Vector3(1.05f,.28f,.49f);
                Bank(center+Vector3.up*size*.08f,radius*size,tint,.89f);
            }
            // Wider rooms get a thin ribbon across the center, below knee height.
            foreach (var room in gen.Rooms)
            {
                if (room.Bounds.size.x<5 || room.Bounds.size.z<5) continue;
                var cell=room.InteriorFloorCell;
                if (room.Holes.Contains(cell)) continue;
                var tint=DungeonFogController.FogColorFor(style,room.Type);
                Bank(Center(cell)+Vector3.up*size*.09f,new Vector3(1.65f,.16f,.83f)*size,tint,.53f);
            }
            var grid = gen.Grid;
            for (int y=0;y<grid.Height;y++)
            for (int z=0;z<grid.Depth;z++)
            for (int x=0;x<grid.Width;x++)
            {
                if (grid[x,y,z]!=CellType.Hallway) continue;
                var cell = new Vector3Int(x,y,z);
                bool damp = gen.IsChamberCell(cell);
                if (Roll() > (damp ? .36f:.095f)) continue;
                var tint = damp ? style.ChamberHue() : style.defaultFogTint;
                if (tint.maxColorComponent<=0) tint = RoomStyle.Hue(style.defaultTorchColor);
                Bank(Center(cell)+Vector3.up*.06f*size,new Vector3(.82f,.19f,.82f)*size,tint,.63f);
            }
            wing?.AddBanks(origin,Bank);
            if (positions.Count==0) return;
            material = new Material(shader) { name = "Dungeon mist" };
            mesh = new Mesh { name = "Dungeon mist banks" };
            if (positions.Count>65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetUVs(0,centers);
            mesh.SetUVs(1,radii);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
        }

        public void Draw(Camera camera,float strength,Transform parent)
        {
            if (!mesh) return;
            if (!renderer)
            {
                var go = new GameObject("Ground mist");
                go.transform.SetParent(parent,true);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.allowOcclusionWhenDynamic = false;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
            renderer.enabled = strength>0 && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                && data.requiresDepthTexture;
            material.SetFloat(Strength,strength);
        }

        public void Hide()
        {
            if (renderer) renderer.enabled = false;
        }

        public void Dispose()
        {
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }
    }
}
