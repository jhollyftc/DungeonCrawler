using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DungeonGen;
using Object = UnityEngine.Object;
using Entry = DungeonGen.PropSet.PropEntry;

// Explicit authoring pass only. No runtime import, automatic re-bake or scene edits.
public static class RoomKitBuilder
{
    const string Kit = "Assets/Art/RoomKit/";
    const string Old = "Assets/Art/Models/Props/";
    const string Sets = "Assets/_Settings/PropSets/Furnishings/";

    static T Load<T>(string path) where T : Object
    {
        T value = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!value) throw new InvalidOperationException("Missing " + path);
        return value;
    }

    static Texture2D Map(string name, bool normal = false, bool srgb = false, int maxSize = 2048)
    {
        string path = Kit + name + (System.IO.File.Exists(Kit + name + ".jpg") ? ".jpg" : ".png");
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        int resolution = Mathf.Min(maxSize, srgb ? 2048 : 1024);
        if (imp.textureType != type || imp.sRGBTexture != srgb || imp.maxTextureSize != resolution || !imp.mipmapEnabled)
        {
            imp.textureType = type;
            imp.sRGBTexture = srgb;
            imp.maxTextureSize = resolution;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        return Load<Texture2D>(path);
    }

    internal static void Dress(string name, float outline, int maxSize = 2048)
    {
        var path = Kit + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Load<Material>("Assets/Resources/Undercroft/ApothecaryScroll.mat"));
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.enableInstancing = true;
        mat.SetTexture("_BaseMap", Map(name, srgb:true,maxSize:maxSize));
        mat.SetTexture("_BumpMap", Map(name + "Normal", normal:true,maxSize:maxSize));
        mat.SetTexture("_MaskMap", Map(name + "Mask",maxSize:maxSize));
        mat.SetFloat("_OutlineWidth", outline);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
    }

    static Transform Add(Transform parent, string path, Vector3 position, float yaw = 0)
    {
        var obj = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), parent);
        var t = obj.transform;
        t.localPosition = position;
        t.localRotation = Quaternion.Euler(0, yaw, 0) * t.localRotation;
        return t;
    }

    static Transform Model(GameObject root, string name, float x=0, float y=0, float z=0, float yaw=0)
    {
        var child = Add(root.transform, Kit + name + ".fbx", new Vector3(x,y,z), yaw);
        child.GetComponentInChildren<MeshRenderer>().sharedMaterial = Load<Material>(Kit + name + ".mat");
        return child;
    }

    static void Box(GameObject root, float w, float h, float d, float x=0, float y=0, float z=0)
    {
        var c = root.AddComponent<BoxCollider>();
        c.size = new Vector3(w,h,d);
        c.center = new Vector3(x,y+h/2,z);
    }

    static GameObject Make(string id, Action<GameObject> fill, SurfaceType material=SurfaceType.Wood)
    {
        var root = new GameObject(id);
        try
        {
            fill(root);
            if (root.GetComponentInChildren<Collider>()) root.AddComponent<Surface>().type = material;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Kit + id + ".prefab");
            if (!prefab) throw new InvalidOperationException(id);
            return prefab;
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void ChartTable(GameObject root)
    {
        var table = Add(root.transform, "Assets/Resources/Arsenal/ArsenalBench.prefab", Vector3.zero);
        table.localScale = new Vector3(.69f,1.06f,.63f);
        Physics.SyncTransforms();
        float top = table.GetComponentsInChildren<BoxCollider>().Max(c=>c.bounds.max.y);
        Model(root,"SurveyChart",.39f,top,-.065f,9);
        Model(root,"MapTubes",-.325f,top,.29f,-5);
        var globe = Add(root.transform, Old+"Globe.fbx", new Vector3(-.625f,top,-.145f),-18);
        globe.localScale *= .54f;
    }

    // Use the altar's existing candle stand, animated wick and light budget.
    static void Candle(GameObject root, float x, float z, float height, float intensity)
    {
        var holder = Add(root.transform,Old+"Candle_Single_03.fbx",new Vector3(x,0,z));
        holder.localScale *= height / holder.GetComponentInChildren<MeshRenderer>().bounds.size.y;
        var mount = new GameObject("Candlelight");
        mount.transform.SetParent(root.transform,false);
        mount.transform.localPosition = new Vector3(x,height*.96f,z+.08f);
        var light = mount.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1,.73f,.44f);
        light.range = 3.2f;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        var flame = mount.AddComponent<TorchFlicker>();
        flame.amount = .11f;
        flame.speed = 3.8f;
        flame.noiseSeed = Mathf.RoundToInt((2+x)*103);
    }

    static void Rack(GameObject root)
    {
        Model(root, "SwordRack");
        // Separate cheeks and rails leave a clean ray to either blade.
        Box(root,1.54f,.15f,.54f,y:.025f);
        Box(root,.15f,.92f,.33f,x:-.68f);
        Box(root,.15f,.92f,.33f,x:.68f);
        Box(root,1.27f,.14f,.12f,y:.745f,z:-.11f);
    }

    static void EquipRack(GameObject root)
    {
        Rack(root);
        // The two original Quartermaster pickups remain independent, even on recall.
        for (int i=1;i<=2;i++)
        {
            var blade = Add(root.transform,"Assets/Art/Prefabs/Props/Sword_0"+i+"_Pickup.prefab",
                new Vector3(i==1 ? -.388f : .129f,1.028f,.065f));
            blade.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
            var rb = blade.GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
            var box = blade.GetComponent<BoxCollider>();
            var size = box.size;
            size.y = .0015f;
            box.size = size;
        }
    }

    static Entry Wall(string label, GameObject asset, float gap)
        => new Entry { label=label, prefabs=new[]{asset}, tier=PropTier.StaticCollider,
            guaranteed=true, count=1, maxPerRoom=1, avoidEntranceCell=true,
            preferredZones=RoomZoneMask.Back|RoomZoneMask.Perimeter, snapToWall=true, wallGap=gap,
            subCellJitter=0, yawRange=Vector2.zero, facing=FacingRule.FaceAwayFromNearestWall };

    static void Insert(string room, string before, params Entry[] entries)
    {
        var set = Load<PropSet>(Sets+room+".asset");
        var list = set.entries;
        list.RemoveAll(old=>entries.Any(e=>e.label==old.label));
        if (room=="Quartermaster")
            list.RemoveAll(e=>string.IsNullOrEmpty(e.label) && e.prefabs is { Length:2 }
                && e.prefabs[0]?.name=="Sword_01_Pickup" && e.prefabs[1]?.name=="Sword_02_Pickup");
        int index = list.FindIndex(e=>e.label==before);
        if (index<0) throw new InvalidOperationException("Can't locate "+room+" / "+before);
        list.InsertRange(index,entries);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(set);
    }

    public static void Build()
    {
        foreach (var model in new[]{"AisleShelf","BookWheel","WatchArmor","SwordRack","StudyArmillary",
                                   "LibraryArmillary","AbbeyMap","MapTubes","SurveyChart","VotiveCase","DrawstringBag","WornBag"})
            Dress(model,model is "SurveyChart" or "MapTubes" or "DrawstringBag" or "WornBag" ? .0015f : .0032f);

        var wheel = Make("BookWheel", r=>{
            Model(r,"BookWheel");
            Box(r,1.32f,2.32f,1.17f);
            Box(r,2.01f,1.13f,.77f,y:.75f);
            Candle(r,-.98f,.83f,1.07f,1.35f);
        });
        var aisle = Make("LibraryStacks",r=>{
            Model(r,"AisleShelf",z:.205f);
            Model(r,"AisleShelf",z:-.205f,yaw:180);
            Box(r,2.17f,1.44f,.81f);
        });
        var caseWithBust = Make("ScholarsShelf",r=>{
            Model(r,"AisleShelf");
            Box(r,2.17f,1.44f,.41f);
            var bust = Add(r.transform,Old+"Bust_01.fbx",new Vector3(.64f,1.435f,0),-15);
            bust.localScale *= .39f;
        });

        GameObject Sphere(string id) => Make(id,r=>{
            Model(r,id);
            Box(r,.51f,.54f,.51f);
            Box(r,.8f,.8f,.8f,y:.52f);
        },SurfaceType.Metal);
        var first = Sphere("LibraryArmillary");
        var second = Sphere("StudyArmillary");
        var chartTable = Make("SurveyTable",ChartTable);
        var map = Make("AbbeyMap",r=>Model(r,"AbbeyMap"));
        Make("MapTubes",r=>Model(r,"MapTubes"));
        Make("SurveyChart",r=>Model(r,"SurveyChart"));
        Make("SwordRack",Rack);
        var loaded = Make("WatchSwords",EquipRack);
        var armor = Make("WatchArmor",r=>{
            Model(r,"WatchArmor");
            Box(r,.71f,.87f,.71f);
            Box(r,.87f,.8f,.5f,y:.86f);
        },SurfaceType.Metal);
        Make("DrawstringBag",r=>Model(r,"DrawstringBag"));
        Make("WornBag",r=>Model(r,"WornBag"));
        var reliquary = Make("VotiveCase",r=>{
            Model(r,"VotiveCase");
            Box(r,1.01f,1.17f,.86f);
            Box(r,.68f,.31f,.73f,y:1.17f);
            Candle(r,-.62f,.64f,.77f,.52f);
            Candle(r,.62f,.64f,.77f,.52f);
        },SurfaceType.Metal);

        var stacks = Wall("Open stacks",aisle,0);
        stacks.snapToWall=false;
        stacks.facing=FacingRule.AlignWithWall;
        stacks.preferredZones=RoomZoneMask.Center;
        stacks.guaranteed=false;
        stacks.chancePerCell=.66f;
        stacks.maxPerRoom=2;
        stacks.minSpacing=2;
        var reading = Wall("Book wheel",wheel,1.02f);
        reading.tier=PropTier.InstancedMeshWithLight;
        Insert("ReadingRoom","Shelving",reading,stacks,
               Wall("Celestial sphere",first,.79f));
        var optionalShelf = Wall("Scholar's shelf",caseWithBust,.56f);
        optionalShelf.guaranteed=false;
        optionalShelf.chancePerCell=.35f;
        Insert("Apothecary","Shelving",optionalShelf);
        var cartography = Wall("Survey table",chartTable,.86f);
        var atlas = Wall("Abbey map",map,.265f);
        atlas.anchor=PropAnchor.WallMounted;
        atlas.tier=PropTier.StaticDecor;
        atlas.snapToWall=false;
        atlas.clearAboveFurniture=true;
        atlas.mountHeight=1.29f;
        Insert("PrivateStudy","Shelving",cartography,Wall("Astronomer's sphere",second,.79f),
               atlas,optionalShelf);
        var weapons = Wall("Watch swords",loaded,.66f);
        weapons.tier=PropTier.FullGameObject;
        Insert("Quartermaster","Stores",weapons,Wall("Watch armor",armor,.82f));
        var stocks = Wall("Stocks",Load<GameObject>(Old+"Stockade_P.prefab"),1.26f);
        stocks.prefabs=new[]{stocks.prefabs[0],Load<GameObject>(Old+"Stockade_Skeleton_P.prefab")};
        stocks.anchor=PropAnchor.Feature;
        Insert("ForgottenCell","Timbers",stocks);
        var votive = Wall("Reliquary",reliquary,.82f);
        votive.tier=PropTier.InstancedMeshWithLight;
        Insert("VotiveVault","Idol",votive);
        OrganicRoomBuilder.BuildScholars();
        OrganicRoomBuilder.BuildWings();
        Debug.Log("RoomKit assets written");
    }
}
