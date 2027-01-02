using UnityEditor;
using UnityEngine;
public static class KoboldSpearImport
{
    public static void Run()
    {
        const string path="Assets/Art/Characters/Kobold/Spear/Spear";
        Texture2D Map(string suffix)
        {
            var file=path+suffix+".jpg";
            var importer=(TextureImporter)AssetImporter.GetAtPath(file);
            importer.textureType=suffix=="Normal"?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.sRGBTexture=suffix=="";
            importer.maxTextureSize=1024;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }
        var mat=new Material(Resources.Load<Material>("GoblinIron/Forged"));
        mat.name="Kobold Spear";
        mat.SetTexture("_BaseMap",Map(""));
        mat.SetTexture("_MaskMap",Map("Mask"));
        mat.SetTexture("_BumpMap",Map("Normal"));
        mat.SetFloat("_OutlineWidth",.003f);
        mat.SetColor("_SpecColor",new Color(.38f,.34f,.29f));
        AssetDatabase.CreateAsset(mat,path+".mat");
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(path+".fbx");
        var obj=Object.Instantiate(source);
        var renderer=obj.GetComponentInChildren<MeshRenderer>();
        renderer.sharedMaterial=mat;
        Debug.Log("Spear fit "+renderer.bounds.ToString("F4")+" shader "+mat.shader.name);
        if(Mathf.Abs(renderer.bounds.size.y-1.38f)>.02f || Mathf.Abs(renderer.bounds.max.y-.87f)>.02f)
            throw new System.Exception("Wrong scale or pivot");
        if(!AssetDatabase.IsValidFolder("Assets/Resources/Kobold"))
            AssetDatabase.CreateFolder("Assets/Resources","Kobold");
        PrefabUtility.SaveAsPrefabAsset(obj,"Assets/Resources/Kobold/KoboldSpear.prefab");
        Object.DestroyImmediate(obj);
        AssetDatabase.SaveAssets();
        DepthReviewBuild.Build();
    }
}