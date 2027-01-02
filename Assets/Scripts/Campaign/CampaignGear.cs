using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Definitions are shared. A copy only gets its own identity when it first enters
    // the player's custody. Drops keep that identity on the actual world pickup.
    [Serializable]
    internal struct Possession : IEquatable<Possession>
    {
        public string id, key;
        public Workmanship make;
        public WeaponRoll roll;
        internal bool Restored => key==Craftsmanship.LostBlade && Campaign.Run?.gear?.Mark(this).rank>0;
        internal string Portrait => Restored?"LastOath":key;
        internal bool ValidMake => roll.Fits(Weapon,make) && (make==Workmanship.Standard || (Weapon && Weapon.Forgeable && Enum.IsDefined(typeof(Workmanship),make)));
        // One-based to leave old saves and fresh pickups unpositioned.
        public int cell;
        public bool Equals(Possession other) => id==other.id && key==other.key;
        public override bool Equals(object obj) => obj is Possession other && Equals(other);
        public override int GetHashCode() => id?.GetHashCode() ?? 0;
        internal bool Valuable => TradeGoods.Model(key)!=null;
        internal bool Empty => string.IsNullOrEmpty(id);
        internal bool Relic => GearBook.Relic(key);
        internal WeaponDefinition Weapon => GearBook.Lookup(key);
        internal string Label => Relic ? GearBook.Title(key) : Restored ? "Last Oath" : Weapon ? roll.Title(Weapon) : key;
        internal static Possession New(string key) => new() { id=Guid.NewGuid().ToString("N"),key=key };
    }

    internal static class GearBook
    {
        internal const string Heart="Red Votive", Spring="Wellglass", Thorn="Briar Seal";
        internal const string Cloister="Cloister Seal", Hour="Blue Hour", Censer="Ash Censer";
        internal static int FirstDepth(string key)=>key switch{Cloister=>2,Hour=>3,Censer=>5,_=>1};
        internal static readonly string[] Charms = { Heart,Spring,Thorn,Cloister,Hour,Censer };
        internal static bool Relic(string key) => key is Heart or Spring or Thorn or Cloister or Hour or Censer;
        internal static string Title(string key) => key switch {
            "HealingFlask"=>"Health potion", "ManaFlask"=>"Mana potion","Lockpick"=>"Lockpick",
            "Bow"=>"Prison bow", "Shield"=>"Round shield","Torch"=>"Pitch torch",_=>key };
        internal static string Effect(string key) => key switch {
            Cloister=>"Blocking drains 12% less stamina.",
            Hour=>"Recover 1 extra mana per second while regenerating.",
            Censer=>"Venom deals 25% less damage.",
            Heart=>"Health potions restore 10 additional HP.",
            Spring=>"Mana potions restore 65 MP instead of 50.",
            Thorn=>"Successful parries restore 8 extra stamina.",
            _=>"" };

        static Dictionary<string,WeaponDefinition> catalog;
        internal static WeaponDefinition Lookup(string key)
        {
            if(string.IsNullOrEmpty(key) || Relic(key) || TradeGoods.Model(key)!=null)return null;
            if(catalog==null)
            {
                catalog=new();
                foreach(var weapon in Resources.LoadAll<WeaponDefinition>("Arsenal")) catalog[weapon.name]=weapon;
                foreach(var weapon in Resources.LoadAll<WeaponDefinition>("Armoury")) catalog[weapon.name]=weapon;
                foreach(var weapon in Resources.LoadAll<WeaponDefinition>("FieldArms")) catalog[weapon.name]=weapon;
                foreach(var weapon in Resources.LoadAll<WeaponDefinition>("Underkeep")) catalog[weapon.name]=weapon;
                var kit=Resources.Load<CampaignKit>("CampaignKit");
                var blade=kit["Sword_01_Pickup"].GetComponentInChildren<WeaponPickup>().weapon;
                catalog[blade.name]=blade;
                if(kit.secondSword)catalog[kit.secondSword.name]=kit.secondSword;
            }
            return catalog.TryGetValue(key,out var result)?result:null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => catalog=null;
    }

    [Serializable]
    internal sealed class Equipment
    {
        internal const int PackSize=8, CharmSlots=3;
        public Possession main, spare, bow;
        // Old saves already have the fixed equipment.
        public bool missingShield, missingBow, missingTorch, gaolerShield;
        public MaterialStock pouch=new();
        public RepairPart parts;
        public List<Possession> pack=new(), relics=new();
        internal bool Full => pack.Count>=PackSize;
        internal bool Wears(string key) => relics.Exists(r=>r.key==key);
        internal IEnumerable<Possession> All()
        {
            yield return main;
            if(!spare.Empty) yield return spare;
            if(!bow.Empty) yield return bow;
            foreach(var item in pack) yield return item;
            foreach(var item in relics) yield return item;
        }
        internal bool Holds(string id) => !string.IsNullOrEmpty(id) && (main.id==id || spare.id==id || bow.id==id ||
            pack.Exists(i=>i.id==id) || relics.Exists(i=>i.id==id));
        internal Equipment Copy() => new() { gaolerShield=gaolerShield,missingShield=missingShield,missingBow=missingBow,missingTorch=missingTorch,
            parts=parts,pouch=pouch.Copy(),main=main,spare=spare,bow=bow,pack=new(pack),relics=new(relics) };

        internal bool Valid(Dictionary<string,string> identities)
        {
            if((parts & ~RepairPart.Portable)!=0 || pouch==null || !pouch.Valid || pack==null || relics==null || pack.Count>PackSize || relics.Count>CharmSlots || !main.Weapon ||
                main.Weapon.BowSlot ||
                (!spare.Empty && (!spare.Weapon || spare.Weapon.BowSlot)) ||
                (!bow.Empty && (!bow.Weapon || !bow.Weapon.BowSlot))) return false;
            var charms=new HashSet<string>();
            foreach(var item in relics) if(!item.Relic || !charms.Add(item.key))return false;
            var ids=new HashSet<string>();
            foreach(var item in All())
            {
                if(item.Empty || (!item.Weapon && !item.Relic && !item.Valuable) || !item.ValidMake || !ids.Add(item.id)) return false;
                if(identities.TryGetValue(item.id,out var key) && key!=item.key)return false;
                identities[item.id]=item.key;
            }
            return true;
        }
    }

    [Serializable]
    internal sealed partial class GearLedger
    {
        // Home is an insurance snapshot. Landing is the carried loadout when
        // this floor was entered. Neither aliases the mutable live inventory.
        public Equipment home, landing;
        public List<Possession> stored=new();
        public int remedies, tonics, picks, silver;
        public bool orra, wardenSlain;
        // Older victories already granted the key and Gatewarden automatically.
        public bool ruskFallen, ruskKeysTaken, ruskSwordTaken;
        internal bool OfficeKey => wardenSlain && (!ruskFallen || ruskKeysTaken);
        public RepairPart securedParts;
        public bool enchanting;
        public bool reinforced, mill, flowing;
        public string westDisplay, eastDisplay;
        internal Possession Exhibit(string id)
        {
            if(!string.IsNullOrEmpty(id))
                foreach(var item in stored)if(item.id==id)return item;
            return default;
        }
        internal bool CacheFull => !reinforced && stored.Count>=Equipment.PackSize;
        // Permanent quest pieces. Installed seals remain part of the recovered set.
        public int recoveredSeals, placedSeals, completedDepths;
        internal const int AllDepths=(1<<DepthAtlas.Finale)-1;

        internal void MigratePrison(bool bound)
        {
            // Old well, brass mark and shrine pickups were demonstration pieces.
            completedDepths=bound?1:0;
            if(bound && highestLanding>=3)completedDepths|=2;
            if(wardenSlain)completedDepths|=1<<(DepthAtlas.WardenDepth-1);
            placedSeals&=recoveredSeals&(wardenSlain?DawnSeals.Key:0);
            recoveredSeals=wardenSlain?DawnSeals.Key:0;
        }

        internal bool RouteClear(int destination)
        {
            if(!DepthAtlas.Current.Playable(destination))return false;
            foreach(var d in DepthAtlas.Current.depths)
                if(d.campaignReady && d.id<destination && d.reward!=DepthAtlas.Seal.None && (completedDepths&d.ProgressBit)==0)
                    return false;
            return true;
        }

        internal void FinishRoute(int depth)
        {
            var d=DepthAtlas.Current.At(depth);
            if(d!=null && d.reward==DepthAtlas.Seal.None)completedDepths|=d.ProgressBit;
        }

        internal bool Defeat(int depth)
        {
            var d=DepthAtlas.Current.At(depth);
            if(!DepthAtlas.Current.Playable(depth) || !d.campaignReady || d.reward==DepthAtlas.Seal.None ||
                !RouteClear(depth) || (completedDepths&d.ProgressBit)!=0)return false;
            completedDepths|=d.ProgressBit;
            if(!Campaign.GateDemo)recoveredSeals|=(int)d.reward;
            if(depth==DepthAtlas.WardenDepth)wardenSlain=true;
            return true;
        }
        public int highestLanding=1;

        internal static GearLedger Begin(Campaign.Record record)
        {
            var sword=Possession.New(string.IsNullOrEmpty(record.secured.weapon)?"Weapon_Sword_01":record.secured.weapon);
            var gear=new GearLedger { home=new Equipment{main=sword},remedies=1,tonics=1,picks=1 };
            gear.stored.Add(Possession.New("Mercy"));
            gear.stored.Add(Possession.New(GearBook.Heart));
            gear.landing=gear.home.Copy();
            if(record.stage==Campaign.Stage.Expedition && !string.IsNullOrEmpty(record.carried.weapon)
                && record.carried.weapon!=sword.key) gear.landing.main=Possession.New(record.carried.weapon);
            gear.ConvertStores();
            return gear;
        }

        public int prisonBowRank;

        internal bool Valid()
        {
            if(prisonBowRank is <0 or >2)return false;
            var ids=new Dictionary<string,string>();
            if(soul==null || !soul.Valid || !DawnSeals.Valid(this))return false;
            if(silver!=0 || stock==null || !stock.Valid || stored==null || home==null || landing==null || remedies<0 || tonics<0 || picks<0 ||
                !home.Valid(ids) || !landing.Valid(ids))return false;
            foreach(var item in stored)
                if(item.Empty || (!item.Weapon && !item.Relic && !item.Valuable) || !item.ValidMake || !ids.TryAdd(item.id,item.key))return false;
            return (!enchanting || (securedParts&RepairPart.Altar)==RepairPart.Altar) &&
                home.parts==0 && (landing.parts & securedParts)==0 && (securedParts & ~RepairPart.All)==0 &&
                home.pouch.Total==0 && stock.Fits(landing.pouch) && ValidWork(ids);
        }

        internal void Bank(Equipment equipped)
        {
            soul.atRisk=0;
            // A bound weapon left on the floor, on another depth or in a slime
            // comes back to the chest. A recovered copy is already accounted for.
            foreach(var item in home.All())
                if(!equipped.Holds(item.id))stored.Add(item);
            // Capture the die before the ring can be dismantled. Parts never occupy a gear slot.
            if(equipped.pack.Exists(i=>i.key==TradeGoods.Ring))securedParts|=RepairPart.Signet;
            securedParts|=equipped.parts;
            equipped.parts=0;
            stock.Deposit(equipped.pouch);
            home=equipped.Copy();
            landing=home.Copy();
        }
    }
}
