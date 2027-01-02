using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        const int WorkshopPage=6;
        SmithJob job;
        readonly List<Possession> rack=new();

        static string Treatment(SmithJob j)=>j switch {
            SmithJob.Attune=>"Bind crystal",SmithJob.Temper=>"Temper",SmithJob.Erase=>"Lift rune",_=>j.ToString()
        };
        static Color Enamel(SmithJob j)=>j switch {
            SmithJob.Cinder=>C(254,148,83),SmithJob.Rime=>C(143,214,246),
            SmithJob.Bloodbond=>C(247,126,120),SmithJob.Attune=>C(173,171,255),SmithJob.Reprisal=>Sea,_=>Gold
        };

        // Inlaid runes share the diamond and stroke weights of the inventory.
        void Sigil(SmithJob kind,float x,float y,float s=1)
        {
            Color c=Enamel(kind);
            void Stroke(float ax,float ay,float bx,float by,float width=2.2f)
            {
                float dx=bx-ax,dy=by-ay;
                float span=s*(Mathf.Sqrt(dx*dx+dy*dy)+1);
                Box(x+(ax+bx)*s*.5f-span/2,y+(ay+by-width)*s*.5f,span,s*width,c,-Mathf.Atan2(dy,dx)*Mathf.Rad2Deg);
            }
            void Gem(float size,float h=0)
            {
                float w=s*size;
                Box(x-w/2,y-w/2+s*h,w,w,c,45);
            }
            switch(kind)
            {
                case SmithJob.Attune:
                    Stroke(-9,-3,0,-14);Stroke(0,-14,9,-3);Stroke(9,-3,0,14);Stroke(0,14,-9,-3);
                    Gem(6,-2);Stroke(-14,2,-8,11);Stroke(14,2,8,11);break;
                case SmithJob.Temper:
                    Stroke(-10,12,7,-6,3);
                    Stroke(-2,-11,12,3,8);
                    Stroke(-8,5,-3,10);
                    break;
                case SmithJob.Cinder:
                    Stroke(0,-14,-10,4); Stroke(-10,4,0,14); Stroke(0,14,10,4);
                    Stroke(10,4,6,-6); Stroke(6,-6,3,-1);Stroke(3,-1,0,-14);Gem(6,5);break;
                case SmithJob.Rime:
                    Stroke(0,-14,0,14); Stroke(-11,-7,11,7); Stroke(-11,7,11,-7);
                    foreach(int i in new[]{-1,1}){Stroke(-5,i*7,0,i*11);Stroke(5,i*7,0,i*11);}break;
                case SmithJob.Bloodbond:
                    Stroke(0,-15,-10,3); Stroke(0,-15,10,3); Stroke(-10,3,0,14);Stroke(10,3,0,14);
                    Gem(6,3);Stroke(0,1,0,-6);break;
                case SmithJob.Reprisal:
                    Stroke(-12,-9,0,-13);Stroke(0,-13,12,-9);Stroke(-12,-9,-8,6);Stroke(12,-9,8,6);
                    Stroke(-8,6,0,14);Stroke(8,6,0,14);Stroke(0,-9,0,8);break;
                default:Stroke(-10,-10,10,10);Stroke(-10,10,10,-10);break;
            }
        }

        SmithJob Suggest(Smithwork mark,WeaponDefinition weapon)
        {
            if(!bag.Altar)return SmithJob.Temper;
            if(mark.Allows(SmithJob.Attune,weapon))return SmithJob.Attune;
            if(mark.Allows(SmithJob.Cinder,weapon))return SmithJob.Cinder;
            if(mark.Allows(SmithJob.Rime,weapon))return SmithJob.Rime;
            return SmithJob.Bloodbond;
        }

        Text strikeHint;
        readonly Image[] beats=new Image[3];

        void SmithingView()
        {
            shade.color=bag.BowSequence?Color.black:Color.clear;
            Box(481,782,638,84,C(7,10,13,204));
            Box(481,782,638,2,Brass);
            Box(481,864,638,2,Brass);
            strikeHint=Type("",495,788,610,37,25,Ivory,true,TextAnchor.MiddleCenter);
            for(int i=0;i<3;i++)
            {
                Box(672+i*29,837,14,14,Brass,45);
                beats[i]=Box(674+i*29,839,10,10,Ink,45);
            }
            Centre("Space   ·   Skip",768,823,177,40,19,Gold);
        }

        internal void ShowStroke(string hint,int count,float fade)
        {
            if(!strikeHint)return;
            strikeHint.text=hint;
            shade.color=new Color(.018f,.012f,.01f,fade);
            for(int i=0;i<3;i++)beats[i].color=i<count?Gold:Ink;
        }

        internal void ResumeForge(){if(canvas)Redraw();}

        void Workshop()
        {
            bool altar=bag.Altar;
            rack.Clear();
            rack.AddRange(bag.Weapons());
            Box(78,48,43,43,Brass,45);
            Box(80,50,39,39,Ink,45);
            Sigil(altar?SmithJob.Attune:SmithJob.Temper,99,69,1.17f);
            Type(altar?"Enchanting altar":"The Old Forge",155,22,725,84,49,Ivory,true);
            Type("S A N C T U A R Y",798,45,254,46,18,Sea,false,TextAnchor.MiddleRight);
            Box(1081,53,1,32,Line);
            StockButton();
            Command("Close   [Esc]",1352,44,180,bag.Close);
            if(rack.Count==0)
            {
                Frame(316,260,968,310);
                Centre("The rack is empty",326,305,948,65,36,Ivory,true);
                Centre(altar?"Bring a staff or melee weapon to the altar.":"Bring a melee weapon to the forge.",326,396,948,43,24,Gold);
                Centre(altar?"Work on bows at the smith’s bench.":"Bows and staffs cannot be tempered.",326,454,948,40,21,Muted);
                return;
            }
            Frame(66,121,418,681);
            Frame(504,121,500,681);
            Frame(1024,121,509,681);
            Type("Weapons",96,137,220,59,30,Ivory,true);
            Type(rack.Count+" held or stored",266,147,187,43,17,Muted,false,TextAnchor.MiddleRight);
            Rule(95,204,358);
            const int perPage=WorkshopPage;
            int last=(rack.Count-1)/perPage;
            for(int i=number*perPage;i<Mathf.Min((number+1)*perPage,rack.Count);i++)
            {
                var item=rack[i];
                int y=225+i%perPage*82;
                var mark=ledger.Mark(item);
                bool active=chosen.Equals(item);
                Button("Select "+i,89,y,372,75,()=>{
                    chosen=item;confirm=false;feedback=null;job=Suggest(mark,item.Weapon);
                    Redraw();
                },false,active);
                Icon(item.Portrait,97,y+5,65);
                Type(item.Label+mark.Suffix,177,y+4,272,36,22,active?Ivory:Gold,true);
                string where=items.main.Equals(item)?"Main hand":items.spare.Equals(item)?"Second hand":
                    ledger.stored.Contains(item)?"Stash":"Pack";
                Type(where+"   ·   "+(item.make!=Workmanship.Standard?item.make.ToString():mark.rune!=Inscription.None?mark.rune.ToString():mark.Grade(item.Weapon)),177,y+38,271,27,17,active?Sea:Muted);
            }
            if(last>0)Pages(177,729,last);
            else Centre("Includes the Sanctuary stash",87,725,376,46,18,Muted);

            var current=ledger.Mark(chosen);
            var w=chosen.Weapon;
            bool staff=w.form==WeaponDefinition.Form.Staff;
            string action=current.rank==0?"Bind crystal":"Attune core";
            bool possible=current.Allows(job,w);
            var after=possible?current.Next(job):current;
            var accent=Enamel(job);
            Centre(altar?"O N   T H E   A L T A R":"O N   T H E   A N V I L",524,148,460,42,18,Gold);
            Rule(539,204,430);
            Picture(585,179,338,338,halo,new Rect(0,0,1,1),accent);
            Icon(chosen.Portrait,618,210,272);
            Centre(chosen.Label+current.Suffix,515,490,478,51,33,Ivory,true);
            Centre(Craftsmanship.Prefix(chosen.make)+current.MarkFor(w),524,541,460,37,21,Sea);
            Rule(539,601,430);
            void Stat(string label,float before,float next,int y,bool lowerBetter=false)
            {
                Type(label,547,y,202,36,20,Muted);
                Type(before.ToString("0.##"),730,y,80,36,21,Ivory,true,TextAnchor.MiddleRight);
                if(Mathf.Approximately(before,next))return;
                Centre("to",820,y,45,36,18,Muted);
                Type(next.ToString("0.##"),866,y,91,36,22,(next>before)!=lowerBetter?Sea:Copper,true,TextAnchor.MiddleRight);
            }
            Stat("Light damage",w.LightDamage*current.Multiplier,w.LightDamage*after.Multiplier,620);
            float heavy=bag.HeavyDamage(w);
            if(staff)Stat("Spell damage",heavy*current.Multiplier+w.bonus,heavy*after.Multiplier+w.bonus,663);
            else if(heavy>0)Stat("Heavy damage",heavy*current.Multiplier,heavy*after.Multiplier,663);
            else Stat("Reach (m)",w.range,w.range,663);
            if(staff)Stat("Mana per cast",current.Mana(w,true),after.Mana(w,true),706,true);
            else Stat("Poise (%)",100*current.Poise,100*after.Poise,706);
            Centre(staff?"Includes innate "+w.power+" damage   ·   "+w.bonus:chosen.Restored?Craftsmanship.Oath:w.name==Craftsmanship.LostBlade?"Temper to uncover the worn inscription":w.bonus>0?"Native  ·  "+w.power+"  +"+w.bonus:"Base damage before combat bonuses",523,752,462,35,17,Muted);

            Type(altar?staff?"Staff work":"Inscriptions":"Smithwork",1056,137,285,59,30,Ivory,true);
            if(altar && current.rune!=Inscription.None)Command("Lift rune",1330,143,172,()=>SelectJob(SmithJob.Erase));
            Rule(1054,204,449);
            if(!altar)
            {
                for(int i=1;i<=2;i++)
                {
                    int y=299+(i-1)*65;
                    var tint=i<=current.rank?Sea:i==current.rank+1?Gold:Muted;
                    Box(1073,y+16,14,14,tint,45);
                    Type(i==1?"Tempered":"Masterwork",1116,y,202,44,23,tint,true);
                    Type("+"+(15*i)+"% damage",1305,y,182,44,20,tint,false,TextAnchor.MiddleRight);
                }
                Centre("Visit the enchanting altar to change runes.",1052,441,452,37,19,Muted);
            }
            if(altar && !staff)Centre("Choose one rune to bind",1050,221,456,40,20,Muted);
            for(int j=altar && !staff?1:0;j<=(altar?4:0);j++)
            {
                var option=j==0 && staff?SmithJob.Attune:(SmithJob)j;
                bool allowed=current.Allows(option,w);
                int y=217+j*54;
                var button=Button(Treatment(option),1050,y,456,49,()=>SelectJob(option),false,option==job);
                Sigil(option,1083,y+25);
                Type(option==SmithJob.Attune?action:Treatment(option),1116,y+2,188,44,23,allowed?Ivory:Muted,true);
                var needs=Recipes.Cost(option,current.rank,w);
                bool ready=allowed && ledger.stock.Has(needs);
                string quote=allowed ? ready?"Ready":"Missing materials" :
                    j==0?"Maximum":option==(SmithJob)current.rune?"Inscribed":option==SmithJob.Reprisal?"No parry":"Innate";
                Type(quote,1294,y+4,191,41,18,ready?Sea:Muted,false,TextAnchor.MiddleRight);
                button.interactable=allowed;
                var colors=button.colors;
                colors.disabledColor=C(10,16,20);
                button.colors=colors;
            }
            Rule(1054,499,449);
            string effect=job switch {
                SmithJob.Attune=>current.rank==0?"Bind a crystal to strengthen strikes and spells. Casting costs less mana.":
                    "Awaken the core for full power and the lowest casting cost.",
                SmithJob.Temper=>possible?"Add 15% of base damage permanently. Your rune stays in place.":"This weapon is already masterwork.",
                SmithJob.Cinder=>"Burn for 3 damage over time. Sacrifice 10% of base damage.",
                SmithJob.Rime=>"Slow enemies on hit. Sacrifice 10% of base damage.",
                SmithJob.Bloodbond=>"Spend 6 mana to steal up to 4 HP once per attack, only when wounded.",
                SmithJob.Reprisal=>"Recover 14 extra stamina on parry. Deal 20% less poise damage.",
                _=>"Remove the rune for free. Ranks stay. The old rune is destroyed."
            };
            Centre(effect,1061,506,435,66,20,Ivory);
            bool replace=job!=SmithJob.Temper && job!=SmithJob.Attune && current.rune!=Inscription.None;
            var cost=Recipes.Cost(job,current.rank,w);
            string gate=WorkshopProgress.Gate(WorkshopProgress.Forge(job,current.rank));
            bool enough=ledger.stock.Has(cost);
            if(possible && cost.Length>0)
            {
                int width=450/cost.Length;
                for(int i=0;i<cost.Length;i++)
                {
                    var part=cost[i];
                    int x=1053+i*width,have=ledger.stock[part.kind];
                    Plate(part.kind,x+(width-48)/2,568,48);
                    Centre(part.Name,x,618,width,28,18,Ivory);
                    Centre(have+" / "+part.count,x,646,width,28,18,have>=part.count?Sea:Copper);
                }
            }
            Centre(!possible?"Maximum rank reached":!enough?"Count shown as held / needed":replace?
                "Destroys "+current.rune+" on this weapon.":job is SmithJob.Temper or SmithJob.Attune?"Permanent   ·   Two ranks maximum":"One rune per weapon",1050,676,456,35,18,replace || !enough?Copper:accent);
            if(possible && gate!=null)Centre(gate,1050,720,456,48,22,Copper);
            else if(possible && enough)
            {
                if(confirm)
                {
                    Command(job==SmithJob.Temper?"Begin forging":"Confirm",1050,720,270,()=>{
                        string error=bag.Work(chosen,job,current);
                        confirm=false;
                        feedback=error==""?chosen.Label+"   ·   "+ledger.Mark(chosen).MarkFor(w):error;
                        if(error=="" && !ledger.Mark(chosen).Allows(job,w))
                            job=Suggest(ledger.Mark(chosen),w);
                        Redraw();
                    },true);
                    Command("Cancel",1333,720,173,()=>{confirm=false;Redraw();});
                }
                else Command(job==SmithJob.Erase?"Remove rune":job==SmithJob.Attune?action:"Apply "+Treatment(job).ToLowerInvariant(),1050,720,456,()=>{confirm=true;Redraw();},true);
            }
            else if(!enough && possible)Command("Find materials",1050,720,456,()=>{
                foreach(var part in cost)
                    if(ledger.stock[part.kind]<part.count){focusMaterial=part.kind;break;}
                findRecipe=job switch {
                    SmithJob.Attune=>(current.rank==0?"Bind ":"Attune ")+chosen.key,
                    SmithJob.Temper when current.rank==1=>"Masterwork",
                    _=>Treatment(job)
                };
                OpenStock();
            });
            Centre(feedback??(possible && !enough?"Missing "+ledger.stock.Missing(cost):"Select a treatment to preview the change. Materials are drawn from Sanctuary."),140,815,1320,57,
                22,feedback==null?Gold:Sea,true);
        }

        void SelectJob(SmithJob selected)
        {
            job=selected;
            confirm=false;
            feedback=null;
            Redraw();
        }
    }
}
