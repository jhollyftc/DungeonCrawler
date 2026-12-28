using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        int selectedBrew;
        bool replaceTonic;

        void ChooseBrew(int index)
        {
            selectedBrew=index;
            replaceTonic=false;
            feedback=null;
            Redraw();
        }

        void BrewPage()
        {
            var run=Campaign.Run;
            var active=Alchemy.Find(run.tonic);
            Badge(PilgrimIcon.Glowcap,76,30,69);
            Type("Alchemy",158,23,510,80,48,Ivory,true);
            Type("S A N C T U A R Y",795,45,254,46,18,Sea,false,TextAnchor.MiddleRight);
            Box(1081,53,1,32,Line);
            StockButton();
            Command("Close   [Esc]",1352,44,180,bag.Close);
            Frame(66,121,612,681);
            Frame(697,121,836,681);

            const int rows=4;
            int page=selectedBrew/rows;
            string[] chapters={"Essentials","Field tonics","Depth 2","Depth 3"};
            for(int i=0;i<chapters.Length;i++)
            {
                int start=i*rows;
                int x=88+i%2*289, y=144+i/2*62;
                Button(chapters[i],x,y,278,54,()=>ChooseBrew(start),false,page==i);
                Type(chapters[i],x,y,278,54,24,page==i?Gold:Ivory,true,TextAnchor.MiddleCenter);
            }
            Rule(93,279,557);
            for(int i=page*rows;i<(page+1)*rows;i++)
            {
                int index=i;
                var f=Alchemy.Book[i];
                bool belt=f.tonic==Tonic.None;
                int y=302+121*(i%rows);
                Button("Select "+f.name,88,y,568,100,()=>ChooseBrew(index),false,i==selectedBrew);
                Badge(f.icon,100,y+11,68);
                Type(f.name,181,y+5,318,45,28,f.Known?Ivory:Muted,true);
                Type(f.Known?f.brief:f.Source,182,y+45,338,36,20,Muted);
                string state=!f.Known?"Unlearned":belt?bag.Quantity(f.mix.belt,false)+" / "+PotionBelt.Capacity:
                    run.tonic==f.tonic?"Active":bag.Ledger.stock.Has(f.mix.cost)?"Ready":"Missing";
                Type(state,493,y+21,140,47,21,!f.Known?Muted:run.tonic==f.tonic&&!belt?Gold:
                    bag.Ledger.stock.Has(f.mix.cost)?Sea:Muted,false,TextAnchor.MiddleRight);
            }
            var chosen=Alchemy.Book[selectedBrew];
            bool tonic=chosen.tonic!=Tonic.None;
            Badge(chosen.icon,730,149,100);
            Type(chosen.name+(chosen.Timed?" Tonic":""),853,143,620,68,41,Ivory,true);
            Type(chosen.Timed?"EXPEDITION    ·    "+(Alchemy.Duration/60)+" MINUTES":tonic?"AUTOMATIC    ·    "+chosen.charges+" USES":"BELT    ·    1 POTION",856,209,581,36,19,Sea);
            Type(chosen.effect,736,255,753,87,24,Ivory);
            Rule(737,351,758);
            if(!chosen.Known)
            {
                Type("Recipe undiscovered",739,369,688,48,29,Gold,true);
                Type("Look for a recipe scroll in the "+chosen.Source+".",739,430,723,76,23,Ivory);
                Type("Read the scroll once to keep the recipe, even after death.",739,527,730,68,22,Muted);
            }
            else
            {
                Type("Ingredients",739,362,520,45,28,Gold,true);
                Type("Stored / Needed",1252,364,233,44,19,Muted,false,TextAnchor.MiddleRight);
                int row=415;
                foreach(var p in chosen.mix.cost)
                {
                    int have=bag.Ledger.stock[p.kind];
                    Plate(p.kind,735,row+3,62);
                    Type(p.Name,810,row,504,34,23,Ivory,true);
                    Type(Recipes.Source(p.kind),810,row+32,660,33,19,Muted);
                    Type(have+" / "+p.count,1321,row,160,36,23,have>=p.count?Sea:C(255,151,115),false,TextAnchor.MiddleRight);
                    row+=74;
                }
            }
            Rule(737,649,758);
            string issue=bag.Blocked(chosen);
            bool swap=tonic && active!=null;
            Type(!chosen.Known?"Learn this formula before brewing.":issue??(swap?"Replaces "+active.name+".":tonic?
                "Activates in the depths. Death removes the tonic.":"Drink from your belt when needed."),738,663,750,45,21,issue==null?Muted:Gold);
            if(issue==null)
            {
                if(replaceTonic)Command("Cancel",736,721,192,()=>{replaceTonic=false;Redraw();});
                Command(replaceTonic?"Replace with "+chosen.name:"Brew "+chosen.name,953,721,536,()=>{
                    if(swap && !replaceTonic){replaceTonic=true;Redraw();return;}
                    feedback=bag.Brew(chosen,replaceTonic);
                    replaceTonic=false;
                    Redraw();
                },true);
            }
            Box(66,816,1467,61,C(4,10,13,219));
            Type(feedback??"Carry one tonic at a time. Potions use separate belt slots.",88,824,891,42,21,feedback==null?Muted:Gold);
            Type(active==null?"No tonic prepared":active.name+"   ·   "+Alchemy.Remaining(run),981,824,523,42,21,Sea,false,TextAnchor.MiddleRight);
        }
    }
}
