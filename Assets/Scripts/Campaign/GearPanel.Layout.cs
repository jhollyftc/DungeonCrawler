using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        static Texture2D Medallion()
        {
            const int n=384;
            var image=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var colors=new Color32[n*n];
            for(int j=0;j<n;j++)
            for(int i=0;i<n;i++)
            {
                float x=(i-192)/192f,y=(j-192)/192f;
                float d=Mathf.Sqrt(x*x+y*y), angle=Mathf.Atan2(y,x);
                float glow=Mathf.Max(0,1-d);
                float rays=.5f+.5f*Mathf.Cos(angle*32);
                float ring=Mathf.Min(Mathf.Abs(d-.785f),Mathf.Abs(d-.825f));
                float light=.21f*glow+.11f*rays*glow+
                    .28f*Mathf.Clamp01(1-ring*160)+
                    (d>.796f && d<.854f && Mathf.Cos(angle*64)>.965f?.39f:0);
                colors[j*n+i]=new Color(1,1,1,light);
            }
            image.SetPixels32(colors);
            image.Apply(false,true);
            return image;
        }

        string Hint()=>crafting?"Select gear to preview salvage. Only packed or stored items can be dismantled.":
            stash?"Drag to swap or store. Move one supply at a time between matching slots.":
            bag.Home?"Select an item to inspect it. Drag gear to equip or rearrange it.":
            "Select to inspect or drag to equip. Return to Sanctuary to secure your finds.";

        string KitName(string key)=>GearBook.Title(key)+(key=="Bow"?bag.BowMark(default).Suffix:"");

        void Header()
        {
            string title=crafting?(bowPage?"Bowcraft":"Workbench"):stash?"Sanctuary Stash":"Inventory";
            Badge(crafting?PilgrimIcon.Ingots:stash?PilgrimIcon.Stash:PilgrimIcon.Pack,76,31,68);
            Type(title,161,24,bag.Home?624:249,81,48,Ivory,true);
            if(crafting)Command(bowPage?"Workbench":"Bowcraft",621,44,240,ToggleBowcraft,true);
            if(!bag.Home)
            {
                var ascent=bag.GetComponent<PrisonAscent>();
                if(ascent)Type(ascent.Journal,364,14,333,60,16,Gold);
                if(SoulProgress.Live is {} soul)
                    Type($"{soul.fragments} fragments   ·   {(soul.atRisk+1)/2} at risk",364,75,333,30,17,Sea);
            }
            if(!crafting)Command("Second Roll",708,44,162,()=>{showRoll=true;Redraw();},true);
            if(Campaign.Run.Bound)
                Command("Repairs   "+RepairCount()+" / "+RepairTotal,891,44,175,()=>{showRepairs=true;Redraw();});
            else Type("D E P T H    "+Campaign.Run.depth,923,45,135,46,19,Sea,false,TextAnchor.MiddleRight);
            Box(1081,53,1,32,Line);
            StockButton();
            Command("Close   [Esc]",1352,44,180,bag.Close);
            Frame(66,121,437,681);
            Frame(522,121,546,681);
            Frame(1087,121,446,681);
        }

        void Slot(Pocket slot,int x,int y,int size,string fallback=null,int width=0,string caption=null,Possession? goods=null)
        {
            var item=goods??bag.At(slot);
            var key=item.Empty?fallback:item.key;
            bool empty=string.IsNullOrEmpty(key);
            bool focus=!empty && (item.Empty?fixedKey==fallback:item.id==chosen.id);
            bool supply=slot.Supply;
            int count=supply?bag.Quantity(slot.index,slot.rack==Rack.Reserve):0;
            int w=width>0?width:size;
            var btn=Button(empty?"Empty "+slot.rack:"Inspect "+key,x,y,w,size,()=>{
                if(!empty)Select(item,fallback);
            },false,focus);
            if(empty || supply && count==0)
            {
                var colors=btn.colors;
                colors.normalColor=C(9,16,20);
                btn.colors=colors;
                btn.targetGraphic.CrossFadeColor(colors.normalColor,0,true,true);
            }
            if(empty)Box(x+Mathf.Min(130,w)*.5f-4,y+size*.5f-4,8,8,C(59,68,63),45);
            else
            {
                int inset=supply?6:8;
                Icon(item.Empty?key:item.Portrait,x+(!supply && w<=130?(w-size)/2:0)+inset,y+inset,size-2*inset);
                if(supply && count==0)Box(x+1,y+1,size-2,size-2,C(10,17,20,155));
            }
            if(focus)
            {
                Box(x,y,4,size,Gold);
                Box(x,y+size-2,w,2,Gold);
                Box(x+Mathf.Min(130,w)*.5f-4,y-4,8,8,Gold,45);
            }
            if(!item.Empty)
            {
                if(slot.rack==Rack.Chest && (ledger.westDisplay==item.id || ledger.eastDisplay==item.id))
                {
                    Box(x+5,y+4,20,23,C(9,16,20,231));
                    Centre(ledger.westDisplay==item.id?"L":"R",x+5,y+4,20,23,16,Gold,true);
                }
                var treatment=ledger.Mark(item);
                if(item.make!=Workmanship.Standard)
                {
                    // Keep the lower-right diamond exclusively for binding status.
                    int cy=y+size-16;
                    if(item.make==Workmanship.Lightened)
                    {
                        Box(x+9,cy-4,15,3,Sea,28);
                        Box(x+11,cy+2,11,3,Sea,28);
                    }
                    else if(item.make==Workmanship.Weighted)
                    {
                        Box(x+10,cy-4,14,9,Copper);
                        Box(x+14,cy-8,6,4,Copper);
                    }
                    else
                    {
                        Box(x+14,cy-10,4,20,Gold);
                        Box(x+8,cy-2,16,4,Gold);
                        Box(x+12,cy-4,8,8,Gold,45);
                    }
                }
                if(treatment.rune!=Inscription.None)
                    Sigil((SmithJob)treatment.rune,x+18,y+18,.76f);
                if(treatment.rank>0 && w<=130)
                    Centre("+"+treatment.rank,x+w-36,y+2,34,29,17,Gold,true);
            }
            if(!item.Empty && !crafting)
                Box(x+Mathf.Min(w,110)-18,y+size-19,10,10,bag.Protected(item)?Sea:Gold,45);
            if(caption!=null)
                Type(caption,x+size+2,y,w-size-5,size,size>60?23:19,supply && count==0?Muted:Ivory);
            EnableDrag(btn,slot,item,key);
        }

        void Worn()
        {
            Type("Equipment",94,141,380,48,32,Ivory,true);
            Rule(94,198,381);
            void Row(int y,string binding,string role,Rack rack,string fallback=null)
            {
                var p=new Pocket(rack);
                var item=bag.At(p);
                Slot(p,94,y,92,fallback,381);
                Box(199,y+16,1,60,Line);
                Type(role,218,y+9,211,28,18,Gold);
                Type(!item.Empty?item.Label+ledger.Mark(item).Suffix:fallback==null?"Empty":KitName(fallback),218,y+34,250,44,24,
                    item.Empty && fallback==null?Muted:Ivory,true);
                Box(433,y+10,30,29,Brass);
                Box(434,y+11,28,27,Ink);
                Centre(binding,433,y+10,30,29,19,Gold);
            }
            bool both=items.main.Weapon && items.main.Weapon.TwoHanded;
            Row(218,"1",both?"BOTH HANDS":"MAIN HAND",Rack.Main);
            Row(320,"4","SECOND WEAPON",Rack.Spare);
            Row(422,"2","BOW & QUIVER",Rack.Bow,items.missingBow?null:"Bow");
            Type("Relics",94,528,222,42,27,Ivory,true);
            Type(items.relics.Count+"  /  3",353,528,120,42,19,Gold,false,TextAnchor.MiddleRight);
            for(int i=0;i<3;i++)Slot(new Pocket(Rack.Relic,i),94+i*131,581,92,null,119);
            Rule(94,694,380);
            void Fixed(string key,int x)
            {
                Button("Inspect "+key,x,714,182,65,()=>Select(default,key),false,fixedKey==key);
                Icon(key,x+6,719,54);
                if(key=="Shield" && bag.ShieldStowed)
                {
                    Type(key,x+70,719,108,30,22,Ivory,true);
                    Type("Stowed",x+70,748,108,24,17,Muted);
                }
                else Type(key,x+70,715,108,63,22,Ivory,true);
            }
            if(!items.missingShield)Fixed("Shield",94);
            if(!items.missingTorch)Fixed("Torch",292);
        }

        void Storage()
        {
            Type("Pack",552,141,205,48,32,Ivory,true);
            Type(items.pack.Count+"  /  8",913,142,125,46,20,items.Full?Copper:Gold,false,TextAnchor.MiddleRight);
            Rule(552,198,486);
            for(int i=0;i<8;i++)Slot(new Pocket(Rack.Pack,i),552+124*(i%4),218+104*(i/4),94,null,114);
            if(stash)
            {
                if(ledger.reinforced)Type("Stash",552,425,190,43,28,Ivory,true);
                else
                {
                    Type("Cache",552,425,101,43,28,Ivory,true);
                    Command("Expand · 2 iron",654,421,182,()=>Run(bag.Reinforce()));
                }
                // Bound equipment always returns, even if it temporarily overfills the cache.
                int last=(ledger.stored.Count-(ledger.CacheFull?1:0))/PageSize;
                number=Mathf.Clamp(number,0,last);
                if(last>0)Pages(840,422,last);
                else Type(ledger.stored.Count+" stored",853,427,185,42,18,Sea,false,TextAnchor.MiddleRight);
                for(int i=0;i<PageSize;i++)
                    Slot(new Pocket(Rack.Chest,number*PageSize+i),552+124*(i%4),477+84*(i/4),75,null,114);
                void SuppliesRow(int y,bool reserve)
                {
                    Type(reserve?"Stash":"Belt",552,y,98,58,21,reserve?Sea:Ivory,true);
                    for(int i=0;i<3;i++)
                    {
                        int count=bag.Quantity(i,reserve);
                        Slot(new Pocket(reserve?Rack.Reserve:Rack.Belt,i),655+i*131,y,58,Supplies[i],121,
                            reserve?"× "+count:count+" / 3");
                    }
                }
                Rule(552,652,486);
                SuppliesRow(664,false);
                SuppliesRow(729,true);
                return;
            }
            Type("Belt",552,438,260,48,28,Ivory,true);
            for(int i=0;i<3;i++)
            {
                int x=552+i*165;
                Slot(new Pocket(Rack.Belt,i),x,498,78,Supplies[i],156,bag.Quantity(i,false)+" / 3");
                Centre(i==0?"[H]  Health":i==1?"[J]  Mana":"[E]  Picks",x,578,154,40,20,Gold);
            }
            Rule(552,637,486);
            if(!Campaign.Run.Bound)
            {
                Type("Unbound",552,656,306,46,27,Ivory,true);
                Type(Campaign.Run.Prison && !Campaign.Run.trial?"Escape the prison through the drains.":Campaign.Run.trial?"Reach the warded arch beyond the Lower Cells.":Campaign.Run.arrived && !Campaign.Run.brothersDefeated?FirstFuneral.Hint:"Bind at the shrine beneath the rose window.",552,718,486,40,20,Muted);
                Type("Death returns you to the cell.",552,753,491,38,20,Gold);
                return;
            }
            Badge(PilgrimIcon.Gem,550,652,52);
            Type("Recall gem",613,656,277,46,27,Ivory,true);
            Type(Campaign.Run.charge+"%",896,655,142,46,24,Sea,false,TextAnchor.MiddleRight);
            Box(552,711,486,7,Line);
            if(Campaign.Run.charge>0)Box(552,711,486*Campaign.Run.charge*.01f,7,Sea);
            string info=bag.Home?Campaign.Run.linked?"Return portal open   ·   Depth "+Campaign.Run.depth:"Your equipment is bound.":
                Campaign.Run.charge==100?"Hold R on level ground to open a passage.":Campaign.Run.wellSpent?
                "Well spent. Take the stairs home.":"Seek the Well of Souls to recharge.";
            Type(info,552,718,486,40,20,Muted);
            Type(DawnSeals.Journal,552,753,491,38,20,Gold);
        }

        void Run(string message)
        {
            feedback=string.IsNullOrEmpty(message)?null:message;
            if(!crafting && !chosen.Empty && !items.Holds(chosen.id) && !ledger.stored.Contains(chosen))chosen=items.main;
            Redraw();
        }

        void Inspect()
        {
            if(crafting && chosen.Empty)
            {
                Centre("Nothing to salvage",1110,386,399,61,31,Ivory,true);
                Centre("Bring treasure home or move spare gear into your pack.",1128,465,363,110,21,Muted);
                return;
            }
            string key=chosen.Empty?fixedKey:chosen.key;
            if(string.IsNullOrEmpty(key))
            {
                Badge(PilgrimIcon.Pack,1245,313,130);
                Centre("Select an item",1110,464,399,54,30,Ivory,true);
                Centre("Inspect gear or supplies to see their effects.",1122,523,375,86,22,Muted);
                return;
            }
            var weapon=chosen.Weapon;
            bool secure=chosen.Empty || bag.Protected(chosen);
            int supply=System.Array.IndexOf(Supplies,key);
            string state=crafting?(ledger.stored.Contains(chosen)?"F R O M   S T A S H":"F R O M   P A C K"):supply>=0?"B E L T":chosen.Empty?"S T A N D A R D   K I T":
                chosen.id==ledger.westDisplay?"ON DISPLAY   ·   LEFT":chosen.id==ledger.eastDisplay?"ON DISPLAY   ·   RIGHT":
                ledger.stored.Contains(chosen)?"S T O R E D":secure?"B O U N D":"U N S E C U R E D";
            var craft=ledger.Mark(chosen);
            Centre(state,1102,weapon?132:148,416,39,19,secure?Sea:Gold);
            Rule(1115,weapon?179:198,390);
            int diameter=weapon?194:280;
            Picture(1310-diameter/2,weapon?163:178,diameter,diameter,halo,new Rect(0,0,1,1),secure?Sea:Gold);
            if(weapon)
            {
                Icon(chosen.Portrait,1233,184,154);
                if(weapon.Forgeable)
                {
                    Centre("Pace",1106,218,115,30,18,Muted);
                    Centre(weapon.tempo<.93f?"Fast":weapon.tempo>1.06f?"Slow":"Steady",1106,249,115,37,22,Ivory,true);
                    Centre("Move",1398,218,115,30,18,Muted);
                    Centre(Mathf.RoundToInt(weapon.moveSpeedMultiplier*100)+"%",1398,249,115,37,22,Ivory,true);
                }
            }
            else Icon(key,1206,211,208);
            Centre(key=="Shield" && items.gaolerShield?"Gaoler’s shield":chosen.Empty?KitName(key):chosen.Label+craft.Suffix,
                1098,weapon?331:417,424,weapon?49:55,31,Ivory,true);
            if(weapon)
            {
                bool bow=weapon.BowSlot;
                string kind=weapon.form switch {
                    WeaponDefinition.Form.Staff=>craft.Grade(weapon)+" staff",
                    WeaponDefinition.Form.Original=>"Sword", WeaponDefinition.Form.SpiritBow=>"Spirit bow",
                    WeaponDefinition.Form.BeardedAxe=>"Bearded axe", WeaponDefinition.Form.Crossbow=>"Heavy crossbow",
                    WeaponDefinition.Form.Cut=>"Slashing blade", WeaponDefinition.Form.Thrust=>"Thrusting blade",
                    WeaponDefinition.Form.Hook=>"Hooked blade", _=>weapon.form.ToString() };
                string extra=weapon.TwoHanded?"   ·   Two-handed":weapon.Casts?"   ·   Includes "+weapon.bonus+" "+weapon.power:weapon.bonus>0?"   ·   +"+weapon.bonus+" "+weapon.power:"";
                Centre(chosen.roll.depth>0?kind+"  "+chosen.roll.Description:Craftsmanship.Prefix(chosen.make)+kind+extra,1107,375,405,34,chosen.roll.depth>0?15:19,Gold);

                var other=bow?items.bow:items.main;
                var current=other.Weapon;
                bool compare=current && chosen.id!=other.id;
                float multiplier=ledger.Mark(other).Multiplier;
                float heavy=bag.HeavyDamage(weapon);
                float priorHeavy=compare?bag.HeavyDamage(current):0;
                Box(1106,417,408,compare?87:68,C(3,10,14,185));
                void Stat(int column,string label,float value,float previous,bool comparable=true)
                {
                    if(column<2)
                    {
                        float boost=column==0 || bow?1+.15f*SoulProgress.Value(AttributePath.Dexterity):
                            1+.2f*SoulProgress.Value(weapon.Casts?AttributePath.Spirit:AttributePath.Strength);
                        value*=boost;previous*=boost;
                    }
                    int x=1106+column*136;
                    if(column>0)Box(x,427,1.5f,compare?66:48,Line);
                    Centre(label,x,418,136,28,18,Muted);
                    Centre(value.ToString("0.##")+(column==2?" m":""),x,444,136,33,25,Ivory,true);
                    if(!compare || !comparable)return;
                    float diff=Mathf.Round((value-previous)*100)*.01f;
                    Centre(diff==0?"—":diff.ToString("+0.##;-0.##"),x,475,136,27,19,
                        diff>0?Sea:diff<0?Copper:Muted);
                }
                float magic=bow && weapon.Casts?weapon.bonus:0;
                Stat(0,bow?"Shot":"Light",weapon.LightDamage*craft.Multiplier+magic,compare?current.LightDamage*multiplier+(bow && current.Casts?current.bonus:0):0);
                if(heavy>0)
                    Stat(1,weapon.form==WeaponDefinition.Form.Crossbow?"Braced":bow?"Charged":weapon.Casts?"Cast":"Heavy",heavy*craft.Multiplier+(weapon.Casts?weapon.bonus:0),
                        priorHeavy*multiplier+(compare && current.Casts?current.bonus:0),priorHeavy>0 && current && weapon.Casts==current.Casts);
                else Centre("—",1242,435,136,48,20,Muted);
                Stat(2,bow?"Range":"Reach",weapon.range+craft.roll.Reach,compare?current.range+other.roll.Reach:0);
                if(weapon.Forgeable)
                    Centre($"Stamina {craft.Cost(false,weapon)} / {craft.Cost(true,weapon)}   ·   Stagger {weapon.poiseDamage*craft.Poise:0.#}",
                        1107,505,405,31,18,Sea);
                else if(compare)Centre("Compared with "+other.Label+ledger.Mark(other).Suffix,
                    1107,505,405,31,18,Muted);
                string technique=string.IsNullOrEmpty(weapon.Technique)?"A plain blade from the prison guard post.":weapon.Technique;
                if(chosen.Restored)technique=Craftsmanship.Oath;
                if(bow)
                {
                    string seconds=bag.DrawSeconds(weapon,craft.rank).ToString("0.##")+" s";
                    technique=weapon.Casts?"Volley of three   ·   Draw "+seconds:
                        "Hold RMB to steady the shot.\nReload   "+seconds;
                }
                if(weapon.Casts)technique+=bow?"\n"+weapon.ManaCost(false)+" / "+craft.Mana(weapon,true)+" MP":
                    "   ·   "+craft.Mana(weapon,true)+" MP";
                bool compact=compare || weapon.Forgeable;
                Centre(technique,1107,compact?534:504,405,compact?52:68,20,Ivory);
                if(chosen.roll.depth>0)
                    Centre(chosen.roll.Detail+(craft.rune!=Inscription.None?"   "+craft.rune:"")+
                        (compare && other.roll.depth>0?$"   vs {other.roll.Crit*100:0.#}% crit / {other.roll.Detail}":""),
                        1097,584,424,32,15,Sea);
                else if(craft.rune!=Inscription.None)
                    Centre(craft.rune+"  ·  "+craft.Power,1101,584,417,32,18,Enamel((SmithJob)craft.rune));
            }
            else if(chosen.Valuable)
            {
                Centre(crafting?"Treasure":"Treasure   ·   Salvage at the bench",1098,475,423,35,22,Gold);
                string tale=TradeGoods.Lore(key);
                Centre(tale,1120,517,378,99,21,Ivory,true);
            }
            else if(chosen.Relic)
            {
                Centre("Relic   ·   "+(items.Wears(key)?"Attuned":"Unattuned"),1093,474,417,36,21,Gold);
                Centre(GearBook.Effect(key),1112,529,379,78,21,Ivory);
            }
            else if(supply>=0)
            {
                int held=bag.Quantity(supply,false);
                string description=supply switch {
                    0=>"H   ·   Restore "+((items.Wears(GearBook.Heart)?40:30)+SoulProgress.Meal)+" health",
                    1=>"J   ·   Restore "+(items.Wears(GearBook.Spring)?65:50)+" mana",
                    _=>"E   ·   Open a locked gate or chest" };
                Centre(description,1095,473,414,43,20,Gold);
                Centre("Belt   "+held+" / 3",1095,525,414,34,22,Ivory);
                Centre(stash?"In stash   "+bag.Quantity(supply,true):"Bound   "+Mathf.Min(held,bag.SecuredCount(supply))+
                    "     /     Unsecured   "+Mathf.Max(0,held-bag.SecuredCount(supply)),1095,565,414,35,19,Sea);
                if(stash)
                {
                    Command("Withdraw one",1105,650,394,()=>Run(bag.Supply(supply,true)),true);
                    Command("Store one",1105,716,394,()=>Run(bag.Supply(supply,false)));
                }
                return;
            }
            else
            {
                Centre(key switch {
                    "Bow"=>$"Full draw   {bag.DrawSeconds(null,ledger.prisonBowRank):0.##} s   ·   {bag.ArrowPower*bag.BowMark(default).Multiplier:0.##} damage\n2   ·   Hold to draw. Release to fire. Your quiver never runs out.",
                    "Torch"=>"3   ·   Carry the flame. Swing to ignite enemies or use F to tend wall torches.",
                    "Shield" when bag.SwordGuard=>
                        "Shield stowed. Hold RMB to halve frontal melee damage with the greatsword. Time it to parry.",
                    "Shield" when bag.ShieldStowed=>
                        "Stowed for a two-handed weapon. Tap RMB to parry a melee hit. Switch to a one-handed weapon to block or bash.",
                    _=>"Hold to guard. Tap Q to shove, or hold and release Q for a charging bash."
                },1110,502,383,126,22,Gold);
                return;
            }

            Rule(1106,624,390);
            if(crafting){ Offer();return; }
            if(ledger.stored.Contains(chosen))
            {
                Command("Withdraw to pack",1105,660,394,()=>Run(bag.Transfer(chosen)),true);
                if(Restoration.CanDisplay && CampaignInventory.DisplaySource(chosen))
                {
                    string Slot(string id,string side)=>id==chosen.id?"Clear "+side:string.IsNullOrEmpty(id)?"Display "+side:"Replace "+side;
                    Command(Slot(ledger.westDisplay,"left"),1105,719,191,()=>Run(bag.Display(chosen,false)));
                    Command(Slot(ledger.eastDisplay,"right"),1308,719,191,()=>Run(bag.Display(chosen,true)));
                }
                else Centre("Stored items survive death.",1105,721,394,45,18,Muted);
                return;
            }
            bool packed=items.pack.Contains(chosen);
            bool stowable=chosen.id!=items.main.id || !items.spare.Empty;
            bool secondary=packed && weapon && !weapon.BowSlot;
            if(chosen.Valuable)
                Centre(secure?"Visit the workbench beside the forge.":"Secure this find before you die.",1100,650,420,48,21,secure?Sea:Gold);
            else if(secondary)
            {
                Command("Main hand",1105,650,190,()=>Run(bag.Equip(chosen,false)),true);
                Command("Second hand",1309,650,190,()=>Run(bag.Equip(chosen,true)));
            }
            else if(chosen.Relic && packed)Command("Attune relic",1105,650,394,()=>Run(bag.Equip(chosen,false)),true);
            else if(!packed && stowable)
            {
                if(!chosen.Relic && chosen.id==items.main.id)
                    Command("Swap hands",1105,650,190,()=>Run(bag.Equip(chosen,true)),true);
                else if(!chosen.Relic)Command(chosen.id==items.spare.id?"Make main":"Wield",1105,650,190,()=>Run(bag.Equip(chosen,false)),true);
                Command("To pack",chosen.Relic?1105:1309,650,chosen.Relic?394:190,()=>Run(bag.Pack(chosen)));
            }
            else if(packed)Command("Equip bow",1105,650,394,()=>Run(bag.Equip(chosen,false)),true);
            else Centre("Your last weapon must stay equipped.",1093,655,417,39,19,Muted);

            if(stash && stowable)Command("Store in stash",1105,716,394,()=>Run(bag.Transfer(chosen)));
            else if(!bag.Home && stowable)
                Command(chosen.Valuable?"Drop treasure":chosen.Relic?"Drop relic":"Drop weapon",1105,716,394,()=>Run(bag.Drop(chosen)));
            else if(!secure)Centre("Lost on death",1105,715,394,48,20,Copper);
        }
    }
}
