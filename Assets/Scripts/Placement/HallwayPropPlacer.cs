using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Places the global corridor prop set (RoomStyle.hallwayProps) — debris,
    /// cobwebs, roots. Hallways aren't rooms: no zones, no centroid, no
    /// entrance, so this is a separate pass from RoomPropPlacer. It scans
    /// CellType.Hallway cells directly and supports the anchors that make
    /// sense in a corridor:
    ///   - FloorScatter  (snapToWall + facing rules; zone fields ignored)
    ///   - CeilingHung   (scatter or Grid stride ALONG the corridor)
    ///   - WallMounted   (torch-negotiated via WallFaceRegistry)
    /// Feature is a room concept and is skipped.
    ///
    /// Safety: a corridor is the through-route. Décor never blocks. A blocking
    /// (collider-tier) prop runs a connectivity check over the hallway+stair
    /// network — if it would sever any door from another, it's rolled back.
    /// In a 1-wide corridor every cell is a chokepoint, so blocking props
    /// naturally only land in wide spots / junctions.
    ///
    /// Deterministic: one global HashStream per pass (anchored at origin, so
    /// distinct from RoomPropPlacer's per-room 110xx streams).
    /// </summary>
    public static class HallwayPropPlacer
    {
        static readonly Vector3Int[] HDirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        internal static HashSet<Vector3Int> ReservedFloor(DungeonGenerator gen, HashSet<Vector3Int> doorCells)
        {
            var reserved = new HashSet<Vector3Int>(doorCells);
            if(gen.Cavern!=null)reserved.Add(gen.Cavern.Cell);
            if(gen.Refuge!=null)reserved.Add(gen.Refuge.cell);
            if(gen.Office!=null)reserved.Add(gen.Office.cell);
            if(gen.Provision!=null)reserved.Add(gen.Provision.cell);
            if(gen.Ascent!=null)reserved.Add(gen.Ascent.cell);
            if(gen.Descent!=null)reserved.Add(gen.Descent.cell);
            if(gen.Road!=null)reserved.Add(gen.Road.cell);

            // The corridor tile in front of each alcove is reserved too: debris piled exactly
            // where you'd stand to look into a niche hides the niche.
            foreach (var a in gen.Alcoves) reserved.Add(a.HallCell);

            // A PORTCULLIS CELL IS A DOORWAY, and a moving one. A crate under a gate is a gate
            // that cannot close — and unlike a door, which shoves obstructions aside with hinge
            // torque, this one is kinematic and simply drives through or stops on top of them.
            foreach (var g in gen.Gates)
                if (g.Kind == GateKind.Portcullis) reserved.Add(g.Cell);

            // Every crawlway MOUTH, for the same reason and a stronger one — a grate is a
            // doorway you enter on your knees, so a crate in front of it doesn't clutter the
            // entrance, it seals it. All three kinds are covered: both ends of the bore, and the
            // sewer chamber's own entry tile. THE CHAMBER ONE IS NOT OPTIONAL — chamber cells
            // are typed Hallway (that is what earns them free walls and floors), so this pass
            // scatters corridor debris inside them like anywhere else, and its entry tile is
            // both the tightest cell in the chamber and the only way out.
            foreach (var cw in gen.Crawlways)
            {
                foreach (var m in cw.Mouths) reserved.Add(m.OpenCell);
                foreach (var ch in cw.Chambers) reserved.Add(ch.MouthCell);
            }
            return reserved;
        }

        /// <summary>
        /// `packing` is DUNGEON-SCOPED and shared with the room and recess passes. Corridors
        /// are the pass this matters most for: a corridor prop routinely lands in the cell
        /// beside a room prop, and a per-pass instance would let the two overlap at exactly
        /// the seam a player notices. Null creates a local one.
        /// </summary>
        public static GameObject Build(DungeonGenerator gen, RoomStyle style, float cellSize, Transform parent,
                                       InstancedDungeonRenderer instancer, WallFaceRegistry wallFaces = null,
                                       DecorPacking packing = null)
        {
            var root = new GameObject("DungeonHallwayProps");
            root.transform.SetParent(parent, false);
            if (style == null) return root;
            packing = packing ?? new DecorPacking();
            PropSet set = style.HallwayProps();
            if (set == null || set.entries == null || set.entries.Count == 0) return root;

            var grid = gen.Grid;
            bool Open(Vector3Int p) => grid.InBounds(p) && grid[p] != CellType.Empty;
            bool Walkable(Vector3Int p) => grid.InBounds(p) &&
                (grid[p] == CellType.Hallway || grid[p] == CellType.StairLower || grid[p] == CellType.StairUpper);

            // All corridor floor cells, stable order.
            //
            // ALCOVE CELLS ARE EXCLUDED. They are typed Hallway so the kit gives them walls and
            // floors for free, which means they would otherwise collect generic corridor debris
            // on top of whatever RecessPropPlacer put there — burying the statue the alcove
            // exists to show. Alcove contents are per-KIND and belong to that pass alone.
            var cells = new List<Vector3Int>();
            for (int i = 0; i < grid.Length; i++)
                if (grid[i] == CellType.Hallway && !gen.IsAlcoveCell(grid.Position(i)) &&
                    gen.Office?.cell!=grid.Position(i) && gen.Provision?.cell!=grid.Position(i) &&
                    gen.Cavern?.Cell!=grid.Position(i) && gen.Refuge?.cell!=grid.Position(i))
                    cells.Add(grid.Position(i));
            if (cells.Count == 0) return root;
            cells.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z != b.z ? a.z.CompareTo(b.z) : a.y.CompareTo(b.y));

            // Door hallway cells: reserved (no debris in a doorway) AND the
            // connectivity anchors the passability check must keep joined.
            var doorCells = new HashSet<Vector3Int>();
            foreach (var d in gen.Doors) doorCells.Add(d.HallwayCell);
            var reserved = ReservedFloor(gen, doorCells);

            var usedFloor = new HashSet<Vector3Int>();
            var usedCeiling = new HashSet<Vector3Int>();
            var blocked = new HashSet<Vector3Int>();

            // All doors mutually reachable across the walkable network minus
            // blocked cells. The hallway net is small; a BFS per blocking
            // placement is fine (and only blocking tiers pay for it).
            bool Connected()
            {
                if (doorCells.Count <= 1) return true;
                Vector3Int start = default; bool have = false;
                foreach (var c in doorCells) { start = c; have = true; break; }
                if (!have) return true;
                var seen = new HashSet<Vector3Int> { start };
                var q = new Queue<Vector3Int>();
                q.Enqueue(start);
                while (q.Count > 0)
                {
                    var c = q.Dequeue();
                    foreach (var d in HDirs)
                    {
                        var n = c + d;
                        if (blocked.Contains(n) || seen.Contains(n) || !Walkable(n)) continue;
                        seen.Add(n);
                        q.Enqueue(n);
                    }
                    // Vertical step through stacked stair cells (the only
                    // vertical connectors in the corridor network).
                    foreach (var d in new[] { Vector3Int.up, Vector3Int.down })
                    {
                        var n = c + d;
                        if (blocked.Contains(n) || seen.Contains(n) || !Walkable(n)) continue;
                        seen.Add(n);
                        q.Enqueue(n);
                    }
                }
                foreach (var c in doorCells)
                    if (!seen.Contains(c)) return false;
                return true;
            }

            var scatterStream = new HashStream(Vector3Int.zero, gen.DecorSalt(12002));
            var ceilingStream = new HashStream(Vector3Int.zero, gen.DecorSalt(12003));
            var wallStream = new HashStream(Vector3Int.zero, gen.DecorSalt(12005));

            bool Blocking(PropTier t) => t != PropTier.StaticDecor;

            GameObject Pick(PropSet.PropEntry e, HashStream s) =>
                (e.prefabs == null || e.prefabs.Length == 0) ? null : e.prefabs[s.Next() % e.prefabs.Length];

            // Takes the ENTRY, not just a tier, so the per-room emissive tint resolves here
            // rather than at each call site. A corridor passes a null Room, which PropTint
            // resolves to the style's DEFAULT torch colour — the same fallback the kit shell
            // uses for a cell in no room, so a corridor candle and the wall behind it cannot
            // end up different colours.
            void Place(PropSet.PropEntry e, GameObject prefab, Vector3 pos, Quaternion rot)
            {
                PropTier t = instancer != null ? e.tier : PropTier.FullGameObject;
                PropTint.Resolve(e, style, null, out var tintFrom, out var tintTo);
                PropInstancer.PlaceProps(instancer, prefab,
                    new[] { new PropPlacement { position = pos, rotation = rot } },
                    t, cellSize, root.transform,
                    replaceMat: tintFrom, withMat: tintTo);
            }

            // Nearest solid wall of a corridor cell (stream-picked among ties),
            // optionally requiring the wall face allows props.
            Vector3Int? NearestWall(Vector3Int cell, HashStream s, bool requirePropsAllowed)
            {
                var solids = new List<Vector3Int>();
                foreach (var d in HDirs)
                {
                    if (Open(cell + d)) continue;
                    if (requirePropsAllowed && wallFaces != null && !wallFaces.PropsAllowed(grid.Index(cell), d)) continue;
                    solids.Add(d);
                }
                if (solids.Count == 0) return null;
                return solids[solids.Count == 1 ? 0 : s.Next() % solids.Count];
            }

            // Corridor scatter yaw: only Random and the wall rules are
            // meaningful (no room entrance/center); others fall back to Random.
            Quaternion Yaw(PropSet.PropEntry e, HashStream s, Vector3Int? wallDir)
            {
                Vector3 dir = Vector3.zero;
                if (e.facing == FacingRule.FaceAwayFromNearestWall && wallDir.HasValue)
                    dir = -(Vector3)wallDir.Value;
                else if (e.facing == FacingRule.AlignWithWall && wallDir.HasValue)
                {
                    dir = Vector3.Cross(Vector3.up, -(Vector3)wallDir.Value);
                    if (s.Next() % 2 == 1) dir = -dir;
                }
                Quaternion baseRot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized) : Quaternion.identity;
                return baseRot * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, s.Next01()), 0f);
            }

            List<Vector3Int> Shuffled(HashStream s, HashSet<Vector3Int> used, bool sharesTile)
            {
                var list = new List<Vector3Int>();
                foreach (var c in cells)
                    if (!reserved.Contains(c) && (sharesTile || !used.Contains(c))) list.Add(c);
                int salt = s.Next();
                list.Sort((a, b) => DungeonKitPlacer.Hash(a, salt).CompareTo(DungeonKitPlacer.Hash(b, salt)));
                return list;
            }

            int total = 0;

            // CORRIDORS RESOLVE PER CELL, unlike rooms. A corridor pass covers the whole dungeon
            // and has no single position, so every region's entries are appended and the
            // per-cell multiplier gates each placement — which is exactly what produces the
            // gradient: cobwebs thickening as you walk toward the nest rather than switching on
            // at a boundary.
            //
            // Appended AFTER the authored entries so every base entry draws first and base
            // placement is unchanged whether regions exist or not.
            var entries = new List<PropSet.PropEntry>(set.entries);
            var regionOf = new Dictionary<PropSet.PropEntry, int>();
            gen.Regions.AppendEntries(null, entries, regionOf);

            foreach (var e in entries)
            {
                if (e.prefabs == null || e.prefabs.Length == 0) continue;

                // A CORRIDOR IS ALWAYS EXACTLY ONE CELL TALL - HallwayPathfinder.SurroundingsOk
                // demands solid rock above AND below every corridor cell, so there is no such
                // thing as a two-storey hallway. Anything asking for more height cannot apply
                // here, which is what keeps a chandelier authored for a great hall out of a
                // corridor set without needing a second field to say so.
                if (e.minRoomHeightCells > 1) continue;

                if (e.anchor == PropAnchor.CeilingHung)
                {
                    bool insideCorner = e.snapToInsideCorner;
                    bool gridLayout = !insideCorner && e.ceilingLayout == CeilingLayout.Grid;
                    int stride = Mathf.Max(1, e.gridStride);
                    bool packed = DecorPacking.Engaged(e);
                    packing.WarnIfRefused(e);
                    int placed = 0, want = e.guaranteed ? e.count : int.MaxValue;
                    foreach (var c in Shuffled(ceilingStream, usedCeiling, e.sharesTile))
                    {
                        if (placed >= want) break;
                        // Grid strides ALONG the corridor: a hallway cell is
                        // wall-adjacent, so step by the axis that runs down the
                        // corridor (the open direction), anchored at origin.
                        if (gridLayout && stride > 1 && !OnCorridorGrid(c, stride, Open)) continue;
                        Vector3Int ca = default, cb = default;
                        if (insideCorner && !PropSnap.TryInsideCorner(grid, c, null, false, ceilingStream.Next(), out ca, out cb))
                            continue;
                        if (!e.guaranteed)
                        {
                            if (e.maxPerRoom > 0 && placed >= e.maxPerRoom) break;
                            if (ceilingStream.Next01() >= e.chancePerCell * gen.Regions.MultiplierAt(regionOf, e, c)) continue;
                        }
                        bool cornerSnap = !insideCorner && !gridLayout && e.snapToCeilingWall;
                        Vector3Int? wallDir = cornerSnap ? NearestWall(c, ceilingStream, true) : null;
                        if (cornerSnap && !wallDir.HasValue) continue;
                        float ceilWorldY = (c.y + 1) * cellSize; // corridors are single-story
                        float range = e.subCellJitter * (cellSize * 0.5f - 0.7f);

                        // One dart, exactly as before — shared with the packed path below so
                        // the two cannot disagree about where this entry may land.
                        Vector3 Candidate()
                        {
                            Vector3 centre = new Vector3((c.x + 0.5f) * cellSize, ceilWorldY, (c.z + 0.5f) * cellSize);
                            if (insideCorner)
                                return centre + PropSnap.CornerOffset(ca, cb, cellSize, e.wallGap) + parent.position;
                            if (cornerSnap)
                            {
                                Vector3 tan = new Vector3(-wallDir.Value.z, 0f, wallDir.Value.x);
                                return centre + (Vector3)wallDir.Value * (cellSize * 0.5f - e.wallGap)
                                       + tan * ((ceilingStream.Next01() - 0.5f) * 2f * range) + parent.position;
                            }
                            return new Vector3(centre.x + (ceilingStream.Next01() - 0.5f) * 2f * range,
                                               ceilWorldY,
                                               centre.z + (ceilingStream.Next01() - 0.5f) * 2f * range) + parent.position;
                        }
                        Quaternion Rotation() =>
                            insideCorner
                                ? Quaternion.LookRotation(PropSnap.CornerFacing(ca, cb).normalized)
                                  * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, ceilingStream.Next01()), 0f)
                                : Yaw(e, ceilingStream, wallDir);

                        if (packed)
                        {
                            // Draw order fixed at prefab → rotation → attempts. The prefab is
                            // first because its clearance radius is what candidates are tested
                            // against, and it is drawn even when nothing fits, so the draws per
                            // item never depend on the outcome (golden rule 4).
                            int items = DecorPacking.RollCount(e, ceilingStream);
                            for (int item = 0; item < items; item++)
                            {
                                GameObject pk = Pick(e, ceilingStream);
                                Quaternion prot = Rotation();
                                bool fit = packing.TryFit(packing.Ceiling, c,
                                    DecorPacking.RadiusFor(e, pk), e.packingAttempts,
                                    Candidate, out Vector3 ppos);
                                if (!fit || pk == null) continue;
                                if (placed >= want) continue;
                                if (!e.guaranteed && e.maxPerRoom > 0 && placed >= e.maxPerRoom) continue;
                                Place(e, pk, ppos, prot);
                                packing.Ceiling.Add(c, ppos, DecorPacking.RadiusFor(e, pk));
                                total++; placed++;
                            }
                            continue;
                        }

                        // NB draw order here is POSITION then ROTATION, the reverse of
                        // RoomPropPlacer's — historical, and preserved so no existing corridor
                        // seed shifts.
                        Vector3 pos = Candidate();
                        Quaternion rot = Rotation();
                        GameObject prefab = Pick(e, ceilingStream);
                        if (prefab == null) continue;
                        Place(e, prefab, pos, rot);
                        if (!e.sharesTile) usedCeiling.Add(c);
                        // Registers whether packed or not — see DecorPacking.
                        packing.Ceiling.Add(c, pos, DecorPacking.RadiusFor(e, prefab));
                        total++; placed++;
                    }
                }
                else if (e.anchor == PropAnchor.WallMounted)
                {
                    // Corridor wall faces, torch-negotiated (one occupant/face).
                    var faces = new List<(Vector3Int c, Vector3Int d)>();
                    foreach (var c in cells)
                    {
                        if (reserved.Contains(c)) continue;
                        foreach (var d in HDirs)
                        {
                            if (Open(c + d)) continue;
                            if (wallFaces != null && (!wallFaces.WallPropsAllowed(grid.Index(c), d) || wallFaces.IsClaimed(grid.Index(c), d))) continue;
                            faces.Add((c, d));
                        }
                    }
                    int salt = wallStream.Next();
                    faces.Sort((a, b) => DungeonKitPlacer.Hash(a.c, salt + DirIdx(a.d)).CompareTo(DungeonKitPlacer.Hash(b.c, salt + DirIdx(b.d))));
                    int placed = 0, want = e.guaranteed ? e.count : int.MaxValue;
                    foreach (var (c, d) in faces)
                    {
                        if (placed >= want) break;
                        if (!e.guaranteed)
                        {
                            if (e.maxPerRoom > 0 && placed >= e.maxPerRoom) break;
                            if (wallStream.Next01() >= e.chancePerCell * gen.Regions.MultiplierAt(regionOf, e, c)) continue;
                        }
                        GameObject prefab = Pick(e, wallStream);
                        if (prefab == null) continue;
                        float h = e.mountHeight + (e.mountHeightJitter > 0f ? (wallStream.Next01() - 0.5f) * 2f * e.mountHeightJitter : 0f);
                        Vector3 tan = new Vector3(-d.z, 0f, d.x);
                        float latRange = e.subCellJitter * (cellSize * 0.5f - 0.3f);
                        Vector3 pos = new Vector3((c.x + 0.5f) * cellSize, c.y * cellSize, (c.z + 0.5f) * cellSize)
                                      + (Vector3)d * (cellSize * 0.5f - e.wallGap)
                                      + tan * ((wallStream.Next01() - 0.5f) * 2f * latRange)
                                      + Vector3.up * h + parent.position;
                        Quaternion rot = Quaternion.LookRotation(-(Vector3)d)
                                         * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, wallStream.Next01()), 0f);
                        Place(e, prefab, pos, rot);
                        wallFaces?.Claim(grid.Index(c), d);
                        total++; placed++;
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
                    int placed = 0, want = e.guaranteed ? e.count : int.MaxValue;
                    foreach (var c in Shuffled(scatterStream, usedFloor, e.sharesTile))
                    {
                        if (placed >= want) break;
                        Vector3Int ca = default, cb = default;
                        if (insideCorner && !PropSnap.TryInsideCorner(grid, c, null, false, scatterStream.Next(), out ca, out cb))
                            continue;
                        if (!e.guaranteed)
                        {
                            if (e.maxPerRoom > 0 && placed >= e.maxPerRoom) break;
                            if (scatterStream.Next01() >= e.chancePerCell * gen.Regions.MultiplierAt(regionOf, e, c)) continue;
                        }
                        Vector3Int? wallDir = wantsWall ? NearestWall(c, scatterStream, e.snapToWall) : null;
                        if (e.snapToWall && !insideCorner && !wallDir.HasValue) continue;

                        float range = e.subCellJitter * (cellSize * 0.5f - 0.7f);

                        // One dart, exactly as before — shared with the packed path below.
                        Vector3 Candidate()
                        {
                            Vector3 centre = new Vector3((c.x + 0.5f) * cellSize, c.y * cellSize, (c.z + 0.5f) * cellSize);
                            if (insideCorner)
                                return centre + PropSnap.CornerOffset(ca, cb, cellSize, e.wallGap) + parent.position;
                            if (e.snapToWall)
                            {
                                Vector3 tan = new Vector3(-wallDir.Value.z, 0f, wallDir.Value.x);
                                return centre + (Vector3)wallDir.Value * (cellSize * 0.5f - e.wallGap)
                                       + tan * ((scatterStream.Next01() - 0.5f) * 2f * range) + parent.position;
                            }
                            return new Vector3(centre.x + (scatterStream.Next01() - 0.5f) * 2f * range,
                                               c.y * cellSize,
                                               centre.z + (scatterStream.Next01() - 0.5f) * 2f * range) + parent.position;
                        }
                        Quaternion Rotation() =>
                            insideCorner
                                ? Quaternion.LookRotation(PropSnap.CornerFacing(ca, cb).normalized)
                                  * Quaternion.Euler(0f, Mathf.Lerp(e.yawRange.x, e.yawRange.y, scatterStream.Next01()), 0f)
                                : Yaw(e, scatterStream, wallDir);

                        if (packed)
                        {
                            // StaticDecor by construction (DecorPacking.Engaged), so the
                            // corridor connectivity BFS below cannot apply and is not reached —
                            // that is the whole reason packing is décor-only.
                            int items = DecorPacking.RollCount(e, scatterStream);
                            for (int item = 0; item < items; item++)
                            {
                                GameObject pk = Pick(e, scatterStream);
                                Quaternion prot = Rotation();
                                bool fit = packing.TryFit(packing.Floor, c,
                                    DecorPacking.RadiusFor(e, pk), e.packingAttempts,
                                    Candidate, out Vector3 ppos);
                                if (!fit || pk == null) continue;
                                if (placed >= want) continue;
                                if (!e.guaranteed && e.maxPerRoom > 0 && placed >= e.maxPerRoom) continue;
                                Place(e, pk, ppos, prot);
                                packing.Floor.Add(c, ppos, DecorPacking.RadiusFor(e, pk));
                                total++; placed++;
                            }
                            continue;
                        }

                        // NB draw order here is POSITION then ROTATION, the reverse of
                        // RoomPropPlacer's — historical, and preserved so no existing corridor
                        // seed shifts.
                        Vector3 pos = Candidate();
                        Quaternion rot = Rotation();
                        GameObject prefab = Pick(e, scatterStream);
                        if (prefab == null) continue;

                        // Blocking décor must not sever the corridor.
                        if (Blocking(e.tier))
                        {
                            // Connected() is a CELL-level BFS and passes a prop sitting at
                            // a stair mouth; the navmesh doesn't — see PropSnap.NearStair.
                            if (PropSnap.NearStair(grid, c)) continue;

                            blocked.Add(c);
                            if (!Connected()) { blocked.Remove(c); continue; }
                        }
                        Place(e, prefab, pos, rot);
                        if (!e.sharesTile) usedFloor.Add(c);
                        // Registers whether packed or not — see DecorPacking.
                        packing.Floor.Add(c, pos, DecorPacking.RadiusFor(e, prefab));
                        total++; placed++;
                    }
                }
                // Feature: room-only, skipped in corridors.
            }

            if(gen.Regions.Any && parent.TryGetComponent<DungeonVisualizer>(out var visuals))
                RegionDressing.Approach(gen,root.transform,cellSize,cells,reserved,usedFloor,usedCeiling,visuals.roomAccents);
            if (Application.isPlaying && wallFaces != null)
                HallRunoff.Build(gen,root.transform,cellSize,cells,reserved,usedFloor,wallFaces);
            if (total > 0) Debug.Log($"[Dungeon] {total} hallway prop(s) placed.");
            return root;
        }

        static int DirIdx(Vector3Int d) => d.x > 0 ? 0 : d.x < 0 ? 1 : d.z > 0 ? 2 : 3;

        // A corridor ceiling cell is on the grid if it steps by `stride` along
        // the axis the corridor RUNS (the open direction), anchored at origin.
        // A junction (open both axes) uses a 2D lattice.
        static bool OnCorridorGrid(Vector3Int c, int stride, System.Func<Vector3Int, bool> open)
        {
            bool openX = open(c + new Vector3Int(1, 0, 0)) || open(c + new Vector3Int(-1, 0, 0));
            bool openZ = open(c + new Vector3Int(0, 0, 1)) || open(c + new Vector3Int(0, 0, -1));
            if (openX && openZ) return c.x % stride == 0 && c.z % stride == 0; // junction: 2D lattice
            if (openX) return c.x % stride == 0; // runs along x
            if (openZ) return c.z % stride == 0; // runs along z
            return true; // dead-end pocket: always
        }
    }
}
