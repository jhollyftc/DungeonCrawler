using UnityEditor;
using UnityEngine;

// Like the office, the kitchen needs only the visible parts of dungeon props.
// Keep their colliders, sockets, loot, sounds and live fire out of the memory.
public static class ProvisionKitBuilder
{
    const string Output = "Assets/Resources/Memories/ProvisionKit.prefab";

    [MenuItem("Tools/Forgotten/Rebuild provision hall furnishings")]
    public static void Build()
    {
        var root = new GameObject("ProvisionKit");
        try
        {
            void Add(string name, string path, float turnHeight = 0)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/" + path);
                if (!src) throw new System.IO.FileNotFoundException(path);
                var group = new GameObject(name).transform;
                group.SetParent(root.transform, false);
                void Copy(Transform tr, Transform parent)
                {
                    if (!tr.gameObject.activeSelf && tr != src.transform) return;
                    var node = new GameObject(tr.name).transform;
                    node.SetParent(parent, false);
                    node.localPosition = tr == src.transform ? Vector3.zero : tr.localPosition;
                    node.localRotation = tr.localRotation;
                    node.localScale = tr.localScale;
                    if (tr.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                        tr.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled)
                    {
                        node.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                        node.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                    }
                    foreach (Transform child in tr) Copy(child, node);
                    if (node.childCount == 0 && !node.GetComponent<MeshRenderer>())
                        Object.DestroyImmediate(node.gameObject);
                }
                Copy(src.transform, group);
                var parts = group.GetComponentsInChildren<MeshRenderer>();
                if (parts.Length == 0) throw new System.InvalidOperationException(path + " has no geometry");
                var bounds = parts[0].bounds;
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                // The bowl flips about its centre. Both the lip and the foot
                // must land on the counter after the half turn.
                if (turnHeight > 0)
                {
                    group.GetChild(0).localPosition -= bounds.center;
                    group.localScale = Vector3.one * (turnHeight / bounds.size.y);
                }
                else group.GetChild(0).localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                Debug.Log($"Provision hall {name} {bounds.size:F3} {bounds.center:F3} {parts[0].sharedMaterial?.name}");
            }

            foreach (var key in new[] { "CraneHearth", "WashStation", "ProvisionShelf", "DryingBraid",
                         "RootBasket", "SuppliesCrock", "CooksBoard", "OliveCrockSetting", "CutWheelSetting" })
                Add(key, "RoomKit/" + key + ".prefab");
            Add("Oven", "Prefabs/Props/Oven.prefab");
            Add("Cask", "Prefabs/Props/Barrel_CarryObj.prefab");
            Add("Crate", "Prefabs/Props/Crate_CarryObj.prefab");
            Add("Sacks", "Models/Props/Sacks.fbx");
            Add("PotRack", "Models/Props/Pot_rack.fbx");
            Add("Bowl", "Models/Props/bowl_small_p.prefab", .12f);
            PrefabUtility.SaveAsPrefabAsset(root, Output, out var saved);
            if (!saved) throw new System.InvalidOperationException("Could not save " + Output);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
