using System.IO;
using System.Linq;
using System.Collections.Generic;
using DungeonGen;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;

public static class InventoryPortraits
{
    const int Size=256;
    [MenuItem("Tools/Forgotten/Bake inventory portraits")]
    public static void Bake()
    {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var previous=EditorSceneManager.GetSceneManagerSetup();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var cam=new GameObject("Portrait").AddComponent<Camera>();
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(0,0,0,0);
        cam.orthographic=true;
        cam.nearClipPlane=.01f; cam.farClipPlane=40;
        cam.allowHDR=false;
        var rt=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGB32);
        cam.targetTexture=rt;
        var sun=new GameObject("Light").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.intensity=2.85f;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=Color.white*.7f;
        RenderSettings.fog=false;
        var weapons=Resources.LoadAll<WeaponDefinition>("Arsenal")
            .Concat(Resources.LoadAll<WeaponDefinition>("Armoury"))
            .Concat(Resources.LoadAll<WeaponDefinition>("Underkeep"))
            .Concat(Resources.LoadAll<WeaponDefinition>("FieldArms"))
            .Concat(AssetDatabase.FindAssets("t:WeaponDefinition",new[]{"Assets/_Settings/WeaponsDefinitions"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(g))))
            .OrderBy(w=>w.name,System.StringComparer.Ordinal).ToArray();
        int rows=Mathf.CeilToInt((weapons.Length+7)/6f);
        var atlas=new Texture2D(6*Size,rows*Size,TextureFormat.RGBA32,false);
        atlas.SetPixels32(new Color32[atlas.width*atlas.height]);
        var names=new List<string>();
        void Paint(string name, GameObject prefab)
        {
            if(!prefab) return;
            var root=new GameObject(name);
            var obj=Object.Instantiate(prefab,root.transform);
            if(name=="LastOath")
            {
                var block=new MaterialPropertyBlock();
                block.SetVector("_Fittings",Vector4.one);
                obj.GetComponent<Renderer>().SetPropertyBlock(block);
            }
            obj.transform.localPosition=Vector3.zero;
            if(name=="Shield")obj.transform.localScale*=100;
            foreach(var t in obj.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            foreach(var mb in obj.GetComponentsInChildren<MonoBehaviour>()) if(mb)mb.enabled=false;
            foreach(var r in obj.GetComponentsInChildren<Renderer>()) r.enabled=r is MeshRenderer || r is SkinnedMeshRenderer;
            var meshes=obj.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
            if(meshes.Length==0){Object.DestroyImmediate(root);return;}
            var box=meshes[0].bounds; foreach(var m in meshes)box.Encapsulate(m.bounds);
            var s=box.size;
            var extent=Mathf.Max(s.x,s.y,s.z);
            var along=extent==s.y?Vector3.up:extent==s.z?Vector3.forward:Vector3.right;
            var depth=Mathf.Min(s.x,s.y,s.z);
            var axis=depth==s.z?Vector3.forward:depth==s.x?Vector3.right:Vector3.up;
            if(Mathf.Abs(Vector3.Dot(axis,along))>.5f)axis=Vector3.forward;
            if(name=="Shield")axis=-axis;
            var roll=name.EndsWith("Flask")?0:name=="Shield"?10:name is "Bow" or "Moonstring" or "Lockpick" or "Torch"?-38:142;
            var rotation=Quaternion.LookRotation(axis,along)*Quaternion.Euler(6,7,-roll);
            cam.transform.SetPositionAndRotation(box.center-rotation*Vector3.forward*9,rotation);
            sun.transform.rotation=rotation*Quaternion.Euler(28,-33,0);
            cam.orthographicSize=extent*.62f;
            // The first URP camera render can just initialise the target in batch mode.
            if(names.Count==0)cam.Render();
            cam.Render();
            var old=RenderTexture.active;
            RenderTexture.active=rt;
            var thumb=new Texture2D(Size,Size,TextureFormat.RGBA32,false);
            thumb.ReadPixels(new Rect(0,0,Size,Size),0,0);thumb.Apply();
            var data=thumb.GetPixels32();
            int l=Size,rgt=0,b=Size,tall=0;
            for(int i=0;i<data.Length;i++)if(data[i].a>40){
                l=Mathf.Min(l,i%Size);rgt=Mathf.Max(rgt,i%Size);
                b=Mathf.Min(b,i/Size);tall=Mathf.Max(tall,i/Size);
            }
            if(l<rgt && b<tall){
                float unit=cam.orthographicSize*2/Size;
                cam.transform.position+=cam.transform.rotation*new Vector3((l+rgt-Size)*unit*.5f,(b+tall-Size)*unit*.5f,0);
                cam.orthographicSize=unit*Mathf.Max(rgt-l,tall-b)*.558f;
                cam.Render();
            }
            RenderTexture.active=rt;
            int n=names.Count;
            atlas.ReadPixels(new Rect(0,0,Size,Size),n%6*Size,(rows-1-n/6)*Size);
            RenderTexture.active=old;
            Debug.Log("ICON "+n+" "+name+" "+s+" "+l+" "+rgt);
            names.Add(name);
            Object.DestroyImmediate(root); Object.DestroyImmediate(thumb);
        }
        foreach(var w in weapons) Paint(w.name,w.worldPrefab);
        var relic=weapons.FirstOrDefault(w=>w.name=="NamelessIron");
        if(relic)Paint("LastOath",relic.worldPrefab);
        foreach(var s in new[]{"HealingFlask","ManaFlask","Lockpick"}) Paint(s,Resources.Load<GameObject>("CombatProps/"+s));
        var rig=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Prefabs/Player.prefab").GetComponent<PlayerLoadout>();
        Paint("Shield",Resources.Load<GameObject>("PatrolShield"));
        Paint("Bow",rig.bowViewmodels.FirstOrDefault());
        Paint("Torch",rig.torchViewmodels.FirstOrDefault());
        // Lift the unlit metal and timber midtones without washing out
        // polished edges or changing alpha along thin bow strings.
        for(int i=0;i<names.Count;i++)
        {
            if(i>=weapons.Length && names[i]!="Bow" && names[i]!="LastOath")continue;
            int x=i%6*Size,y=(rows-1-i/6)*Size;
            var pixels=atlas.GetPixels(x,y,Size,Size);
            for(int j=0;j<pixels.Length;j++)
            {
                var c=pixels[j];
                float k=names[i]=="Bow"?1.6f:1.05f;
                float lift=1+k*(1-c.maxColorComponent);
                pixels[j]=new Color(c.r*lift,c.g*lift,c.b*lift,c.a);
            }
            atlas.SetPixels(x,y,Size,Size,pixels);
        }
        atlas.Apply();
        const string path="Assets/Resources/GearPortraits.png";
        File.WriteAllBytes(path,atlas.EncodeToPNG());
        File.WriteAllLines("Assets/Resources/GearIndex.txt",names);
        cam.targetTexture=null; rt.Release();
        Object.DestroyImmediate(rt); Object.DestroyImmediate(atlas);
        AssetDatabase.Refresh();
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency=true; importer.npotScale=TextureImporterNPOTScale.None;
        importer.mipmapEnabled=true;importer.SaveAndReimport();
        if(!Application.isBatchMode)EditorSceneManager.RestoreSceneManagerSetup(previous);
    }
}
