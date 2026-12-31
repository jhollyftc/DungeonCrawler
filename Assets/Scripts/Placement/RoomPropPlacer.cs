using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// A named draw sequence from the room's positional hash. Each pass
    /// (feature/scatter/ceiling/...) owns its own stream so tuning one pass's
    /// density or jitter never shifts another pass's draws.
    /// </summary>
    public class HashStream
    {
        readonly Vector3Int pos;
        readonly int seed;
        int n;

        public HashStream(Vector3Int pos, int seed)
        {
            this.pos = pos;
            this.seed = seed;
        }

        public int Next() => DungeonKitPlacer.Hash(pos, seed + n++);
        public float Next01() => (Next() % 10000) / 10000f;
    }

    /// <summary>
    /// One room's placement context: floor cells (stable order), reserved
    /// threshold cells, primary entrance + entering direction, and the zone
    /// classification of every floor cell. Computed by
    /// RoomPropPlacer.ComputeZones — the single source of truth shared by
    /// placement and DungeonVisualizer's colorCellsByZone debug gizmo.
    /// </summary>
    public class RoomZones
    {
        public List<Vector3Int> Floor = new List<Vector3Int>();
        public HashSet<Vector3Int> Reserved = new HashSet<Vector3Int>();
        public Vector3Int Entrance;
        public Vector3Int EnterDir;
        public Dictionary<Vector3Int, RoomZone> Zones = new Dictionary<Vector3Int, RoomZone>();
    }

    /// <summary>
    /// Places per-room-type props (from RoomStyle's PropSets) with an occupancy
    /// system that guarantees props never break the dungeon:
    ///   - Threshold cells (any floor cell at a doorway/arch opening) are
    ///     reserved — nothing places there.
    ///   - Blocking props (collider tiers) claim cells; after each blocking
    ///     placement a flood-fill confirms every threshold still reaches every
    ///     other. If not, that placement is rolled back and skipped.
    ///   - Décor never blocks; everything gets sub-cell jitter + yaw so the
    ///     3m grid disappears visually.
    /// Entry order per room: features first (they claim prime cells), then
    /// guaranteed counts, then chance scatter. Fully deterministic per layout.
    /// Meshes batch through PropInstancer; with no instancer (PrefabKit mode)
    /// everything spawns as full GameObjects so nothing is invisible.
    /// </summary>
    public static class RoomPropPlacer
    {
        static readonly Vector3Int[] HDirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        /// <summary>
        /// Classifies a room's floor cells into RoomZones (first match wins):
        ///   1. Entrance — reserved threshold cells, plus cells within 1 step.
        ///   2. Perimeter — wall-adjacent cells that aren't Entrance.
        ///   3. Back / Center — remainder, split by normalized distance along
        ///      the entrance axis (>= 0.66 of the way in = Back).
        /// Irregular rooms classify only real footprint cells; deterministic,
        /// no RNG draws.
        /// </summary>
        public static RoomZones ComputeZones(DungeonGenerator gen, Room room)
        {
            var grid = gen.Grid;
            bool Open(Vector3Int p) => grid.InBounds(p) && grid[p] != CellType.Empty;

            var rz = new RoomZones();
            int yFloor = room.Bounds.yMin;
            // Pit openings are excluded from the floor set entirely, which propagates to every
            // consumer of ComputeZones at once — zone classification, prop targets, the
            // entrance-axis maths and the threshold flood-fill. Without this the placer
            // cheerfully drops a chest into the void, and it fails SILENTLY.
            foreach (var c in room.Cells)
                if (c.y == yFloor && !room.Holes.Contains(c)) rz.Floor.Add(c);
            rz.Floor.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
            if (rz.Floor.Count == 0) return rz;

            // Room-side threshold cells from door records (covers satellite
            // closets, whose openings are Room↔Room and invisible to the
            // hallway-adjacency test below). Ladder feet count as thresholds
            // too: they're access points — props must never block the climb,
            // and the flood-fill must keep them reachable.
            var doorRoomCells = new HashSet<Vector3Int>();
            // Include the return route in the same connected floor check as a door.
            if(gen.Office!=null && room.Contains(gen.Office.cell))doorRoomCells.Add(gen.Office.cell);
            if(gen.Provision!=null && room.Contains(gen.Provision.cell))doorRoomCells.Add(gen.Provision.cell);
            if(gen.Refuge!=null && room.Contains(gen.Refuge.cell))doorRoomCells.Add(gen.Refuge.cell);
            if(gen.Ascent!=null && room.Contains(gen.Ascent.cell))doorRoomCells.Add(gen.Ascent.cell);
            if(gen.Descent!=null && room.Contains(gen.Descent.cell))doorRoomCells.Add(gen.Descent.cell);
            if(gen.Road!=null && room.Contains(gen.Road.cell))doorRoomCells.Add(gen.Road.cell);
            foreach (var door in gen.Doors)
            {
                doorRoomCells.Add(door.HallwayCell + door.Direction);
                doorRoomCells.Add(door.HallwayCell); // host side of satellite doors
            }
            foreach (var ladder in gen.Ladders)
            {
                doorRoomCells.Add(ladder.BaseCell);
                if (gen.PitAt(ladder.BaseCell) != null)
                    doorRoomCells.Add(ladder.BaseCell + Vector3Int.up * ladder.HeightCells + ladder.WallDir);
            }

            // A BRIDGE AND ITS LANDINGS ARE A DOORWAY. The deck is walkable — deliberately NOT
            // in room.Holes, or the threshold flood-fill can't cross it — so it needs reserving
            // like any other threshold, and so do the floor cells it lands on. A collider prop
            // at either end blocks the only crossing of a pit that may legitimately sever the
            // room, which is exactly why door thresholds are reserved: a doorway you can't walk
            // through isn't decorated, it's broken.
            foreach (var pit in gen.Pits)
                foreach (var c in pit.BridgeCells)
                {
                    if (room.Contains(c)) doorRoomCells.Add(c);
                    foreach (var d in HDirs)
                    {
                        Vector3Int landing = c + d;
                        if (room.Contains(landing) && !room.Holes.Contains(landing))
                            doorRoomCells.Add(landing);
                    }
                }

            // A CRAWLWAY MOUTH IS A DOORWAY, and a small one you enter on your knees — so a
            // blocking prop in front of it is worse than in a real doorway, not better. The
            // WallFaceRegistry's allowPropsInFront flag stops props SNAPPED to that wall, but
            // an unsnapped scatter prop lands wherever its cell put it and never consults a
            // wall face at all. Reserving the cell is the mechanism that actually holds,
            // exactly as it does for door thresholds and bridge landings above.
            foreach (var cw in gen.Crawlways)
            {
                foreach (var m in cw.Mouths)
                    if (room.Contains(m.OpenCell)) doorRoomCells.Add(m.OpenCell);
            }

            foreach (var c in rz.Floor)
            {
                if (doorRoomCells.Contains(c)) { rz.Reserved.Add(c); continue; }
                foreach (var d in HDirs)
                {
                    Vector3Int nb = c + d;
                    if (grid.InBounds(nb) && grid[nb] == CellType.Hallway)
                    {
                        rz.Reserved.Add(c);
                        break;
                    }
                }
            }

            // Primary entrance: first threshold in stable order, else the
            // room's interior cell.
            rz.Entrance = room.InteriorFloorCell;
            foreach (var c in rz.Floor)
                if (rz.Reserved.Contains(c)) { rz.Entrance = c; break; }

            // Direction from the entrance INTO the room. Zones and feature
            // walls (Back/Left/Right/Front) are named relative to this —
            // "which way you'd face walking in the door" — not
            // world-cardinal directions.
            rz.EnterDir = new Vector3Int(0, 0, 1); // degenerate fallback (no real threshold)
            foreach (var d in HDirs)
            {
                Vector3Int nb = rz.Entrance + d;
                if (Open(nb) && !room.Cells.Contains(nb)) { rz.EnterDir = -d; break; }
            }

            // Normalized depth along the entrance axis (0 = entrance side,
            // 1 = far side), from the floor cells' own extent — irregular
            // rooms just have no cells to classify in their bites.
            int minDot = int.MaxValue, maxDot = int.MinValue;
            foreach (var c in rz.Floor)
            {
                int dot = c.x * rz.EnterDir.x + c.z * rz.EnterDir.z;
                if (dot < minDot) minDot = dot;
                if (dot > maxDot) maxDot = dot;
            }
            float span = Mathf.Max(1, maxDot - minDot);

            foreach (var c in rz.Floor)
            {
                bool nearEntrance = rz.Reserved.Contains(c);
                if (!nearEntrance)
                    foreach (var d in HDirs)
                        if (rz.Reserved.Contains(c + d)) { nearEntrance = true; break; }

                RoomZone zone;
                if (nearEntrance) zone = RoomZone.Entrance;
                else
                {
                    bool wallAdjacent = false;
                    foreach (var d in HDirs)
                        if (!Open(c + d)) { wallAdjacent = true; break; }
                    if (wallAdjacent) zone = RoomZone.Perimeter;
                    else
                    {
                        float t = (c.x * rz.EnterDir.x + c.z * rz.EnterDir.z - minDot) / span;
                        zone = t >= 0.66f ? RoomZone.Back : RoomZone.Center;
                    }
                }
                rz.Zones[c] = zone;
            }
            return rz;
        }

        /// <summary>
        /// `packing` is DUNGEON-SCOPED and shared with the hallway and recess passes — a
        /// corridor prop can land in the cell next to a room prop, and a per-pass instance
        /// would let those two overlap across the boundary. A null argument creates a local
        /// one so a standalone call still arbitrates within itself.
        /// </summary>
        public static GameObject Build(DungeonGenerator gen, DungeonKit kit, RoomStyle style,
                                       float cellSize, Transform parent,
                                       InstancedDungeonRenderer instancer,
                                       WallFaceRegistry wallFaces = null,
                                       DecorPacking packing = null,
                                       RoomStories stories = null)
        {
            var root = new GameObject("DungeonProps");
            root.transform.SetParent(parent, false);
            if (style == null) return root;
            packing = packing ?? new DecorPacking();

            var grid = gen.Grid;
            bool Open(Vector3Int p) => grid.InBounds(p) && grid[p] != CellType.Empty;
            var hDirs = HDirs;
            var visuals = parent.GetComponent<DungeonVisualizer>();
            var accents = visuals ? visuals.roomAccents : null;

            var vaults = new HashSet<Room>();
            int totalPlaced = 0;
            // Socket diagnostics — sockets fail silently by design (skips are
            // legitimate outcomes), so the summary log says why.
            int socketFilled = 0, socketOutside = 0, socketReserved = 0, socketFlood = 0;

            var spawnType = parent.TryGetComponent<DungeonPlayerSpawner>(out var spawner) && spawner.spawnOnPlay
                ? spawner.spawnRoomType : RoomType.Start;
            var spawnRoom = gen.Rooms.Find(r => r.Type == spawnType);
            var lastTheme = new Dictionary<RoomType,PropSet>();
            for (int ri = 0; ri < gen.Rooms.Count; ri++)
            {
                Room room = gen.Rooms[ri];
                int firstAccent = accents?.Count ?? 0;
                var theme = new HashStream(room.Bounds.min, gen.DecorSalt(11000));
                PropSet set = style.PropsFor(room.Type, theme.Next01());
                // Give a repeated room type a second look before repeating a
                // layout. All rolls stay local to this room's theme stream.
                if (lastTheme.TryGetValue(room.Type, out var previous))
                    for (int retry=0; retry<5 && set==previous; retry++)
                        set = style.PropsFor(room.Type, theme.Next01());
                lastTheme[room.Type] = set;
                if (set == null || set.entries == null || set.entries.Count == 0) continue;

                int yFloor = room.Bounds.yMin;
                var regionOf = new Dictionary<PropSet.PropEntry, int>();

                // Independent per-pass RNG streams (deterministic, room-local).
                // Changing one pass's tuning must never shift another's draws.
                var featureStream = new HashStream(room.Bounds.min, gen.DecorSalt(11001));
                var scatterStream = new HashStream(room.Bounds.min, gen.DecorSalt(11002));
                var ceilingStream = new HashStream(room.Bounds.min, gen.DecorSalt(11003));
                var socketStream  = new HashStream(room.Bounds.min, gen.DecorSalt(11004));
                var wallStream    = new HashStream(room.Bounds.min, gen.DecorSalt(11005));
                var nearStream    = new HashStream(room.Bounds.min, gen.DecorSalt(11006));

                // ---- Floor cells, thresholds, entrance, zones ----
                // One shared computation (also drives the visualizer's
                // colorCellsByZone gizmo, so debug view and placement can
                // never disagree).
                var rz = ComputeZones(gen, room);
                var floor = rz.Floor;
                if (floor.Count == 0) continue;
                var reserved = rz.Reserved;
                if (room == spawnRoom || room.Type == RoomType.Start)
                    reserved.Add(room.InteriorFloorCell);
                if(gen.Refuge!=null && room.Contains(gen.Refuge.cell))
                for(int i=0;i<gen.Refuge.pierRows;i++)
                {
                    reserved.Add(gen.Refuge.Pier(i,-1));
                    reserved.Add(gen.Refuge.Pier(i,1));
                }
                Vector3Int entrance = rz.Entrance;
                Vector3Int enterDir = rz.EnterDir;
                var zones = rz.Zones;

                // True footprint centroid — used by RoomCenter features and
                // FaceRoomCenter scatter. NOT room.InteriorFloorCell, whose
                // bbox-center snap lands beside the notch in L/T/plus rooms.
                float sxAll = 0f, szAll = 0f;
                foreach (var c in floor) { sxAll += c.x + 0.5f; szAll += c.z + 0.5f; }
                Vector3 centroid = new Vector3(sxAll / floor.Count, yFloor, szAll / floor.Count);

                // A cell is placeable only if it's actual room floor — NOT an
                // interior-stair cell (StairLower/StairUpper carved inside the
                // room keep their spot in room.Cells, so `floor` still lists
                // them and they'd otherwise get props under/inside the stairs).
                // Stairs stay in `floor` so the flood-fill treats them as
                // walkable; they're just excluded as placement candidates.
                bool Placeable(Vector3Int c) => grid[c] == CellType.Room;

                var usedCells = new HashSet<Vector3Int>();        // one FLOOR prop per cell
                var usedCeilingCells = new HashSet<Vector3Int>(); // one CEILING prop per cell (separate plane)
                var blocked = new HashSet<Vector3Int>();          // collider-tier FLOOR cells

                // Floor props placed so far, with their entry Label — drives
                // NearPropAsset (attach beside a labeled host) and minSpacing
                // (keep same-Label props apart). Ceiling/wall live on other
                // planes and aren't tracked here.
                var placedProps = new List<(Vector3Int cell, string label, Quaternion rotation)>();
                bool TooCloseSameLabel(Vector3Int cell, string label, int minSpacing)
                {
                    if (minSpacing <= 0 || string.IsNullOrEmpty(label)) return false;
                    int minSq = minSpacing * minSpacing;
                    foreach (var (c, l, _) in placedProps)
                    {
                        if (l != label) continue;
                        int dx = c.x - cell.x, dz = c.z - cell.z;
                        if (dx * dx + dz * dz < minSq) return true;
                    }
                    return false;
                }

                // A pit can divide the walkable floor into banks already linked
                // by ladders below this plane. Preserve every existing connection
                // on each bank. Removing cells can only split groups, never join them.
                int ThresholdGroups()
                {
                    if (reserved.Count <= 1) return reserved.Count;
                    var open = new HashSet<Vector3Int>(floor);
                    open.ExceptWith(blocked);
                    var q = new Queue<Vector3Int>();
                    int groups = 0;
                    foreach (var start in reserved)
                    {
                        if (!open.Remove(start)) continue;
                        groups++;
                        q.Enqueue(start);
                        while (q.Count > 0)
                        {
                            var c = q.Dequeue();
                            foreach (var d in hDirs)
                                if (open.Remove(c+d)) q.Enqueue(c+d);
                        }
                    }
                    return groups;
                }
                int initialGroups = room.Holes.Count > 0 ? ThresholdGroups() : 1;
                bool ThresholdsConnected() => ThresholdGroups() <= initialGroups;

                // Test a feature's footprint before committing to the first
                // wall or centroid. Do not roll a different model per retry.
                bool CanAnchor(Vector3Int c)
                {
                    if (PropSnap.NearStair(grid,c) || !blocked.Add(c)) return false;
                    bool fits = ThresholdsConnected();
                    blocked.Remove(c);
                    return fits;
                }

                // ---- Placement helpers ----
                var frequency = new Dictionary<GameObject,int>();
                var floorHeights = set.entries.Any(e => e.clearAboveFurniture)
                    ? new Dictionary<Vector3Int,float>() : null;
                var renderers = new List<MeshRenderer>();
                GameObject PickPrefab(PropSet.PropEntry e, HashStream s)
                {
                    if (e.prefabs == null || e.prefabs.Length == 0) return null;
                    int start = s.Next() % e.prefabs.Length;
                    if (!e.varyModels || (e.anchor != PropAnchor.FloorScatter && e.anchor != PropAnchor.WallMounted))
                        return e.prefabs[start];
                    // A random starting point breaks ties without consuming extra draws.
                    GameObject choice = null;
                    int best = int.MaxValue;
                    for (int i=0; i<e.prefabs.Length; i++)
                    {
                        var model = e.prefabs[(start+i)%e.prefabs.Length];
                        if (!model) continue;
                        frequency.TryGetValue(model,out int count);
                        if (count == 0) return model;
                        if (count < best) { choice = model; best = count; }
                    }
                    return choice;
                }

                bool Blocking(PropTier t) => t != PropTier.StaticDecor;

                void Spawn(PropSet.PropEntry e, GameObject prefab, Vector3Int cell,
                           Vector3 worldPos, Quaternion rot)
                {
                    // The coffin shares the hinge but is never a treasure container.
                    if (prefab.TryGetComponent<ChestHinge>(out var chest) && chest.treasure && e.label!="Barrel" &&
                        (!TreasureChest.Allowed(room.Type) || !vaults.Add(room))) return;
                    // No instancer (PrefabKit mode): full GameObjects so the
                    // mesh path never silently vanishes.
                    GameObject placed=null;
                    System.Action<GameObject> remember=Application.isPlaying && prefab.TryGetComponent<Rigidbody>(out _) ? go=>placed=go : null;
                    PropTier tier = instancer != null ? e.tier : PropTier.FullGameObject;
                    // The imported water is a submesh of the stone. Keep both
                    // together so each fountain can have its own waterline and flow.
                    if (Application.isPlaying && e.label=="Fountain Wall")
                    {
                        tier=PropTier.FullGameObject;
                        int salt=DungeonKitPlacer.Hash(cell,gen.DecorSalt(79112));
                        remember=go=>FountainFlow.Install(go,salt,room.Type==RoomType.Start);
                    }
                    // Per-room emissive tint (opt-in per entry). Named args, never positional:
                    // PlaceProps takes `bool castShadows` before the material pair and
                    // UnityEngine.Object has an implicit operator bool, so a positional call
                    // COMPILES while silently shifting every argument (§12).
                    PropTint.Resolve(e, style, room, out var tintFrom, out var tintTo);
                    PropInstancer.PlaceProps(instancer, prefab,
                        new[] { new PropPlacement { position = worldPos, rotation = rot, configure=remember } },
                        tier, cellSize, root.transform,
                        replaceMat: tintFrom, withMat: tintTo);
                    if (!e.sharesTile) usedCells.Add(cell); // sharesTile doesn't reserve
                    // EVERY floor prop registers, packed or not. A packed entry ignores tile
                    // occupancy by definition, so without this it would happily drop rubble
                    // inside an ordinary crate. Registration draws nothing, so an unpacked
                    // dungeon is unaffected.
                    packing.Floor.Add(cell, worldPos, DecorPacking.RadiusFor(e, prefab));
                    placedProps.Add((cell, e.label, rot));  // for NearPropAsset + minSpacing
                    if (accents != null)
                        RoomAccent.Record(accents, firstAccent, room.Type, e.label, worldPos, rot);
                    frequency.TryGetValue(prefab,out int uses);
                    frequency[prefab] = uses + 1;
                    if (floorHeights != null)
                    {
                        prefab.GetComponentsInChildren(false,renderers);
                        floorHeights.TryGetValue(cell,out float top);
                        foreach (var r in renderers)
                            top = Mathf.Max(top,r.bounds.max.y-prefab.transform.position.y);
                        floorHeights[cell] = top;
                    }
                    totalPlaced++;
                    FillSockets(prefab, worldPos, rot, cell.y, 0, e.tintIntensity,placed);
                }

                // Resolves a placed prop's PropSockets and spawns children
                // (recursing one level: parent -> child -> grandchild). Reads
                // sockets from the PREFAB ASSET — décor-tier parents never
                // spawn a GameObject, so there is no instance to read from.
                // Children are independent placements (never parented), so
                // batching stays intact.
                // `tintIntensity` rides down from the ENTRY that placed the parent — this is a
                // sibling of Spawn, not nested inside it, so the entry is not in scope here.
                // Each socket still supplies its own material and opt-in; only the brightness
                // is inherited, since that belongs to the fitting as a whole.
                void FillSockets(GameObject parentPrefab, Vector3 parentPos, Quaternion parentRot, int parentCellY, int depth,
                                 float tintIntensity,GameObject support=null)
                {
                    if (depth >= 2) return; // cap: grandchildren spawn, but have no children
                    var sockets = parentPrefab.GetComponentsInChildren<PropSocket>(true);
                    if (sockets.Length == 0) return;
                    // Hierarchy order is stable, but sort by name anyway —
                    // belt-and-braces for the socket stream's determinism.
                    if (sockets.Length > 1)
                        System.Array.Sort(sockets, (a, b) => string.CompareOrdinal(a.name, b.name));

                    // The socket's world pose composes from the parent's FULL
                    // visual pose: placement * the prefab root's own rotation
                    // and scale (the same correction BuildProto/BuildFunctional
                    // apply internally). The child's PlaceProps call below then
                    // passes placement-only rotation again, per the invariant —
                    // composing root rotation on the mesh path too would
                    // double-rotate (see CLAUDE.md §5).
                    Transform parentRoot = parentPrefab.transform;
                    Matrix4x4 parentWorld =
                        Matrix4x4.TRS(parentPos, parentRot * parentRoot.rotation, parentRoot.lossyScale)
                        * parentRoot.worldToLocalMatrix;

                    foreach (var s in sockets)
                    {
                        if (s.childPrefabs == null || s.childPrefabs.Length == 0) continue;
                        if (socketStream.Next01() >= s.fillChance) continue;
                        GameObject child = s.childPrefabs[socketStream.Next() % s.childPrefabs.Length];
                        if (child == null) continue;

                        Matrix4x4 m = parentWorld * s.transform.localToWorldMatrix;
                        Quaternion childRot = m.rotation
                            * Quaternion.Euler(0f, (socketStream.Next01() - 0.5f) * 2f * s.yawJitter, 0f);
                        Vector3 jitter = new Vector3(
                            (socketStream.Next01() - 0.5f) * 2f * s.positionJitter, 0f,
                            (socketStream.Next01() - 0.5f) * 2f * s.positionJitter);
                        Vector3 childPos = (Vector3)m.GetColumn(3) + childRot * jitter;
                        if (room.Type is (RoomType.Study or RoomType.Library) && s.name=="Socket_Chair")
                        {
                            // Leave a clear approach to the writing strip and the sealed recipe.
                            var offset = new HashStream(room.Bounds.min,gen.DecorSalt(11120));
                            int side = offset.Next()%2==0 ? 1 : -1;
                            childPos += parentRot * new Vector3(side*(.42f+offset.Next01()*.14f),0,.22f);
                            childRot = Quaternion.Euler(0,side*(15+16*offset.Next01()),0)*childRot;
                        }

                        // Occupancy: a child that lands outside the room's
                        // footprint or on a reserved threshold is skipped (a
                        // table near a door must not push a chair into the
                        // doorway); blocking children claim their cell and
                        // respect the flood-fill like any other blocker.
                        // Cell Y comes from the PARENT's cell, never from the
                        // child's float Y: a chair socket authored exactly at
                        // floor height comes out of the matrix chain at
                        // y ≈ ±0.0001, and FloorToInt on the negative side
                        // would put it a story down — outside the footprint,
                        // silently skipping every child.
                        Vector3 local = (childPos - parent.position) / cellSize;
                        var cell = new Vector3Int(Mathf.FloorToInt(local.x), parentCellY, Mathf.FloorToInt(local.z));
                        if (!room.Contains(cell) || room.Holes.Contains(cell) || !Placeable(cell))
                            { socketOutside++; continue; }
                        if (reserved.Contains(cell)) { socketReserved++; continue; }
                        if (Blocking(s.childTier))
                        {
                            if (PropSnap.NearStair(grid,cell)) { socketReserved++; continue; }
                            bool newlyBlocked = blocked.Add(cell);
                            if (newlyBlocked && !ThresholdsConnected())
                            {
                                blocked.Remove(cell); // would seal a door off — skip
                                socketFlood++;
                                continue;
                            }
                        }

                        bool supported=support && childPos.y>parentPos.y+.32f && !s.name.Contains("Chair");
                        PropTier childTier = instancer != null && !supported ? s.childTier : PropTier.FullGameObject;
                        // The SOCKET carries the material and the opt-in (its child is a
                        // different prefab with a different material from its parent); the
                        // parent entry supplies the intensity.
                        PropTint.Resolve(s, tintIntensity, style, room,
                                         out var childTintFrom, out var childTintTo);
                        PropInstancer.PlaceProps(instancer, child,
                            new[] { new PropPlacement { position = childPos, rotation = childRot,
                                configure=supported ? go=>TableContents.Attach(support,go,childTintFrom,childTintTo) : null } },
                            childTier, cellSize, root.transform,
                            replaceMat: childTintFrom, withMat: childTintTo);
                        totalPlaced++;
                        socketFilled++;
                        FillSockets(child, childPos, childRot, cell.y, depth + 1, tintIntensity);
                    }
                }

                // NOTE: props do NOT get kit.globalVisualOffset — that offset
                // compensates the KIT assets' origin-above-base authoring; prop
                // prefabs with clean base origins sit at the nominal floor,
                // which is where the (offset-corrected) visual floor renders.
                Vector3 FloorWorld(Vector3Int cell, PropSet.PropEntry e, HashStream s)
                {
                    // Sub-cell jitter within a safe margin (keeps clear of
                    // walls, corner posts, and interior columns at lattice
                    // corners).
                    float range = e.subCellJitter * (cellSize * 0.5f - 0.7f);
                    float jx = (s.Next01() - 0.5f) * 2f * range;
                    float jz = (s.Next01() - 0.5f) * 2f * range;
                    return new Vector3((cell.x + 0.5f) * cellSize + jx,
                                       cell.y * cellSize,
                                       (cell.z + 0.5f) * cellSize + jz)
                           + parent.position;
                }

                // Snap-to-wall variant of FloorWorld: the prop origin sits
                // wallGap meters off the nominal wall plane; jitter applies
                // along the wall tangent only, so a row of snapped props
                // stays flush but still varies laterally.
                Vector3 FloorWorldSnapped(Vector3Int cell, PropSet.PropEntry e, HashStream s, Vector3Int wallDir)
                {
                    float range = e.subCellJitter * (cellSize * 0.5f - 0.7f);
                    float jt = (s.Next01() - 0.5f) * 2f * range;
                    Vector3 tangent = new Vector3(-wallDir.z, 0f, wallDir.x);
                    return new Vector3((cell.x + 0.5f) * cellSize, cell.y * cellSize, (cell.z + 0.5f) * cellSize)
                           + (Vector3)wallDir * (cellSize * 0.5f - e.wallGap)
                           + tangent * jt
                           + parent.position;
                }

                Quaternion ScatterYaw(PropSet.PropEntry e, HashStream s) =>
                    Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, s.Next01()), 0f);

                // The cell's nearest solid wall direction (stream-picked when
                // a corner cell touches several). Shared by the wall facing
                // rules AND snapToWall so a corner shelf can never face away
                // from one wall while snapping to the other. With
                // requirePropsAllowed, faces whose wall asset forbids props
                // (recessed niches etc.) are excluded — a corner cell then
                // snaps to its OTHER wall if that one allows props.
                Vector3Int? NearestWallDir(Vector3Int cell, HashStream s, bool requirePropsAllowed = false)
                {
                    var solids = new List<Vector3Int>();
                    foreach (var d in hDirs)
                    {
                        if (Open(cell + d)) continue;
                        if (requirePropsAllowed && wallFaces != null &&
                            !wallFaces.PropsAllowed(grid.Index(cell), d)) continue;
                        solids.Add(d);
                    }
                    if (solids.Count == 0) return null;
                    return solids[solids.Count == 1 ? 0 : s.Next() % solids.Count];
                }

                // Scatter yaw per FacingRule (A3). yawRange is applied ON TOP
                // of every facing direction (Random = identity base, so the
                // range IS the yaw) — narrow ranges give wall-aligned props
                // slight natural variation. Wall rules with no wall at the
                // cell fall back to the identity base (= Random).
                Quaternion ScatterRotation(PropSet.PropEntry e, Vector3Int cell, HashStream s, Vector3Int? wallDir)
                {
                    Vector3 dir = Vector3.zero;
                    switch (e.facing)
                    {
                        case FacingRule.FaceEntrance:
                            dir = new Vector3(entrance.x - cell.x, 0f, entrance.z - cell.z);
                            break;
                        case FacingRule.FaceRoomCenter:
                            dir = new Vector3(centroid.x - (cell.x + 0.5f), 0f, centroid.z - (cell.z + 0.5f));
                            break;
                        case FacingRule.FaceAwayFromNearestWall:
                            if (wallDir.HasValue) dir = -(Vector3)wallDir.Value; // back to the wall, facing the room
                            break;
                        case FacingRule.AlignWithWall:
                            if (wallDir.HasValue)
                            {
                                // Forward along the wall tangent; either way
                                // along it, picked per placement.
                                dir = Vector3.Cross(Vector3.up, -(Vector3)wallDir.Value);
                                if (s.Next() % 2 == 1) dir = -dir;
                            }
                            break;
                    }
                    Quaternion baseRot = dir.sqrMagnitude > 0.01f
                        ? Quaternion.LookRotation(dir.normalized)
                        : Quaternion.identity;
                    return baseRot * ScatterYaw(e, s);
                }

                bool TryPlaceAt(PropSet.PropEntry e, Vector3Int cell, Quaternion rot, Vector3 worldPos, HashStream s)
                {
                    GameObject prefab = PickPrefab(e, s);
                    if (prefab == null) return false;
                    return TryPlaceWith(e, prefab, cell, rot, worldPos);
                }

                // Split out so the PACKED path can pick its prefab FIRST — it needs the
                // prefab's clearance radius before it can test any candidate position, and
                // picking it afterwards would mean the number of draws depended on whether a
                // fit was found (golden rule 4).
                bool TryPlaceWith(PropSet.PropEntry e, GameObject prefab, Vector3Int cell, Quaternion rot, Vector3 worldPos)
                {
                    if (Blocking(e.tier))
                    {
                        // Keep the stair approach clear. ThresholdsConnected() below is a
                        // CELL flood-fill and happily passes a prop at a stair foot, but
                        // the navmesh doesn't — see PropSnap.NearStair.
                        if (PropSnap.NearStair(grid, cell)) return false;

                        if (blocked.Add(cell) && !ThresholdsConnected())
                        {
                            blocked.Remove(cell); // would seal a door off — skip
                            return false;
                        }
                    }
                    Spawn(e, prefab, cell, worldPos, rot);
                    return true;
                }

                // Eligible cells for an entry, hash-shuffled (never scan order).
                // FloorScatter and CeilingHung keep cells whose zone is in the
                // entry's preferredZones mask (multi-select), unless the
                // legacy allowCenter ("anywhere") toggle is on. A ceiling
                // cell's zone is its floor column's zone (same x/z cell).
                List<Vector3Int> Eligible(PropSet.PropEntry e, HashStream s)
                {
                    // Inside-corner is its own geometric selection (corners are
                    // inherently wall-adjacent) — don't also zone-filter it, or
                    // a non-Perimeter zone silently drops every corner.
                    bool zoneFilter = (e.anchor == PropAnchor.FloorScatter || e.anchor == PropAnchor.CeilingHung)
                                      && !e.allowCenter && !e.snapToInsideCorner;
                    // Ceiling props occupy their own plane — a floor rack and a
                    // ceiling light can share a cell.
                    var used = e.anchor == PropAnchor.CeilingHung ? usedCeilingCells : usedCells;
                    var list = new List<Vector3Int>();
                    foreach (var c in floor)
                    {
                        if (!Placeable(c) || reserved.Contains(c)) continue;
                        if (!e.sharesTile && used.Contains(c)) continue; // sharesTile ignores prop occupancy
                        if (zoneFilter && (e.preferredZones & (RoomZoneMask)(1 << (int)zones[c])) == 0) continue;
                        // Explicit entrance refusal, independent of the zone mask. Mostly
                        // redundant in rooms — clearing Entrance from preferredZones does the
                        // same — but it is applied here so the field means ONE thing across
                        // rooms and recesses, and recesses have no zones to clear.
                        if (e.avoidEntranceCell && zones[c] == RoomZone.Entrance) continue;
                        list.Add(c);
                    }
                    // Guaranteed entries must land somewhere — an empty zone
                    // (tiny room, L-bite ate it) falls back to any free cell.
                    // Chance scatter just places nothing: spilling it outside
                    // its authored zone would betray intent more than absence.
                    if (list.Count == 0 && zoneFilter && e.guaranteed)
                        foreach (var c in floor)
                            if (Placeable(c) && !reserved.Contains(c) && (e.sharesTile || !used.Contains(c))) list.Add(c);
                    int shuffleSalt = s.Next();
                    list.Sort((a, b) =>
                        DungeonKitPlacer.Hash(a, shuffleSalt).CompareTo(DungeonKitPlacer.Hash(b, shuffleSalt)));
                    return list;
                }

                // Keep the original seeded shuffle as a tie breaker. At a corner
                // the whole row shares a wall normal, including its last piece.
                bool ClearWall(Vector3Int c,Vector3Int d) =>
                    !Open(c+d) && (wallFaces==null || (wallFaces.PropsAllowed(grid.Index(c),d) &&
                    wallFaces.WallPropsAllowed(grid.Index(c),d) && !wallFaces.IsClaimed(grid.Index(c),d)));

                bool Walk(Vector3Int p)=>zones.ContainsKey(p) && Placeable(p) && !blocked.Contains(p)
                    && !gen.IsManholeOpening(p) && !PropSnap.NearStair(grid,p);

                // Check the working face before committing a host to a wall.
                // Prefer a continuous run with a spare mount for the fire.
                int KitchenSpace(Vector3Int c,Vector3Int d)
                {
                    if(!Walk(c-d))return -1;
                    int space=0;
                    var tangent=new Vector3Int(-d.z,0,d.x);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var p=c+side*tangent;
                        if(Walk(p) && Walk(p-d) && !reserved.Contains(p) && ClearWall(p,d))space++;
                    }
                    return space;
                }

                Dictionary<Vector3Int,Vector3Int> PlanRow(List<Vector3Int> cells, int limit, bool clear)
                {
                    var available = new HashSet<Vector3Int>(cells);
                    int best = 0;
                    float bestView = float.NegativeInfinity;
                    var fromDoor = new Vector3(entrance.x+.5f,yFloor,entrance.z+.5f);
                    var viewAxis = (centroid-fromDoor).normalized;
                    Vector3Int head = default, normal = default, step = default;
                    foreach (var c in cells)
                    foreach (var d in hDirs)
                    {
                        var tangent = new Vector3Int(-d.z,0,d.x);
                        int count = 0;
                        for (var p=c; count<limit && available.Contains(p); p+=tangent)
                        {
                            if (Open(p+d) || PropSnap.NearStair(grid,p) || (clear && (!ClearWall(p,d) || !Walk(p-d))) ||
                                (wallFaces!=null && !wallFaces.PropsAllowed(grid.Index(p),d))) break;
                            count++;
                        }
                        if (count==0 || count<best) continue;
                        // Among equally long runs prefer beds whose fronts can be
                        // seen on entry, close enough to read through the fog.
                        float view=0;
                        if(clear)
                        {
                            var toBeds=(Vector3)(c-entrance)+(Vector3)tangent*((count-1)*.5f);
                            view=2f*Vector3.Dot(viewAxis,toBeds.normalized)
                                +Vector3.Dot(d,toBeds.normalized)-.29f*toBeds.magnitude;
                        }
                        if(count==best && view<=bestView)continue;
                        best=count; bestView=view; head=c; normal=d; step=tangent;
                    }
                    var row = new Dictionary<Vector3Int,Vector3Int>();
                    for (int i=0; i<best; i++)
                    {
                        var cell=head+step*i;
                        row.Add(cell,normal);
                        cells.Remove(cell);
                        cells.Insert(i,cell);
                    }
                    return row;
                }

                int DirIndex(Vector3Int d) => d.x > 0 ? 0 : d.x < 0 ? 1 : d.z > 0 ? 2 : 3;

                // Lay short parallel runs beside a clear spine. A missing tile, pillar or
                // crossing breaks a run rather than pushing its end to a random wall.
                void PlaceAisles(PropSet.PropEntry e,HashStream rng)
                {
                    var anchor=placedProps.Find(p=>p.label==e.hostLabel);
                    if(anchor.label==null)return;
                    var front=Vector3Int.RoundToInt(anchor.rotation*Vector3.forward);
                    var across=new Vector3Int(-front.z,0,front.x);
                    int placed=0, firstSide=rng.Next()%2==0 ? 1 : -1;
                    for(int row=1;row<=4 && placed<e.maxPerRoom;row++)
                    {
                        var middle=anchor.cell+front*row;
                        if(!Walk(middle))break;
                        usedCells.Add(middle);
                        for(int side=firstSide;side!=0 && placed<e.maxPerRoom;side=side==firstSide?-side:0)
                        {
                            var c=middle+across*side;
                            if(!Walk(c)||reserved.Contains(c)||usedCells.Contains(c)||
                               !Walk(c+across*side)||!Walk(c+front)||NearEntry(c))continue;
                            var pos=parent.position+((Vector3)c+new Vector3(.5f,0,.5f))*cellSize;
                            pos+=(Vector3)front*((rng.Next01()-.5f)*.24f)-(Vector3)across*side*.24f;
                            if(TryPlaceAt(e,c,Quaternion.LookRotation(-side*across),pos,rng))placed++;
                        }
                    }
                    bool NearEntry(Vector3Int c)=>zones[c]==RoomZone.Entrance || gen.IsManholeOpening(c);
                }

                // Score the places a cook or guard could actually reach from the
                // host. Measuring from the working side avoids linking furniture
                // across a wall, missing floor, or a stairwell. Each run of bunks
                // shares one locker, even when it has several possible hosts.
                void PlaceCompanion(PropSet.PropEntry e)
                {
                    var rng=new HashStream(room.Bounds.min,gen.DecorSalt(11008+set.entries.IndexOf(e)));
                    if(rng.Next01()>=e.chancePerHost)return;
                    if(e.companionLayout==CompanionLayout.Aisle){PlaceAisles(e,rng);return;}
                    if(e.companionLayout==CompanionLayout.Runner)
                    {
                        var host=placedProps.Find(p=>p.label==e.hostLabel);
                        if(host.label==null)return;
                        var cell=host.cell+Vector3Int.RoundToInt(host.rotation*Vector3.forward);
                        if(!Walk(cell)||reserved.Contains(cell)||usedCells.Contains(cell))return;
                        var origin=parent.position+((Vector3)cell+new Vector3(.5f,0,.5f))*cellSize;
                        TryPlaceAt(e,cell,host.rotation,origin,rng);
                        return;
                    }
                    bool table=e.companionLayout==CompanionLayout.WorkTable;
                    bool storage=e.companionLayout==CompanionLayout.Stockroom;
                    float best=float.NegativeInfinity;
                    Vector3Int chosen=default, facing=default, approach=default;
                    foreach(var (host,label,rotation) in placedProps)
                    {
                        if(label!=e.hostLabel)continue;
                        var front=Vector3Int.RoundToInt(rotation*Vector3.forward);
                        var start=storage?host-front:host+front;
                        if(!Walk(start))continue;
                        var queue=new Queue<Vector3Int>();
                        var distance=new Dictionary<Vector3Int,int>{{start,0}};
                        queue.Enqueue(start);
                        while(queue.Count>0)
                        {
                            var aisle=queue.Dequeue();
                            int steps=distance[aisle];
                            foreach(var dir in hDirs)
                            {
                                var c=aisle+dir;
                                if(!Walk(c))continue;
                                if(steps<4 && distance.TryAdd(c,steps+1))queue.Enqueue(c);
                                if(c==start || usedCells.Contains(c) || reserved.Contains(c) ||
                                    TooCloseSameLabel(c,e.label,e.minSpacing))continue;
                                if(!table && (Open(c+dir) || (e.needsClearWall ? !ClearWall(c,dir) :
                                    wallFaces!=null && !wallFaces.PropsAllowed(grid.Index(c),dir))))continue;
                                if((c-host).sqrMagnitude>16)continue;
                                // The table faces the oven across the work area. For
                                // wall fittings prefer the same run, then turn a corner.
                                float score=table ? -steps*1.25f+rng.Next01()*2.4f : -steps*2f+rng.Next01()*1.6f;
                                if(table)
                                {
                                    if((c-host).sqrMagnitude<2)continue;
                                    score+=Vector3.Dot(dir,front)*1.6f;
                                    if(!Open(c+dir))score-=1.5f;
                                }
                                else if(storage)
                                {
                                    if(Vector3.Dot(c-host,front)>=0)continue;
                                    score-=Mathf.Abs(Vector3.Dot(c-host,rotation*Vector3.right))*1.4f;
                                    if(dir==-front)score+=4f;
                                }
                                else if(dir==-front)score+=2.7f;
                                if(score<=best || !CanAnchor(c))continue;
                                best=score;chosen=c;facing=-dir;approach=aisle;
                            }
                        }
                    }
                    if(float.IsNegativeInfinity(best))return;
                    var point=table?FloorWorld(chosen,e,rng):FloorWorldSnapped(chosen,e,rng,-facing);
                    var pose=Quaternion.LookRotation(facing)*ScatterYaw(e,rng);
                    if(!TryPlaceAt(e,chosen,pose,point,rng))return;
                    // A paired wall mount claims this face itself, before any paintings.
                    if(!table && e.needsClearWall && !set.entries.Any(m=>m.anchor==PropAnchor.WallMounted && m.hostLabel==e.label))
                        wallFaces?.Claim(grid.Index(chosen),-facing);
                    // Other groups can share the aisle. Keep ordinary scatter off it.
                    usedCells.Add(approach);
                }

                // Wall faces available to a WallMounted entry: every solid
                // face of every floor cell, minus faces whose wall asset
                // forbids props and faces already CLAIMED by a torch or an
                // earlier wall mount (one occupant per face). Hash-shuffled.
                List<(Vector3Int cell, Vector3Int dir)> WallFaces(HashStream s)
                {
                    var list = new List<(Vector3Int, Vector3Int)>();
                    foreach (var c in floor)
                    {
                        if (!Placeable(c)) continue; // no wall mounts off a stair cell
                        foreach (var d in hDirs)
                        {
                            if (Open(c + d)) continue; // need a solid wall
                            if (wallFaces != null &&
                                (!wallFaces.WallPropsAllowed(grid.Index(c), d) || wallFaces.IsClaimed(grid.Index(c), d)))
                                continue;
                            list.Add((c, d));
                        }
                    }
                    int salt = s.Next();
                    list.Sort((a, b) =>
                        DungeonKitPlacer.Hash(a.Item1, salt + DirIndex(a.Item2))
                            .CompareTo(DungeonKitPlacer.Hash(b.Item1, salt + DirIndex(b.Item2))));
                    return list;
                }

                // ---- Entry order (most-constrained first, so tight
                // placements claim their cells before flexible ones):
                //   0 Feature        — the centrepiece spot
                //   1 NearWallAsset and guaranteed pairs flanking a feature
                //   2 guaranteed     — must place N, but anywhere eligible
                //   3 scatter        — chance filler
                //   4 NearPropAsset  — beside a HOST PROP
                //   5 wall hangings that need clear space over the furniture
                // Stable sort preserves author order within a rank.
                var ordered = new List<PropSet.PropEntry>(set.entries);
                int Rank(PropSet.PropEntry e) =>
                    e.anchor == PropAnchor.Feature ? 0 :
                    e.anchor == PropAnchor.WallMounted && !string.IsNullOrEmpty(e.hostLabel) ? 2 :
                    e.anchor == PropAnchor.NearWallAsset ? 1 :
                    e.anchor == PropAnchor.NearPropAsset && e.companionLayout!=CompanionLayout.Adjacent ? 2 :
                    e.anchor == PropAnchor.NearPropAsset ? (e.guaranteed && e.flankHost ? 1 : 4) :
                    e.anchor == PropAnchor.WallMounted && e.clearAboveFurniture ? 5 :
                    e.guaranteed ? 2 : 3;
                ordered = ordered.OrderBy(Rank).ToList();

                // REGIONS RESOLVE ONCE PER ROOM, at its interior floor cell — never per cell.
                // A boundary slicing a room in half reads as a fault (one end webbed, the other
                // ivied); a room is one coherent space. Corridors and recesses resolve per cell
                // instead, where the gradient reads as the approach to somewhere. Same instinct
                // DungeonMapper follows: rooms reveal wholesale, corridors drip.
                //
                // Appended AFTER the sort, so every base entry draws first and base placement is
                // unchanged whether regions exist or not.
                if(RegionField.CanHost(room.Type)) gen.Regions.AppendEntries(room.InteriorFloorCell, ordered, regionOf);

                // Nearest free floor cell to the room's true centroid (hoisted
                // above — shared with FaceRoomCenter scatter facing).
                (Vector3Int cell, bool ok) PickRoomCenterCell(string spacingLabel, int minSpacing, bool retry = false)
                {
                    Vector3Int best = default; float bestDist = float.MaxValue; bool ok = false;
                    foreach (var c in floor)
                    {
                        if (!Placeable(c) || reserved.Contains(c) || usedCells.Contains(c)) continue;
                        if (TreasureChest.Allowed(room.Type) && PropSnap.NearStair(grid,c)) continue;
                        if (TooCloseSameLabel(c, spacingLabel, minSpacing)) continue;
                        float dist = (new Vector3(c.x + 0.5f, c.y, c.z + 0.5f) - centroid).sqrMagnitude;
                        if (dist < bestDist && (!retry || CanAnchor(c))) { bestDist = dist; best = c; ok = true; }
                    }
                    return (best, ok);
                }

                // Finds the named wall's run and a spot on it. targetNormal
                // is derived from enterDir, so Back/Left/Right/Front are
                // stable regardless of how this room is oriented on the grid.
                Vector3Int WallNormal(FeatureWallSide side) => side switch
                {
                    FeatureWallSide.Front => -enterDir,
                    FeatureWallSide.Right => new Vector3Int(enterDir.z, 0, -enterDir.x),
                    FeatureWallSide.Left  => new Vector3Int(-enterDir.z, 0, enterDir.x),
                    _ => enterDir,
                };

                (Vector3Int cell, Vector3Int normal, bool ok) PickWallSideCell(FeatureWallSide side, FeatureSpot spot,
                                                                               bool requirePropsAllowed,
                                                                               string spacingLabel, int minSpacing)
                {
                    Vector3Int targetNormal = WallNormal(side);

                    // Seed: first free cell (stable order) that's solid in
                    // exactly this direction. No seed = this room has no wall
                    // on that side (e.g. an L-bite ate it) — caller skips.
                    Vector3Int seed = default; bool found = false;
                    foreach (var c in floor)
                    {
                        if (!Placeable(c) || reserved.Contains(c) || usedCells.Contains(c) || Open(c + targetNormal)) continue;
                        seed = c; found = true; break;
                    }
                    if (!found) return (default, default, false);

                    Vector3Int tangent = new Vector3Int(-targetNormal.z, 0, targetNormal.x);

                    // Walk the wall run both ways from the seed (same outward
                    // normal); run ends are the room's real corners. Stair
                    // cells break the run (not placeable).
                    bool OnRun(Vector3Int c) =>
                        room.Cells.Contains(c) && c.y == yFloor && grid[c] == CellType.Room && !Open(c + targetNormal);
                    var run = new List<Vector3Int>();
                    Vector3Int cur = seed;
                    while (true) { cur -= tangent; if (!OnRun(cur)) break; run.Add(cur); }
                    run.Reverse();
                    run.Add(seed);
                    cur = seed;
                    while (true) { cur += tangent; if (!OnRun(cur)) break; run.Add(cur); }

                    // Target index along the run: middle for Center, one end
                    // for Corner (end picked by the stream).
                    int targetIdx = spot == FeatureSpot.Corner
                        ? (featureStream.Next() % 2 == 0 ? 0 : run.Count - 1)
                        : run.Count / 2;

                    // Nearest run cell to the target that's actually free
                    // (target itself may be reserved/used, or its wall asset
                    // may forbid props when the feature snaps to the wall).
                    Vector3Int? pick = null;
                    for (int r = 0; r < run.Count && pick == null; r++)
                    {
                        foreach (int idx in new[] { targetIdx - r, targetIdx + r })
                        {
                            if (idx < 0 || idx >= run.Count) continue;
                            var cand = run[idx];
                            if (reserved.Contains(cand) || usedCells.Contains(cand)) continue;
                            if (TooCloseSameLabel(cand, spacingLabel, minSpacing)) continue;
                            if (requirePropsAllowed && wallFaces != null &&
                                !wallFaces.PropsAllowed(grid.Index(cand), targetNormal)) continue;
                            pick = cand;
                            break;
                        }
                    }
                    return pick.HasValue ? (pick.Value, targetNormal, true) : (default, default, false);
                }

                // Direction a Feature entry's base yaw should look along,
                // before featureYaw is added. wallNormal is null for
                // RoomCenter placements (no wall to reference), in which case
                // Outward/Inward fall back to entrance-relative facing.
                Vector3 FeatureFacingDir(FeatureFacing facing, Vector3Int cell, Vector3Int? wallNormal)
                {
                    switch (facing)
                    {
                        case FeatureFacing.Outward:
                            if (wallNormal.HasValue) return -(Vector3)wallNormal.Value;
                            goto case FeatureFacing.FaceEntrance;
                        case FeatureFacing.Inward:
                            if (wallNormal.HasValue) return (Vector3)wallNormal.Value;
                            goto case FeatureFacing.FaceAwayFromEntrance;
                        case FeatureFacing.FaceAwayFromEntrance:
                            return new Vector3(cell.x - entrance.x, 0f, cell.z - entrance.z);
                        case FeatureFacing.FaceEntrance:
                        default:
                            return new Vector3(entrance.x - cell.x, 0f, entrance.z - cell.z);
                    }
                }

                // The room's vertical extent in CELLS. BuildFootprint writes a room's cells at
                // every Y within its bounds, so a two-storey hall really is 2 here.
                int roomHeightCells = Mathf.Max(1, room.Bounds.size.y);

                foreach (var e in ordered)
                {
                    // The sandbox still uses its exit hatch. The campaign has actual passages.
                    if (room.Type == RoomType.Exit && Campaign.Active && e.label == "TheWayOut") continue;
                    if (e.prefabs == null || e.prefabs.Length == 0) continue;

                    // Height requirement, checked ONCE per entry rather than per cell: it is a
                    // property of the ROOM, so a per-cell test would ask the same question
                    // dozens of times and give the same answer. A chandelier that needs two
                    // storeys simply does not apply to this room.
                    if (e.minRoomHeightCells > roomHeightCells) continue;

                    if (e.anchor == PropAnchor.Feature)
                    {
                        bool focal = e.guaranteed && room.Type is (RoomType.ThroneRoom or RoomType.Merchant
                            or RoomType.Shrine or RoomType.Kitchen or RoomType.Pantry or RoomType.Barracks
                            or RoomType.Treasury or RoomType.Library or RoomType.Study or RoomType.ChestVault or RoomType.Reliquary);
                        Vector3Int chosen; Vector3Int? wallNormal; bool foundCell;
                        if (e.featurePositionMode == FeaturePositionMode.RoomCenter)
                        {
                            var (cell, ok) = PickRoomCenterCell(e.label, e.minSpacing, focal);
                            chosen = cell; wallNormal = null; foundCell = ok;
                        }
                        else
                        {
                            var (cell, normal, ok) = PickWallSideCell(e.featureWallSide, e.featureSpot, e.snapToWall, e.label, e.minSpacing);
                            chosen = cell; wallNormal = ok ? normal : (Vector3Int?)null; foundCell = ok;
                            bool oven = room.Type==RoomType.Kitchen && e.label=="Oven";
                            bool Occupied(Vector3Int c, Vector3Int d) =>
                                wallFaces!=null && wallFaces.IsClaimed(grid.Index(c),d);
                            if (focal && (!ok || !CanAnchor(cell) || (oven &&
                                (Occupied(cell,normal) || KitchenSpace(cell,normal)<1))))
                            {
                                // The first run can end at a stair, a missing bank
                                // or a protected wall. Prefer another bay on the same
                                // side, then an adjacent wall with open floor in front.
                                foundCell = false;
                                float best = float.MaxValue;
                                var preferred = WallNormal(e.featureWallSide);
                                foreach (var c in floor)
                                {
                                    if (!Placeable(c) || reserved.Contains(c) || usedCells.Contains(c) ||
                                        TooCloseSameLabel(c,e.label,e.minSpacing)) continue;
                                    foreach (var d in hDirs)
                                    {
                                        if (Open(c+d) || !zones.ContainsKey(c-d)) continue;
                                        if (e.snapToWall && wallFaces!=null && !wallFaces.PropsAllowed(grid.Index(c),d)) continue;
                                        float score = ((Vector3)c + new Vector3(.5f,0,.5f) - centroid).magnitude
                                            - 12 * Vector3.Dot(d,preferred);
                                        if(oven)
                                        {
                                            int space=KitchenSpace(c,d);
                                            if(space<0)score+=200;
                                            else score-=space*18;
                                            if(Occupied(c,d))score+=60;
                                        }
                                        var tangent = new Vector3Int(-d.z,0,d.x);
                                        if (!zones.ContainsKey(c+tangent) || !zones.ContainsKey(c-tangent)) score += 6;
                                        if (score >= best || !CanAnchor(c)) continue;
                                        best = score; chosen = c; wallNormal = d; foundCell = true;
                                    }
                                }
                            }
                        }
                        // A crawlway behind the wall can invalidate the preferred
                        // face. Keep the reward freestanding and facing the door.
                        if (e.guaranteed && TreasureChest.Allowed(room.Type) &&
                            (!foundCell || PropSnap.NearStair(grid,chosen)))
                        {
                            (chosen, foundCell) = PickRoomCenterCell(e.label, e.minSpacing);
                            wallNormal = null;
                        }
                        if (!foundCell) continue;

                        Vector3 pos = new Vector3((chosen.x + 0.5f) * cellSize,
                                                  chosen.y * cellSize,
                                                  (chosen.z + 0.5f) * cellSize)
                                      + parent.position;
                        // Snap flush against the feature's own wall (throne
                        // backed to the wall instead of floating at the cell
                        // center, 1.5m off it).
                        if (e.snapToWall && wallNormal.HasValue)
                            pos += (Vector3)wallNormal.Value * (cellSize * 0.5f - e.wallGap);

                        Quaternion baseRot;
                        if (e.featureFacing == FeatureFacing.Fixed)
                        {
                            baseRot = Quaternion.identity;
                        }
                        else
                        {
                            Vector3 dir = FeatureFacingDir(e.featureFacing, chosen, wallNormal);
                            // The full-width counter must stay square to its 3m tile.
                            if (room.Type == RoomType.Merchant && !wallNormal.HasValue)
                                dir = -enterDir;
                            baseRot = dir.sqrMagnitude > 0.01f
                                ? Quaternion.LookRotation(dir.normalized)
                                : Quaternion.identity;
                        }
                        Quaternion rot = baseRot * Quaternion.Euler(0f, e.featureYaw, 0f);
                        if(TryPlaceAt(e, chosen, rot, pos, featureStream) && wallNormal.HasValue &&
                            (room.Type==RoomType.Kitchen && e.label=="Oven" || room.Type is RoomType.Library or RoomType.Study))
                        {
                            usedCells.Add(chosen-wallNormal.Value);
                            wallFaces?.Claim(grid.Index(chosen),wallNormal.Value);
                        }
                    }
                    else if (e.anchor == PropAnchor.CeilingHung)
                    {
                        int ceilY = room.Bounds.yMax; // top plane of the room
                        float ceilWorldY = ceilY * cellSize;

                        // HOW MUCH FURTHER A HANGING PROP MUST DROP TO READ THE WAY IT DOES IN A
                        // SINGLE-STOREY ROOM. `Bounds.yMax` is exclusive, so a 1-cell room is
                        // exactly one storey and this is zero — which means corridors, alcoves,
                        // prisons and chambers can never trigger it, since a hard generator rule
                        // keeps all of them one cell tall. Only a tall ROOM pays anything out.
                        float hangDrop = (room.Bounds.yMax - room.Bounds.yMin - 1) * cellSize;
                        // Inside-corner snap wins over grid/wall-snap.
                        bool insideCorner = e.snapToInsideCorner;
                        bool gridLayout = !insideCorner && e.ceilingLayout == CeilingLayout.Grid;
                        int stride = Mathf.Max(1, e.gridStride);
                        // Corner-snap (single wall) is a Scatter feature; a grid
                        // places at cell centers on the lattice.
                        bool cornerSnap = !insideCorner && !gridLayout && e.snapToCeilingWall;
                        bool wantsWall = cornerSnap ||
                                         e.facing == FacingRule.FaceAwayFromNearestWall ||
                                         e.facing == FacingRule.AlignWithWall;
                        bool packed = DecorPacking.Engaged(e);
                        packing.WarnIfRefused(e);

                        // Grid membership, anchored to the room corner. A
                        // PERIMETER cell steps ALONG its wall (every `stride`
                        // cells down the wall) — a 2D lattice would drop whole
                        // walls whose fixed coordinate isn't on the lattice,
                        // which is why perimeter grids came out nearly empty.
                        // An INTERIOR cell uses the true 2D lattice (light grid
                        // across the ceiling).
                        bool OnCeilingGrid(Vector3Int c)
                        {
                            if (stride <= 1) return true;
                            int dx = c.x - room.Bounds.xMin, dz = c.z - room.Bounds.zMin;
                            bool wallX = !Open(c + new Vector3Int(1, 0, 0)) || !Open(c + new Vector3Int(-1, 0, 0));
                            bool wallZ = !Open(c + new Vector3Int(0, 0, 1)) || !Open(c + new Vector3Int(0, 0, -1));
                            if (wallX && wallZ) return dx % stride == 0 || dz % stride == 0; // corner
                            if (wallX) return dz % stride == 0;  // left/right wall runs along z
                            if (wallZ) return dx % stride == 0;  // top/bottom wall runs along x
                            return dx % stride == 0 && dz % stride == 0; // interior 2D lattice
                        }

                        var cells = Eligible(e, ceilingStream);
                        int placedCount = 0;
                        int want = e.guaranteed ? e.count : int.MaxValue;
                        foreach (var c in cells)
                        {
                            if (placedCount >= want) break;
                            // Skipped BEFORE the chance roll so gaps come only
                            // from chance, not lattice misses.
                            if (gridLayout && !OnCeilingGrid(c)) continue;
                            // Inside-corner: only concave-corner cells qualify.
                            Vector3Int ca = default, cb = default;
                            if (insideCorner &&
                                !PropSnap.TryInsideCorner(grid, c, null, false, ceilingStream.Next(), out ca, out cb))
                                continue;
                            if (!e.guaranteed)
                            {
                                if (e.maxPerRoom > 0 && placedCount >= e.maxPerRoom) break;
                                if (ceilingStream.Next01() >= e.chancePerCell * gen.Regions.MultiplierAt(regionOf, e, room.InteriorFloorCell)) continue;
                            }
                            Vector3Int? wallDir = wantsWall ? NearestWallDir(c, ceilingStream, cornerSnap) : null;
                            // A corner-snap entry belongs against a wall: no
                            // (props-allowed) wall at the cell = skip.
                            if (cornerSnap && !wallDir.HasValue) continue;

                            // One position / one rotation, exactly as before — shared with the
                            // packed path so the two can never disagree about where a prop of
                            // this entry may land. Packing changes only how many darts are
                            // thrown and which is kept.
                            Vector3 Candidate()
                            {
                                float range = e.subCellJitter * (cellSize * 0.5f - 0.7f);
                                Vector3 centre = new Vector3((c.x + 0.5f) * cellSize, ceilWorldY, (c.z + 0.5f) * cellSize);
                                if (insideCorner)
                                    return centre + PropSnap.CornerOffset(ca, cb, cellSize, e.wallGap) + parent.position;
                                if (cornerSnap)
                                {
                                    Vector3 tangent = new Vector3(-wallDir.Value.z, 0f, wallDir.Value.x);
                                    return centre + (Vector3)wallDir.Value * (cellSize * 0.5f - e.wallGap)
                                           + tangent * ((ceilingStream.Next01() - 0.5f) * 2f * range)
                                           + parent.position;
                                }
                                return new Vector3(centre.x + (ceilingStream.Next01() - 0.5f) * 2f * range,
                                                   ceilWorldY,
                                                   centre.z + (ceilingStream.Next01() - 0.5f) * 2f * range)
                                       + parent.position;
                            }
                            Quaternion Rotation() =>
                                insideCorner
                                    ? Quaternion.LookRotation(PropSnap.CornerFacing(ca, cb).normalized)
                                      * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, ceilingStream.Next01()), 0f)
                                    : ScatterRotation(e, c, ceilingStream, wallDir);

                            // Ceiling plane: no floor blocking / flood-fill (a
                            // hanging prop doesn't obstruct walking), own used-set.
                            void SpawnCeiling(GameObject prefab, Vector3 at, Quaternion r)
                            {
                                PropTier ctier = instancer != null ? e.tier : PropTier.FullGameObject;
                                PropTint.Resolve(e, style, room, out var ceilTintFrom, out var ceilTintTo);
                                // Static lamps have no joints. Hang them on a repeated segment
                                // of the original cage chain, keeping an extra 75 cm in tall bays.
                                if (e.suspension && e.tier == PropTier.StaticDecor && hangDrop > .75f)
                                {
                                    var links = new PropPlacement[Mathf.FloorToInt(hangDrop / .75f) - 1];
                                    for (int i = 0; i < links.Length; i++)
                                    {
                                        links[i] = new PropPlacement { position = at, rotation = r };
                                        at.y -= .75f;
                                    }
                                    PropInstancer.PlaceProps(instancer, e.suspension, links, ctier,
                                        cellSize, root.transform, castShadows: false);
                                }
                                // A prop that hangs on a chain lengthens it here, through the
                                // configure hook, so the joints are re-anchored in the same
                                // frame they were built and before the first physics step. The
                                // hook is only attached in a tall room, so an ordinary ceiling
                                // prop never pays even a GetComponent for it.
                                System.Action<GameObject> hang = !e.suspension && hangDrop > 0.01f
                                    ? (go => HangingChain.Extend(go, hangDrop, instancer))
                                    : (System.Action<GameObject>)null;
                                PropInstancer.PlaceProps(instancer, prefab,
                                    new[] { new PropPlacement { position = at, rotation = r, configure = hang } },
                                    ctier, cellSize, root.transform,
                                    replaceMat: ceilTintFrom, withMat: ceilTintTo);
                                if (!e.sharesTile) usedCeilingCells.Add(c); // sharesTile doesn't reserve
                                if (accents!=null && room.Type==RoomType.Merchant && e.label=="Trade lamps")
                                    RoomAccent.Record(accents,firstAccent,room.Type,e.label,at,r);
                                // Registers whether packed or not — see DecorPacking. The
                                // ceiling is its own plane, so a hanging lantern never
                                // arbitrates against the floor prop under it.
                                packing.Ceiling.Add(c, at, DecorPacking.RadiusFor(e, prefab));
                                totalPlaced++;
                                placedCount++;
                            }

                            if (packed)
                            {
                                // Draw order fixed at prefab → rotation → attempts; see the
                                // matching note in the FloorScatter path.
                                int items = DecorPacking.RollCount(e, ceilingStream);
                                for (int item = 0; item < items; item++)
                                {
                                    GameObject pk = PickPrefab(e, ceilingStream);
                                    Quaternion prot = Rotation();
                                    bool fit = packing.TryFit(packing.Ceiling, c,
                                        DecorPacking.RadiusFor(e, pk), e.packingAttempts,
                                        Candidate, out Vector3 ppos);
                                    if (!fit || pk == null) continue;
                                    if (placedCount >= want) continue;
                                    if (!e.guaranteed && e.maxPerRoom > 0 && placedCount >= e.maxPerRoom) continue;
                                    SpawnCeiling(pk, ppos, prot);
                                }
                                continue;
                            }

                            Quaternion rot = Rotation();
                            Vector3 pos = Candidate();
                            GameObject cprefab = PickPrefab(e, ceilingStream);
                            if (cprefab == null) continue;
                            SpawnCeiling(cprefab, pos, rot);
                        }
                    }
                    else if (e.anchor == PropAnchor.WallMounted)
                    {
                        // Mounted ON wall faces (banners, shields). No floor
                        // occupancy — a wall mount doesn't block movement — so
                        // no flood-fill; it just claims its face so a torch or
                        // another mount won't share it.
                        var faces = WallFaces(wallStream);
                        if(room.Type==RoomType.Pantry && e.label=="Dry stores")
                        {
                            // The only two free tiles may connect opposite entrances.
                            // In that case a hanging cupboard leaves the entire floor clear.
                            if(placedProps.Any(p=>p.label=="Rations"))continue;
                            faces.RemoveAll(f=>usedCells.Contains(f.cell)||!Walk(f.cell));
                        }
                        if(!string.IsNullOrEmpty(e.hostLabel))
                        {
                            var host=placedProps.Find(p=>p.label==e.hostLabel);
                            if(host.label!=null)
                            {
                                var wall=-Vector3Int.RoundToInt(host.rotation*Vector3.forward);
                                faces.RemoveAll(f=>f.cell!=host.cell || f.dir!=wall);
                            }
                            else if(e.label=="Abbey map")faces.RemoveAll(f=>usedCells.Contains(f.cell));
                            else continue;
                        }
                        int placedCount = 0;
                        int want = e.guaranteed ? e.count : int.MaxValue;
                        foreach (var (c, d) in faces)
                        {
                            if (placedCount >= want) break;
                            if (e.avoidEntranceCell && reserved.Contains(c)) continue;
                            if (e.clearAboveFurniture && floorHeights != null &&
                                floorHeights.TryGetValue(c,out float top) &&
                                top+.05f > e.mountHeight-e.mountHeightJitter) continue;
                            if (!e.guaranteed)
                            {
                                if (e.maxPerRoom > 0 && placedCount >= e.maxPerRoom) break;
                                if (wallStream.Next01() >= e.chancePerCell * gen.Regions.MultiplierAt(regionOf, e, room.InteriorFloorCell)) continue;
                            }
                            GameObject prefab = PickPrefab(e, wallStream);
                            if (prefab == null) continue;

                            float h = e.mountHeight + (e.mountHeightJitter > 0f
                                ? (wallStream.Next01() - 0.5f) * 2f * e.mountHeightJitter : 0f);
                            Vector3 tangent = new Vector3(-d.z, 0f, d.x);
                            float latRange = e.subCellJitter * (cellSize * 0.5f - 0.3f);
                            float lat = (wallStream.Next01() - 0.5f) * 2f * latRange;
                            Vector3 pos = new Vector3((c.x + 0.5f) * cellSize, c.y * cellSize, (c.z + 0.5f) * cellSize)
                                          + (Vector3)d * (cellSize * 0.5f - e.wallGap) // out to the face, then off it
                                          + tangent * lat
                                          + Vector3.up * h
                                          + parent.position;
                            Quaternion rot = Quaternion.LookRotation(-(Vector3)d) // forward = away from wall
                                             * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, wallStream.Next01()), 0f);

                            PropTier tier = instancer != null ? e.tier : PropTier.FullGameObject;
                            PropTint.Resolve(e, style, room, out var wallTintFrom, out var wallTintTo);
                            PropInstancer.PlaceProps(instancer, prefab,
                                new[] { new PropPlacement { position = pos, rotation = rot } },
                                tier, cellSize, root.transform,
                                replaceMat: wallTintFrom, withMat: wallTintTo);
                            if (e.varyModels)
                            {
                                frequency.TryGetValue(prefab, out int uses);
                                frequency[prefab] = uses + 1;
                            }
                            wallFaces?.Claim(grid.Index(c), d);
                            totalPlaced++;
                            placedCount++;
                        }
                    }
                    else if (e.anchor == PropAnchor.FloorScatter)
                    {
                        bool insideCorner = e.snapToInsideCorner;
                        bool wantsWall = !insideCorner && (e.snapToWall ||
                                         e.facing == FacingRule.FaceAwayFromNearestWall ||
                                         e.facing == FacingRule.AlignWithWall);
                        bool packed = DecorPacking.Engaged(e);
                        packing.WarnIfRefused(e);
                        var cells = Eligible(e, scatterStream);
                        var row = e.wallRun && e.snapToWall && !insideCorner
                            ? PlanRow(cells,e.guaranteed ? e.count : e.maxPerRoom>0 ? e.maxPerRoom : cells.Count,e.needsClearWall)
                            : null;
                        int placedCount = 0;
                        int want = e.guaranteed ? e.count : int.MaxValue;
                        foreach (var c in cells)
                        {
                            if (placedCount >= want) break;
                            if (e.needsClearWall && usedCells.Contains(c)) continue;
                            if(e.label=="Lost colors" && !Walk(c))continue;
                            // Keep same-Label props apart (statues, etc.).
                            if (TooCloseSameLabel(c, e.label, e.minSpacing)) continue;
                            // Inside-corner: only concave-corner cells qualify.
                            Vector3Int ca = default, cb = default;
                            if (insideCorner &&
                                !PropSnap.TryInsideCorner(grid, c, null, false, scatterStream.Next(), out ca, out cb))
                                continue;
                            if (!e.guaranteed)
                            {
                                if (e.maxPerRoom > 0 && placedCount >= e.maxPerRoom) break;
                                if (scatterStream.Next01() >= e.chancePerCell * gen.Regions.MultiplierAt(regionOf, e, room.InteriorFloorCell)) continue;
                            }
                            Vector3Int? wallDir = row!=null && row.TryGetValue(c,out var along) ? along :
                                wantsWall ? NearestWallDir(c, scatterStream, e.snapToWall) : null;
                            // A snap entry belongs against a wall: a cell with
                            // no (props-allowed) wall is skipped, not placed
                            // floating at its center.
                            if (e.snapToWall && !insideCorner && !wallDir.HasValue) continue;
                            if (e.needsClearWall && (!wallDir.HasValue || !ClearWall(c,wallDir.Value) || !Walk(c-wallDir.Value))) continue;

                            // One position, the way it has always worked. Shared by the packed
                            // path below as its dart-thrower, so the two can never disagree
                            // about WHERE a prop of this entry may land — packing changes only
                            // how many darts are thrown and which one is kept.
                            Vector3 Candidate() =>
                                insideCorner
                                    ? new Vector3((c.x + 0.5f) * cellSize, c.y * cellSize, (c.z + 0.5f) * cellSize)
                                      + PropSnap.CornerOffset(ca, cb, cellSize, e.wallGap) + parent.position
                                    : e.snapToWall
                                        ? FloorWorldSnapped(c, e, scatterStream, wallDir.Value)
                                        : FloorWorld(c, e, scatterStream);
                            Quaternion Rotation() =>
                                insideCorner
                                    ? Quaternion.LookRotation(PropSnap.CornerFacing(ca, cb).normalized)
                                      * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, scatterStream.Next01()), 0f)
                                    : ScatterRotation(e, c, scatterStream, wallDir);

                            if (packed)
                            {
                                // ---- SUB-CELL PACKED PATH ----
                                // DRAW ORDER IS FIXED: count, then per item prefab → rotation →
                                // attempts. The prefab must come FIRST because its clearance
                                // radius is what every candidate is tested against, and it is
                                // drawn even when nothing fits — so the number of draws per
                                // item never depends on the outcome (golden rule 4).
                                int items = DecorPacking.RollCount(e, scatterStream);
                                for (int item = 0; item < items; item++)
                                {
                                    GameObject pk = PickPrefab(e, scatterStream);
                                    Quaternion prot = Rotation();
                                    bool fit = packing.TryFit(packing.Floor, c,
                                        DecorPacking.RadiusFor(e, pk), e.packingAttempts,
                                        Candidate, out Vector3 ppos);
                                    // Caps are checked AFTER the draws, never as a break, so a
                                    // full room doesn't shorten the stream for everything after
                                    // it. Not fitting is silent: it is décor.
                                    if (!fit || pk == null) continue;
                                    if (placedCount >= want) continue;
                                    if (!e.guaranteed && e.maxPerRoom > 0 && placedCount >= e.maxPerRoom) continue;
                                    if (TryPlaceWith(e, pk, c, prot, ppos)) placedCount++;
                                }
                                continue;
                            }

                            Quaternion rot = Rotation();
                            Vector3 pos = Candidate();
                            if (TryPlaceAt(e, c, rot, pos, scatterStream))
                            {
                                placedCount++;
                                if(e.needsClearWall && wallDir.HasValue)
                                {
                                    wallFaces?.Claim(grid.Index(c),wallDir.Value);
                                    usedCells.Add(c-wallDir.Value);
                                }
                            }
                        }
                        // Open galleries can have doors on every usable wall.
                        // Put a camp bed on the open floor only if the whole
                        // footprint, including the bedside crate, fits one tile.
                        if (placedCount==0 && (room.Type==RoomType.Barracks && e.label=="Bedrolls" ||
                            room.Type==RoomType.Armory && e.label=="Watch swords"))
                        {
                            var (c,free)=PickRoomCenterCell(e.label,e.minSpacing,true);
                            if (free && zones[c]!=RoomZone.Entrance)
                            {
                                var pos=parent.position+((Vector3)c+new Vector3(.5f,0,.5f))*cellSize;
                                TryPlaceAt(e,c,Quaternion.LookRotation(-enterDir),pos,scatterStream);
                            }
                        }
                    }
                    else if (e.anchor == PropAnchor.NearPropAsset)
                    {
                        // Place beside already-placed floor props whose Label
                        // matches Host Label. Cell-adjacency (a free neighbor
                        // cell) prevents overlap; occupancy + spacing rules
                        // still apply, so no doorways/stairs/overlaps.
                        if (string.IsNullOrEmpty(e.hostLabel)) continue;
                        if(e.companionLayout!=CompanionLayout.Adjacent)
                        {
                            PlaceCompanion(e);
                            continue;
                        }
                        var hosts = placedProps.Where(p => p.label == e.hostLabel).ToList();
                        foreach (var (host, _, facing) in hosts)
                        {
                            if (nearStream.Next01() >= e.chancePerHost) continue;
                            if (e.flankHost)
                            {
                                Vector3 right = facing * Vector3.right;
                                var axis = Mathf.Abs(right.x) >= Mathf.Abs(right.z) ? Vector3Int.right : Vector3Int.forward;
                                var match = PickPrefab(e, nearStream);
                                if (!match) continue;
                                for (int sign=-1; sign<=1; sign+=2)
                                {
                                    var side = host + axis * sign;
                                    if (!room.Contains(side) || room.Holes.Contains(side) || !Placeable(side) ||
                                        reserved.Contains(side) || usedCells.Contains(side) ||
                                        TooCloseSameLabel(side,e.label,e.minSpacing)) continue;
                                    if (e.needsClearWall)
                                    {
                                        // The wall behind the host may end at a doorway or turn.
                                        // Each flank needs its own solid, unoccupied backing.
                                        var wall = Vector3Int.RoundToInt(facing * Vector3.back);
                                        if (wall.sqrMagnitude != 1 || !ClearWall(side,wall) || !Walk(side-wall)) continue;
                                        var at = FloorWorldSnapped(side,e,nearStream,wall);
                                        if (TryPlaceWith(e,match,side,Quaternion.LookRotation(-wall),at))
                                        {
                                            wallFaces?.Claim(grid.Index(side),wall);
                                            usedCells.Add(side-wall);
                                        }
                                        continue;
                                    }
                                    TryPlaceWith(e, match, side, facing * ScatterYaw(e,nearStream),
                                        FloorWorld(side,e,nearStream));
                                }
                                continue;
                            }
                            // Free neighbor cells (8-dir), hash-ordered so the
                            // side chosen is deterministic but varied.
                            var neighbors = new List<Vector3Int>();
                            for (int dx = -1; dx <= 1; dx++)
                                for (int dz = -1; dz <= 1; dz++)
                                {
                                    if (dx == 0 && dz == 0) continue;
                                    var n = new Vector3Int(host.x + dx, host.y, host.z + dz);
                                    if (!room.Contains(n) || room.Holes.Contains(n) || !Placeable(n)) continue;
                                    if (reserved.Contains(n) || usedCells.Contains(n)) continue;
                                    if (TooCloseSameLabel(n, e.label, e.minSpacing)) continue;
                                    neighbors.Add(n);
                                }
                            if (neighbors.Count == 0) continue;
                            int salt = nearStream.Next();
                            neighbors.Sort((a, b) =>
                                DungeonKitPlacer.Hash(a, salt).CompareTo(DungeonKitPlacer.Hash(b, salt)));
                            foreach (var cell in neighbors)
                                if (TryPlaceAt(e, cell, ScatterYaw(e, nearStream),
                                    FloorWorld(cell, e, nearStream), nearStream)) break;
                        }
                    }
                    else if (e.anchor == PropAnchor.NearWallAsset)
                    {
                        // Place BESIDE a labeled feature wall (firewood next to
                        // a fireplace), snapped to that same wall — never ON the
                        // feature cell (that would cover it). Feature faces are
                        // recorded by the kit placer; match Host Label.
                        if (wallFaces == null || string.IsNullOrEmpty(e.hostLabel)) continue;
                        foreach (var (fc, d, lbl) in wallFaces.FeatureFaces)
                        {
                            if (lbl != e.hostLabel) continue;
                            // Floor props attach only to floor-level features
                            // (a woodpile by a hearth, not a mid-wall banner).
                            if (fc.y != room.Bounds.yMin || !room.Cells.Contains(fc)) continue;
                            if (nearStream.Next01() >= e.chancePerHost) continue;
                            // Candidates: the two neighbors ALONG the wall (NOT
                            // the feature cell itself) — beside, not in front —
                            // each still fronting that same wall.
                            Vector3Int tangent = new Vector3Int(-d.z, 0, d.x);
                            var cands = new List<Vector3Int> { fc + tangent, fc - tangent };
                            var valid = new List<Vector3Int>();
                            foreach (var cc in cands)
                            {
                                if (!room.Cells.Contains(cc) || !Placeable(cc)) continue;
                                if (reserved.Contains(cc) || usedCells.Contains(cc)) continue;
                                if (Open(cc + d)) continue; // must still front the same wall
                                if (TooCloseSameLabel(cc, e.label, e.minSpacing)) continue;
                                valid.Add(cc);
                            }
                            if (valid.Count == 0) continue;
                            int salt = nearStream.Next();
                            valid.Sort((a, b) =>
                                DungeonKitPlacer.Hash(a, salt).CompareTo(DungeonKitPlacer.Hash(b, salt)));
                            Vector3Int cell = valid[0];
                            // Face into the room (away from the wall) + variation.
                            Quaternion rot = Quaternion.LookRotation(-(Vector3)d)
                                * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, nearStream.Next01()), 0f);
                            Vector3 pos = FloorWorldSnapped(cell, e, nearStream, d);
                            TryPlaceAt(e, cell, rot, pos, nearStream);
                        }
                    }
                }

                foreach(var site in gen.Regions.Sites)
                    if(room.Contains(site.Cell))
                        RegionDressing.Dress(gen,room,rz,cellSize,site,root.transform,instancer,
                            wallFaces,packing,accents);

                // Keep the floor and wall restrictions from this pass. The inhabitants
                // aren't known until the navigation surface and spawn posts exist.
                if (stories != null)
                {
                    var stream = new HashStream(room.Bounds.min, gen.DecorSalt(11007));
                    foreach (var c in floor)
                    {
                        if (!Placeable(c) || reserved.Contains(c) || usedCells.Contains(c) ||
                            blocked.Contains(c) || PropSnap.NearStair(grid, c)) continue;
                        var wall = NearestWallDir(c, stream, true);
                        if (!wall.HasValue) continue;
                        var p = parent.position + new Vector3(c.x + .5f, c.y, c.z + .5f) * cellSize
                            + (Vector3)wall.Value * (cellSize * .5f - 1.36f);
                        if (packing.Floor.Fits(c, new Vector2(p.x, p.z), 1.44f))
                            stories.Offer(room, p, Quaternion.LookRotation(-(Vector3)wall.Value));
                    }
                }
            }

            if (totalPlaced > 0)
                Debug.Log($"[Dungeon] {totalPlaced} prop(s) placed. Sockets: {socketFilled} filled" +
                          (socketOutside + socketReserved + socketFlood > 0
                              ? $", skipped {socketOutside} outside footprint, {socketReserved} on thresholds, {socketFlood} flood-fill"
                              : "") + ".");
            return root;
        }
    }
}
