using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>Per-generation handoff from the furnishing pass to the populated dungeon.</summary>
    public sealed class RoomStories
    {
        public enum Resident { Any, Ogre, Kobold, Skeleton, Goblin, Slime }

        [System.Serializable]
        public struct Rule
        {
            public GameObject prefab;
            public Resident resident;
            [Tooltip("Leave empty for any eligible room.")]
            public RoomType[] rooms;
            [Range(0, 1)] public float chance;
        }

        readonly Dictionary<Room, List<Pose>> sites = new();
        readonly HashSet<Vector3Int> occupied = new();

        internal void Reserve(Vector3Int cell) => occupied.Add(cell);

        public void Offer(Room room, Vector3 position, Quaternion rotation)
        {
            if (room.Type is RoomType.Start or RoomType.Exit or RoomType.Merchant) return;
            if (!sites.TryGetValue(room, out var list)) sites.Add(room, list = new List<Pose>());
            list.Add(new Pose(position, rotation));
        }

        static Resident Identify(Transform mob)
        {
            if (mob.TryGetComponent<OgreEncounter>(out _)) return Resident.Ogre;
            if (mob.TryGetComponent<KoboldEncounter>(out _)) return Resident.Kobold;
            if (mob.TryGetComponent<SkeletonCombat>(out _)) return Resident.Skeleton;
            if (mob.TryGetComponent<GoblinBodyLanguage>(out _)) return Resident.Goblin;
            if (mob.TryGetComponent<SlimeCombat>(out _)) return Resident.Slime;
            return Resident.Any;
        }

        public void Place(DungeonVisualizer vis, DungeonGenerator gen)
        {
            if (sites.Count == 0) return;
            Transform root = null;
            var occupants = new HashSet<(Room, Resident)>();
            // Deferred destruction leaves inactive roots with the same name on rerolls.
            foreach (Transform group in vis.transform)
            {
                if (!group.gameObject.activeSelf) continue;
                if (group.name == "DungeonProps") root = group;
                if (group.name != "DungeonNpcs") continue;
                foreach (Transform mob in group)
                {
                    var cell = Vector3Int.FloorToInt((mob.position - vis.transform.position + Vector3.up * .25f) / vis.cellSize);
                    var room = gen.RoomAt(cell);
                    if (room != null) occupants.Add((room, Identify(mob)));
                }
            }
            if (!root) return;

            Physics.SyncTransforms();
            var used = new HashSet<GameObject>();
            var choices = new List<GameObject>();
            foreach (var room in gen.Rooms)
            {
                if (!sites.TryGetValue(room, out var list)) continue;
                var random = new HashStream(room.Bounds.min, gen.DecorSalt(11008));
                choices.Clear();
                // Resident-specific scenes take precedence over general room history.
                void Collect(bool requireResident)
                {
                    foreach (var rule in vis.roomStyle.stories)
                    {
                        if (!rule.prefab || used.Contains(rule.prefab)) continue;
                        if ((rule.resident != Resident.Any) != requireResident) continue;
                        if (requireResident && !occupants.Contains((room, rule.resident))) continue;
                        if (rule.rooms is { Length: > 0 } && System.Array.IndexOf(rule.rooms, room.Type) < 0) continue;
                        if (random.Next01() < rule.chance) choices.Add(rule.prefab);
                    }
                }
                Collect(true);
                if (choices.Count == 0) Collect(false);
                if (choices.Count == 0) continue;
                var prefab = choices[random.Next() % choices.Count];
                int start = random.Next() % list.Count;
                for (int i = 0; i < list.Count; i++)
                {
                    var pose = list[(start + i) % list.Count];
                    if (occupied.Contains(Vector3Int.FloorToInt((pose.position - vis.transform.position +
                        Vector3.up * .1f) / vis.cellSize))) continue;
                    // Keep the entire footprint inside its cell, including at the smallest supported tile size.
                    var rotation = pose.rotation * Quaternion.Euler(0, random.Next01() * 12f - 6f, 0);
                    if (Physics.CheckBox(pose.position + Vector3.up * .39f, new Vector3(1.22f, .31f, .83f),
                        rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    Object.Instantiate(prefab, pose.position, rotation, root);
                    used.Add(prefab);
                    break;
                }
            }
        }
    }
}
