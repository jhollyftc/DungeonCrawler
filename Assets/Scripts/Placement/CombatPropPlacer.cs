using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    static class CombatPropPlacer
    {
        internal static void Build(Transform dungeon)
        {
            var containers = new List<DestructibleProp>();
            foreach (var prop in dungeon.GetComponentsInChildren<DestructibleProp>())
                if (prop.enabled && prop.TryGetComponent<Carryable>(out var item) &&
                    (item.displayName == "Crate" || item.displayName == "Barrel"))
                    containers.Add(prop);
            if (containers.Count == 0) return;

            // Use the generated positions to vary selection without consuming
            // any layout or encounter RNG. Include containers inside clusters.
            containers.Sort((a,b) => Rank(a.transform).CompareTo(Rank(b.transform)));
            var barricade = Resources.Load<GameObject>("CombatProps/Barricade");
            int barriers = containers.Count / 6;
            var barrels = containers.FindAll(p => p.GetComponent<Carryable>().displayName == "Barrel");
            var crates = new List<DestructibleProp>();
            var ordinaryBarrels = new List<DestructibleProp>();
            int powder = Mathf.CeilToInt(barrels.Count / 3f);
            Physics.SyncTransforms();
            foreach (var prop in containers)
            {
                var t = prop.transform;
                // FBX containers stand on local Z. Keep their yaw only.
                var facing = Vector3.Cross(t.right,Vector3.up);
                var rotation = facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : Quaternion.identity;
                if (powder > 0 && barrels.Contains(prop) && prop.GetComponent<CapsuleCollider>())
                {
                    prop.gameObject.AddComponent<PowderBarrel>();
                    powder--;
                }
                else if (barriers > 0 && barricade && FreeStanding(t,rotation))
                {
                    Object.Instantiate(barricade,t.position,rotation,t.parent);
                    prop.gameObject.SetActive(false);
                    Object.Destroy(prop.gameObject);
                    barriers--;
                }
                else if (barrels.Contains(prop)) ordinaryBarrels.Add(prop);
                else crates.Add(prop);
            }
            // Reserve a share of actual crates even on barrel-heavy floors.
            Stock(crates, Mathf.CeilToInt(crates.Count / 4f));
            Stock(ordinaryBarrels, Mathf.RoundToInt(ordinaryBarrels.Count / 8f));
        }

        static void Stock(List<DestructibleProp> eligible, int count)
        {
            for (int i=0;i<count;i++)
            {
                var prop = eligible[i];
                prop.OnDestroyed += _ => HealingFlask.Drop(prop.gameObject);
            }
        }

        static uint Rank(Transform t)
        {
            var p = Vector3Int.RoundToInt(t.position * 100);
            uint h = unchecked((uint)(p.x*73856093 ^ p.y*19349663 ^ p.z*83492791));
            return h ^ (h >> 16);
        }

        static bool FreeStanding(Transform t, Quaternion rotation)
        {
            if (!Physics.Raycast(t.position+Vector3.up*.12f,Vector3.down,.21f,1,QueryTriggerInteraction.Ignore))
                return false;
            // Leave stacks, overhead sockets, adjacent walls and doors intact.
            foreach (var c in Physics.OverlapBox(t.position+Vector3.up*.65f,new Vector3(.5f,.6f,.34f),
                         rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(t)) return false;
            return true;
        }
    }
}
