using UnityEngine;

namespace DungeonGen
{
    /// <summary>Use the separate reduced mesh only for distant, instanced bore visuals.</summary>
    [DisallowMultipleComponent]
    public sealed class CrawlwayDetail : MonoBehaviour
    {
        public Mesh source;
        public Mesh distant;
        [Min(6f)] public float distance = 9f;
    }
}