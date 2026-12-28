using System.IO;
using UnityEditor;
using UnityEngine;
using Form = DungeonGen.WeaponDefinition.Form;
using Power = DungeonGen.WeaponDefinition.Power;

public static partial class ArmouryBuilder
{
    static void RestoredArms()
    {
        Arm("BeardedAxe","Bearded Axe",Form.BeardedAxe,Power.None,11,23,0,1.55f,.128f,1.08f,23,4,.97f,
            "Hook a guard open on the third chop.");
        Arm("Exile","Exile’s Rapier",Form.Rapier,Power.None,9,20,0,1.94f,.051f,.91f,12,2,1,
            "Parry, then thrust within 1.4 s for +9.");
        Arm("Chapel","Chapel Flail",Form.Flail,Power.None,14,31,0,1.78f,.143f,1.24f,27,5,.91f,
            "A delayed swing curls past raised shields.");
        Arm("Siege","Siege Crossbow",Form.Crossbow,Power.None,26,34,0,40,.042f,1,34,6,.86f,
            "LMB fires. Hold RMB to steady for +8.\nReloads in 2.35 s while held.");
    }

    // Unity keeps a static mesh for pickups, portraits and the forge. The same
    // vertex buffer carries the articulated parts used only by the player.
    static void ReadRig(Mesh mesh,BinaryReader reader)
    {
        int n=mesh.vertexCount, count=reader.ReadInt32();
        bool draw=reader.ReadInt32()!=0;
        var paint=new Color32[n];
        var joints=new Matrix4x4[count];
        for(int i=0;i<count;i++)
            joints[i]=Matrix4x4.Translate(-new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));
        var skin=count>0?new BoneWeight[n]:null;
        var delta=draw?new Vector3[n]:null;
        for(int i=0;i<n;i++)
        {
            paint[i]=new(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
            if(skin!=null)skin[i]=new BoneWeight{boneIndex0=reader.ReadByte(),weight0=1};
            if(draw)delta[i]=new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        }
        if(reader.BaseStream.Position!=reader.BaseStream.Length)throw new InvalidDataException(mesh.name);
        mesh.colors32=paint;
        if(draw)mesh.AddBlendShapeFrame("Draw",100,delta,null,null);
        if(skin!=null){mesh.bindposes=joints;mesh.boneWeights=skin;}
        // Keep wear in rest coordinates even when the weighted head is moving.
        mesh.uv2=System.Array.ConvertAll(mesh.vertices,p=>new Vector2(p.y,-p.z));
    }

    static void MovingParts(GameObject go,Mesh mesh,Material mat,Form form)
    {
        Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        var skin=go.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=mesh;
        skin.sharedMaterial=mat;
        skin.updateWhenOffscreen=true;
        if(form==Form.Flail)
        {
            var poses=mesh.bindposes;
            var bones=new Transform[poses.Length];
            bones[0]=go.transform;
            for(int i=1;i<bones.Length;i++)
            {
                var name=i==1?"Grip swivel":i==13?"Head swivel":i==14?"Crown":"Link "+(i-1).ToString("D2");
                var part=bones[i]=new GameObject(name).transform;
                part.SetParent(go.transform,false);
                part.localPosition=poses[i].inverse.MultiplyPoint3x4(Vector3.zero);
            }
            skin.bones=bones;
            skin.rootBone=go.transform;
            skin.localBounds=new Bounds(Vector3.back*.32f,Vector3.one*1.24f);
            go.AddComponent<DungeonGen.FlailRig>();
        }
        else
        {
            skin.localBounds=mesh.bounds;
            skin.SetBlendShapeWeight(0,100);
            // The same arrow model and proportions as the launched quarrel.
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Prefabs/Props/Arrow_Prefab.prefab");
            var bolt=new GameObject("Quarrel",typeof(MeshFilter),typeof(MeshRenderer));
            bolt.layer=go.layer;
            bolt.transform.SetParent(go.transform,false);
            bolt.GetComponent<MeshFilter>().sharedMesh=source.GetComponentInChildren<MeshFilter>().sharedMesh;
            bolt.GetComponent<MeshRenderer>().sharedMaterials=source.GetComponentInChildren<MeshRenderer>().sharedMaterials;
            bolt.transform.localScale=Vector3.Scale(source.transform.localScale,DungeonGen.SiegeRig.BoltScale);
            go.AddComponent<DungeonGen.SiegeRig>();
        }
    }

    static void FitDrop(BoxCollider root,Form form)
    {
        void Shape(BoxCollider box,Vector3 centre,Vector3 size){box.center=centre;box.size=size;}
        void Extra(Vector3 centre,Vector3 size)=>Shape(root.gameObject.AddComponent<BoxCollider>(),centre,size);
        switch(form)
        {
            case Form.Crossbow:
                Shape(root,new(0,0,.13f),new(.087f,.118f,.75f));
                Extra(new(0,.044f,.344f),new(.712f,.062f,.119f));
                Extra(new(0,.028f,.512f),new(.128f,.086f,.17f));
                break;
            case Form.Flail:
                Shape(root,new(0,0,-.084f),new(.053f,.053f,.482f));
                Extra(new(0,0,-.478f),new(.032f,.032f,.333f));
                var ball=root.gameObject.AddComponent<SphereCollider>();
                ball.center=new(0,0,-.709f);ball.radius=.063f;
                break;
            case Form.Rapier:
                Shape(root,new(0,0,-.535f),new(.018f,.024f,.886f));
                Extra(new(0,0,0),new(.126f,.14f,.19f));
                break;
            case Form.BeardedAxe:
                Shape(root,new(0,0,-.151f),new(.05f,.05f,.685f));
                Extra(new(0,.056f,-.437f),new(.077f,.212f,.165f));
                break;
        }
    }
}
