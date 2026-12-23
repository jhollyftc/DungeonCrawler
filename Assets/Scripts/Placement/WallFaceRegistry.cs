using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Per-face placement restrictions authored on RoomStyle.WallAsset
    /// (allowPropsInFront / allowTorch) — the start of the shared "wall real
    /// estate" system. Which wall asset lands on a face is only decided
    /// inside DungeonKitPlacer's emission (hash picks + capped reservations),
    /// so the kit placer RECORDS restricted faces here as it emits walls, and
    /// TorchPlacer / RoomPropPlacer QUERY it afterward. Build order in
    /// DungeonVisualizer guarantees walls emit before torches and props.
    ///
    /// A face is keyed by (open cell index, direction toward the solid wall)
    /// — the same convention TorchPlacer's slots and RoomPropPlacer's wall
    /// picks already use. Only restricted faces are stored; unknown faces
    /// (kit generic walls, GeneratedMesh mode) allow everything.
    ///
    /// Also tracks CLAIMED faces (a torch or wall-mounted prop took this
    /// face) so the two don't overlap — one occupant per face. TorchPlacer
    /// claims as it accepts; RoomPropPlacer's WallMounted pass skips claimed
    /// faces and claims its own.
    /// </summary>
    public class WallFaceRegistry
    {
        readonly HashSet<long> noProps = new HashSet<long>();     // no FLOOR prop in front
        readonly HashSet<long> noWallProps = new HashSet<long>(); // nothing MOUNTED on the face
        readonly HashSet<long> noTorch = new HashSet<long>();
        readonly HashSet<long> claimed = new HashSet<long>();
        // Faces that got a LABELED feature wall asset (fireplace, altar wall) —
        // NearWallAsset props with a matching Host Label attach beside these.
        readonly List<(Vector3Int cell, Vector3Int dir, string label)> featureFaces
            = new List<(Vector3Int, Vector3Int, string)>();

        static long Key(int cellIndex, Vector3Int dir)
        {
            int di = dir.x > 0 ? 0 : dir.x < 0 ? 1 : dir.z > 0 ? 2 : 3;
            return (long)cellIndex * 4 + di;
        }

        /// <summary>
        /// Record what a face refuses.
        ///
        /// FLOOR-IN-FRONT AND WALL-MOUNTED ARE SEPARATE QUESTIONS, and they were one flag until
        /// a real asset needed the distinction (§7 said to split it exactly then). A wall that is
        /// not FLAT — a recessed window, a candle niche, barred relief — has nothing wrong with
        /// the floor tile in front of it, so debris and crates there are fine; what it cannot
        /// take is something MOUNTED on it, which ends up floating over a recess or buried in
        /// relief. Collapsing the two meant clearing one forced you to clear the other.
        /// </summary>
        public void Record(int cellIndex, Vector3Int dir, bool allowProps, bool allowWallProps, bool allowTorch)
        {
            long key = Key(cellIndex, dir);
            if (!allowProps) noProps.Add(key);
            if (!allowWallProps) noWallProps.Add(key);
            if (!allowTorch) noTorch.Add(key);
        }

        /// <summary>May a FLOOR prop stand against this face (snapped scatter, NearWallAsset)?</summary>
        public bool PropsAllowed(int cellIndex, Vector3Int dir) => !noProps.Contains(Key(cellIndex, dir));

        /// <summary>May something MOUNT on this face (banner, shield, lever, torch bracket)?</summary>
        public bool WallPropsAllowed(int cellIndex, Vector3Int dir) => !noWallProps.Contains(Key(cellIndex, dir));
        internal void ReserveMarking(int cellIndex, Vector3Int dir) => noWallProps.Add(Key(cellIndex,dir));

        public bool TorchAllowed(int cellIndex, Vector3Int dir) => !noTorch.Contains(Key(cellIndex, dir));

        /// <summary>Mark a face as occupied by a torch or wall-mounted prop.</summary>
        public void Claim(int cellIndex, Vector3Int dir) => claimed.Add(Key(cellIndex, dir));
        public bool IsClaimed(int cellIndex, Vector3Int dir) => claimed.Contains(Key(cellIndex, dir));

        /// <summary>Record that this face got a labeled feature wall asset.
        /// cell = the open room cell in front of the wall, dir = toward it.</summary>
        public void RecordFeature(Vector3Int cell, Vector3Int dir, string label) => featureFaces.Add((cell, dir, label));
        public IReadOnlyList<(Vector3Int cell, Vector3Int dir, string label)> FeatureFaces => featureFaces;

        readonly List<(Vector3Int cell, Vector3Int dir)> preplacedTorches = new List<(Vector3Int, Vector3Int)>();

        /// <summary>
        /// An AUTHORED torch — one spawned from a kit piece's socket rather than chosen by
        /// TorchPlacer's spacing. Recorded so TorchPlacer can seed its spacing buckets with it
        /// BEFORE thinning, which makes computed torches keep their distance instead of landing
        /// a metre from a sconce the artist placed deliberately. Authored torches therefore
        /// DISPLACE computed ones rather than adding to them, so a room's brightness still
        /// matches what its palette intends.
        ///
        /// Cells and directions, not world positions, because that is what TorchPlacer's
        /// spacing works in: it buckets by wall plane and measures distance ALONG the wall.
        /// </summary>
        public void RecordTorch(Vector3Int cell, Vector3Int dir) => preplacedTorches.Add((cell, dir));
        public IReadOnlyList<(Vector3Int cell, Vector3Int dir)> PreplacedTorches => preplacedTorches;
    }
}
