using UnityEngine;

namespace DungeonGen
{
    // A permanent property of one copy. Standard is also the pre-v14 save default.
    internal enum Workmanship { Standard, Lightened, Weighted, Fine }

    internal static class Craftsmanship
    {
        internal const string LostBlade="NamelessIron";
        internal const string Oath="“I held the stair until the children passed.”";
        internal static string Prefix(Workmanship make)=>make==Workmanship.Standard?"":make+" ";

        // Use a separate deterministic draw. Taking another value from the chest
        // stream would also move potions, materials and subsequent rewards.
        internal static Workmanship Roll(int roll,int depth,bool guarded)
        {
            uint n=unchecked((uint)roll*2654435761u);
            int chance=(int)((n^(n>>16))%100);
            if(depth>=2 && chance<(guarded?12:4))return Workmanship.Fine;
            int cutoff=guarded?65:depth==1?28:45;
            if(chance>=cutoff)return Workmanship.Standard;
            return (chance&1)==0?Workmanship.Lightened:Workmanship.Weighted;
        }

        // Each renderer owns the finish. Shared materials and weapon definitions
        // must stay pristine when two copies have different owners or ranks.
        internal static void Finish(Renderer renderer,Workmanship make,bool restored)
        {
            if(!renderer || !renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty("_Fittings") ||
                renderer.sharedMaterial.GetVector("_BladeSection").w<=0)return;
            var block=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            var tint=make switch {
                Workmanship.Lightened=>new Vector3(.68f,1.23f,2.65f),
                Workmanship.Weighted=>new Vector3(.88f,.66f,.55f),
                Workmanship.Fine=>new Vector3(1.09f,1.24f,1.36f),
                _=>Vector3.one };
            block.SetVector("_Fittings",new Vector4(tint.x,tint.y,tint.z,restored?1:0));
            renderer.SetPropertyBlock(block);
        }
    }
}
