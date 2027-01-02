using System;
using UnityEngine;
using static DungeonGen.Ingredient;

namespace DungeonGen
{
    // Persisted in this order. Append new entries, never reorder existing ones.
    internal enum Ingredient { Iron, Coal, Steel, Stone, Ember, Frost, Blood, Ward, Ash, Dust, Essence, Venom, Sapphire, Glowcap, Hardwood, Sinew, Count }

    [Serializable]
    internal sealed class MaterialStock : ISerializationCallbackReceiver
    {
        public void OnBeforeSerialize(){}
        public void OnAfterDeserialize()
        {
            // Pre-foraging and pre-bowcraft saves end at different offsets.
            if(units?.Length==(int)Sapphire || units?.Length==(int)Hardwood)Array.Resize(ref units,(int)Count);
        }
        public int[] units=new int[(int)Count];
        internal int this[Ingredient kind]=>units[(int)kind];
        internal bool Valid=>units!=null && units.Length==(int)Count && Array.TrueForAll(units,n=>n>=0);
        internal MaterialStock Copy()=>new(){units=(int[])units.Clone()};
        internal long Total
        {
            get { long n=0; foreach(int count in units)n+=count; return n; }
        }

        internal bool Fits(MaterialStock other)
        {
            for(int i=0;i<units.Length;i++)if(units[i]>int.MaxValue-other.units[i])return false;
            return true;
        }

        internal void Deposit(MaterialStock pouch)
        {
            for(int i=0;i<units.Length;i++)
            {
                units[i]=checked(units[i]+pouch.units[i]);
                pouch.units[i]=0;
            }
        }

        internal bool CanAdd(params Portion[] parts)
        {
            foreach(var p in parts)if(this[p.kind]>int.MaxValue-p.count)return false;
            return true;
        }

        internal bool Has(params Portion[] parts)
        {
            foreach(var p in parts)if(this[p.kind]<p.count)return false;
            return true;
        }

        // Each fixed recipe has a single entry per ingredient.
        internal void Adjust(Portion[] parts,int direction)
        {
            foreach(var p in parts)units[(int)p.kind]=checked(this[p.kind]+direction*p.count);
        }

        internal string Missing(Portion[] parts)
        {
            string result="";
            foreach(var p in parts)
            {
                int shortfall=p.count-this[p.kind];
                if(shortfall>0)result+=(result.Length==0?"":", ")+new Portion(p.kind,shortfall);
            }
            return result;
        }
    }

    internal readonly struct Portion
    {
        internal readonly Ingredient kind;
        internal readonly int count;
        internal string Name=>Recipes.Name(kind);
        internal Portion(Ingredient kind,int count=1){this.kind=kind;this.count=count;}
        public override string ToString()=>count+" "+(kind==Iron && count==1?"Iron fragment":Name);
        internal static string List(Portion[] parts)=>string.Join("   ·   ",parts);
    }

    internal sealed class Pattern
    {
        internal readonly int belt;
        internal readonly Portion product;
        internal readonly Portion[] cost;
        internal readonly bool precision;
        internal string Name=>belt switch { 0=>"Health potion",1=>"Mana potion",2=>"Lockpick",_=>product.Name };
        internal Pattern(int supply,params Portion[] needs){belt=supply;cost=needs;}
        internal Pattern(Portion result,bool signet,params Portion[] needs)
        {product=result;precision=signet;cost=needs;belt=-1;}
    }

    internal static class Recipes
    {
        static readonly string[] names={
            "Iron fragments","Charcoal","Refined steel","Whetstone",
            "Ember crystal","Frost crystal","Bloodstone","Guardian rune",
            "Ash","Silver dust","Essence","Venom","Sapphire","Glowcap","Hardwood","Sinew"};
        internal static string Name(Ingredient key)=>names[(int)key];
        internal static string Source(Ingredient key)=>key switch {
            Iron=>"Break supply crates or salvage spare weapons.",
            Coal=>"Extinguish wall torches or check fireplace edges.",
            Steel=>"Refine iron with charcoal at the workbench.",
            Stone=>"Salvage burial urns or shape one at the bench.",
            Ember=>"Salvage fire weapons or refine ash with the signet.",
            Frost=>"Harvest violet azurite or salvage a tide opal.",
            Blood=>"Break down urns or distil spider venom.",
            Ward=>"Recover one from a vigil chalice or an armoured guard.",
            Ash=>"Extinguish a fresh wall torch or salvage burial urns.",
            Dust=>"Scrape silver seams in caverns or reclaim at the bench.",
            Essence=>"Clear mature amber glowcaps or hunt shades.",
            Sapphire=>"Loot caches and scattered blue gems.",
            Glowcap=>"Pick luminous clusters. Dim caps are unripe.",
            Hardwood or Sinew=>"Break crates, search chests or salvage a spare bow or crossbow.",
            Venom=>"Search the remains of stone spiders.",
            _=>""
        };
        internal const int SupplyCount=5;
        internal static readonly Pattern[] Bench={
            new(0,new Portion(Blood),new Portion(Ash)),
            new(1,new Portion(Essence),new Portion(Ash)),
            new(2,new Portion(Iron)),
            new(0,new Portion(Glowcap,2),new Portion(Ash)),
            new(1,new Portion(Glowcap),new Portion(Sapphire)),
            new(new Portion(Steel),false,new Portion(Iron,3),new Portion(Coal)),
            new(new Portion(Stone),false,new Portion(Iron),new Portion(Ash,2)),
            new(new Portion(Blood,2),false,new Portion(Venom),new Portion(Ash)),
            new(new Portion(Ember),true,new Portion(Ash,3),new Portion(Dust)),
            new(new Portion(Frost),true,new Portion(Essence),new Portion(Dust)),
            new(new Portion(Ward),true,new Portion(Steel),new Portion(Dust,2)),
            // Reclaim. Every conversion spends more units than it yields.
            new(new Portion(Coal),false,new Portion(Hardwood,2)),
            new(new Portion(Ash,2),false,new Portion(Coal),new Portion(Hardwood,2)),
            new(new Portion(Essence),false,new Portion(Glowcap,3),new Portion(Ash)),
            new(new Portion(Dust),false,new Portion(Iron,3),new Portion(Essence)),
            new(new Portion(Sinew),false,new Portion(Venom,2),new Portion(Hardwood)),
            new(new Portion(Sapphire),false,new Portion(Frost),new Portion(Dust,2))
        };

        internal static Portion[] StaffCost(WeaponDefinition w,int rank)
        {
            var crystal=w.power switch {
                WeaponDefinition.Power.Flame=>Ember, WeaponDefinition.Power.Frost=>Frost,
                WeaponDefinition.Power.Storm=>Sapphire, WeaponDefinition.Power.Bloom=>Blood,
                _=>throw new ArgumentOutOfRangeException(nameof(w))
            };
            return rank==0?new[]{new Portion(crystal),new Portion(crystal switch {
                Ember=>Ash,Frost=>Dust,Blood=>Glowcap,_=>Iron },2)}:
                new[]{new Portion(crystal),new Portion(Essence,2),new Portion(Ward)};
        }

        internal static Portion[] Cost(SmithJob job,int rank,WeaponDefinition weapon=null)=>job switch {
            SmithJob.Attune=>StaffCost(weapon,rank),
            SmithJob.Temper when rank==0=>new[]{new Portion(Iron,2),new Portion(Coal)},
            SmithJob.Temper=>new[]{new Portion(Steel,2),new Portion(Stone),new Portion(Coal,2)},
            SmithJob.Cinder=>new[]{new Portion(Ember),new Portion(Ash,2)},
            SmithJob.Rime=>new[]{new Portion(Frost),new Portion(Dust)},
            SmithJob.Bloodbond=>new[]{new Portion(Blood),new Portion(Essence,2)},
            SmithJob.Reprisal=>new[]{new Portion(Ward),new Portion(Steel)},
            SmithJob.Erase=>Array.Empty<Portion>(),
            _=>throw new ArgumentOutOfRangeException(nameof(job))
        };

        internal static Portion[] Recover(Possession item,Smithwork mark)
        {
            if(item.Empty)return Array.Empty<Portion>();
            if(item.Relic)return new[]{new Portion(Essence,2),new Portion(item.key==GearBook.Heart?Blood:item.key==GearBook.Spring?Frost:Ward)};
            if(item.Weapon)
            {
                var w=item.Weapon;
                if(w.BowSlot)return new[]{new Portion(Hardwood,2),new Portion(Sinew),
                    new Portion(w.Casts?Essence:mark.rank>0?Steel:Iron)};
                var extra=w.power switch {
                    WeaponDefinition.Power.Flame=>Ember, WeaponDefinition.Power.Frost=>Frost,
                    WeaponDefinition.Power.Siphon or WeaponDefinition.Power.Execution=>Blood,
                    WeaponDefinition.Power.Rally=>Ward, WeaponDefinition.Power.Rupture=>Stone,
                    WeaponDefinition.Power.Storm or WeaponDefinition.Power.Bloom=>Essence,
                    _=>w.Casts?Essence:Coal
                };
                var metal=new Portion(Iron,w.Casts?2:3);
                var trace=new Portion(extra,w.Casts?2:1);
                if(mark.rank>0)return new[]{metal,trace,new Portion(Steel)};
                return new[]{metal,trace};
            }
            return item.key switch {
                TradeGoods.Ring=>new[]{new Portion(Dust,3),new Portion(Essence)},
                TradeGoods.Gem=>new[]{new Portion(Frost),new Portion(Dust,2),new Portion(Essence)},
                TradeGoods.Vase=>new[]{new Portion(Stone),new Portion(Blood),new Portion(Ash,2)},
                TradeGoods.Cup=>new[]{new Portion(Ward),new Portion(Dust,3),new Portion(Steel)},
                _=>Array.Empty<Portion>()
            };
        }
    }

    internal sealed partial class GearLedger
    {
        public MaterialStock stock=new();

        // v7 and earlier. Silver and giftUsed are retained only to read old checkpoints.
        internal bool ConvertStores()
        {
            if(silver<0 || home==null || landing==null)return false;
            home.pouch=new MaterialStock();
            landing.pouch=new MaterialStock();
            stock=new MaterialStock();
            if(!giftUsed)stock.Adjust(Recipes.Cost(SmithJob.Temper,0),1);
            if(silver>0)
            {
                stock.Adjust(new[]{
                    new Portion(Iron,1+(silver-1)/5),new Portion(Coal,silver/10),
                    new Portion(Ash,silver/8),new Portion(Blood,silver/16+((silver/8)%2)),
                    new Portion(Essence,silver/16),new Portion(Dust,silver/20),
                    new Portion(Steel,silver/28),new Portion(Stone,silver/28)
                },1);
            }
            silver=0;
            giftUsed=true;
            return true;
        }
    }
}
