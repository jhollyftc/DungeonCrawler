using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        readonly List<Possession> offers=new();
        Possession FirstOffer()
        {
            offers.Clear();
            offers.AddRange(items.pack);
            offers.AddRange(ledger.stored);
            offers.Sort((a,b)=>b.Valuable.CompareTo(a.Valuable));
            return offers.Count>0?offers[0]:default;
        }

        void Pages(int x,int y,int last)
        {
            if(number>0)Command("<",x,y,45,()=>{number--;Redraw();});
            if(number<last)Command(">",x+153,y,45,()=>{number++;Redraw();});
            Centre((number+1)+"  /  "+(last+1),x+48,y+3,102,42,18,Gold);
        }

        int benchTab;
        bool refining=>benchTab!=0;
        void Workbench()
        {
            Type("Salvage",94,141,370,48,32,Ivory,true);
            Rule(94,198,381);
            int last=Mathf.Max(0,(offers.Count-1)/12);
            number=Mathf.Clamp(number,0,last);
            Type("PACK  &  STASH",94,212,181,44,17,Gold);
            if(last>0)Pages(277,210,last);
            else Type(offers.Count+" items",292,212,181,44,18,Muted,false,TextAnchor.MiddleRight);
            for(int i=0;i<12;i++)
            {
                int j=i+number*12,x=94+131*(i%3),y=274+127*(i/3);
                var item=j<offers.Count?offers[j]:default;
                Slot(new Pocket(Rack.Pack,j),x,y,114,null,118,null,item);
                if(item.Empty)continue;
                Box(x+1,y+86,116,27,C(5,10,14,222));
                Centre(ledger.stored.Contains(item)?"Stash":"Pack",x,y+85,118,29,16,Gold);
            }

            for(int i=0;i<3;i++)
            {
                int x=548+166*i,tab=i;
                string label=i==0?"Supplies":i==1?"Refine":"Reclaim";
                Button(label,x,144,160,48,()=>{benchTab=tab;confirm=false;feedback=null;Redraw();},false,benchTab==tab);
                Centre(label,x,144,160,48,23,benchTab==tab?Ivory:Gold,true);
            }
            Rule(552,207,486);
            int first=benchTab==2?11:refining?Recipes.SupplyCount:0;
            int end=benchTab==2?Recipes.Bench.Length:refining?11:Recipes.SupplyCount;
            for(int i=first;i<end;i++)
            {
                int y=refining?216+(i-first)*84:213+i*103,t=i;
                var pattern=Recipes.Bench[i];
                string gate=WorkshopProgress.Gate(WorkshopProgress.Bench(i));
                bool locked=gate!=null || pattern.precision && !ledger.orra;
                bool full=!refining && bag.Quantity(pattern.belt,false)>=(pattern.belt==2?PotionBelt.LockpickCapacity:PotionBelt.Capacity);
                bool ready=!locked && !full && ledger.stock.Has(pattern.cost);
                string label=pattern.Name;
                if(refining)
                {
                    Plate(pattern.product.kind,548,y+4,62);
                    if(pattern.product.count>1)label+="  ×"+pattern.product.count;
                }
                else
                {
                    Icon(Supplies[pattern.belt],548,y+6,66);
                    Type("Belt   "+bag.Quantity(pattern.belt,false)+" / "+(pattern.belt==2?PotionBelt.LockpickCapacity:PotionBelt.Capacity),903,y+69,135,24,16,Muted);
                }
                int left=refining?619:634;
                Type(label,left,y+1,269,38,refining?22:25,Ivory,true);
                string ingredients=gate??Portion.List(pattern.cost);
                if(!ready && !locked && !full)ingredients="Need "+ledger.stock.Missing(pattern.cost);
                Type(ingredients,left,y+37,refining?279:263,refining?40:42,17,ready?Sea:locked || full?Muted:Copper);
                if(ready)
                    Command(benchTab==2?"Reclaim":refining?"Refine":"Craft",903,y+(refining?11:21),135,()=>{
                        confirm=false;
                        var missing=bag.Craft(t);
                        Run(missing!=""?missing:label+(pattern.belt>=0?" added to your belt.":" added to storage."));
                    },true);
                else
                {
                    int yy=y+(refining?11:21);
                    Box(903,yy,135,48,Ink);
                    Centre(full?"Belt full":locked?"Sealed":"Missing",903,yy,135,48,19,Muted,true);
                }
                Box(552,y+(refining?78:98),486,1,Line);
            }
            if(!refining)
            {
                Centre("The last two recipes use glowcaps for alchemy.",549,731,491,38,18,Muted);
            }
            else if(benchTab==2)Centre("Trade surplus materials for scarce ingredients.",553,725,486,60,18,Muted);
            else Centre(ledger.orra?"The signet unlocks precision refining.":"Fit the signet imprint at the scales to unlock precision refining.",553,725,486,60,18,ledger.orra?Sea:Gold);
        }

        void Offer()
        {
            if(chosen.Empty)return;
            var mark=ledger.Mark(chosen);
            var parts=Recipes.Recover(chosen,mark);
            int w=413/parts.Length;
            for(int i=0;i<parts.Length;i++)
            {
                int x=1103+w*i;
                Plate(parts[i].kind,x+w/2-22,629,44);
                Centre(parts[i].ToString(),x,674,w,24,16,Sea);
            }
            if(confirm)
            {
                Centre(mark.Plain?"This permanently destroys the item.":"This destroys the weapon and its upgrades.",1105,696,407,32,17,Copper);
                Command("Salvage",1114,732,236,()=>{
                    var selected=chosen;
                    string error=bag.Salvage(selected);
                    confirm=false;
                    if(error.Length==0)chosen=FirstOffer();
                    Run(error.Length==0?selected.Label+" salvaged   ·   "+Portion.List(parts):error);
                },true);
                Command("Cancel",1360,732,142,()=>{confirm=false;Redraw();});
            }
            else
            {
                var b=Button("Review salvage",1114,708,389,49,()=>{confirm=true;Redraw();},true);
                Centre("Review salvage",1114,708,389,49,22,Ivory,true);
                EnableDrag(b,new Pocket(Rack.Offer),default,null);
                Centre("Drag here or click to review",1110,759,398,30,16,Muted);
            }
        }
    }
}
