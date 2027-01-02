using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal enum Inscription { None, Cinder, Rime, Bloodbond, Reprisal }
    internal enum SmithJob { Temper, Cinder, Rime, Bloodbond, Reprisal, Erase, Attune }

    // Records live with the permanent ledger, keyed by the physical copy.
    // A weapon on the ground still has its id and its insured home copy.
    [Serializable]
    internal struct Smithwork
    {
        public string id;
        public int rank;
        public Inscription rune;
        // Computed from the physical item when the ledger is consulted.
        [NonSerialized] internal Workmanship make;
        [NonSerialized] internal WeaponRoll roll;
        internal float Cost(bool heavy,WeaponDefinition weapon=null) => Mathf.Max(heavy?22:10,-roll.Saving+(heavy?MeleeStamina.Heavy:MeleeStamina.Light)+
            (roll.depth>0?DepthBalance.Weight(weapon,heavy):
                (weapon && weapon.TwoHanded ? (heavy?8:5) : 0)+
                (weapon ? weapon.form switch {
                    WeaponDefinition.Form.Rapier=>heavy?-5:-4,
                    WeaponDefinition.Form.Flail=>heavy?5:3,
                    _=>0
                } : 0))+
            (make switch {
                Workmanship.Lightened=>heavy?-5:-3,
                Workmanship.Weighted=>heavy?5:3,
                Workmanship.Fine=>heavy?-3:-2,
                _=>0
            }));
        internal bool Plain=>rank==0 && rune==Inscription.None;
        internal float Multiplier=>roll.Power*(1+.15f*rank-(rune is Inscription.Cinder or Inscription.Rime?.10f:0));
        internal float Poise=>roll.Stagger*(rune==Inscription.Reprisal?.8f:1)*(make switch {
            Workmanship.Lightened=>.85f, Workmanship.Weighted=>1.25f, Workmanship.Fine=>1.08f, _=>1f });
        internal string Name=>rank==0?"Untempered":rank==1?"Tempered":"Masterwork";
        internal string Grade(WeaponDefinition w)=>w.form!=WeaponDefinition.Form.Staff?Name:
            rank==0?"Unbound":rank==1?"Crystal bound":"Attuned";
        internal string MarkFor(WeaponDefinition w)=>Grade(w)+(rune==Inscription.None?"":"   ·   "+rune);
        internal int Mana(WeaponDefinition w,bool heavy)
        {
            int baseCost=w.ManaCost(heavy);
            return w.form==WeaponDefinition.Form.Staff?(baseCost*(10-rank)+9)/10:baseCost;
        }
        internal string Suffix=>rank==0?"":"  +"+rank;
        internal string Power=>rune switch
        {
            Inscription.Cinder=>"Burn for 3 HP, −10% base damage",
            Inscription.Rime=>"Slow on hit, −10% base damage",
            Inscription.Bloodbond=>"6 MP for up to 4 HP per attack",
            Inscription.Reprisal=>"Parry +14 stamina, −20% poise",
            _=>"Open rune slot."
        };
        internal Smithwork Next(SmithJob job)
        {
            var next=this;
            if(job is SmithJob.Temper or SmithJob.Attune)next.rank++;
            else next.rune=job==SmithJob.Erase?Inscription.None:(Inscription)job;
            return next;
        }
        internal bool Allows(SmithJob job,WeaponDefinition w)
        {
            if(!w || w.BowSlot)return false;
            return job switch {
                SmithJob.Temper=>w.Forgeable && rank<2,
                SmithJob.Attune=>w.form==WeaponDefinition.Form.Staff && rank<2,
                SmithJob.Cinder=>rune!=Inscription.Cinder && w.power!=WeaponDefinition.Power.Flame,
                SmithJob.Rime=>rune!=Inscription.Rime && w.power!=WeaponDefinition.Power.Frost,
                SmithJob.Reprisal=>w.Forgeable && rune!=Inscription.Reprisal,
                SmithJob.Bloodbond=>rune!=Inscription.Bloodbond,
                SmithJob.Erase=>rune!=Inscription.None,
                _=>false
            };
        }
    }

    internal sealed partial class GearLedger
    {
        public List<Smithwork> work=new();
        public bool giftUsed;
        internal Smithwork Mark(Possession item)
        {
            if(!item.Empty)
                foreach(var entry in work)
                {
                    if(entry.id!=item.id)continue;
                    var mark=entry;
                    mark.make=item.make;
                    mark.roll=item.roll;
                    return mark;
                }
            return new Smithwork{id=item.id,make=item.make,roll=item.roll};
        }
        internal void SetMark(Smithwork entry)
        {
            int i=work.FindIndex(e=>e.id==entry.id);
            if(i<0){if(!entry.Plain)work.Add(entry);}
            else if(entry.Plain)work.RemoveAt(i);
            else work[i]=entry;
        }
        internal bool ValidWork(Dictionary<string,string> owners)
        {
            if(work==null)return false;
            var ids=new HashSet<string>();
            foreach(var entry in work)
            {
                if(string.IsNullOrEmpty(entry.id) || !ids.Add(entry.id) || entry.rank<0 || entry.rank>2 ||
                    entry.Plain || !owners.TryGetValue(entry.id,out var key) || !GearBook.Lookup(key) ||
                    !Enum.IsDefined(typeof(Inscription),entry.rune))return false;
            }
            return true;
        }
    }

    internal sealed partial class CampaignInventory
    {
        internal ForgeStation Station {get;private set;}
        internal EnchantingAltar Altar {get;private set;}
        internal EnchantSequence Ritual {get;private set;}
        internal void EndRitual()=>Ritual=null;
        internal IEnumerable<Possession> Weapons()
        {
            bool Eligible(WeaponDefinition w)=>w && (w.Forgeable || Altar && w.form==WeaponDefinition.Form.Staff);
            foreach(var item in Items.All())if(Eligible(item.Weapon))yield return item;
            foreach(var item in Ledger.stored)if(Eligible(item.Weapon))yield return item;
        }

        internal string Work(Possession item,SmithJob job,Smithwork quoted)
        {
            if(!Open || !Home || !player.Sheltered || item.Empty || !item.Weapon ||
                (job==SmithJob.Temper ? !Station || !Campaign.Run.smith : !Altar || !Ledger.enchanting))
                return "Visit the appropriate Sanctuary workshop.";
            if(Ritual || Station && Station.Sequence)return "Finish the current weapon first.";
            bool owned=false;
            foreach(var candidate in Weapons())if(candidate.Equals(item)){owned=true;item=candidate;break;}
            var prior=Ledger.Mark(item);
            if(WorkshopProgress.Gate(WorkshopProgress.Forge(job,prior.rank)) is string gate)return gate;
            if(!owned || !prior.Equals(quoted) || !prior.Allows(job,item.Weapon))return "Choose another treatment.";
            var needs=Recipes.Cost(job,prior.rank,item.Weapon);
            if(!Ledger.stock.Has(needs))return "Missing "+Ledger.stock.Missing(needs)+".";
            Ledger.stock.Adjust(needs,-1);
            Ledger.SetMark(prior.Next(job));
            if(!Commit())
            {
                Ledger.stock.Adjust(needs,1);
                Ledger.SetMark(prior);
                return "No changes made. Checkpoint unavailable.";
            }
            // Only present a successful, saved upgrade. Skipping never replays the debit.
            if(job==SmithJob.Temper)
            {
                if(item.Equals(Items.main))slots.FinishBlade(item);
                Station.Temper(item.Weapon,prior.rank+1,panel,item.make);
            }
            else
            {
                Ritual=gameObject.AddComponent<EnchantSequence>();
                Ritual.Begin(this,panel,Altar,item,job,prior);
            }
            return "";
        }

        internal float HeavyDamage(WeaponDefinition w) => w.form==WeaponDefinition.Form.Original
            ? GetComponent<PlayerMelee>().StandardHeavyDamage : w.HeavyDamage;

        internal string WorkedName(Possession item)
        {
            var work=Ledger.Mark(item);
            return Craftsmanship.Prefix(item.make)+item.Label+work.Suffix+(work.rune==Inscription.None?"":"   ·   "+work.rune);
        }

        internal Smithwork HeldMark()
        {
            if(!Campaign.Active || Items==null || loadout.Current==PlayerLoadout.Slot.Torch)return default;
            return Ledger.Mark(loadout.Current==PlayerLoadout.Slot.Bow?Items.bow:Items.main);
        }
    }
}
