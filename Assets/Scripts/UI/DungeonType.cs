using UnityEngine;
namespace DungeonGen
{
    internal static class DungeonType
    {
        // Each caller owns the dynamic face and releases it with its canvas.
        internal static Font Face(int size)=>Font.CreateDynamicFontFromOSFont(
            new[]{"Goudy Old Style","Palatino Linotype","Book Antiqua","DejaVu Serif","Arial"},size);
    }
}