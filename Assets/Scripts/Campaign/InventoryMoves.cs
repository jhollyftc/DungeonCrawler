using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal enum Rack { Pack, Chest, Main, Spare, Bow, Relic, Belt, Reserve, Offer }
    internal readonly struct Pocket
    {
        internal readonly Rack rack;
        internal readonly int index;
        internal Pocket(Rack rack,int index=0){this.rack=rack;this.index=index;}
        internal bool Supply=>rack==Rack.Belt || rack==Rack.Reserve;
    }

    internal sealed partial class CampaignInventory
    {
        // Lists remain compact for ownership and death checks. Empty squares cost
        // no pack space, and the player's arrangement survives a checkpoint.
        internal void Arrange()
        {
            static void Place(List<Possession> items,int limit)
            {
                var used=new HashSet<int>();
                for(int i=0;i<items.Count;i++)
                {
                    var item=items[i];
                    if(item.cell>0 && item.cell<=limit && used.Add(item.cell))continue;
                    item.cell=0;
                    items[i]=item;
                }
                int next=1;
                for(int i=0;i<items.Count;i++)
                {
                    var item=items[i];
                    if(item.cell!=0)continue;
                    while(used.Contains(next))next++;
                    item.cell=next++;
                    items[i]=item;
                }
            }
            Place(Items.pack,Equipment.PackSize);
            Place(Items.relics,Equipment.CharmSlots);
            if(AtStash)Place(Ledger.stored,Mathf.Max(1,(Ledger.stored.Count+7)/8)*8);
        }

        internal Possession At(Pocket slot)=>slot.rack switch {
            Rack.Main=>Items.main, Rack.Spare=>Items.spare, Rack.Bow=>Items.bow,
            Rack.Relic=>Items.relics.Find(i=>i.cell==slot.index+1),
            Rack.Chest=>Ledger.stored.Find(i=>i.cell==slot.index+1),
            Rack.Pack=>Items.pack.Find(i=>i.cell==slot.index+1),
            _=>default };

        static bool Fits(Rack rack,Possession item)=>rack switch {
            Rack.Main or Rack.Spare=>item.Weapon && !item.Weapon.BowSlot,
            Rack.Bow=>item.Weapon && item.Weapon.BowSlot,
            Rack.Relic=>item.Relic, Rack.Pack or Rack.Chest=>true, _=>false };

        bool Available(Pocket p)=>p.index>=0 && p.rack switch {
            Rack.Chest=>AtStash && p.index<=(Ledger.stored.Count/8+1)*8-1,
            Rack.Reserve=>AtStash && p.index<3, Rack.Belt=>p.index<3,
            Rack.Relic=>p.index<Equipment.CharmSlots, Rack.Pack=>p.index<Equipment.PackSize,
            Rack.Main or Rack.Spare or Rack.Bow=>p.index==0, _=>false };

        internal string ValidateMove(Pocket from,Pocket to)
        {
            if(!Open || AtBench || Retiring || Routes || !Available(from) || !Available(to))return "Unavailable.";
            if(from.Supply || to.Supply)
            {
                if(!from.Supply || !to.Supply || from.index!=to.index || from.rack==to.rack)
                    return "Use the matching supply slot.";
                if(Quantity(from.index,from.rack==Rack.Reserve)<1)return "None left.";
                if(to.rack==Rack.Belt && Quantity(to.index,false)>=(to.index==2?PotionBelt.LockpickCapacity:PotionBelt.Capacity))return "Belt full.";
                return "";
            }
            var a=At(from);var b=At(to);
            if(to.rack==Rack.Chest && from.rack!=Rack.Chest && b.Empty && Ledger.CacheFull)return CacheLimit;
            if(a.Empty || a.id==b.id)return "Choose another slot.";
            if(!Fits(to.rack,a) || !b.Empty && !Fits(from.rack,b))return "Those items do not fit.";
            if(b.Empty && from.rack==Rack.Main && (Items.spare.Empty || to.rack==Rack.Spare))return "Keep a weapon ready.";
            bool Duplicate(Possession p,Possession removed)=>Items.relics.Exists(r=>r.key==p.key && r.id!=removed.id);
            if(from.rack!=to.rack && (to.rack==Rack.Relic && Duplicate(a,b) ||
                from.rack==Rack.Relic && !b.Empty && Duplicate(b,a)))return "Already attuned.";
            return "";
        }

        void WriteSlot(Pocket slot,Possession item)
        {
            item.cell=0;
            switch(slot.rack)
            {
                case Rack.Main: Items.main=item;break;
                case Rack.Spare: Items.spare=item;break;
                case Rack.Bow: Items.bow=item;break;
                default:
                    var list=slot.rack==Rack.Pack?Items.pack:slot.rack==Rack.Relic?Items.relics:Ledger.stored;
                    item.cell=slot.index+1;
                    int at=list.FindIndex(i=>i.cell==item.cell);
                    if(at>=0 && item.Empty)list.RemoveAt(at);
                    else if(at>=0)list[at]=item;
                    else if(!item.Empty)list.Add(item);
                    break;
            }
        }

        internal string Move(Pocket from,Pocket to)
        {
            string issue=ValidateMove(from,to);
            if(issue.Length!=0)return issue;
            if(from.Supply)return Supply(from.index,from.rack==Rack.Reserve);
            var a=At(from);var b=At(to);
            WriteSlot(from,b);
            WriteSlot(to,a);
            if(Items.main.Empty){Items.main=Items.spare;Items.spare=default;}
            if(from.rack is Rack.Main or Rack.Bow || to.rack is Rack.Main or Rack.Bow)
                slots.Wear(Items.main.Weapon,Items.bow.Weapon,to.rack==Rack.Bow?PlayerLoadout.Slot.Bow:
                    to.rack==Rack.Main?PlayerLoadout.Slot.Melee:loadout.Current);
            Commit();
            return "";
        }
    }
}
