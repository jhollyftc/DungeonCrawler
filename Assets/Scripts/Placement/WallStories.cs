using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>Dress the foot of an actual rendered wall after ordinary furnishings have claimed space.</summary>
    public sealed class WallStories
    {
        public enum Anchor { Collapse, Tallies, Footings, Plain }
        [System.Serializable]
        public struct Rule
        {
            public GameObject prefab;
            public Anchor anchor;
            public RoomType[] rooms;
            public bool allowHallway;
            [Range(0f, 1f)] public float chance;
            [Min(0)] public int perFloor;
            [Tooltip("Local X and Z footprint in metres, centered at the root.")]
            public Vector2 footprint;
        }

        readonly List<(Vector3Int cell, Quaternion rotation, Anchor anchor, Room room)> candidates = new();

        readonly HashSet<Vector3Int> dry = new();
        readonly Mesh[] floors;

        public WallStories(Mesh[] floors) => this.floors = floors;

        internal void Offer(Stonework.Pick finish, Mesh source, Material material, bool changed)
        {
            var palette = finish.palette;
            if (source != palette.masonry)
            {
                // A solid navigation slab can still have a pool rendered above it.
                if (floors != null && System.Array.IndexOf(floors, source) >= 0) dry.Add(finish.cell);
                return;
            }
            Anchor anchor;
            if (material == palette.countingDays) anchor = Anchor.Tallies;
            else if (finish.prison) return;
            else if (changed && material == palette.fault) anchor = Anchor.Collapse;
            else if (changed && material == palette.seep) anchor = Anchor.Footings;
            else if (material == palette.originalWall) anchor = Anchor.Plain;
            else return;
            candidates.Add((finish.cell, finish.rotation, anchor, finish.room));
        }

        internal void Place(DungeonVisualizer vis, DungeonGenerator gen, InstancedDungeonRenderer renderer,
                            WallFaceRegistry faces, DecorPacking packing, RoomStories stories)
        {
            foreach (var site in candidates)
                if (site.anchor == Anchor.Tallies)
                    faces.ReserveMarking(gen.Grid.Index(site.cell), Vector3Int.RoundToInt(site.rotation * Vector3.back));
            if (candidates.Count == 0 || dry.Count == 0) return;
            var doors = new HashSet<Vector3Int>();
            foreach (var door in gen.Doors) doors.Add(door.HallwayCell);
            var reserved = HallwayPropPlacer.ReservedFloor(gen, doors);
            var checkedRooms = new HashSet<Room>();
            var dressed = new HashSet<Room>();
            var used = new List<Vector3Int>();
            var stream = new HashStream(Vector3Int.zero, gen.DecorSalt(11019));
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = stream.Next() % (i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            // The shuffle settles ties. Prefer a matching room over corridor fallback.
            var roomFirst = new List<(Vector3Int cell, Quaternion rotation, Anchor anchor, Room room)>();
            foreach (var site in candidates) if (site.room != null) roomFirst.Add(site);
            foreach (var site in candidates) if (site.room == null) roomFirst.Add(site);
            Physics.SyncTransforms();
            foreach (var rule in vis.roomStyle.wallStories)
            {
                if (!rule.prefab || rule.perFloor <= 0 || stream.Next01() >= rule.chance) continue;
                float half = rule.footprint.x * .5f, depth = rule.footprint.y * .5f;
                if (half <= 0 || half > 1.15f || depth <= 0 || depth > .56f) continue;
                int count = 0;
                foreach (var (cell, rotation, anchor, room) in rule.anchor == Anchor.Plain ? roomFirst : candidates)
                {
                    if (anchor != rule.anchor || reserved.Contains(cell) || !dry.Contains(cell)) continue;
                    var type = gen.Grid[cell];
                    if (type == CellType.Room)
                    {
                        if (room == null || cell.y != room.Bounds.yMin || room.Holes.Contains(cell) ||
                            room.Type is RoomType.Start or RoomType.Exit or RoomType.Merchant) continue;
                        if (rule.rooms is { Length: > 0 } && System.Array.IndexOf(rule.rooms, room.Type) < 0) continue;
                        if (dressed.Contains(room) && anchor != Anchor.Collapse) continue;
                        if (checkedRooms.Add(room)) reserved.UnionWith(RoomPropPlacer.ComputeZones(gen, room).Reserved);
                        if (reserved.Contains(cell)) continue;
                    }
                    else if (type == CellType.Hallway)
                    {
                        if (!rule.allowHallway || gen.IsAlcoveCell(cell)) continue;
                    }
                    else if (type != CellType.Prison || anchor != Anchor.Tallies) continue;
                    if (!gen.NeedsSlabBetween(cell + Vector3Int.down, cell) || gen.PitAt(cell) != null ||
                        PropSnap.NearStair(gen.Grid, cell)) continue;

                    Vector3 inward = rotation * Vector3.forward;
                    var face = Vector3Int.RoundToInt(-inward);
                    int index = gen.Grid.Index(cell);
                    if (!faces.PropsAllowed(index, face) || faces.IsClaimed(index, face)) continue;
                    bool clear = true;
                    foreach (var prior in used)
                        if ((prior - cell).sqrMagnitude < 5) { clear = false; break; }
                    if (!clear) continue;

                    var center = vis.transform.position + ((Vector3)cell + new Vector3(.5f, 0, .5f)) * vis.cellSize;
                    var at = center - inward * (vis.cellSize * .5f - .29f - depth);
                    // A short row of discs covers the entire rectangle, including its corners.
                    Vector3 step = rotation * Vector3.right * (half * 2f / 3f);
                    float radius = Mathf.Sqrt(depth * depth + half * half / 9f);
                    for (int k = -1; k <= 1; k++)
                    {
                        var p = at + k * step;
                        if (!packing.Floor.Fits(cell, new Vector2(p.x, p.z), radius)) { clear = false; break; }
                    }
                    if (!clear || Physics.CheckBox(at + Vector3.up * .46f, new Vector3(half, .37f, depth),
                        rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    // Only repeated piles vary in scale. Shrinking keeps the checked footprint conservative.
                    float scale = rule.perFloor > 1 ? .8f + .2f * Stonework.Roll(cell, gen.DecorSalt(11020)) / 99f : 1f;
                    // One roll per arrangement, independent of the furnishing stream and world origin.
                    int glowcaps = rule.prefab.name == "SporeHarvest"
                        ? 2 + DungeonKitPlacer.Hash(cell, gen.DecorSalt(11031)) % 3 : 0;
                    renderer.AddInstance(rule.prefab, Matrix4x4.TRS(at, rotation, Vector3.one * scale),
                        castShadows: false, glowcapYield: glowcaps);
                    for (int k = -1; k <= 1; k++) packing.Floor.Add(cell, at + k * step, radius);
                    stories?.Reserve(cell);
                    used.Add(cell);
                    if (room != null) dressed.Add(room);
                    if (++count >= rule.perFloor) break;
                }
            }
        }
    }
}
