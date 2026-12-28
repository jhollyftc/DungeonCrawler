namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        bool readingRegister;
        void Landings()
        {
            if(readingRegister){Register();return;}
            Frame(288,84,1024,732);
            Centre("S A N C T U A R Y      /      P R I S O N   R O U T E S",344,117,912,38,17,Sea);
            Centre(Campaign.Region(1),346,160,908,72,48,Ivory,true);
            Centre("Follow the descending stair or use a deeper landing you have reached.",333,236,934,42,22,Muted);
            Rule(352,302,896);
            Box(405,365,2,215,Brass);
            for(int i=1;i<=Campaign.Summit;i++)
            {
                int depth=i, y=321+(depth-1)*108;
                bool open=depth>=2 && ledger.highestLanding>=depth && ledger.RouteClear(depth);
                Box(384,y+24,44,44,open?Brass:Line,45);
                Box(386,y+26,40,40,Ink,45);
                Centre(depth==1?"I":depth==2?"II":"III",378,y+22,56,48,22,open?Gold:Muted,true);
                Type(PrisonAscent.Name(depth),475,y,465,47,31,open?Ivory:Muted,true);
                Type(depth==1?"The passage behind the shrine collapsed.":depth==2?"Take the long stair through the right arch.":
                    ledger.wardenSlain?"The Warden has fallen.":"Face the Warden in the last hall.",475,y+45,540,38,20,Muted);
                if(depth==1)Centre("Sealed",992,y+22,250,48,20,Muted);
                else if(depth==2 && bag.Connected && !Campaign.Run.LegacyWalk)Command("On foot",1010,y+22,213,bag.Close);
                else if(open)Command("Depth "+depth,1010,y+22,213,()=>bag.Choose(depth),depth==ledger.highestLanding);
                else Centre("Reach Depth "+depth,992,y+22,250,48,20,Muted);
            }
            Rule(352,659,896);
            if(ledger.wardenSlain)Command("Warden’s register",387,710,380,()=>{readingRegister=true;Redraw();});
            Command("Stay in Sanctuary",ledger.wardenSlain?825:610,710,380,bag.Close);
        }

        void Register()
        {
            Frame(330,83,940,734);
            Centre("S A N C T U A R Y      /      H I G H   G A L L E R Y",365,120,870,42,17,Sea);
            Centre("The Warden’s register",350,166,900,80,46,Ivory,true);
            Rule(416,270,768);
            Centre("“Lowest cell. One prisoner. Strike the name from the roll.\nLeave the irons on. No one is to collect the remains.”",368,293,864,112,27,Ivory,true);
            Centre("Someone has scratched out the name. I know the shape of the letters.",365,404,870,52,21,Muted);
            Rule(416,479,768);
            Icon("Gatewarden",436,502,102);
            Type("Gatewarden",562,509,610,43,28,Gold,true);
            Type("His weapon was sent to your Sanctuary stash.",562,554,646,43,21,Muted);
            Command("Back to prison routes",610,701,380,()=>{readingRegister=false;Redraw();},true);
        }
    }
}
