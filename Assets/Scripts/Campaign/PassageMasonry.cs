using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Both campaign wings and the moving stair landing use local three-metre bays.
    // Keep the posts parented to the walls so streaming never leaves a post behind.
    internal static class PassageMasonry
    {
        internal static void Post(Transform parent, CampaignKit art, float x, float z,
            float floor = 0, bool outside = false, int courses = 1, float width = .76f)
        {
            var source = art[outside ? "CornerPillar_outside_P" : "CornerPillar_inside_P"];
            var post = new GameObject("Masonry corner").transform;
            post.SetParent(parent, false);
            post.localPosition = new Vector3(x, floor, z);
            // The outside variant is authored diagonally. Face a square edge into
            // the passage and shrink only the footprint in narrow service halls.
            post.localScale = new Vector3(width, 1, width);
            var rotation = Quaternion.Euler(0, outside ? 45 : 0, 0) * source.transform.rotation;
            for (int j = 0; j < courses; ++j)
            {
                var piece = Object.Instantiate(source, post, false);
                piece.transform.localPosition = Vector3.up * (1.5f + j * 3);
                piece.transform.localRotation = rotation;
                foreach (var c in piece.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            var core = post.gameObject.AddComponent<BoxCollider>();
            core.center = Vector3.up * (1.5f * courses);
            core.size = new Vector3(.84f, 3 * courses, .84f);
        }

        internal static void Prison(Transform parent, CampaignKit art, HashSet<Vector2Int> bays)
        {
            var seen = new HashSet<Vector2Int>();
            foreach (var bay in bays)
            for (int i = 0; i < 4; ++i)
            {
                Vector2Int corner = bay + new Vector2Int(i & 1, i >> 1);
                if (!seen.Add(corner)) continue;
                // Cell jambs and the sliding bookcase already occupy these joints.
                if (corner.y <= 5 && (corner.x == 1 || corner.x == 2)) continue;
                if (corner.x == -3 && (corner.y == 12 || corner.y == 13)) continue;
                if (corner.x == 7 && corner.y >= 19) continue; // open to the stair
                int open = 0;
                for (int q = 0; q < 4; ++q)
                    if (bays.Contains(corner - new Vector2Int(q & 1, q >> 1))) open++;
                if (open != 1 && open != 3) continue;
                Post(parent, art, corner.x * 3 - 1.5f, corner.y * 3 - 1.5f,
                    outside: open == 3, width: corner.y <= 5 ? .62f : .74f);
            }
        }
    }
}
