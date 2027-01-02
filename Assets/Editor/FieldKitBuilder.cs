using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;
using DungeonGen;
using Object=UnityEngine.Object;

public static class FieldKitBuilder
{
    static T Store<T>(T obj,string path) where T:Object
    {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old){AssetDatabase.CreateAsset(obj,path);return obj;}
        EditorUtility.CopySerialized(obj,old);
        EditorUtility.SetDirty(old);
        return old;
    }

    static void Armor()
    {
        const string folder="Assets/Resources/Kobold/";
        var mat=new Material(Resources.Load<Material>("GoblinIron/Forged")){name="BlackIron"};
        mat.SetColor("_BaseColor",new Color(.85f,.8f,.73f));
        mat.SetColor("_SpecColor",new Color(.22f,.2f,.18f));
        mat.SetFloat("_OutlineWidth",.003f);
        Store(mat,folder+"BlackIron.mat");
        var skin=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Kobold/Kobold_Dungeon.prefab")
            .GetComponentInChildren<SkinnedMeshRenderer>(true);
        using var file=new BinaryReader(File.OpenRead("ArtSource/KoboldIron/Plates.bin"));
        while(file.BaseStream.Position<file.BaseStream.Length)
        {
            int bone=file.ReadInt32(),count=file.ReadInt32();
            var m=new Mesh{name="Plate"+bone};
            var pos=new Vector3[count];var uv=new Vector2[count];
            var bind=skin.sharedMesh.bindposes[bone];
            for(int i=0;i<count;i++){
                pos[i]=bind.MultiplyPoint3x4(new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle()));
                uv[i]=new Vector2(file.ReadSingle(),file.ReadSingle());
            }
            m.vertices=pos;m.uv=uv;m.triangles=Enumerable.Range(0,count).ToArray();
            m.RecalculateNormals();m.RecalculateTangents();
            Store(m,folder+m.name+".asset");
        }
    }

    static void Arm(string id,string title,string template,MeshRenderer source,Matrix4x4 fit,float light,float heavy,float range)
    {
        const string dir="Assets/Art/Characters/Kobold/Spear/";
        var w=Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Resources/"+template+".asset"));
        w.name=id;w.displayName=title;w.damage=light;w.heavyDamage=heavy;w.range=range;
        w=Store(w,"Assets/Resources/FieldArms/"+id+".asset");
        var mesh=Object.Instantiate(source.GetComponent<MeshFilter>().sharedMesh);
        mesh.name=id;
        mesh.vertices=mesh.vertices.Select(fit.MultiplyPoint3x4).ToArray();
        mesh.normals=mesh.normals.Select(n=>fit.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();mesh.RecalculateTangents();
        mesh=Store(mesh,dir+id+".asset");
        GameObject Make(string suffix)
        {
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Forge/Pilgrim"+suffix+".prefab"));
            go.name=id+suffix;
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial=source.sharedMaterial;
            if(go.TryGetComponent<WeaponPickup>(out var drop)){
                drop.weapon=w;
                var box=go.GetComponent<BoxCollider>();
                box.center=mesh.bounds.center;
                box.size=Vector3.Max(Vector3.one*.05f,mesh.bounds.size*.93f);
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,dir+go.name+".prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }
        w.viewmodelPrefab=Make("Hand");w.worldPrefab=Make("Drop");
        EditorUtility.SetDirty(w);
        Debug.Log("Carried "+id+" "+mesh.bounds);
    }
    public static void Run()
    {
        if(!AssetDatabase.IsValidFolder("Assets/Resources/FieldArms"))
            AssetDatabase.CreateFolder("Assets/Resources","FieldArms");
        Armor();
        var spear=Resources.Load<GameObject>("Kobold/KoboldSpear").GetComponentInChildren<MeshRenderer>();
        Arm("Burrowthorn","Burrowthorn","Armoury/Watchspike",spear,
            Matrix4x4.Rotate(Quaternion.Euler(0,0,90)*Quaternion.Euler(-90,0,0))*spear.localToWorldMatrix,10,20,1.78f);
        var guard=Object.Instantiate(Resources.Load<GameObject>("ArmoredSkeleton"));
        var hand=guard.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name=="Sword");
        var scale=Matrix4x4.Scale(Vector3.one*100);
        Arm("WatchSword","Watchman's edge","Underkeep/GoblinSword",hand,scale,12,24,1.66f);
        FieldForge.Reforge(guard.transform,false);
        Arm("WatchMace","Watch flanged mace","Underkeep/GoblinMace",hand,scale,13,26,1.5f);
        FieldForge.Reforge(guard.transform,true);
        Arm("WatchHammer","Watch hammer","Underkeep/GoblinHammer",hand,scale,14,29,1.47f);
        Object.DestroyImmediate(guard);
        AssetDatabase.SaveAssets();
        InventoryPortraits.Bake();
        Debug.Log("Field arms ready");
    }
}