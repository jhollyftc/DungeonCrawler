using System.IO;
using DungeonGen;
using UnityEditor;
using UnityEngine;
using Form = DungeonGen.WeaponDefinition.Form;
using Power = DungeonGen.WeaponDefinition.Power;

// Run ArtSource/Armoury/ImportHeavyArms.py first. Keep the same asset GUIDs on rebake.
public static partial class ArmouryBuilder
{
    const string Art="Assets/Art/Armoury/";
    const string Data="Assets/Resources/Armoury/";
    [MenuItem("Tools/Forgotten/Rebuild campaign arms")]
    public static void Build()
    {
        Directory.CreateDirectory(Art);
        Directory.CreateDirectory(Data);
        AssetDatabase.Refresh();
        Arm("Watchspike","Watchspike",Form.Spear,Power.Pierce,9,19,3,2.16f,.063f,1.03f,17,4,.96f,"Third jab and heavy thrust deal +3 damage.");
        Arm("Blackbriar","Blackbriar",Form.Spear,Power.Bloom,10,22,4,2.24f,.065f,1.12f,15,4,.93f,"Barbs leave venom in the wound.");
        Arm("LongVigil","Long Vigil",Form.Spear,Power.Pierce,12,26,6,2.43f,.055f,1.22f,26,6,.88f,"Heavy thrusts deal +6 and repel foes.");
        Arm("Reed","Reed",Form.Sabre,Power.Rally,8,17,0,1.61f,.11f,.82f,12,3,1,"Third cut restores stamina.");
        Arm("Gloamhook","Gloamhook",Form.Sabre,Power.Siphon,10,21,2,1.72f,.12f,.94f,17,4,.98f,"Heavy cuts draw life from the wound.");
        Arm("NamelessIron","Nameless Iron",Form.Cut,Power.Execution,13,27,7,1.94f,.082f,1.09f,24,5,.94f,"A line of script lies beneath the rust.");
        RestoredArms();
        BuildHeavy();
    }

    [MenuItem("Tools/Forgotten/Bake two-handed weapons")]
    public static void BuildHeavy()
    {
        AssetDatabase.Refresh();
        Arm("Greatsword","Watch Greatsword",Form.Greatsword,Power.None,18,42,0,2.20f,.15f,1.30f,34,6,.82f,
            "Cleave groups. Hold RMB to block melee. Time it to parry.");
        Arm("Halberd","Gaoler’s Hook",Form.Halberd,Power.None,13,28,0,2.55f,.082f,1.19f,23,4,.87f,
            "Heavy pulls foes in. RMB parries melee.");
        AssetDatabase.SaveAssets();
        InventoryPortraits.Bake();
    }

    // Run ArtSource/Armoury/RuskGreatsword.py in Blender first.
    [MenuItem("Tools/Forgotten/Bake Rusk's greatsword")]
    public static void BuildRusk()
    {
        AssetDatabase.Refresh();
        Arm("RuskGreatsword","Rusk’s Greatsword",Form.Greatsword,Power.Execution,20,46,8,2.32f,.15f,
            1.34f,40,7,.8f,"Cleave. +8 damage at one-third health or less. RMB blocks and parries.");
        AssetDatabase.SaveAssets();
        InventoryPortraits.Bake();
    }

    static void ReadTexturedMesh(Mesh mesh)
    {
        using var reader=new BinaryReader(File.OpenRead("Library/Armoury/"+mesh.name+".heavy"));
        int n=reader.ReadInt32();
        var indices=new int[reader.ReadInt32()];
        var vertices=new Vector3[n];
        var normals=new Vector3[n];
        var uv=new Vector2[n];
        Vector3 Read3()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        for(int i=0;i<n;i++)
        {
            vertices[i]=Read3();
            normals[i]=Read3();
            uv[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
        }
        for(int i=0;i<indices.Length;i++)indices[i]=reader.ReadUInt16();
        mesh.vertices=vertices;
        mesh.normals=normals;
        mesh.uv=uv;
        mesh.triangles=indices;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if(reader.BaseStream.Position<reader.BaseStream.Length)ReadRig(mesh,reader);
    }

    // Project blade wear around the sabre's actual curve, independently of its painted UVs.
    static void BakeSabreSection(Mesh mesh,float shoulder)
    {
        const int slices=32;
        float depth=-mesh.bounds.min.z-shoulder;
        var low=new float[slices];
        var high=new float[slices];
        System.Array.Fill(low,float.PositiveInfinity);
        System.Array.Fill(high,float.NegativeInfinity);
        var points=mesh.vertices;
        float Slice(Vector3 p)=>Mathf.Clamp((-p.z-shoulder)/depth*(slices-1),0,slices-1);
        foreach(var p in points)
        {
            if(-p.z<shoulder)continue;
            int i=Mathf.RoundToInt(Slice(p));
            low[i]=Mathf.Min(low[i],p.y);
            high[i]=Mathf.Max(high[i],p.y);
        }
        var sections=new Vector2[points.Length];
        if(System.Array.Exists(low,float.IsInfinity))
            throw new InvalidDataException("Empty blade cross-section in "+mesh.name);
        for(int i=0;i<points.Length;i++)
        {
            float s=Slice(points[i]);
            int j=Mathf.Min((int)s,slices-2);
            float a=Mathf.Lerp(low[j],low[j+1],s-j);
            float b=Mathf.Lerp(high[j],high[j+1],s-j);
            sections[i]=new Vector2((2*points[i].y-a-b)/Mathf.Max(.024f,b-a),0);
        }
        mesh.uv2=sections;
    }

    static Texture2D Texture(string key,string channel)
    {
        string path=Art+key+"_"+channel+".jpg";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        var type=channel=="normal"?TextureImporterType.NormalMap:TextureImporterType.Default;
        bool srgb=channel=="basecolor";
        if(importer.textureType!=type || importer.sRGBTexture!=srgb)
        {
            importer.textureType=type;
            importer.sRGBTexture=srgb;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Arm(string key,string title,Form form,Power power,float light,float heavy,float bonus,
        float reach,float radius,float tempo,float poise,float push,float move,string technique)
    {
        T Keep<T>(T fresh,string path) where T:Object
        {
            var old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!old){AssetDatabase.CreateAsset(fresh,path);return fresh;}
            EditorUtility.CopySerialized(fresh,old);
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(fresh);
            return old;
        }
        var mesh=new Mesh{name=key};
        ReadTexturedMesh(mesh);
        float end=-mesh.bounds.min.z;
        // Half width and distance from grip to the start of exposed steel, in metres.
        (float width,float shoulder)=key switch
        {
            "Greatsword"=>(.074f,end-.91f),
            "RuskGreatsword"=>(.067f,.26f),
            "Halberd"=>(.34f,end-.76f),
            "Blackbriar"=>(mesh.bounds.extents.y,end-.30f*mesh.bounds.size.z),
            "Chapel"=>(.069f,.638f),
            "BeardedAxe"=>(.17f,.35f),
            "Exile"=>(.012f,.104f),
            "Siege"=>(.37f,-.61f),
            "LongVigil"=>(.054f,end-.51f),
            "Reed"=>(.039f,.184f),
            "Gloamhook"=>(.07f,.26f),
            "NamelessIron"=>(.043f,.212f),
            _=>(.075f,end-.28f*mesh.bounds.size.z)
        };
        if(form==Form.Sabre)BakeSabreSection(mesh,shoulder);
        mesh=Keep(mesh,Art+key+".asset");
        var mat=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Forge/Pilgrim.mat")){name=key};
        if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",null);
        mat.SetTexture("_BaseMap",Texture(key,"basecolor"));
        mat.SetTexture("_BumpMap",Texture(key,"normal"));
        mat.SetTexture("_MaskMap",Texture(key,"rm"));
        float finish=key=="NamelessIron"?2:form==Form.Sabre?1:mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)?1.25f:.5f;
        mat.SetVector("_BladeSection",new Vector4(width,shoulder,end-shoulder,finish));
        mat.SetFloat("_OutlineWidth",.0015f);
        mat=Keep(mat,Art+mat.name+".mat");
        var w=ScriptableObject.CreateInstance<WeaponDefinition>();
        EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Resources/Arsenal/Pilgrim.asset"),w);
        w.name=key;w.displayName=title;w.form=form;w.power=power;w.damage=light;w.heavyDamage=heavy;
        w.bonus=bonus;w.range=reach;w.sweepRadius=radius;w.tempo=tempo;w.poiseDamage=poise;
        w.knockback=push;w.moveSpeedMultiplier=move;w.technique=technique;
        w=Keep(w,Data+key+".asset");
        GameObject Create(string suffix)
        {
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Forge/Pilgrim"+suffix+".prefab"));
            try
            {
                go.name=key+suffix;
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial=mat;
                if(suffix=="Hand" && form is Form.Crossbow or Form.Flail)
                    MovingParts(go,mesh,mat,form);
                if(go.TryGetComponent<WeaponPickup>(out var pickup))
                {
                    pickup.weapon=w;
                    var box=go.GetComponent<BoxCollider>();
                    box.center=mesh.bounds.center;
                    box.size=Vector3.Scale(mesh.bounds.size,new Vector3(.86f,.73f,.96f));
                    if(form is Form.Crossbow or Form.Flail or Form.Rapier or Form.BeardedAxe)
                        FitDrop(box,form);
                    else if(key=="Blackbriar")
                    {
                        // Only the flared barbs span the full width of the head.
                        box.size=new Vector3(.064f,.064f,mesh.bounds.size.z*.97f);
                        var barbs=go.AddComponent<BoxCollider>();
                        barbs.center=Vector3.back*(shoulder+.103f);
                        barbs.size=new Vector3(.098f,width*1.92f,.206f);
                    }
                    else if(form is Form.Greatsword or Form.Halberd)
                    {
                        // Leave free space beside the shaft and the blade on the ground.
                        bool bill=form==Form.Halberd;
                        box.center=new Vector3(0,0,mesh.bounds.center.z);
                        box.size=new Vector3(bill?.078f:.05f,bill?.08f:.113f,mesh.bounds.size.z*.97f);
                        var head=go.AddComponent<BoxCollider>();
                        head.center=Vector3.back*(bill?.79f:.178f);
                        head.size=bill?new Vector3(.117f,.62f,.26f):new Vector3(.092f,.4f,.072f);
                    }
                }
                return PrefabUtility.SaveAsPrefabAsset(go,Art+go.name+".prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }
        w.viewmodelPrefab=Create("Hand");w.worldPrefab=Create("Drop");
        EditorUtility.SetDirty(w);
    }
}
