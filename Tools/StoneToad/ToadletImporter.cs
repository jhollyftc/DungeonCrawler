#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
namespace DungeonGen
{
    public static class ToadletImporter
    {
        [MenuItem("Tools/Bake Cavern Toadlet")]
        public static void Bake()=>BakeRig(false);

        [MenuItem("Tools/Bake Swimming Stone Toad")]
        public static void BakeAdult()=>BakeRig(true);

        static void BakeRig(bool adult)
        {
            const string folder="Assets/Resources/StoneToad/";
            string asset=adult?"StoneToad":"Toadlet";
            string path="Assets/Art/Characters/StoneToad/"+(adult?"Toad":"Toadlet")+".asset";
            using var r=new BinaryReader(File.OpenRead(adult?"Logs/StoneToadSwimmer.bytes":"Logs/ToadletSwimmer.bytes"));
            int count=r.ReadInt32(),n=r.ReadInt32();
            Vector3 Read()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            var model=new GameObject(asset);
            try{
                var skin=model.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMaterials=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"StoneToad.prefab")
                    .GetComponent<SkinnedMeshRenderer>().sharedMaterials;
                if(adult){
                    var tongue=new GameObject("Tongue");
                    tongue.transform.SetParent(model.transform,false);
                    tongue.AddComponent<MeshFilter>();
                    tongue.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(
                        "Assets/Art/Characters/StoneToad/Tongue.mat");
                }
                var bones=new Transform[count];
                var bind=new Matrix4x4[count];
                for(int i=0;i<count;i++){
                    var b=bones[i]=new GameObject(r.ReadString()).transform;
                    int parent=r.ReadInt32();
                    b.SetParent(parent<0?model.transform:bones[parent],false);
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
                var mesh=new Mesh{name=asset,vertices=p,normals=normals,uv=uv,bindposes=bind,
                    boneWeights=weights,subMeshCount=3};
                for(int i=0;i<3;i++){
                    var tris=new int[r.ReadInt32()];
                    for(int k=0;k<tris.Length;k++)tris[k]=r.ReadInt32();
                    mesh.SetTriangles(tris,i);
                }
                mesh.RecalculateBounds();mesh.RecalculateTangents();
                var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;}
                else AssetDatabase.CreateAsset(mesh,path);
                skin.sharedMesh=mesh;
                skin.bones=bones;
                skin.rootBone=bones[0];
                skin.quality=SkinQuality.Bone4;
                skin.localBounds=new Bounds(Vector3.back*.25f,Vector3.one*2.5f);
                PrefabUtility.SaveAsPrefabAsset(model,folder+asset+".prefab");
                AssetDatabase.SaveAssets();
            }finally{Object.DestroyImmediate(model);}
        }
    }
}
#endif
