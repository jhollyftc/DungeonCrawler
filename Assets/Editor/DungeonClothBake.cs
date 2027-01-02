using System.Linq;
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class DungeonClothBake
{
    public static void Build()
    {
        Bake();
        DepthReviewBuild.Build();
    }

    public static void Bake()
    {
        Append("Goblin","Assets/Art/Characters/Goblin/Goblin_Expressions.asset");
        AssetDatabase.SaveAssets();
    }

    static void Append(string kind,string path)
    {
        var original=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var mesh=UnityEngine.Object.Instantiate(original);
        mesh.name=original.name;
        using var input=new BinaryReader(File.OpenRead("ArtSource/DungeonCloth/"+kind+".bin"));
        if(input.ReadInt32()!=mesh.vertexCount)throw new InvalidDataException(path);
        int count=input.ReadInt32(),frames=input.ReadInt32();
        var ids=new int[count];
        for(int i=0;i<count;i++)ids[i]=input.ReadInt32();
        if(kind=="Goblin"){
            // Anchor the center panels to the pelvis instead of folding
            // them between opposing thigh rotations.
            var weights=mesh.boneWeights;
            var v=mesh.vertices;
            float height=mesh.bounds.size.z;
            foreach(int id in ids){
                Vector3 p=v[id]/height;
                float center=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.102f,.036f,Mathf.Abs(p.y)));
                float loose=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.39f,.28f,p.z));
                float amount=.71f*center*loose;
                if(amount<=0 || Mathf.Abs(p.x)<.1f)continue;
                var w=weights[id];
                int[] bone={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};
                float[] influence={w.weight0,w.weight1,w.weight2,w.weight3};
                int pelvis=Array.IndexOf(bone,0);
                if(pelvis<0){pelvis=3;bone[3]=0;}
                for(int k=0;k<4;k++)if(k!=pelvis)influence[k]*=1-amount;
                influence[pelvis]=0;
                influence[pelvis]=1-influence.Sum();
                Array.Sort(influence,bone);Array.Reverse(influence);Array.Reverse(bone);
                weights[id]=new BoneWeight{boneIndex0=bone[0],boneIndex1=bone[1],boneIndex2=bone[2],boneIndex3=bone[3],
                    weight0=influence[0],weight1=influence[1],weight2=influence[2],weight3=influence[3]};
            }
            mesh.boneWeights=weights;
        }
        var deltas=new Vector3[mesh.vertexCount];
        for(int k=0;k<frames;k++){
            foreach(int id in ids)deltas[id]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            mesh.AddBlendShapeFrame("TravelCloth"+k,100,deltas,null,null);
        }
        if(mesh.blendShapeCount!=original.blendShapeCount+12)throw new InvalidDataException(kind);
        var dest=path.Replace(".asset","_Cloth.asset");
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(dest);
        if(existing)EditorUtility.CopySerialized(mesh,existing);
        else {AssetDatabase.CreateAsset(mesh,dest);mesh.name=original.name;EditorUtility.SetDirty(mesh);}
        Debug.Log($"Baked {kind} on {count} vertices, preserved {original.blendShapeCount} original shapes");
    }
}
