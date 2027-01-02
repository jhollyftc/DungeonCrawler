using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignInventory
    {
        AudioSource tools;
        internal void Chime()
        {
            if(!tools)
            {
                tools=gameObject.AddComponent<AudioSource>();
                tools.playOnAwake=false;
                tools.ignoreListenerPause=true;
                AudioBus.Route(tools,null);
            }
            tools.pitch=1.19f;
            tools.PlayOneShot(Resources.Load<AudioClip>("CombatProps/PickPin"),.28f);
        }

        bool CanCraft=>AtBench && !BowSequence && Open && Home && player.Sheltered;

        internal string Salvage(Possession offer)
        {
            if(!CanCraft || offer.Empty)return "Use the workbench in Sanctuary.";
            var source=Items.pack.Contains(offer)?Items.pack:Ledger.stored;
            int index=source.IndexOf(offer);
            if(index<0)return "Equip something else or pack this item first.";
            var item=source[index];
            var mark=Ledger.Mark(item);
            var parts=Recipes.Recover(item,mark);
            if(parts.Length==0 || !Ledger.stock.CanAdd(parts))return "Cannot salvage this item.";
            if(!mark.Plain)Ledger.SetMark(new Smithwork{id=item.id});
            source.RemoveAt(index);
            Ledger.stock.Adjust(parts,1);
            if(!Commit())
            {
                Ledger.stock.Adjust(parts,-1);
                source.Insert(index,item);
                if(!mark.Plain)Ledger.SetMark(mark);
                SyncHome();
                return "Salvage cancelled. Checkpoint unavailable.";
            }
            Chime();
            tools.pitch=.82f;
            tools.PlayOneShot(Resources.Load<AudioClip>("WorldFoley/IronStop2"),.31f);
            return "";
        }

        internal string Craft(int index)
        {
            if(!CanCraft || (uint)index>=Recipes.Bench.Length)return "Use the workbench in Sanctuary.";
            return WorkshopProgress.Gate(WorkshopProgress.Bench(index))??Make(Recipes.Bench[index]);
        }

        string Make(Pattern pattern)
        {
            if(pattern.precision && !Ledger.orra)return "Fit the signet imprint at the assayer’s scales.";
            var stock=Ledger.stock;
            if(!stock.Has(pattern.cost))return "Missing "+stock.Missing(pattern.cost)+".";
            int t=pattern.belt;
            if(t>=0 && Quantity(t,false)>=(t==2?PotionBelt.LockpickCapacity:PotionBelt.Capacity))
                return "Belt full. Store supplies in the stash first.";
            if(t<0 && !stock.CanAdd(pattern.product))return "Material storage full.";
            int h=Belt.Count,m=Belt.ManaCount,p=Belt.Lockpicks;
            stock.Adjust(pattern.cost,-1);
            if(t>=0)Belt.RestoreSupplies(h+(t==0?1:0),m+(t==1?1:0),p+(t==2?1:0));
            else stock.Adjust(new[]{pattern.product},1);
            if(!Commit())
            {
                if(t>=0)Belt.RestoreSupplies(h,m,p);
                else stock.Adjust(new[]{pattern.product},-1);
                stock.Adjust(pattern.cost,1);
                SyncHome();
                return "Crafting cancelled. Checkpoint unavailable.";
            }
            Chime();
            tools.pitch=t<0?.9f:1.18f;
            return "";
        }
    }
}
