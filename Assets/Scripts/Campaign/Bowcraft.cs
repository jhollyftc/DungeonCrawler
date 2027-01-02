using System.Collections.Generic;
using UnityEngine;
using static DungeonGen.Ingredient;

namespace DungeonGen
{
    // A pair of bench jobs for each mechanism. Special weapons keep the same
    // identity, rank and any legacy inscription through storage and travel.
    internal static class Bowcraft
    {
        internal readonly struct Job
        {
            internal readonly string title;
            internal readonly Portion[] cost;
            internal Job(string name,params Portion[] materials){title=name;cost=materials;}
        }

        internal static readonly Job[] Jobs={
            new("Restring bow",new Portion(Sinew),new Portion(Iron)),
            new("Brace the limbs",new Portion(Hardwood,3),new Portion(Sinew),new Portion(Steel)),
            new("Bind mooncord",new Portion(Sinew,2),new Portion(Essence)),
            new("Resonant limbs",new Portion(Hardwood,3),new Portion(Frost),new Portion(Essence,2)),
            new("Tune windlass",new Portion(Iron,3),new Portion(Sinew),new Portion(Steel)),
            new("Reinforce prod",new Portion(Hardwood,4),new Portion(Steel,2),new Portion(Sinew,2))
        };
        internal static Job Plan(WeaponDefinition w,int step)=>Jobs[(!w?0:w.Casts?2:4)+step];

        // Improve handling once. The second rank adds power without speeding
        // up the crossbow's sight picture or the spirit bow's recovery.
        internal static float Timing(WeaponDefinition w,int rank)=>rank==0?1f:w && w.form==WeaponDefinition.Form.Crossbow?.82f:.85f;

        internal static Smithwork Equipped(Component player,WeaponDefinition weapon)
        {
            if(!Campaign.Active && weapon && player.TryGetComponent<PlayerWeaponSlots>(out var slots))return slots.fieldBow;
            if(!Campaign.Active || !player.TryGetComponent<CampaignInventory>(out var bag) || bag.Items==null)
                return default;
            if(!weapon)return new Smithwork{rank=bag.Ledger.prisonBowRank};
            return bag.Items.bow.Weapon==weapon?bag.Ledger.Mark(bag.Items.bow):default;
        }
    }

    internal sealed partial class CampaignInventory
    {
        internal BowSequence BowSequence {get;private set;}

        // The fixed prison bow is still owned while a special bow is equipped.
        // Use the default value only on this rack, never as a salvageable item.
        internal IEnumerable<Possession> Bows()
        {
            if(!Items.missingBow)yield return default;
            foreach(var item in Items.All())if(item.Weapon && item.Weapon.BowSlot)yield return item;
            foreach(var item in Ledger.stored)if(item.Weapon && item.Weapon.BowSlot)yield return item;
        }

        internal Smithwork BowMark(Possession item)=>item.Empty?
            new Smithwork{rank=Ledger.prisonBowRank}:Ledger.Mark(item);

        internal float DrawSeconds(WeaponDefinition w,int rank)
        {
            float baseline=!w?GetComponent<PlayerBow>().drawTime:
                w.Casts?GetComponent<PlayerMelee>().MoonDraw(w):SiegeRig.Reload;
            return baseline*Bowcraft.Timing(w,rank);
        }

        internal float ArrowPower=>GetComponent<PlayerBow>().arrowPrefab.GetComponent<Arrow>().damage;

        internal string UpgradeBow(Possession item,int quotedRank)
        {
            if(!CanCraft)return "Use the Sanctuary workbench.";
            bool found=false;
            foreach(var owned in Bows())if(item.Equals(owned)){found=true;break;}
            if(!found)return "That weapon is no longer here.";
            var mark=BowMark(item);
            if(mark.rank>=2)return "Both upgrades are complete.";
            if(WorkshopProgress.Gate(WorkshopProgress.Bow(mark.rank)) is string gate)return gate;
            if(mark.rank!=quotedRank)return "Review the current upgrade.";
            var cost=Bowcraft.Plan(item.Weapon,mark.rank).cost;
            if(!Ledger.stock.Has(cost))return "Missing "+Ledger.stock.Missing(cost);
            void Set(int rank)
            {
                if(item.Empty)Ledger.prisonBowRank=rank;
                else
                {
                    var changed=mark;
                    changed.rank=rank;
                    Ledger.SetMark(changed);
                }
            }

            Ledger.stock.Adjust(cost,-1);
            Set(quotedRank+1);
            if(!Commit())
            {
                Set(quotedRank);
                Ledger.stock.Adjust(cost,1);
                return "Could not save. Materials returned.";
            }
            var view=Camera.main;
            if(player.BowBench && view)
            {
                BowSequence=gameObject.AddComponent<BowSequence>();
                BowSequence.Begin(this,panel,view,player.BowBench,item.Weapon,quotedRank+1);
            }
            return "";
        }

        internal void ReleaseBow()=>BowSequence=null;
    }
}
