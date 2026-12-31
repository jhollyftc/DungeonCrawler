using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        bool showRoll;
        int entry;
        // Derive every line from witnessed events. A new expedition, death or
        // loading an old campaign cannot manufacture dialogue or erase a name.
        void Journal()
        {
            var run=Campaign.Run;
            bool Has(StoryBeat beat)=>run.Saw(beat);
            var pages=new List<(string name,string place,string title,string body,string trace,PilgrimIcon icon)>();
            if(Has(StoryBeat.MetTom))
            {
                string body="A boy was calling for his little sister. He waited for me to stop before he asked if I’d seen her. Her name is Ada. She’s eight.";
                if(Has(StoryBeat.Answer))body+="\n\nTwo knocks. Are you there?\nThree knocks. I’m here.";
                if(Has(StoryBeat.Counting))body+="\n\nTom used to pretend he’d fallen asleep so she could win.";
                pages.Add(("Tom & Ada","The prison cells","The answering knock",body,
                    Has(StoryBeat.Promise)?"I promised Tom I’d look for Ada in the Warden’s register.":
                    Has(StoryBeat.Transfer)?"Tom asked me to look for Ada in the Warden’s register.":
                    Has(StoryBeat.Answer)?"I knew the rhythm before he taught it to me.":"I’ll listen for two knocks on the way down.",PilgrimIcon.Wellglass));
            }
            if(Has(StoryBeat.TransferSheet))
                pages.Add(("Transfer slips","The High Gallery","Two slips on the rail",
                    "Thomas Moss. Transfer to the High Gallery.\n\nAda Moss. Remain in the Lower Cells.\n\nSomeone took the trouble to copy both names onto separate slips.",
                    "They moved the boy alone.",PilgrimIcon.SilverDust));
            if(Has(StoryBeat.Matthias))
                pages.Add(("Matthias Grey","Cell XVII","Within reach",
                    "He asked for water. I found him across from the desk, still in irons. The cup lay just beyond his hand.",
                    "I moved it closer.",PilgrimIcon.Wellglass));
            if(Has(StoryBeat.Merrit))
                pages.Add(("Merrit","The prison cells","Just out of reach",
                    "The chain scraped a little arc in the stone. Someone had left a cup a hand’s breadth beyond it.\n\nMerrit was the turnkey. He remembered where he’d been told to put it.",
                    "I slid the cup inside the arc.",PilgrimIcon.Wellglass));
            if(Has(StoryBeat.Orra) || Has(StoryBeat.Impression))
                pages.Add(("Orra","The Gaolers’ Walk","An assayer’s mark",
                    "There’s an impression in the wax beside the well. A careful hand pressed a ring into it. Even after they took it, the seal still read Orra.",
                    Has(StoryBeat.Orra)?"For the first time, the empty pans hung level.":"Let the empty balance settle beside the well.",PilgrimIcon.SilverDust));
            if(Has(StoryBeat.Bowl))
                pages.Add((Has(StoryBeat.Tovin)?"Tovin":"A potter’s bowl","The High Gallery","The second serving",
                    "I found a bowl turned upside down. There’s a small blue line under the rim."+
                    (Has(StoryBeat.Tovin)?"\n\nThe same line was on the bowl at the serving hatch. Tovin set two places each night, even after a name disappeared from the list.":""),
                    Has(StoryBeat.Tovin)?"I set them side by side again.":"Look for its mate at the serving hatch in the High Gallery.",PilgrimIcon.RedVotive));
            if(Has(StoryBeat.Guard))
                pages.Add(("An unnamed guard","The High Gallery","The last pair of feet",
                    "I held the bolt back. Boots went by in the dark. Then, after I thought they’d all gone, one last pair came running.\n\nThere isn’t a name on the watch list for that night.",
                    "Someone stayed behind to hold the passage open.",PilgrimIcon.Guardian));
            bool heard=Has(StoryBeat.AdaCounting), rations=Has(StoryBeat.Rations);
            int adaPage=heard?pages.Count:-1;
            if(heard || rations)
            {
                string body=heard?"Ada counted to nine. She waited a long time before ten.\n\nWhen no one answered, she offered to start again.":"";
                if(rations)body+=(heard?"\n\n":"")+"The evening bread list still hangs above two bowls. Someone drew a line through Thomas Moss and another through Ada Moss. Neither child got a ration.";
                pages.Add((heard?"Ada Moss":"The ration list","The Provisioner’s Hall","A Second Place",body,
                    !heard?"Return to the list above the bowls.":!rations?"There was a list above the bowls.":
                    Has(StoryBeat.Counting)?"Tom used to let her win. She was still giving him time.":"She kept playing on her own.",PilgrimIcon.Wellglass));
            }
            bool memory=run.gear.wardenSlain || Has(StoryBeat.WetInk);
            if(memory)
                pages.Add(("The Warden’s desk","The High Gallery","Wet Ink",
                    Has(StoryBeat.WetInk)?"Matthias Grey asked for water from Cell XVII. Warden Rusk had him recorded as dead while he was still alive.\n\nThen Rusk gave another order.\n“Bring me the Moss children.”":
                    "Warden Rusk kept a record of every prisoner. I can look up Ada Moss and see where they took her.",
                    Has(StoryBeat.WetInk)?"What happened to Tom and Ada?":"Return to the High Gallery. Look for the Warden’s office near the last hall.",PilgrimIcon.Guardian));

            if(pages.Count==0)
                pages.Add(("The first sound","The Lower Cells","Two knocks",
                    Has(StoryBeat.Awakening)?"I heard them in the dark before I opened my eyes.":"There are blank lines at the back of this register.",
                    "Listen at the cells.",PilgrimIcon.Wellglass));
            entry=Mathf.Clamp(entry,0,pages.Count-1);
            var selected=pages[entry];
            Frame(112,68,1376,762);
            Type("The Second Roll",164,93,706,73,49,Ivory,true);
            Type("NAMES I HAVE KEPT",168,166,360,30,17,Gold);
            Command("Back to pack",1055,112,180,()=>{showRoll=false;Redraw();});
            Command("Close   [Esc]",1254,112,176,bag.Close);
            Rule(162,211,1276);
            Box(534,243,1,522,Line);
            for(int i=0;i<pages.Count;i++)
            {
                int index=i;
                float y=247+i*Mathf.Min(73,512f/pages.Count);
                var p=pages[i];
                Button(p.name,160,y,341,64,()=>{entry=index;Redraw();},false,i==entry);
                Box(177,y+28,8,8,i==entry?Gold:Line,45);
                Type(p.name,202,y+1,293,62,25,i==entry?Gold:Ivory,true);
            }
            Type(selected.place.ToUpperInvariant(),593,246,660,40,19,Sea);
            Type(selected.title,591,291,783,64,39,Ivory,true);
            if(Has(StoryBeat.MetTom) && entry==0)
                Picture(1260,237,126,142,Resources.Load<Texture2D>("Moss/Thomas"),new Rect(.29f,.61f,.42f,.39f),Color.white);
            else if(entry==adaPage)
                Picture(1260,237,126,142,Resources.Load<Texture2D>("Moss/Ada"),new Rect(.29f,.61f,.42f,.39f),Color.white);
            else Badge(selected.icon,1303,243,90);
            Type(selected.body,596,389,791,249,24,Ivory,false,TextAnchor.UpperLeft);
            Rule(598,652,790);
            Type(selected.trace,598,671,786,68,22,Gold,true);
            if(entry==adaPage && rations && bag.Home)
                Command("Replay A Second Place",597,747,305,()=>
                {
                    if(MemorySession.VisitHatch(bag.gameObject,run,null))bag.Close();
                },true);
            else if(Has(StoryBeat.WetInk) && entry==pages.Count-1 && bag.Home)
                Command("Replay Wet Ink",597,747,245,()=>
                {
                    if(MemorySession.OpenRegister(bag.gameObject,true))bag.Close();
                },true);
        }
    }
}
