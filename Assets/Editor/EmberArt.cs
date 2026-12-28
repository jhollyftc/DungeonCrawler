using UnityEditor;
using UnityEngine;
using System.IO;

namespace DungeonGen.Editor
{
    // Rebuild after running ArtSource/Embers/RigFireElemental.py.
    public static class EmberArt
    {
        const string Art = "Assets/Art/Embers/";
        const string Door = "Assets/Art/Models/";
        const string Iron = Door + "Textures/iron_jail_door_3d_model_basecolor.JPEG";

        static Texture2D Map(string path, Texture2D src, Color32[] pixels, bool srgb)
        {
            var t = new Texture2D(src.width, src.height, TextureFormat.RGB24, false, !srgb);
            t.SetPixels32(pixels);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 2048;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Decode the source without changing its import settings.
        static Texture2D Read(string path)
        {
            var src = new Texture2D(2,2,TextureFormat.RGB24,false,true);
            if (!src.LoadImage(File.ReadAllBytes(path))) throw new IOException(path);
            return src;
        }

        [MenuItem("Tools/Forgotten/Rebuild elemental art")]
        public static void Bake()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Art+"FireElemental.fbx");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            var src = Read(Art+"Basalt.jpg");
            var map = src.GetPixels32();
            for(int i=0; i<map.Length; ++i)
            {
                Color32 c=map[i];
                // Isolate orange seams and eyes. Leave the specular on the basalt cool.
                float heat = Mathf.InverseLerp(34,133,c.r-c.g) * Mathf.InverseLerp(6,46,c.g-c.b);
                float core = Mathf.InverseLerp(132,246,c.r);
                // Include the red, cooler edges around the molten core. Keep white-hot
                // emission confined to the brightest parts of the cracks.
                float edge = Mathf.InverseLerp(25,86,c.r-c.g) * Mathf.InverseLerp(59,157,c.r);
                map[i] = new Color(Mathf.Max(heat,.33f*edge), heat*(.58f+.42f*core), heat*core, 1);
            }
            // A soft ember fringe also survives on cameras with low bloom settings.
            // Limit the spill to warm rock so unrelated UV islands don't glow.
            var heatMap = new Texture2D(src.width,src.height,TextureFormat.RGBA32,true,true);
            heatMap.SetPixels32(map);
            heatMap.Apply();
            var rock = src.GetPixels32();
            for(int i=0; i<map.Length; ++i)
            {
                float u=(i%src.width+.5f)/src.width, v=(i/src.width+.5f)/src.height;
                float warmth=Mathf.InverseLerp(9,38,rock[i].r-rock[i].g);
                float halo=heatMap.GetPixelBilinear(u,v,3).r*warmth;
                map[i]=(Color)map[i]+new Color(.15f,.065f,0,0)*halo;
            }
            Object.DestroyImmediate(heatMap);
            var fissures=Map(Art+"Fissures.png",src,map,false);
            Object.DestroyImmediate(src);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"Obsidian.mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("Dungeon/ToonLit"));
                AssetDatabase.CreateAsset(mat,Art+"Obsidian.mat");
            }
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Basalt.jpg"));
            mat.SetTexture("_EmissionMap",fissures);
            mat.SetColor("_EmissionColor",new Color(16f,3.95f,.94f));
            mat.SetFloat("_FlickerAmount",.18f);
            mat.SetFloat("_FlickerSpeed",1.15f);
            mat.SetFloat("_OutlineWidth",.004f);
            mat.SetFloat("_RimAmount",.12f);
            mat.SetColor("_RimColor",new Color(.95f,.27f,.055f));
            mat.SetColor("_SpecColor",new Color(.32f,.24f,.21f));
            EditorUtility.SetDirty(mat);
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art+"FireElemental.fbx"));
            var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterial=mat;
            // The root is the chest. Include both reaching claws and the swinging tip.
            skin.localBounds = new Bounds(skin.rootBone.InverseTransformPoint(root.transform.position+Vector3.up),
                Vector3.one*2.9f/skin.rootBone.lossyScale.x);
            PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
            foreach(var b in skin.bones)Debug.Log("EMBER "+b.name+" "+b.position.ToString("F3"));
            Debug.Log("EMBER "+skin.bounds+" "+skin.transform.lossyScale+" "+skin.rootBone);
            PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/FireElemental.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Forgotten/Rebuild prison iron")]
        public static void Forge()
        {
            var src = Read(Iron);
            var paint = src.GetPixels32();
            int w = src.width;
            var metal = new Color32[paint.Length];
            for(int i=0; i<paint.Length; ++i)
            {
                float x=(i%w)*2048f/w, y=(i/w)*2048f/w;
                float flakes=Mathf.PerlinNoise(x*.12f,y*.12f);
                float grain=Mathf.PerlinNoise(x*.55f+.26f,y*.55f);
                float tarnish=Mathf.PerlinNoise(x*.041f,y*.037f);
                float streak=Mathf.PerlinNoise(x*.27f,y*.033f);
                Color iron=paint[i];
                float value=iron.grayscale;
                float oxide=Mathf.InverseLerp(.54f,.79f,.51f*tarnish+.23f*flakes+.26f*grain);
                float wear=Mathf.InverseLerp(.24f,.53f,value);
                float pits=Mathf.InverseLerp(.35f,.14f,grain*.6f+flakes*.4f);
                float forging=(flakes-.5f)*.31f+(streak-.5f)*.17f+(grain-.5f)*.23f;
                Color finish=Color.Lerp(new Color(.89f,.95f,1.04f),new Color(1.14f,.99f,.81f),wear);
                finish=Color.Lerp(finish,new Color(1.34f,.79f,.55f),oxide*(1-wear));
                paint[i]=iron*finish*(1.06f+forging-.34f*pits);
                metal[i]=new Color(0,.47f-.31f*wear+.22f*oxide+.23f*pits-forging,.51f-.36f*oxide,1);
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Door+"Materials/Material_PrisonDoor.mat");
            mat.SetTexture("_BaseMap",Map(Door+"Textures/CellIron.png",src,paint,true));
            mat.SetTexture("_MaskMap",Map(Door+"Textures/CellIronMask.png",src,metal,false));
            mat.SetColor("_SpecColor",new Color(.31f,.32f,.35f));
            mat.SetFloat("_SpecPower",46);
            EditorUtility.SetDirty(mat);
            Object.DestroyImmediate(src);
            AssetDatabase.SaveAssets();
            Debug.Log("EMBER iron baked");
        }

        public static void BuildBoth() { Bake(); Forge(); }
    }
}
