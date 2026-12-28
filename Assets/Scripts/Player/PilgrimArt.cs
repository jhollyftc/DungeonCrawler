using UnityEngine;

namespace DungeonGen
{
    // Each sheet is a separate 3 x 3 grid in reading order. Only the first
    // needs to be loaded for the HUD. These indices are independent of saves.
    internal enum PilgrimIcon
    {
        Heart, Bolt, Drop, HealthPotion, ManaPotion, Pick, Pack, Ingots, Gem,
        Iron, Charcoal, Steel, Whetstone, Ember, Frost, Sapphire, Glowcap, Stash,
        Bloodstone, Guardian, Ash, SilverDust, Essence, Venom, RedVotive, Wellglass, BriarSeal, Hardwood, Sinew
    }

    internal static class PilgrimArt
    {
        static readonly string[] paths={"PilgrimIcons","PilgrimOres","PilgrimArcana","PilgrimBowcraft"};
        static readonly Texture2D[] sheets=new Texture2D[paths.Length];
        internal static Texture2D Atlas => Sheet(PilgrimIcon.Heart);

        internal static Texture2D Sheet(PilgrimIcon icon)
        {
            int index=(int)icon/9;
            if(!sheets[index])sheets[index]=Resources.Load<Texture2D>(paths[index]);
            return sheets[index];
        }

        internal static Rect Region(PilgrimIcon icon)
        {
            if(icon is PilgrimIcon.Hardwood or PilgrimIcon.Sinew)
                return new Rect(icon==PilgrimIcon.Hardwood?0:.5f,0,.5f,1);
            // The tip of Wellglass crosses the nominal row boundary. Place
            // the split in the clear band below Essence, allowing for mipmaps.
            const float side=1254f;
            if(icon==PilgrimIcon.Essence)return new Rect(418/side,442/side,404/side,404/side);
            if(icon==PilgrimIcon.Wellglass)return new Rect(410/side,8/side,434/side,434/side);
            int cell=(int)icon%9;
            return new Rect(cell%3/3f,(2-cell/3)/3f,1/3f,1/3f);
        }
    }
}
