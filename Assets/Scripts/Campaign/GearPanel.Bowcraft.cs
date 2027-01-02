using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        bool bowPage;
        Possession bowChoice;

        void ToggleBowcraft()
        {
            bowPage=!bowPage;
            number=0;
            confirm=false;
            feedback=null;
            if(bowPage)bowChoice=items.bow;
            Redraw();
        }

        static string BowTitle(Possession item)=>item.Empty?"Prison bow":item.Label;
        static string BowArt(Possession item)=>item.Empty?"Bow":item.Portrait;

        void BowcraftView()
        {
            const int perPage=6;
            var bows=new List<Possession>(bag.Bows());
            Type("Bows & crossbows",94,139,386,50,30,Ivory,true);
            Rule(94,200,381);
            if(bows.Count==0)
            {
                Centre("Bring a bow to the workbench.",530,380,530,86,26,Muted);
                return;
            }

            void Select(Possession item)
            {
                bowChoice=item;
                confirm=false;
                feedback=null;
                Redraw();
            }
            int index=bows.IndexOf(bowChoice);
            if(index<0){bowChoice=bows[0];index=0;confirm=false;}
            int start=index/perPage*perPage;
            for(int i=start;i<Mathf.Min(start+perPage,bows.Count);i++)
            {
                var item=bows[i];
                var craft=bag.BowMark(item);
                int y=217+(i-start)*83;
                bool selected=i==index;
                Button("Bow "+i,89,y,391,76,()=>Select(item),false,selected);
                if(selected)Box(89,y,4,76,Gold);
                Icon(BowArt(item),100,y+4,68);
                Type(BowTitle(item)+craft.Suffix,182,y+4,288,38,23,selected?Ivory:Gold,true);
                string where=item.Empty?(items.bow.Empty?"Equipped":"Standard kit"):
                    items.bow.Equals(item)?"Equipped":ledger.stored.Contains(item)?"Stash":"Pack";
                Type(where+"   ·   "+craft.rank+" / 2",182,y+41,278,27,18,selected?Sea:Muted);
            }
            if(start>0)Command("<",169,730,48,()=>Select(bows[start-perPage]));
            if(start+perPage<bows.Count)Command(">",350,730,48,()=>Select(bows[start+perPage]));
            Centre(bows.Count<=perPage?"Includes the Sanctuary stash":
                (index/perPage+1)+" / "+((bows.Count-1)/perPage+1),94,731,381,46,19,Muted);

            var itemShown=bowChoice;
            var w=itemShown.Weapon;
            var mark=bag.BowMark(itemShown);
            bool ready=mark.rank==2;
            bool siege=w && w.form==WeaponDefinition.Form.Crossbow,moon=w && w.Casts;
            var next=mark;
            if(!ready)next.rank++;
            Centre(BowTitle(itemShown)+mark.Suffix,544,140,502,56,34,Ivory,true);
            Picture(632,178,326,326,halo,new Rect(0,0,1,1),moon?Sea:Gold);
            Icon(BowArt(itemShown),667,214,256);
            Centre(siege?"Hold RMB to steady a bolt.":moon?
                $"Three arrows per volley   ·   {w.ManaCost(false)} / {w.ManaCost(true)} MP":
                "Hold to draw. Release to shoot.",540,475,510,41,22,Gold);
            Rule(554,532,482);
            Type("Performance",555,546,225,37,21,Ivory,true);
            Centre("Current",788,546,121,37,18,Muted);
            if(!ready)Centre("After",916,546,121,37,18,Gold);

            void Compare(int row,string label,float before,float after,string unit="")
            {
                int y=593+row*55;
                if(row%2==0)Box(548,y,494,51,C(4,11,15,149));
                Type(label,558,y,224,51,21,Muted);
                Centre(before.ToString("0.##")+unit,788,y,121,51,24,Ivory,true);
                if(ready)return;
                bool changes=!Mathf.Approximately(before,after);
                Centre(changes?after.ToString("0.##")+unit:"—",916,y,121,51,24,changes?Sea:Muted,true);
            }
            Compare(0,siege?"Reload":"Full draw",bag.DrawSeconds(w,mark.rank),bag.DrawSeconds(w,next.rank)," s");
            float shot=w?w.LightDamage:bag.ArrowPower;
            float extra=moon?w.bonus:0;
            Compare(1,!w?"Full draw damage":"Shot damage",shot*mark.Multiplier+extra,shot*next.Multiplier+extra);
            if(w)Compare(2,siege?"Braced damage":"Volley per arrow",w.HeavyDamage*mark.Multiplier+extra,w.HeavyDamage*next.Multiplier+extra);

            Type("Upgrades",1116,139,321,50,30,Ivory,true);
            Rule(1116,200,387);
            for(int i=0;i<2;i++)
            {
                int y=222+72*i;
                bool active=i==mark.rank;
                Color tone=i<mark.rank?Sea:active?Gold:Muted;
                if(active)Box(1109,y,402,62,C(81,57,32,130));
                Box(1130,y+25,12,12,tone,45);
                if(i>=mark.rank)Box(1133,y+28,6,6,Ink,45);
                Type(Bowcraft.Plan(w,i).title,1161,y,240,62,23,tone,true);
                Type(i<mark.rank?"Fitted":active?"Next":"Later",1404,y,83,62,18,tone,false,TextAnchor.MiddleRight);
            }
            Rule(1116,376,387);
            if(ready)
            {
                Centre("Fully upgraded",1118,468,384,65,30,Sea,true);
                Centre("The fittings will last for the life of this weapon.",1137,547,346,92,22,Ivory);
            }
            else
            {
                var job=Bowcraft.Plan(w,mark.rank);
                Type("Materials",1119,394,196,47,24,Ivory,true);
                Type("Stored / needed",1317,394,181,47,18,Muted,false,TextAnchor.MiddleRight);
                for(int i=0;i<job.cost.Length;i++)
                {
                    int y=449+i*66;
                    var part=job.cost[i];
                    int have=ledger.stock[part.kind];
                    Plate(part.kind,1115,y,58);
                    Type(part.Name,1185,y,181,58,22,Ivory);
                    Type(have+" / "+part.count,1366,y,130,58,22,have>=part.count?Sea:Copper,true,TextAnchor.MiddleRight);
                }
                if(WorkshopProgress.Gate(WorkshopProgress.Bow(mark.rank)) is string gate)Centre(gate,1114,653,391,47,20,Copper);
                else if(!ledger.stock.Has(job.cost))
                {
                    Centre("More materials needed",1114,653,391,47,20,Copper);
                    Command("Find materials",1115,715,389,()=>{
                        foreach(var p in job.cost)if(ledger.stock[p.kind]<p.count){focusMaterial=p.kind;break;}
                        findRecipe=job.title;
                        OpenStock();
                    });
                }
                else if(confirm)
                {
                    Centre("Spend these materials?",1115,653,389,47,22,Gold);
                    Command("Confirm",1116,715,192,()=>{
                        confirm=false;
                        string result=bag.UpgradeBow(itemShown,mark.rank);
                        feedback=result==""?BowTitle(itemShown)+"   ·   "+job.title+" complete":result;
                        Redraw();
                    },true);
                    Command("Cancel",1325,715,179,()=>{confirm=false;Redraw();});
                }
                else Command(job.title,1115,715,389,()=>{confirm=true;Redraw();},true);
            }
            Centre(feedback??"Upgrades stay with the selected weapon. Materials come from Sanctuary storage.",
                88,821,1424,51,22,feedback==null?Muted:Gold);
        }
    }
}
