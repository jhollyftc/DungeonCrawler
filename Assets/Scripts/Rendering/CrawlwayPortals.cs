using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // A bore can only be seen from outside its network through a wall mouth,
    // chamber opening, or drain. Use full cell faces, including closed grates:
    // opening a grate never needs a visibility rebuild.
    public sealed class CrawlwayPortals
    {
        readonly List<(Vector3 center, Vector3 inward)> faces = new();
        readonly CrawlwaySpec network;
        readonly Vector3 origin;
        readonly float size;

        public CrawlwayPortals(CrawlwaySpec spec, Vector3 origin, float size)
        {
            network = spec;
            this.origin = origin;
            this.size = size;
            void Add(Vector3Int cell, Vector3 inward) =>
                faces.Add((Center(cell) + inward * (.5f * size), inward));
            foreach (var m in spec.Mouths) Add(m.OpenCell, m.IntoRock);
            foreach (var ch in spec.Chambers)
                foreach (var op in ch.Openings) Add(op.ChamberCell, op.IntoBore);
            foreach (var drain in spec.Manholes) Add(drain.OpenCell, Vector3.down);
        }

        Vector3 Center(Vector3Int c) => origin + ((Vector3)c + Vector3.one * .5f) * size;

        public sealed class Tile
        {
            readonly CrawlwayPortals portals;
            readonly Vector3 center;
            int lastFrame = -1;
            bool result;

            public Tile(CrawlwayPortals portals, Vector3Int cell)
            {
                this.portals = portals;
                center = portals.Center(cell);
            }

            // Submeshes share the same test. Only the main camera calls this.
            public bool Visible(Vector3 eye, int frame)
            {
                if (frame != lastFrame)
                {
                    lastFrame = frame;
                    result = portals.CanSee(eye, center);
                }
                return result;
            }
        }

        bool CanSee(Vector3 eye, Vector3 target)
        {
            if (faces.Count == 0 || network.Cells.Contains(Vector3Int.FloorToInt((eye - origin) / size)))
                return true;

            float half = size * .5f + .16f;
            Vector3 delta = target - eye;
            if (delta.sqrMagnitude < size * size * 2.25f) return true;
            foreach (var face in faces)
            {
                Vector3 offset = face.center - eye;
                Vector3 n = face.inward;
                float near = Vector3.Dot(offset, n);
                if (near < -.16f) continue;
                float depth = Vector3.Dot(delta, n);
                if (depth + half < near) continue;
                // The cone from the eye through the portal has four side planes.
                // Reject only when the entire padded tile is outside one plane.
                if (n.x == 0 && !Overlaps(near, depth, offset.x, delta.x, half)) continue;
                if (n.y == 0 && !Overlaps(near, depth, offset.y, delta.y, half)) continue;
                if (n.z == 0 && !Overlaps(near, depth, offset.z, delta.z, half)) continue;
                return true;
            }
            return false;
        }

        static bool Overlaps(float near, float depth, float offset, float delta, float half)
        {
            near = Mathf.Max(0, near);
            float lo = offset - half, hi = offset + half;
            return near * (delta + half) >= lo * depth - Mathf.Abs(lo) * half
                && near * (delta - half) <= hi * depth + Mathf.Abs(hi) * half;
        }
    }
}