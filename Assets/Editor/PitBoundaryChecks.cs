using System.Collections.Generic;
using DungeonGen;
using UnityEngine;
using UnityEditor.SceneManagement;

// Run with -batchmode -executeMethod PitBoundaryChecks.Run -quit.
public static class PitBoundaryChecks
{
    static readonly Vector3Int[] Sides = { Vector3Int.forward, Vector3Int.back, Vector3Int.right, Vector3Int.left };

    static void Check(bool ok, string label)
    {
        if (!ok) throw new System.InvalidOperationException("Pit boundary: " + label);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        var v = Object.FindAnyObjectByType<DungeonVisualizer>();
        int pits = 0, partitions = 0, openings = 0, decks = 0;
        for (int i = 0; i <= 60; i++)
        {
            var cfg = v.config;
            cfg.depth = i == 0 ? 4 : 1 + (i - 1) % 20;
            int seed = i == 0 ? 145243 : 13037 + i * 421;
            if (i > 0)
            {
                cfg.pitChance = 1;
                cfg.pitBridges = i % 2 == 0;
            }
            var gen = new DungeonGenerator(cfg, seed);
            gen.Generate();
            var faces = new HashSet<(Vector3Int, Vector3Int)>();
            foreach (var pit in gen.Pits)
            {
                pits++;
                decks += pit.BridgeCells.Count;
                foreach (var side in new[] { pit.CrossDirection, -pit.CrossDirection })
                    Check(gen.Ladders.Exists(l => pit.Cells.Contains(l.BaseCell) && l.WallDir == side &&
                        l.BaseCell.y + l.HeightCells == pit.FloorY), $"missing ladder {side} seed {seed}");
                foreach (var c in pit.Openings)
                {
                    openings++;
                    Check(!gen.NeedsSlabBetween(c + Vector3Int.down, c), $"floor at {c} seed {seed}");
                    foreach (var dir in Sides)
                        Check(!gen.IsPitPartition(c, c + dir), $"blocked lip {c} seed {seed}");
                }
                foreach (var c in pit.Cells)
                foreach (var dir in Sides)
                {
                    var n = c + dir;
                    bool external = gen.Grid.InBounds(n) && gen.Grid[n] != CellType.Empty && !pit.Cells.Contains(n);
                    Check(gen.IsPitPartition(c,n) == external && gen.IsPitPartition(n,c) == external,
                        $"wrong boundary {c} {n} seed {seed}");
                    if (!external) continue;
                    faces.Add((c, dir));
                    faces.Add((n, -dir));
                }
            }
            if (i == 0)
            {
                Check(gen.Pits.Count == 1 && gen.Pits[0].DepthCells == 5, "original pit changed");
                Check(faces.Contains((new Vector3Int(19,4,24), Vector3Int.right)), "prison side");
                Check(faces.Contains((new Vector3Int(25,4,24), Vector3Int.left)), "hallway side");
                Debug.Log($"Pit check kit {string.Join(", ", System.Array.ConvertAll(v.kit.wallPrefabs, p => p.name))}, offset {v.kit.wallOffset}, margin {v.wallMargin}");
            }
            if (faces.Count == 0) continue;
            partitions += faces.Count / 2;
            var sites = new List<DungeonKitPlacer.SurfaceSite>();
            DungeonKitPlacer.Enumerate(gen, v.kit, new HashSet<string>(), (p, pos, rot, offset, c) => {},
                v.roomStyle, surfaceSites: sites);
            var shell = DungeonMesher.Build(gen, v.cellSize, null, v.wallMargin);
            var collider = shell.GetComponent<MeshCollider>();
            Physics.SyncTransforms();
            foreach (var (cell, dir) in faces)
            {
                var match = sites.FindAll(s => s.Cell == cell && s.FaceDir == dir);
                Check(match.Count == 1 && match[0].Prefab, $"missing/duplicate wall {cell} {dir} seed {seed}");
                Check(Vector3.Dot(match[0].OffsetMeters - v.kit.globalVisualOffset - v.kit.wallOffset, dir) < 0,
                    $"overlapping wall backs {cell} {dir} seed {seed}");
                var center = ((Vector3)cell + Vector3.one * .5f) * v.cellSize;
                Check(collider.Raycast(new Ray(center, dir), out var hit, v.cellSize * .51f)
                    && Vector3.Dot(hit.normal, dir) < -.99f, $"missing collision {cell} {dir} seed {seed}");
                if (i == 0) Debug.Log($"Pit check {cell} {dir} {match[0].Prefab.name} hit {hit.distance}");
            }
            foreach (var material in shell.GetComponent<MeshRenderer>().sharedMaterials)
                Object.DestroyImmediate(material);
            Object.DestroyImmediate(collider.sharedMesh);
            Object.DestroyImmediate(shell);
        }
        Check(decks > 0, "no bridge coverage");
        Debug.Log($"Pit checks passed. 61 layouts, {pits} pits, {openings} openings, {decks} bridge tiles, {partitions} two-sided partitions.");
    }
}
