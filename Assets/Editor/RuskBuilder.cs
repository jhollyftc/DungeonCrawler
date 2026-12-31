using System;
using System.Collections.Generic;
using System.Linq;
using DungeonGen;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Run ArtSource/Moss/Rusk.py first. Preserve the guard's avatar, reactions,
// equipment sockets, ragdoll joints and weapon grips in a dedicated variant.
public static class RuskBuilder
{
    const string Folder="Assets/Art/Characters/Rusk/";
    const string Target="Assets/Resources/WardenRusk.prefab";

    static T Save<T>(T value,string path) where T:Object
    {
        var previous=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!previous)
        {
            AssetDatabase.CreateAsset(value,path);
            return value;
        }
        EditorUtility.CopySerialized(value,previous);
        Object.DestroyImmediate(value);
        EditorUtility.SetDirty(previous);
        return previous;
    }

    static Material Surface(string name,bool cloth)
    {
        var color=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+name+".png");
        if(!color)throw new InvalidOperationException("Missing "+name+" texture");
        var m=new Material(Shader.Find("Dungeon/ToonLit")){name=name,enableInstancing=true};
        m.SetTexture("_BaseMap",color);
        m.SetColor("_BaseColor",Color.white);
        m.SetColor("_SpecColor",cloth?new Color(.055f,.028f,.025f):new Color(.29f,.24f,.18f));
        m.SetFloat("_SpecPower",cloth?14:34);
        m.SetFloat("_OutlineEnabled",1);
        m.SetFloat("_OutlineWidth",cloth?.003f:.0045f);
        m.SetFloat("_RimAmount",cloth?.018f:.033f);
        m.SetFloat("_RimThreshold",.77f);
        m.SetColor("_RimColor",new Color(.86f,.60f,.36f));
        return Save(m,Folder+name+".mat");
    }

    [MenuItem("Forgotten/Art/Rebuild Warden Rusk")]
    public static void Build()
    {
        var path=Folder+"RuskRig.fbx";
        var importer=(ModelImporter)AssetImporter.GetAtPath(path);
        if(importer.importAnimation || importer.materialImportMode!=ModelImporterMaterialImportMode.None ||
            importer.animationType!=ModelImporterAnimationType.Generic)
        {
            importer.importAnimation=false;
            importer.animationType=ModelImporterAnimationType.Generic;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }
        var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        var actor=(GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>("ArmoredSkeleton"));
        try
        {
            actor.name="WardenRusk";
            var animator=actor.GetComponent<Animator>();
            animator.applyRootMotion=false;
            actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var breakup=actor.GetComponent<SkeletonBreakup>();
            var body=breakup.body;
            var original=body.bones;
            var bind=body.sharedMesh.bindposes;
            // The serialized prefab stands at rest. Only its inverse bind
            // matrices describe the actual T-pose the armor was built around.
            var bones=new Dictionary<string,Transform>();
            var rest=new Dictionary<string,Matrix4x4>();
            for(int i=0;i<original.Length;i++)
            {
                var name=original[i].name.Replace("mixamorig:","");
                bones.Add(name,original[i]);
                rest.Add(name,body.transform.localToWorldMatrix*bind[i].inverse);
            }
            var source=model.GetComponentsInChildren<SkinnedMeshRenderer>().ToDictionary(x=>x.name);
            var guides=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var motion=actor.AddComponent<RuskMantle>();
            Transform Mount(string name,string parent)
            {
                var mount=new GameObject(name).transform;
                mount.SetParent(bones[parent],false);
                var matrix=Matrix4x4.Translate(guides[name].position);
                var local=rest[parent].inverse*matrix;
                mount.localPosition=local.GetColumn(3);
                mount.localRotation=local.rotation;
                mount.localScale=local.lossyScale;
                bones[name]=mount;
                rest[name]=matrix;
                return mount;
            }
            motion.left=Mount("LeftPlate","Spine2");
            motion.right=Mount("RightPlate","Spine2");
            motion.keys=Mount("Keys","Hips");
            motion.folds=new Transform[15];
            for(int col=0;col<3;col++)
            for(int row=0;row<5;row++)
                motion.folds[5*col+row]=Mount($"Fold{col}{row}",row==0?"Spine2":$"Fold{col}{row-1}");

            void Fit(SkinnedMeshRenderer skin,string name,bool cloth)
            {
                var s=source[name];
                var matrix=s.transform.localToWorldMatrix;
                skin.transform.localPosition=matrix.GetColumn(3);
                skin.transform.localRotation=matrix.rotation;
                skin.transform.localScale=matrix.lossyScale;
                var mesh=Object.Instantiate(s.sharedMesh);
                mesh.name=name;
                mesh.bindposes=s.bones.Select(t=>rest[t.name].inverse*matrix).ToArray();
                skin.bones=s.bones.Select(t=>bones[t.name]).ToArray();
                skin.rootBone=bones["Hips"];
                skin.sharedMesh=Save(mesh,Folder+name+".asset");
                skin.sharedMaterial=Surface(name,cloth);
                skin.localBounds=new Bounds(Vector3.zero,new Vector3(3,3.45f,3));
                skin.quality=SkinQuality.Bone4;
            }
            Fit(body,"Rusk",false);
            var mantle=new GameObject("Embroidered mantle"){layer=body.gameObject.layer};
            mantle.transform.SetParent(actor.transform,false);
            Fit(mantle.AddComponent<SkinnedMeshRenderer>(),"RuskCape",true);
            breakup.separatedSkin=null;
            var eyes=actor.GetComponent<SkeletonEyes>().embers.transform;
            eyes.localPosition=rest["Head"].inverse.MultiplyPoint3x4(new Vector3(-.007f,1.897f,.080f));
            eyes.localScale=new Vector3(.63f,.62f,.62f);
            actor.transform.localScale=Vector3.one*1.105f;
            foreach(var part in new Object[]{actor,actor.transform,animator,body,body.transform,breakup,eyes})
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            if(!PrefabUtility.SaveAsPrefabAsset(actor,Target))throw new InvalidOperationException("Could not save Rusk");
            AssetDatabase.SaveAssets();
            Debug.Log("Warden Rusk rig built with "+body.sharedMesh.vertexCount+" armor vertices");
        }
        finally
        {
            Object.DestroyImmediate(actor);
            Object.DestroyImmediate(model);
        }
    }
}
