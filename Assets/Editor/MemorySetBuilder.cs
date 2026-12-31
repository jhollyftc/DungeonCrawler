using UnityEngine;
using UnityEditor;

// Visual geometry only. Never instantiate live doors, loot, colliders, triggers,
// light scripts or NPC controllers when the player opens a memory.
public static class MemorySetBuilder
{
    [MenuItem("Tools/Forgotten/Rebuild memory furnishings")]
    public static void Bake()
    {
        var root=new GameObject("Furnishings");
        try
        {
            void Add(string name,string path)
            {
                var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/"+path+".prefab");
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
            if(!PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Memories/Furnishings.prefab"))
                throw new System.InvalidOperationException("Could not save memory kit");
        }
        finally{Object.DestroyImmediate(root);}
    }
}
