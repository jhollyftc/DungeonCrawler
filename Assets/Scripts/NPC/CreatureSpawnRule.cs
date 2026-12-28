using UnityEngine;

namespace DungeonGen
{
    [System.Serializable]
    public sealed class CreatureSpawnRule
    {
        [Tooltip("Use these floor settings instead of the original spawning rules for this species.")]
        public bool overrideDefaults;
        [Min(0), Tooltip("Placed first where possible. Requires suitable terrain, depth and available population slots.")]
        public int minimum;
        [Min(0), Tooltip("Hard limit per floor. Zero disables this creature.")]
        public int maximum;
        [Range(0,1), Tooltip("Chance for each extra group above the minimum, rolled once per floor. Zero requests the minimum only.")]
        public float probability=1;
        [Range(1,8), Tooltip("Preferred encounter size, limited by space. On vine walls this sets the number of tendrils.")]
        public int groupSize;
        [HideInInspector] public int groupLimit;
        public CreatureSpawnRule(int max,int group,int limit=8)
        {
            maximum=max;groupSize=group;groupLimit=limit;
        }

        [System.NonSerialized] internal int placed;
        [System.NonSerialized] int target;
        [System.NonSerialized] bool unrevealed;
        internal int Min => !unrevealed && overrideDefaults?Mathf.Clamp(minimum,0,Mathf.Max(0,maximum)):0;
        internal int Need => Mathf.Max(0,Min-placed);
        internal int Left => unrevealed ? 0 : overrideDefaults ? Mathf.Max(0,target-placed) : int.MaxValue;
        internal int Size => Mathf.Clamp(groupSize,1,Mathf.Max(1,groupLimit));
        internal int Groups(int original)=>unrevealed || overrideDefaults?Left:original;
        internal bool Available => Left>0;
        internal void Begin(int seed,bool eligible=true)
        {
            unrevealed=!eligible;
            placed=0;
            target=Roll(seed);
        }
        internal int Roll(int seed)
        {
            if(!overrideDefaults || probability>=1)return Mathf.Max(0,maximum);
            if(probability<=0)return Min;
            var rng=new System.Random(seed);
            int count=Min;
            int stride=groupLimit==4 ? 1 : Size;
            for(int i=Min;i<maximum;i+=stride)
                if(rng.NextDouble()<probability)count+=Mathf.Min(stride,maximum-i);
            return count;
        }
    }
}
