using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        bool showRepairs;
        int RepairTotal=>Restoration.Total;
        int RepairCount()=>Restoration.Count;

        void Repairs()
        {
            Badge(PilgrimIcon.Guardian,76,30,70);
            Type("Sanctuary   ·   "+Restoration.Stage,164,23,603,82,39,Ivory,true);
            Type(RepairCount()+" of "+RepairTotal+" restored",780,39,274,57,24,Sea,true,TextAnchor.MiddleRight);
            Command("Back",1101,44,229,()=>{showRepairs=false;Redraw();},true);
            Command("Close   [Esc]",1352,44,180,bag.Close);
            Frame(66,121,1467,681);
            int y=139;
            void Row(PilgrimIcon icon,string title,string status,Color tint,string need,string benefit)
            {
                Badge(icon,104,y+11,76);
                Type(title,210,y,368,61,31,Ivory,true);
                Type(status,211,y+56,356,46,22,tint);
                Box(590,y+18,1,79,Line);
                Type(need,626,y+5,863,56,23,tint);
                Type(benefit,626,y+58,863,47,21,Muted);
                y+=109;
                if(y<770)Rule(103,y-6,1390);
            }
            bool ready=ledger.stock[Ingredient.Iron]>=2;
            Row(PilgrimIcon.Stash,"Warded chest",ledger.reinforced?"Restored":ready?"Ready to reinforce":"Worn hinges",
                ledger.reinforced?Sea:Gold,ledger.reinforced?"The iron hinges hold.":"Open the stash and reinforce the hinges with two iron fragments.",
                ledger.reinforced?"Store equipment across multiple pages.":"Expand the eight-slot cache to hold more equipment.");
            foreach(var p in Restoration.Tools)
            {
                bool done=p.Installed(), safe=p.Secured(), held=p.Carried(items);
                var icon=p switch { RepairPart.Altar=>PilgrimIcon.Guardian, RepairPart.Hammer=>PilgrimIcon.Iron, RepairPart.Signet=>PilgrimIcon.SilverDust,
                    RepairPart.Wheel=>PilgrimIcon.Wellglass, _=>PilgrimIcon.Glowcap };
                string where=p==RepairPart.Hammer?"anvil":p.Station().ToLowerInvariant();
                string next=done?p==RepairPart.Wheel && Campaign.Run.springSpent?"Next drink available on a fresh expedition.":"Fitted the "+p.Tool()+".":
                    safe?"Fit the "+p.Tool()+" at the "+where+".":
                    held?"Bring "+(p==RepairPart.Signet?TradeGoods.Ring:"the "+p.Tool())+" back to Sanctuary.":p.Clue();
                if(p==RepairPart.Altar && !safe)
                {
                    string Status(RepairPart part)=>part.Secured()?"safe":part.Carried(items)?"carried":"missing";
                    Row(icon,p.Station(),"Runes "+Status(RepairPart.Fragments)+"   ·   Crystal "+Status(RepairPart.Focus),
                        held?Copper:Ivory,held?"Return to Sanctuary to secure the parts you carry.":p.Clue(),p.Benefit());
                    continue;
                }
                Row(icon,p.Station(),done?"Restored":safe?"Secured   ·   Ready to fit":held?"Carried   ·   At risk":"Missing part",
                    done?Sea:safe?Gold:held?Copper:Ivory,next,p.Benefit());
            }
            Box(66,816,1467,61,C(4,10,13,219));
            Centre(RepairCount()==RepairTotal?"A passage has opened beneath the rose window.   ·   Display two stored weapons from the chest.":
                Restoration.CanDisplay?"Display weapons from the chest.   ·   Finish all six repairs to reveal what lies behind the shrine.":
                "Four repairs restore the glass and unlock weapon displays.   ·   Return to secure parts. Lost parts can be found again.",77,819,1440,53,21,Gold);
        }
    }
}
