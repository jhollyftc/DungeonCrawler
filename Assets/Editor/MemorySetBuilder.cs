using UnityEngine;
using UnityEditor;

// Visual geometry only. Never instantiate live doors, loot, colliders, triggers,
// light scripts or NPC controllers when the player opens a memory.
public static class MemorySetBuilder
{
    [MenuItem("Tools/Forgotten/Rebuild memory furnishings")]
    public static void Bake()=>Build(false);

    [MenuItem("Tools/Forgotten/Rebuild register office details")]
    public static void Office()=>Build(true);

    // Keep the full-size passage lantern available on every depth without
    // pulling in the entire office and its character and furniture textures.
    [MenuItem("Tools/Forgotten/Rebuild stair lantern")]
    public static void StairLantern()
    {
        var set=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Memories/OfficeDetails.prefab");
        var lamp=Object.Instantiate(set.transform.Find("Lantern").gameObject);
        try
        {
            lamp.name="StairLantern";
            if(!PrefabUtility.SaveAsPrefabAsset(lamp,"Assets/Resources/StairLantern.prefab"))
                throw new System.InvalidOperationException("Could not save the stair lantern.");
        }
        finally{Object.DestroyImmediate(lamp);}
    }

    // Move the crossbar and its lock together on just the gallery copies.
    // With the standard rail the seated prisoner's face vanishes from the desk.
    static void GalleryDoor(Transform gate)
    {
        var leaf=gate.GetChild(0).Find("Prison_Door");
        var filter=leaf.GetComponent<MeshFilter>();
        var mesh=Object.Instantiate(filter.sharedMesh);
        mesh.name="GalleryGrille";
        var vertices=mesh.vertices;
        var up=leaf.InverseTransformVector(Vector3.up);
        for(int i=0;i<vertices.Length;i++)
        {
            float y=leaf.TransformPoint(vertices[i]).y-.342f;
            float lift=Mathf.Min(Mathf.InverseLerp(.36f,.73f,y),Mathf.InverseLerp(1.93f,1.37f,y));
            vertices[i]+=up*(.245f*lift);
        }
        mesh.vertices=vertices;
        mesh.RecalculateBounds();
        const string path="Assets/Art/RoomKit/GalleryGrille.asset";
        var target=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!target)
        {
            AssetDatabase.CreateAsset(mesh,path);
            target=mesh;
        }
        else
        {
            EditorUtility.CopySerialized(mesh,target);
            Object.DestroyImmediate(mesh);
            AssetDatabase.SaveAssetIfDirty(target);
        }
        filter.sharedMesh=target;
    }

    static void Build(bool office)
    {
        var root=new GameObject(office?"OfficeDetails":"Furnishings");
        try
        {
            void Add(string name,string path)
            {
                var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/"+path+(path.EndsWith(".fbx")?"":".prefab"));
                if(!src)throw new System.IO.FileNotFoundException(path);
                var group=new GameObject(name).transform;
                group.SetParent(root.transform,false);
                void Copy(Transform tr,Transform parent)
                {
                    if(!tr.gameObject.activeSelf && tr!=src.transform)return;
                    var node=new GameObject(tr.name).transform;
                    node.SetParent(parent,false);
                    node.localPosition=tr==src.transform?Vector3.zero:tr.localPosition;
                    node.localRotation=tr.localRotation;
                    node.localScale=tr.localScale;
                    if(tr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh &&
                        tr.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled)
                    {
                        node.gameObject.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                        node.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mr.sharedMaterials;
                    }
                    foreach(Transform child in tr)Copy(child,node);
                }
                Copy(src.transform,group);
                var parts=group.GetComponentsInChildren<MeshRenderer>();
                if(parts.Length==0)throw new System.InvalidOperationException(path+" has no geometry");
                var bounds=parts[0].bounds;
                foreach(var part in parts)bounds.Encapsulate(part.bounds);
                group.GetChild(0).localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                Debug.Log($"Stage {name} {bounds.size:F3} {bounds.center:F3} {parts[0].sharedMaterial?.name}");
            }
            if(office)
            {
                // The artist's two plates share a single atlas. Their centred
                // pivots are deliberately different from the floor-based kit.
                RoomKitBuilder.Dress("PrisonSigns",.0011f,1024);
                RoomKitBuilder.Dress("Matthias",.0018f);
                foreach(string item in new[]{"PrisonSigns","Matthias"})
                {
                    var path="Assets/Art/RoomKit/"+item;
                    var model=AssetDatabase.LoadAssetAtPath<GameObject>(path+".fbx");
                    var surface=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
                    foreach(var filter in model.GetComponentsInChildren<MeshFilter>())
                    {
                        var part=new GameObject(filter.name).transform;
                        part.SetParent(root.transform,false);
                        part.gameObject.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=surface;
                        Debug.Log($"Office fitting {filter.name} {filter.sharedMesh.bounds:F4}");
                    }
                }
                foreach(string key in new[]{"MapTubes","LibraryBay","LibraryStacks","SurveyTable","KitBox","VigilChest","Crest","DrawstringBag"})
                    Add(key,"Art/RoomKit/"+key);
                // The hall's kit floor, RoomStyle hallway ceiling and actual hinged cell doorway.
                Add("HallFloor","Art/Prefabs/Floors/cobblestone_tiled.fbx");
                Add("HallCeiling","Art/Prefabs/Ceiling/Ceiling_plain.fbx");
                Add("OakDoor","Art/Prefabs/Doors/WoodenDoor_Prefab_PhysicsBased");
                Add("PrisonGate","Art/Prefabs/Doors/PrisonDoor_Prefab_PhysicsBased");
                GalleryDoor(root.transform.Find("PrisonGate"));
                Add("ShortCandle","Art/Models/Props/Candle_Single_01.fbx");
                Add("TallCandle","Art/Models/Props/Candle_Single_03.fbx");
                Add("Web","_Settings/PropSets/Regions/Pocket_Cobweb_Wall");
                Add("CornerWeb","Art/Models/Cobweb.fbx");
                Add("Canopy","Art/Models/Cobweb_ceiling.fbx");
                Add("Column","Art/Prefabs/Columns/Column_P");
                // The barracks wall uses different stonework. The cloth and rod
                // keep their original atlas and sit on a copy of the plain wall.
                Add("Standard","Art/Prefabs/Walls/Wall_Basic_P");
                var banner=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/RoomKit/CourtBanner.fbx");
                var pennant=new GameObject("Crossed swords");
                pennant.transform.SetParent(root.transform.Find("Standard"),false);
                pennant.AddComponent<MeshFilter>().sharedMesh=banner.GetComponentInChildren<MeshFilter>().sharedMesh;
                pennant.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/Art/Models/Materials/Material_WallBanner.mat");
                Add("Lantern","Art/Models/Props/Lantern_hanging.fbx");
                Add("Rubble","_Settings/PropSets/Regions/Pocket_Rubble_01");
                Add("Lock","Art/RoomKit/TreasuryLock");
                Add("Vault","Art/Prefabs/Archways/Archway_Stone_Doorway_P");
                Add("CourtGrille","Art/Prefabs/Doors/Archway_Portcullis_Prefab");
                Add("Drawer","Art/Prefabs/Props/Dresser_03_P");
            }
            else
            {
                Add("Stone","Art/Prefabs/Walls/Wall_Basic_P");
                Add("Window","Art/Prefabs/Walls/Wall_Basic_WindowBarred");
                Add("Slab","Art/Prefabs/Floors/Cobblestone_Floor_P");
                Add("Bars","Art/Prefabs/Archways/Arch_Basic_wBarsFull_P");
                Add("Arch","Art/Prefabs/Archways/Archway_Basic");
                Add("Pier","Art/Prefabs/Columns/CornerPillar_inside_P");
                Add("Shelf","Art/RoomKit/ScholarsShelf");
                Add("Chair","Art/Prefabs/Props/WoodenChair_P");
                Add("Table","Art/Prefabs/Props/WoodenTable_P");
                Add("Votive","Art/RoomKit/CourtLight");
                Add("Altar","Art/RoomKit/VigilAltar");
                Add("Seat","Art/RoomKit/RoyalSeat");
                Add("Guard","Art/RoomKit/CourtSentinel");
                Add("Crown","Art/RoomKit/RoyalRegalia");
                Add("Prisoner","Resources/Moss/Merrit");
                Add("Desk","Resources/Moss/WardenRegister");
                Add("Map","Art/RoomKit/AbbeyMap");
                Add("Candle","Art/Models/Shrine/Wall_Candles_01_P");
                foreach(var id in new[]{"EleanorVenn","KingsVigil","FirstLight","ChapelOfTheUnnamed","WardensPromise"})
                    Add(id,"Art/Paintings/"+id);
            }
            if(!PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Memories/"+root.name+".prefab"))
                throw new System.InvalidOperationException("Could not save memory kit");
        }
        finally{Object.DestroyImmediate(root);}
    }
}
