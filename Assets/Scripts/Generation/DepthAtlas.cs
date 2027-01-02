using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Asset references are resolved on the main thread. The streamed generator reads
    // the same serialized entries through DungeonConfig.depthProfile on its worker.
    [CreateAssetMenu(menuName="Dungeon/Depth Atlas")]
    public sealed class DepthAtlas : ScriptableObject
    {
        public const int WardenDepth=3, Finale=20, PlaytestLimit=Finale;
        public enum Seal { None, Tree=1, Moon=2, Flame=4, Warden=8, Sun=16 }

        [Serializable]
        public class Chapter
        {
            public string title;
            public Color haze;
            [Range(0,.6f)] public float mix;
            [Range(.8f,1.25f)] public float density=1;
            public DepthProfile generation;
        }

        [Serializable]
        public class Entry
        {
            public string title;
            [Range(1,Finale)] public int id;
            public int chapter;
            public bool campaignReady;
            public string objective;
            public string guardian;
            public Seal reward;
            [Tooltip("Leave empty to inherit the chapter's layout and room budgets.")]
            public DepthProfile generation;
            [Range(0,5)] public int count;
            public List<RegionRule> regions=new();
            public int ProgressBit=>1<<(id-1);
        }
        public List<Chapter> chapters=new();
        public List<Entry> depths=new();
        static DepthAtlas current;
        public static DepthAtlas Current=>current ? current : current=Resources.Load<DepthAtlas>("DepthAtlas");

        public Entry At(int depth)
        {
            foreach(var d in depths)if(d.id==depth)return d;
            return null;
        }
        public Chapter For(Entry d)=>d!=null && (uint)d.chapter<chapters.Count ? chapters[d.chapter] : null;
        // Campaign traversal is open for progression testing. Keep authored story
        // readiness separate so an unfinished boss cannot award its seal.
        internal const int CampaignLimit=PlaytestLimit;
        public bool Playable(int depth)=>depth>=1 && depth<=CampaignLimit && At(depth)!=null;

        internal string CampaignObjective(int depth)
        {
            var entry=At(depth);
            if(entry==null)return "Explore the dungeon";
            if(!entry.campaignReady && entry.reward!=Seal.None)
                return depth==Finale?"Explore and return to Sanctuary":"Descend to Depth "+(depth+1);
            return entry.objective;
        }
    }
}
