using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public static class ScoutRigBuilder
{
    const string Base="Assets/Art/Characters/Kobold/";
    const string Folder=Base+"Scout/";
    static T Save<T>(T fresh,string path) where T:Object
    {
        var old=AssetDatabase.LoadAssetAtPath<T>(Folder+path);
        if(!old){AssetDatabase.CreateAsset(fresh,Folder+path);return fresh;}
        EditorUtility.CopySerialized(fresh,old);
        EditorUtility.SetDirty(old);
        return old;
    }
    public static void Bake()
    {
        using var input=new BinaryReader(File.OpenRead("ArtSource/KoboldRemodel/Scout.bin"));
        Vector3 V()=>new(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
        string path=Base+"Kobold_Character.prefab";
        var actor=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var rig=actor.GetComponent<KoboldBodyLanguage>();
            var skin=rig.skin;
            var transforms=actor.GetComponentsInChildren<Transform>(true);
            var bones=new Transform[input.ReadInt32()];
            for(int i=0;i<bones.Length;i++)
            {
                string name=input.ReadString();
                int parent=input.ReadInt32();
                var bone=transforms.FirstOrDefault(x=>x.name==name);
                if(!bone)bone=new GameObject(name).transform;
                bone.SetParent(parent<0?actor.transform:bones[parent],false);
                bone.localRotation=Quaternion.identity;
                bone.localScale=Vector3.one;
                bone.position=actor.transform.TransformPoint(V());
                bones[i]=bone;
            }
            int n=input.ReadInt32();
            var verts=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];
            var weights=new BoneWeight[n];
            var shapes=new[]{new Vector3[n],new Vector3[n],new Vector3[n]};
            for(int i=0;i<n;i++)
            {
                verts[i]=V();normals[i]=V();uv[i]=new(input.ReadSingle(),input.ReadSingle());
                weights[i]=new BoneWeight{boneIndex0=input.ReadByte(),boneIndex1=input.ReadByte(),boneIndex2=input.ReadByte(),boneIndex3=input.ReadByte(),
                    weight0=input.ReadSingle(),weight1=input.ReadSingle(),weight2=input.ReadSingle(),weight3=input.ReadSingle()};
                foreach(var d in shapes)d[i]=V();
            }
            var mesh=new Mesh{name="Scout",vertices=verts,normals=normals,uv=uv,boneWeights=weights,
                bindposes=bones.Select(t=>t.worldToLocalMatrix*skin.transform.localToWorldMatrix).ToArray(),subMeshCount=6};
            var indices=Enumerable.Range(0,6).Select(_=>new List<int>()).ToArray();
            int count=input.ReadInt32();
            for(int i=0;i<count;i++){
                var list=indices[input.ReadInt32()];
                for(int k=0;k<3;k++)list.Add(input.ReadInt32());
            }
            for(int j=0;j<6;j++)mesh.SetTriangles(indices[j],j);
            mesh.RecalculateTangents();
            string[] names={"Blink","Brow","Snarl"};
            for(int j=0;j<3;j++)mesh.AddBlendShapeFrame(names[j],100,shapes[j],null,null);
            using(var hem=new BinaryReader(File.OpenRead("ArtSource/KoboldRemodel/Hem.bin")))
            {
                if(hem.ReadInt32()!=n)throw new InvalidDataException("Rebake the scout cloth with this mesh.");
                int points=hem.ReadInt32(),frames=hem.ReadInt32();
                int[] ids=Enumerable.Range(0,points).Select(_=>hem.ReadInt32()).ToArray();
                var delta=new Vector3[n];
                for(int frame=1;frame<=frames;frame++)
                {
                    foreach(int id in ids)delta[id]=new Vector3(hem.ReadSingle(),hem.ReadSingle(),hem.ReadSingle());
                    string name=frame<=32 ? $"Hem{3*frame:00}" : $"{(frame<=44?"Walk":frame<=56?"Run":"Retreat")}{(frame-33)%12:00}";
                    mesh.AddBlendShapeFrame(name,100,delta,null,null);
                }
            }
            skin.sharedMesh=Save(mesh,"Scout.asset");
            skin.bones=bones;
            skin.localBounds=new Bounds(Vector3.zero,Vector3.one*3.6f);
            Material Paint(string name, Color tint,bool mapped=false)
            {
                var mat=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Models/Textures/Kobold_material.mat")){name=name};
                mat.SetTexture("_BaseMap",mapped?AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+name+".png"):null);
                mat.SetTexture("_BumpMap",null);
                mat.SetColor("_BaseColor",tint);
                if(!mapped)mat.SetFloat("_OutlineWidth",0);
                return Save(mat,name+".mat");
            }
            skin.sharedMaterials=new[]{Paint("Body",Color.white,true),AssetDatabase.LoadAssetAtPath<Material>(Base+"Kobold_Eyes.mat"),
                Paint("Nape",Color.white,true),Paint("Gums",new Color(.25f,.06f,.08f)),Paint("Throat",new Color(.074f,.015f,.019f)),Paint("Tongue",new Color(.56f,.19f,.19f))};
            foreach(var other in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(other.name=="TailSkin"){other.enabled=false;other.sharedMesh=null;}
            PrefabUtility.SaveAsPrefabAsset(actor,path);
            AssetDatabase.SaveAssets();
        }
        finally{PrefabUtility.UnloadPrefabContents(actor);}
    }
    public static void BakeBuild(){Bake();DepthReviewBuild.Build();}
}
