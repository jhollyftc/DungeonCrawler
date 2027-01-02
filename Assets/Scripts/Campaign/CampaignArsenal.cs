using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Damage belongs to a weapon, never to the current floor. A blade brought
    // home from an expedition keeps its strengths alongside its own smithwork.
    internal static class CampaignArsenal
    {
        // Fresh loot and the equipment rules have separate lifetimes. An older
        // saved floor must rebuild the original pickups, including their positions.
        internal static bool NewLoot => Campaign.Active && !Campaign.Run.legacyLoot;
        internal static bool LowerCells(int floor)=>NewLoot && floor==1;

        static readonly Dictionary<string,(int depth,int light,int heavy)> profiles=new()
        {
            // Prison weapons. Mercy is already waiting in Sanctuary.
            ["GoblinMace"]=(0,11,22), ["GoblinHammer"]=(0,12,25), ["Mercy"]=(0,7,16),
            ["Watchspike"]=(1,9,19), ["Reed"]=(1,8,17),
            ["Blackbriar"]=(2,10,22), ["Gloamhook"]=(2,10,21),
            ["Greatsword"]=(2,18,42), ["Halberd"]=(3,13,28),
            ["BeardedAxe"]=(1,11,23), ["Exile"]=(2,9,20),
            ["Chapel"]=(3,14,31), ["Siege"]=(3,26,34),
            ["LongVigil"]=(3,12,26), [Craftsmanship.LostBlade]=(3,13,27),
            ["Gutthorn"]=(1,8,16), ["Pilgrim"]=(1,10,19), ["Sawtooth"]=(1,10,21),
            ["Nightglass"]=(1,9,22), ["BarbedOath"]=(1,11,24),
            // Enchanted melee, control spells and the spirit bow.
            ["Adderfang"]=(2,8,17), ["Verdigris"]=(2,9,21), ["Rimefang"]=(2,10,22),
            ["Kilnbrand"]=(2,10,24), ["Briarheart"]=(2,9,21), ["Winterbell"]=(2,8,19),
            ["Moonstring"]=(2,10,14),
            // Charged finishers, sustain and crowd damage.
            ["RedTithe"]=(3,12,26), ["BoneHarvester"]=(3,13,28), ["Headsman"]=(3,15,33),
            ["Faultmaker"]=(3,16,36), ["Starfracture"]=(3,10,23),
            ["Stormcall"]=(3,9,24), ["Sunspire"]=(3,10,28),
            // Keep the old one-handed reward in saved games. Both are
            // excluded from expedition draws. Rusk carries the greatsword.
            ["Gatewarden"]=(0,15,36), [RuskBlade.Key]=(0,20,46)
        };

        internal static int Debut(WeaponDefinition w)=>profiles.TryGetValue(w.name,out var p)?p.depth:0;

        internal static float Damage(WeaponDefinition w,bool heavy)
        {
            if((Campaign.Active || DepthBalance.Enabled) && profiles.TryGetValue(w.name,out var p))
            {
                if(DepthBalance.Enabled && w.name=="Greatsword")return heavy?38:17;
                if(DepthBalance.Enabled && w.name=="Watchspike")return heavy?20:10;
                return heavy?p.heavy:p.light;
            }
            return heavy?w.heavyDamage:w.damage;
        }

        // These draws are independent of chest order and of whether a sleeping
        // slime has started updating yet. Never replace an actual swallowed item.
        internal static WeaponDefinition FindInWild(Transform parent,int roll)
        {
            var vis=parent.GetComponentInParent<DungeonVisualizer>();
            int depth=vis ? vis.config.depth : Campaign.Run?.MapDepth??1;
            string key=depth switch
            {
                1=>roll%2==0 ? "Sawtooth":"Gutthorn",
                2=>(roll%3) switch {0=>"Kilnbrand",1=>"Rimefang",_=>"Adderfang"},
                _=>(roll%4) switch {0=>"RedTithe",1=>"Starfracture",2=>"Rimefang",_=>"Verdigris"}
            };
            return GearBook.Lookup(key);
        }
    }

    // Owned by one generated floor. Neither opening order, inventory contents
    // nor another depth being prepared in the background can change its rolls.
    internal sealed class ExpeditionLoot
    {
        readonly List<WeaponDefinition> pool;
        readonly int depth;
        readonly bool expanded;
        WeaponDefinition artifact;
        readonly List<string> charms=new(GearBook.Charms);

        internal ExpeditionLoot(int floor,List<WeaponDefinition> catalog)
        {
            depth=Mathf.Clamp(floor,1,20);
            charms.RemoveAll(key=>GearBook.FirstDepth(key)>depth);
            expanded=Campaign.Active && !Campaign.Run.legacyArmoury;
            pool=catalog.FindAll(w=>{
                int first=CampaignArsenal.Debut(w);
                return first>0 && first<=depth && w.name!=Craftsmanship.LostBlade;
            });
            if(!expanded)return;
            var extra=Resources.LoadAll<WeaponDefinition>("Armoury");
            System.Array.Sort(extra,(a,b)=>string.CompareOrdinal(a.name,b.name));
            foreach(var w in extra)
            {
                if(w.TwoHanded && Campaign.Run.legacyTwoHanded)continue;
                if(Campaign.Run.legacyWorkshop && w.form is WeaponDefinition.Form.BeardedAxe or
                    WeaponDefinition.Form.Rapier or WeaponDefinition.Form.Flail or WeaponDefinition.Form.Crossbow)continue;
                int first=CampaignArsenal.Debut(w);
                if(first<1 || first>depth || !w.worldPrefab)continue;
                if(w.name==Craftsmanship.LostBlade)artifact=w;
                else if(!pool.Contains(w))pool.Add(w);
            }
        }

        internal void Finish(Transform tray,int roll,bool guarded)
        {
            if(!expanded)return;
            var pickup=tray.GetComponentInChildren<WeaponPickup>(true);
            if(!pickup || !pickup.weapon)return;
            if(DepthBalance.Enabled){new DepthBalance(depth).Dress(pickup,roll^0x517abc);return;}
            if(!pickup.weapon.Forgeable)return;
            pickup.Dress(pickup.weapon.name==Craftsmanship.LostBlade?Workmanship.Standard:
                Craftsmanship.Roll(roll,depth,guarded));
        }

        internal string Charm(int roll,bool secret)
        {
            if(charms.Count==0)return null;
            // Red Votive is in the starter stash. Teach stamina recovery before
            // magic and put Wellglass alongside the first hidden staff.
            int index=secret && depth<3 ? charms.IndexOf(depth==1 ? GearBook.Thorn : GearBook.Spring) : -1;
            if(index<0)index=roll%charms.Count;
            string key=charms[index];
            charms.RemoveAt(index);
            return key;
        }

        // Prefer new discoveries. An unlocked approach chest teaches the
        // new melee tier. Bookshelf secrets reward a different play style.
        internal WeaponDefinition Chest(int roll,RoomType room,bool approach,bool secret,bool locked)
        {
            // One chance per floor, even if a seed produces many locked chests.
            if(artifact && (secret || locked) && !approach)
            {
                var reward=artifact;
                artifact=null;
                if(roll%4==0)return reward;
            }
            int Score(WeaponDefinition w)
            {
                int score=CampaignArsenal.Debut(w)*10;
                if(depth==1)
                {
                    bool specialist=w.name is "BarbedOath" or "Nightglass";
                    if(specialist==(secret || locked))score+=5;
                }
                else if(approach && !w.Casts)score+=6;
                else if(secret && w.form==WeaponDefinition.Form.Staff)score+=6;
                else if(!approach && !secret)
                {
                    if(room==RoomType.Reliquary && w.Casts)score+=5;
                    if(room is RoomType.Barracks or RoomType.Armory && !w.Casts)score+=5;
                }
                return score;
            }
            return Draw(roll,Score);
        }

        internal WeaponDefinition Cavern(int roll,LimestoneGrotto.CavernType layout,bool den)
        {
            int Score(WeaponDefinition w)
            {
                bool affinity=den ? w.form is WeaponDefinition.Form.Axe or WeaponDefinition.Form.Maul or
                    WeaponDefinition.Form.BeardedAxe or WeaponDefinition.Form.Flail :
                    layout switch
                    {
                        LimestoneGrotto.CavernType.Flooded=>w.power is WeaponDefinition.Power.Storm or WeaponDefinition.Power.Frost,
                        LimestoneGrotto.CavernType.Cathedral=>w.power is WeaponDefinition.Power.Flame or WeaponDefinition.Power.Rupture,
                        LimestoneGrotto.CavernType.Gallery=>w.Casts,
                        LimestoneGrotto.CavernType.Chambers=>w.power==WeaponDefinition.Power.Bloom,
                        LimestoneGrotto.CavernType.Ravine=>w.power is WeaponDefinition.Power.Pierce or WeaponDefinition.Power.Execution,
                        _=>w.power is WeaponDefinition.Power.Siphon or WeaponDefinition.Power.Frost
                    };
                return CampaignArsenal.Debut(w)*10+(affinity?6:0);
            }
            return Draw(roll,Score);
        }

        WeaponDefinition Draw(int roll,System.Func<WeaponDefinition,int> score)
        {
            if(pool.Count==0)return null;
            var best=new List<WeaponDefinition>();
            int top=int.MinValue;
            foreach(var w in pool)
            {
                int value=score(w);
                if(value<top)continue;
                if(value>top){best.Clear();top=value;}
                best.Add(w);
            }
            var prize=best[roll%best.Count];
            pool.Remove(prize);
            return prize;
        }
    }
}
