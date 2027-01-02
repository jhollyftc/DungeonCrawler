using System.Linq;
using UnityEditor;
using UnityEngine;

public static class GoblinArmorer
{
    const string Art="Assets/Art/Characters/Goblin/";
    const string Output="Assets/Resources/GoblinIron/";
    [MenuItem("Tools/Forgotten/Bake Goblin armor")]
    public static void Bake()
    {
        if(!AssetDatabase.IsValidFolder("Assets/Resources/GoblinIron"))
            AssetDatabase.CreateFolder("Assets/Resources","GoblinIron");
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Goblin_New_Prefab.prefab");
        var skin=source.GetComponentInChildren<SkinnedMeshRenderer>();
        var iron=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"GoblinIron.fbx");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Output+"Forged.mat");
        // Preserve Inspector settings when rebuilding meshes.
        bool initialize=!material;
        if(initialize)
        {
            material=new Material(Shader.Find("Dungeon/ToonLit"));
            AssetDatabase.CreateAsset(material,Output+"Forged.mat");
            material.SetFloat("_BumpScale",.85f);
            material.SetFloat("_OutlineWidth",.0035f);
            material.SetFloat("_SpecPower",24);
            material.SetColor("_SpecColor",new Color(.2f,.2f,.2f));
            EditorUtility.SetDirty(material);
        }
        var texture=(TextureImporter)AssetImporter.GetAtPath(Art+"GoblinIron.png");
        if(texture.textureCompression!=TextureImporterCompression.Uncompressed)
        {
            texture.textureCompression=TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
        }
        if(initialize)material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"GoblinIron.png"));
        foreach(var suffix in new[]{"Normal","Mask"})
        {
            var path=Art+"GoblinIron"+suffix+".png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            var normal=suffix=="Normal";
            var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            if(importer.textureType!=type || importer.sRGBTexture)
            {
                importer.textureType=type;
                importer.sRGBTexture=false;
                importer.SaveAndReimport();
            }
            if(initialize)material.SetTexture(normal?"_BumpMap":"_MaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        var parts=iron.GetComponentsInChildren<MeshFilter>();
        if(parts.Length!=9)throw new System.Exception("Expected nine armor joints");
        // Match the character import scale and transform from model space into
        // the original skin's bind space. No animation samples are baked in.
        var intoSkin=skin.transform.worldToLocalMatrix*source.transform.localToWorldMatrix*
            Matrix4x4.Scale(Vector3.one*((ModelImporter)AssetImporter.GetAtPath(Art+"Goblin_New.fbx")).globalScale);
        for(int tier=1;tier<=3;tier++)
        {
            var combines=new System.Collections.Generic.List<CombineInstance>();
            var weights=new System.Collections.Generic.List<BoneWeight>();
            foreach(var part in parts)
            {
                int minimum=part.name switch{"Head"=>3,"Spine2" or "Hips"=>2,_=>1};
                if(tier<minimum)continue;
                int index=System.Array.FindIndex(skin.bones,b=>b && b.name=="mixamorig:"+part.name);
                if(index<0 || part.sharedMesh.subMeshCount!=1)throw new System.Exception("Unexpected plate "+part.name);
                var matrix=intoSkin*part.transform.localToWorldMatrix;
                combines.Add(new CombineInstance{mesh=part.sharedMesh,transform=matrix});
                weights.AddRange(Enumerable.Repeat(new BoneWeight{boneIndex0=index,weight0=1},part.sharedMesh.vertexCount));
            }
            var path=Output+"Tier"+tier+".asset";
            var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!m){m=new Mesh();AssetDatabase.CreateAsset(m,path);}
            m.Clear();
            m.CombineMeshes(combines.ToArray(),true,true);
            m.RecalculateTangents();
            m.bindposes=skin.sharedMesh.bindposes;
            m.boneWeights=weights.ToArray();
            m.RecalculateBounds();
            Debug.Log($"Forged tier {tier} verts {m.vertexCount} center {m.bounds.center:F6} extents {m.bounds.extents:F6}");
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
    }
}
