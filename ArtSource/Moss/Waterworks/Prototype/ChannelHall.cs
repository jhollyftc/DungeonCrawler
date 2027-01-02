using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // The wheel, both voices and the water have the same coordinates in
    // either era. Keep the flagstones, supports and sightlines fixed too.
    internal sealed class ChannelHall : MonoBehaviour
    {
        const float Roof = 6, Wall = 7.46f;
        readonly List<Rect> obstacles = new();
        Transform fittings, masonry, stores;
        Material glass, arcade, garden;
        Texture3D exposure;
        Light lantern;

        internal static ChannelHall Make(Transform stage, bool restored)
        {
            var room = new GameObject("Old waterworks").AddComponent<ChannelHall>();
            room.transform.SetParent(stage, false);
            room.masonry = Resources.Load<GameObject>("Memories/Furnishings").transform;
            room.fittings = Resources.Load<GameObject>("Memories/OfficeDetails").transform;
            room.stores = Resources.Load<GameObject>("Memories/ProvisionKit").transform;
            room.Vault();
            room.ChapelWall(restored);
            room.Works(restored);
            if (!restored) room.Overgrowth();
            room.Weathering(restored);
            foreach (var t in room.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
            return room;
        }

        Transform Set(string key, float x, float y, float z, float yaw = 0, float scale = 1)
        {
            var model = fittings.Find(key) ?? masonry.Find(key) ?? stores.Find(key);
            var t = Instantiate(model, transform, false);
            t.SetLocalPositionAndRotation(new(x,y,z), Quaternion.Euler(0,yaw,0));
            t.localScale *= scale;
            return t;
        }

        static Material Finish(string name)
        {
            var surface = new Material(Resources.Load<Shader>("Undercroft/Relief"));
            surface.SetTexture("_BaseMap", Resources.Load<Texture2D>("Undercroft/" + name));
            return surface;
        }

        Transform Artwork(string key, Material surface, Vector3 at, float yaw, float scale)
        {
            var t = Instantiate(Resources.Load<GameObject>("Undercroft/" + key), transform, false).transform;
            t.SetLocalPositionAndRotation(at, Quaternion.Euler(0,yaw,0));
            t.localScale *= scale;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = surface;
            return t;
        }

        void OnDestroy()
        {
            if (glass) Destroy(glass);
            if (arcade) Destroy(arcade);
            if (garden) Destroy(garden);
            if (exposure) Destroy(exposure);
        }

        // The remote stage has no generated dungeon grid. Give the same
        // dungeon shader a local damp profile, leaving the live grid intact.
        void Weathering(bool restored)
        {
            var block = new MaterialPropertyBlock();
            block.SetVector("_StoneScale", Vector4.zero);
            if (!restored && SystemInfo.supports3DTextures)
            {
                const int rows = 5, slices = 11;
                var field = new Color32[rows*slices];
                for (int z=0; z<slices; ++z)
                {
                    float damp = Clamp01(1-Abs(z-6)*.31f);
                    field[rows*z] = new Color(.16f+.65f*damp,damp,0,1);
                    field[rows*z+1] = new Color(.08f,damp*.43f,0,0);
                }
                exposure = new Texture3D(1,rows,slices,TextureFormat.RGBA32,false) {
                    name="Old high water mark", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
                };
                exposure.SetPixels32(field);
                exposure.Apply(false,true);
                var p = transform.position;
                block.SetTexture("_StoneField",exposure);
                block.SetVector("_StoneOrigin",new Vector4(p.x,p.y,p.z-7.5f,2f/3));
                block.SetVector("_StoneScale",new Vector4(1,1f/rows,1f/slices,1));
            }
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial && r.sharedMaterial.IsKeywordEnabled("_AGED_STONE")) r.SetPropertyBlock(block);
        }

        void Block(Transform prop)
        {
            var meshes = prop.GetComponentsInChildren<MeshRenderer>(true);
            var bounds = meshes[0].bounds;
            foreach (var m in meshes) bounds.Encapsulate(m.bounds);
            var min = transform.InverseTransformPoint(bounds.min);
            obstacles.Add(new Rect(min.x-.21f,min.z-.21f,bounds.size.x+.42f,bounds.size.z+.42f));
        }

        internal Vector3 Move(Vector3 from, Vector3 to)
        {
            to.x = Clamp(to.x,-7,7);
            to.z = Clamp(to.z,-7,-.22f);
            foreach (var block in obstacles)
            {
                if (block.Contains(new Vector2(to.x,from.z))) to.x = from.x;
                if (block.Contains(new Vector2(to.x,to.z))) to.z = from.z;
            }
            return to;
        }

        Light Pool(Vector3 p, Color colour, float strength, float reach)
        {
            var light = new GameObject("Reflected light").AddComponent<Light>();
            light.transform.SetParent(transform,false);
            light.transform.localPosition = p;
            light.type = LightType.Point;
            light.color = colour;
            light.intensity = strength;
            light.range = reach;
            light.cullingMask = 1 << 30;
            return light;
        }

        void Vault()
        {
            // Shorten only the two rows that meet the canal. The inset bed
            // catches the bottom of the opening through each lateral grate.
            // The paving includes extra stones beyond its 3 m grid spacing.
            const float paverLength = 3.141f;
            for (int i=-2; i<=2; ++i)
            {
                float x = 3*i;
                for (int j=-2; j<=2; ++j) Set("HallCeiling",x,Roof-.06f,3*j);
                Set("HallFloor",x,-.079f,-6);
                Set("HallFloor",x,-.079f,-3);
                Set("HallFloor",x,-.079f,-.53f).localScale = new(1,1,2.06f/paverLength);
                Set("HallFloor",x,-1.179f,1.55f);
                Set("HallFloor",x,-.079f,3.58f).localScale = new(1,1,1.96f/paverLength);
                Set("HallFloor",x,-.079f,6);
                // Retaining courses bridge the space between the undersides
                // of the deck stones and the waterline, even at grazing angles.
                Set("Stone",x,-3.03f,.33f);
                Set("Stone",x,-3.03f,2.77f,180);
                Set("Stone",x,3,Wall,180);
                Set("Stone",x,3,-Wall);
                Set("Stone",x,0,Wall,180);
                Set(i==0 ? "OakDoor" : "Stone",x,0,-Wall);
                Set("Stone",Wall,3,x,-90);
                Set("Stone",-Wall,3,x,90);
            }
            Set("Stone",0,0,-8.3f);

            // Low springing versions of the Chapel's stone ribs. Carry the
            // arch across the canal, leaving the Rose framed from the wheel.
            arcade = Finish("Arcade");
            arcade.SetFloat("_Stone",1);
            foreach (float z in new[]{-2.16f,3.84f})
            {
                var rib = Artwork("HighRib",arcade,new(0,2.89f,z),z<0?0:180,1);
                rib.localScale = Vector3.Scale(rib.localScale,new(1,.535f,1));
            }
            for (int s=-1; s<=1; s+=2)
            {
                float x = Wall*s, yaw = -90*s;
                Set("Stone",x,0,-6,yaw);
                Set("Stone",x,0,-3,yaw);
                Set("Stone",x,0,-.75f,yaw).localScale = new(.5f,1,1);
                Set("Bars",x,-.307f,1.5f,yaw);
                Set("Stone",x,0,3.75f,yaw).localScale = new(.5f,1,1);
                Set("Stone",x,0,6,yaw);
                Set("Stone",x,-3,1.5f,yaw);
                Set("Stone",s*8.65f,-.32f,1.5f,yaw);
                Pool(new(s*6.26f,.88f,1.55f),new(.26f,.59f,.8f),4.6f,5.1f);
                Block(Set("Column",4.5f*s,0,-2.16f));
                Set("Column",4.5f*s,0,3.84f);
                var rib = Artwork("AisleRib",arcade,new(4.5f*s,2.89f,.84f),yaw,1);
                rib.localScale = Vector3.Scale(rib.localScale,new(1,.635f,1));
                var corner = Set("Pier",s*6.96f,0,-6.96f,s*90);
                corner.localScale = new(1,2.02f,1);
                Block(corner);
                Set("Pier",s*6.96f,0,6.96f,s*90).localScale = new(1,2.02f,1);
            }
        }

        void ChapelWall(bool restored)
        {
            // The body of the window is only 25 cm thick. Bring the stone
            // forward inside the two pilasters so the rim beds into it.
            for (int i=0; i<2; ++i)
                Set("Stone",0,i*3,7.12f,180).localScale = new(1.62f,1,1);
            glass = new Material(Resources.Load<Material>("Undercroft/RoseWindow"));
            glass.SetFloat("_Mending",restored ? 1 : .12f);
            glass.SetFloat("_Vow",restored ? 1 : 0);
            Artwork("SanctuaryRose",glass,new(0,3.68f,6.86f),180,3.76f);
            Pool(new(0,3.82f,5.49f),restored ? new(.45f,.88f,1) : new(.34f,.54f,.75f),
                restored ? 9 : 3.65f,7.1f);
            // The neglected service bays sit on the far bank. Only the
            // light of the old shift returns when the machinery comes alive.
            for (int s=-1; s<=1; s+=2)
            {
                // Leave room for the outer riser and its brass collars.
                Set("Pier",s*2.45f,0,7.15f,180).localScale = new(1,2.02f,.87f);
                Set("Bars",s*4.50f,-.31f,6.55f,180);
                Set("Stone",s*4.50f,3,6.55f,180);
                for (int i=0; i<2; ++i)
                    Set("Stone",s*6.75f,i*3,6.55f,180).localScale = new(.5f,1,1);
                if (restored)
                {
                    Set("TallCandle",s*2.53f,.014f,6.15f);
                    Set("ShortCandle",s*2.28f,.014f,6.04f);
                    Pool(new(s*2.46f,.88f,5.78f),new(1,.52f,.2f),4.1f,4.52f);
                }
            }
        }

        void Works(bool restored)
        {
            // The flared bells and wheel project beyond their respective
            // pedestals at eye level. Leave elbow room at the controls.
            obstacles.Add(new Rect(-.75f,-.52f,1.5f,1));
            for (int side=-1; side<=1; side+=2)
                obstacles.Add(new Rect(side*2.25f-.51f,-.54f,1.02f,1));
            var honey = new Color(1,.56f,.22f);
            Set("Lantern",-3.06f,Roof-1.45f,-.68f,28);
            lantern = Pool(new(-2.97f,4.82f,-.62f),honey,9,7.4f);
            Pool(new(.1f,2.66f,-2.46f),restored ? new(1,.8f,.58f) : new(.46f,.65f,.85f),
                restored ? 5.6f : 3.25f,7.1f);
            Pool(new(2.03f,2.07f,-5.97f),new(.38f,.53f,.76f),3.45f,5.9f);
            Pool(new(-5.43f,2.02f,-4.76f),new(.37f,.53f,.72f),3.54f,5.4f);
            if (restored)
            {
                Set("Lantern",3.66f,Roof-1.45f,-4.28f,-25);
                Pool(new(3.66f,4.86f,-4.28f),honey,10.8f,7.8f);
            }
            Block(Set("WashStation",6.54f,0,-2.17f,-90));
            Block(Set("Cask",5.98f,.01f,-3.68f,24));
            Block(Set("Crate",-6.12f,.01f,-3.45f,-12,.9f));
            Block(Set("Cask",-6.41f,.01f,-2.27f,39));
            Block(Set("Cask",-5.93f,.01f,-1.31f,-9,.84f));
            Set("Crate",5.8f,.01f,3.87f,19);
            Set("Cask",6.14f,.01f,5.17f,-19);
            Set("Cask",-5.85f,.01f,5.27f,11);
        }

        void Overgrowth()
        {
            garden = Finish("Garden");
            // The foliage kit has ground pivots, even for the hanging ivy.
            void Hang(Vector3 anchor, float length)
            {
                var ivy = Artwork("Ivy",garden,anchor,180,length);
                float top = ivy.GetComponentInChildren<MeshRenderer>(true).bounds.max.y;
                ivy.position += Vector3.up*(transform.position.y+anchor.y-top);
            }
            for (int s=-1; s<=1; s+=2)
            {
                Hang(new(s*2.53f,6.02f,6.13f),s<0 ? 2.35f : 1.51f);
                Hang(new(s*4.38f,2.96f,3.1f),s<0 ? 1.84f : 2.47f);
                Set("Rubble",s*4.08f,.012f,-1.14f,21*s,.71f);
                Set("Rubble",s*3.17f,.012f,3.7f,86*s,1.1f);
                Set("Rubble",s*3.88f,.012f,-6.71f,52*s,1.22f);
                Set("Canopy",s*5.13f,5.48f,-4.17f,180,.79f);
                for (int i=0; i<6; ++i)
                {
                    var p = new Vector3((3.36f+.62f*i)*s,0,2.98f+.28f*Sin(i*4+s));
                    var tuft = Artwork(i%3==0 ? "Bracken" : "Sedge",garden,p,53*i*s,.66f+.34f*Cos(i+s));
                    tuft.position += Vector3.up*(transform.position.y-.037f-tuft.GetComponentInChildren<MeshRenderer>(true).bounds.min.y);
                }
            }
        }

        void LateUpdate()
        {
            float t = Time.unscaledTime;
            lantern.intensity = 9+.46f*Sin(11*t)+.29f*Cos(17*t);
        }
    }
}
