using UnityEngine;
using static DungeonGen.Ingredient;

namespace DungeonGen
{
    internal enum Tonic { None, Stoneblood, Clearvein, Starwell, Ironhide, Berserker, Windstep, Vitality, Endurance, Deadeye, Arcane, Nightshade, Bloodthorn, Emberguard, Purity }

    internal sealed class Formula
    {
        internal readonly string name, effect, brief;
        internal readonly PilgrimIcon icon;
        internal readonly Tonic tonic;
        internal readonly int charges;
        internal readonly Color tint;
        internal readonly Pattern mix;
        internal bool Timed=>tonic!=Tonic.None && charges==0;
        internal int Depth=>tonic switch
        {
            Tonic.Berserker or Tonic.Deadeye or Tonic.Nightshade or Tonic.Vitality=>2,
            Tonic.Bloodthorn or Tonic.Arcane or Tonic.Emberguard or Tonic.Purity=>3,
            _=>0
        };
        internal RoomType Room=>tonic is Tonic.Berserker or Tonic.Nightshade or Tonic.Arcane or Tonic.Purity ?
            RoomType.Library : RoomType.Study;
        internal string Source=>(Room==RoomType.Library?"Library":"Study")+"   ·   Depth "+Depth;
        internal int Bit=>1<<(int)tonic;
        internal bool Known=>Depth==0 || (Campaign.Run.learnedTonics & Bit)!=0;
        internal Formula(Pattern potion,PilgrimIcon art,Color color,string summary,string description)
        {
            mix=potion;name=potion.Name;icon=art;tint=color;brief=summary;effect=description;
        }
        internal Formula(Tonic kind,int uses,PilgrimIcon art,Color color,string summary,string description,params Portion[] parts)
        {
            mix=new Pattern(-1,parts);tonic=kind;charges=uses;name=kind.ToString();
            icon=art;tint=color;brief=summary;effect=description;
        }
    }

    internal static partial class Alchemy
    {
        internal static readonly Formula[] Book={
            new(CampaignInventory.GroundRemedy,PilgrimIcon.HealthPotion,new Color(1,.14f,.06f),
                "Restore health","Adds one health potion to your belt. Press H when wounded to drink it."),
            new(new Pattern(1,new Portion(Glowcap),new Portion(Essence)),PilgrimIcon.ManaPotion,new Color(.08f,.56f,1),
                "Restore mana","Adds one mana potion to your belt. Press J to recover mana after casting."),
            new(Tonic.Ironhide,0,PilgrimIcon.Steel,new Color(.6f,.8f,.98f),
                "Armor and resistance","Gain 2 armor against direct strikes and resist 25% of incoming damage.",
                new Portion(Glowcap),new Portion(Iron,2)),
            new(Tonic.Stoneblood,0,PilgrimIcon.Guardian,new Color(1,.49f,.09f),
                "Weather heavy blows","Take 65% less poise damage and knockback, even while blocking.",
                new Portion(Glowcap,2),new Portion(Blood)),
            new(Tonic.Windstep,0,PilgrimIcon.Sinew,new Color(.64f,1,.88f),
                "Move faster","Move 18% faster on foot, including while crouched or sprinting.",
                new Portion(Glowcap),new Portion(Sinew)),
            new(Tonic.Endurance,0,PilgrimIcon.Bolt,new Color(.46f,.95f,.14f),
                "Recover stamina faster","Regenerate stamina 50% faster once you catch your breath.",
                new Portion(Glowcap),new Portion(Ash)),
            new(Tonic.Clearvein,3,PilgrimIcon.Venom,new Color(.29f,1,.47f),
                "Resist poison","Prevent three doses of spider venom, toxic spores or slime poison. Direct hits still hurt.",
                new Portion(Glowcap),new Portion(Venom)),
            new(Tonic.Starwell,4,PilgrimIcon.Essence,new Color(.58f,.32f,1),
                "Conserve mana","Your next four spells cost half as much mana. Failed casts keep their charge.",
                new Portion(Glowcap),new Portion(Frost),new Portion(Essence)),

            new(Tonic.Berserker,0,PilgrimIcon.Bloodstone,new Color(.96f,.19f,.04f),
                "Stronger melee hits","Deal 30% more damage with direct melee strikes.",
                new Portion(Glowcap),new Portion(Blood),new Portion(Iron)),
            new(Tonic.Deadeye,0,PilgrimIcon.Sapphire,new Color(.12f,.66f,1),
                "Stronger ranged hits","Deal 35% more damage with arrows, bolts and spirit bow shots.",
                new Portion(Glowcap),new Portion(Sinew),new Portion(Sapphire)),
            new(Tonic.Nightshade,0,PilgrimIcon.Ash,new Color(.38f,.19f,.7f),
                "Muffle your steps","Halve footstep noise and make it harder for sentries to spot you. They still see you up close.",
                new Portion(Glowcap),new Portion(Venom),new Portion(Ash)),
            new(Tonic.Vitality,0,PilgrimIcon.Heart,new Color(1,.19f,.37f),
                "Raise maximum health","Gain 25 maximum health and fill the extra health once. Remaining health is capped when the tonic fades.",
                new Portion(Glowcap,2),new Portion(Blood),new Portion(Ward)),

            new(Tonic.Arcane,0,PilgrimIcon.Wellglass,new Color(.67f,.28f,1),
                "Stronger spells","Deal 30% more damage with staff spells, including their chained and area strikes.",
                new Portion(Glowcap),new Portion(Essence),new Portion(Sapphire)),
            new(Tonic.Purity,0,PilgrimIcon.SilverDust,new Color(.7f,.93f,1),
                "Ward off afflictions","Prevent poison and resist 75% of disease and curse damage from giant rat bites and necromancer drains.",
                new Portion(Glowcap),new Portion(Dust),new Portion(Ward)),
            new(Tonic.Bloodthorn,0,PilgrimIcon.BriarSeal,new Color(.84f,.04f,.25f),
                "Siphon life","Restore up to 3 health per direct hit on an enemy. Can trigger once every half second.",
                new Portion(Glowcap),new Portion(Blood),new Portion(Venom)),
            new(Tonic.Emberguard,0,PilgrimIcon.Ember,new Color(1,.4f,.02f),
                "Resist fire","Take 70% less fire damage from flames and burns.",
                new Portion(Glowcap),new Portion(Frost),new Portion(Ember))
        };
        internal static Formula Find(Tonic kind)
        {
            if(kind!=Tonic.None)foreach(var f in Book)if(f.tonic==kind)return f;
            return null;
        }
        internal const int Duration=180;
        internal static string Remaining(Campaign.Record run)
        {
            if(run.doses>0)return "× "+run.doses;
            int left=Mathf.CeilToInt(run.tonicSeconds);
            return $"{left/60}:{left%60:00}";
        }
        internal static bool Valid(Campaign.Record run)
        {
            if(run.tonic==Tonic.None)return run.doses==0 && run.tonicSeconds==0;
            var f=Find(run.tonic);
            if(!run.Bound || f==null || f.Depth>0 && (run.learnedTonics&f.Bit)==0)return false;
            return f.Timed ? run.doses==0 && run.tonicSeconds is >0 and <=Duration :
                run.tonicSeconds==0 && run.doses>0 && run.doses<=f.charges;
        }
        internal static bool Active(Component subject,Tonic kind)=>Campaign.Active &&
            Campaign.Run.stage==Campaign.Stage.Expedition && Campaign.Run.tonic==kind &&
            (Campaign.Run.doses>0 || Campaign.Run.tonicSeconds>0) && subject && subject.TryGetComponent<CampaignPlayer>(out _);

        // Charges travel with the player, never in a floor snapshot or a second copy in the stash.
        // Like mana and health, update the running expedition and persist at its next checkpoint.
        internal static bool Use(Component subject,Tonic kind)
        {
            if(!Active(subject,kind) || Campaign.Run.doses<=0)return false;
            var run=Campaign.Run;
            if(--run.doses==0)run.tonic=Tonic.None;
            if(kind==Tonic.Clearvein || run.doses==0)
                PlayerMessage.Show((kind==Tonic.Clearvein?"Poison resisted":kind.ToString())+
                    (run.doses==0?"   ·   Tonic spent":"   ·   "+run.doses+" left"));
            return true;
        }
    }

    internal sealed partial class CampaignInventory
    {
        internal WorkshopFitting Apothecary {get;private set;}
        internal BrewSequence Brewing {get;private set;}
        internal void EndBrew()=>Brewing=null;

        internal string Blocked(Formula f)
        {
            if(!Home || !player.Sheltered || !Ledger.mill || !Apothecary || !Apothecary.Tool ||
                !Apothecary.Tool.gameObject.activeInHierarchy || Brewing)return "Use the restored alchemy table.";
            if(WorkshopProgress.Gate(WorkshopProgress.Brew(f.tonic)) is string gate)return gate;
            if(!f.Known)return "Find the recipe in the "+f.Source+".";
            if(f.tonic==Tonic.None && Quantity(f.mix.belt,false)>=PotionBelt.Capacity)
                return "Belt full. Store a potion in the stash first.";
            if(f.tonic!=Tonic.None && Campaign.Run.tonic==f.tonic && (f.Timed?Campaign.Run.tonicSeconds>=Alchemy.Duration:Campaign.Run.doses==f.charges))
                return "Already prepared at full strength.";
            return Ledger.stock.Has(f.mix.cost)?null:"Gather the missing ingredients and return to Sanctuary.";
        }

        internal string Brew(Formula f,bool replace)
        {
            if(!Open)return "Use the restored alchemy table.";
            var reason=Blocked(f);
            if(reason!=null)return reason;
            if(f.tonic==Tonic.None)
            {
                var error=Make(f.mix);
                if(error!="")return error;
            }
            else
            {
                var run=Campaign.Run;
                var previous=run.tonic;
                int remaining=run.doses;
                float seconds=run.tonicSeconds, health=run.health;
                var hp=GetComponent<Health>();
                if(previous!=Tonic.None && !replace)return "Confirm replacing your current tonic.";
                Ledger.stock.Adjust(f.mix.cost,-1);
                run.tonic=f.tonic;
                run.doses=f.charges;
                run.tonicSeconds=f.Timed?Alchemy.Duration:0;
                bool addLife=previous!=Tonic.Vitality && f.tonic==Tonic.Vitality;
                if(addLife || previous==Tonic.Vitality)
                    run.health=addLife?hp.Current+25:Mathf.Min(hp.Current,hp.max-(f.tonic==Tonic.Vitality?0:25));
                if(!Commit())
                {
                    run.tonic=previous;
                    run.doses=remaining;
                    run.health=health;
                    run.tonicSeconds=seconds;
                    Ledger.stock.Adjust(f.mix.cost,1);
                    return "Could not save. Ingredients returned.";
                }
                hp.SetVitality(f.tonic==Tonic.Vitality);
                if(addLife)hp.Heal(25);
            }
            Brewing=gameObject.AddComponent<BrewSequence>();
            Brewing.Begin(this,panel,Apothecary.Tool,f);
            return f.name+(f.tonic==Tonic.None?" added to belt.":" prepared for the depths.");
        }
    }
}
