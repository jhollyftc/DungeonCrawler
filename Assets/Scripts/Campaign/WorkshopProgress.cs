namespace DungeonGen
{
    // A landing must actually be visited. Binding unlocks travel to D2 early.
    internal static class WorkshopProgress
    {
        internal static int Bench(int i)=>i switch{5 or 6 or 7 or 11 or 12 or 13 or 15=>2,8 or 9 or 14 or 16=>3,10=>5,_=>1};
        internal static int Forge(SmithJob job,int rank)=>job switch{
            SmithJob.Temper or SmithJob.Attune=>rank==0?2:5,
            SmithJob.Reprisal or SmithJob.Bloodbond=>4,
            SmithJob.Cinder or SmithJob.Rime=>3,_=>1};
        internal static int Bow(int rank)=>rank==0?2:4;
        internal static int Brew(Tonic t)=>t switch{
            Tonic.Arcane or Tonic.Bloodthorn=>5,Tonic.Emberguard or Tonic.Purity=>4,
            Tonic.Berserker or Tonic.Deadeye or Tonic.Nightshade or Tonic.Vitality=>3,_=>2};
        internal static int Training(int depth)=>depth switch{3=>3,4=>5,5=>7,_=>99};
        internal static string Gate(int depth)
        {
            var soul=SoulProgress.Live;
            if(depth<=1 || soul==null || (soul.landings&(1<<depth))!=0 ||
                Campaign.Run.gear.highestLanding>depth || soul.Total>=Training(depth))return null;
            return depth==2?"Visit Depth 2":"Depth "+depth+" or "+Training(depth)+" ranks";
        }
    }
}
