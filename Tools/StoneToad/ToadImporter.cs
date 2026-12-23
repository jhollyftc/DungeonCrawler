#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;
namespace DungeonGen
{
    public static class ToadImporter
    {
        const string Art="Assets/Art/Characters/StoneToad/";
        static T Store<T>(T asset,string path) where T: Object
        {
            var old=AssetDatabase.LoadAssetAtPath<T>(Art+path);
            if(!old){AssetDatabase.CreateAsset(asset,Art+path);return asset;}
            EditorUtility.CopySerialized(asset,old);
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(asset);
            return old;
        }

        [MenuItem("Tools/Bake Stone Toad")]
        public static void Bake()
        {
            using var r=new BinaryReader(File.OpenRead("Tools/StoneToad/Skin.bytes"));
            int count=r.ReadInt32(),n=r.ReadInt32(),m=r.ReadInt32();
            Vector3 Read()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            var root=new GameObject("StoneToad");
            try
            {
                var bones=new Transform[count];
                var bind=new Matrix4x4[count];
                for(int i=0;i<count;i++){
                    var b=bones[i]=new GameObject(r.ReadString()).transform;
                    int parent=r.ReadInt32();
                    b.SetParent(parent<0?root.transform:bones[parent],false);
                    b.position=Read();
                    bind[i]=b.worldToLocalMatrix;
                }
                var p=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];var weights=new BoneWeight[n];
                for(int i=0;i<n;i++){
                    p[i]=Read();normals[i]=Read();uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                    weights[i]=new BoneWeight{
                        boneIndex0=(int)r.ReadSingle(),boneIndex1=(int)r.ReadSingle(),boneIndex2=(int)r.ReadSingle(),boneIndex3=(int)r.ReadSingle(),
                        weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()};
                }
                var indices=new int[m];
                for(int i=0;i<m;i++)indices[i]=r.ReadInt32();
                var mesh=new Mesh{name="Stone Toad",vertices=p,normals=normals,uv=uv,bindposes=bind,boneWeights=weights,triangles=indices};
                var lining=new int[r.ReadInt32()];
                for(int i=0;i<lining.Length;i++)lining[i]=r.ReadInt32();
                var eyes=new int[r.ReadInt32()];
                for(int i=0;i<eyes.Length;i++)eyes[i]=r.ReadInt32();
                mesh.subMeshCount=3;
                mesh.SetTriangles(eyes,2);
                mesh.SetTriangles(lining,1);
                mesh.RecalculateTangents();mesh.RecalculateBounds();
                var mat=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/StoneSpider/StoneShell.mat")){name="Toad Hide"};
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Hide.jpg");
                mat.SetTexture("_BaseMap",tex);mat.SetTexture("_MainTex",tex);
                mat.SetColor("_BaseColor",new Color(1.12f,1.15f,.96f));
                mat.SetFloat("_OutlineWidth",.0035f);
                var skin=root.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=Store(mesh,"Toad.asset");
                var flesh=new Material(mat){name="Palate"};
                var tissue=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Mimic/Tongue.png");
                flesh.SetTexture("_BaseMap",tissue);flesh.SetTexture("_MainTex",tissue);
                flesh.SetColor("_BaseColor",new Color(.46f,.075f,.11f));
                flesh.SetFloat("_OutlineWidth",0);
                var tongue=new Material(flesh){name="Tongue"};
                tongue.SetColor("_BaseColor",new Color(1.12f,.36f,.39f));
                tongue.SetFloat("_OutlineWidth",.0018f);
                Store(tongue,"Tongue.mat");
                var amber=new Material(mat){name="River Amber"};
                var iris=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Amber.png");
                amber.SetTexture("_BaseMap",iris);amber.SetTexture("_MainTex",iris);
                amber.SetColor("_BaseColor",new Color(1.55f,1.55f,1.35f));
                amber.SetFloat("_OutlineWidth",0);
                amber.SetFloat("_SpecPower",36);
                amber.SetFloat("_Smoothness",.91f);
                skin.sharedMaterials=new[]{Store(mat,"Hide.mat"),Store(flesh,"Palate.mat"),Store(amber,"Amber.mat")};
                var tip=new GameObject("Tongue");
                tip.transform.SetParent(root.transform,false);
                tip.AddComponent<MeshFilter>();
                tip.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"Tongue.mat");
                skin.bones=bones;skin.rootBone=bones[0];skin.quality=SkinQuality.Bone4;
                skin.localBounds=new Bounds(Vector3.zero,Vector3.one*1.9f);
                PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/StoneToad/StoneToad.prefab");
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
#endif
