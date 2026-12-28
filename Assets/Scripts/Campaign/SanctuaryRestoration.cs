using UnityEngine;

namespace DungeonGen
{
    [System.Flags]
    internal enum RepairPart
    {
        None=0, Hammer=1, Mortar=2, Wheel=4, Signet=8,
        Fragments=16, Focus=32, Altar=Fragments|Focus,
        Portable=Hammer|Mortar|Wheel|Altar, All=Portable|Signet
    }

    internal static class Restoration
    {
        internal static readonly RepairPart[] Tools={RepairPart.Mortar,RepairPart.Signet,RepairPart.Hammer,RepairPart.Wheel,RepairPart.Altar};
        internal static readonly WorldCue Ceramic=new("Bowl");
        internal static Material ToolMaterial()
        {
            var material=new Material(Resources.Load<Shader>("Undercroft/Relief"));
            material.SetFloat("_Inlay",1);
            return material;
        }
        internal static string Tool(this RepairPart p)=>p switch
        {
            RepairPart.Fragments=>"runestone fragments", RepairPart.Focus=>"focusing crystal",
            RepairPart.Altar=>"altar stones",
            RepairPart.Hammer=>"smith’s hammer",
            RepairPart.Mortar=>"mortar and pestle",
            RepairPart.Wheel=>"sluice wheel",
            RepairPart.Signet=>"signet imprint",
            _=>""
        };
        internal static void Dress(this RepairPart part,Transform tool,Material metal)
        {
            if(part!=RepairPart.Mortar && part!=RepairPart.Wheel && part!=RepairPart.Hammer)return;
            if(part==RepairPart.Mortar)
            {
                var handle=Object.Instantiate(Resources.Load<GameObject>("Undercroft/PilgrimPestle"),tool,false).transform;
                handle.name="Pestle";
                handle.localPosition=new Vector3(-.018f,.115f,0);
                handle.localRotation=Quaternion.AngleAxis(36,Vector3.forward);
            }
            var finish=new MaterialPropertyBlock();
            finish.SetTexture("_BaseMap",Resources.Load<Texture2D>("Undercroft/"+part.Model()));
            finish.SetFloat("_Inlay",0);
            foreach(var r in tool.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial=metal;
                r.SetPropertyBlock(finish);
            }
        }

        internal static string Model(this RepairPart p)=>p switch
        {
            RepairPart.Hammer=>"SmithMallet", RepairPart.Mortar=>"PilgrimMortar",
            RepairPart.Wheel=>"IronWheel", RepairPart.Signet=>"AssayDie",
            _=>throw new System.ArgumentOutOfRangeException(nameof(p))
        };
        internal static string Station(this RepairPart p)=>p switch
        {
            RepairPart.Altar=>"Enchanting altar", RepairPart.Hammer=>"Forge", RepairPart.Mortar=>"Alchemy table",
            RepairPart.Wheel=>"Cathedral spring", RepairPart.Signet=>"Assayer’s scales", _=>""
        };
        internal static string Clue(this RepairPart p)=>p switch
        {
            RepairPart.Altar when !RepairPart.Fragments.Secured()=>"Search the first hall of Depth 2, or the shrine if you find one.",
            RepairPart.Altar=>"Look beside the Well of Souls on Depth 2 for a focusing crystal.",
            RepairPart.Hammer=>"Search the brass circle in the last hall of Depth 2.",
            RepairPart.Mortar=>"Look for a mortar and pestle in the first hall of Depth 2.",
            RepairPart.Wheel=>"Search the ground by the Well of Souls on Depth 3.",
            RepairPart.Signet=>"Bring Orra’s ring home from a Well of Souls to take its imprint.",
            _=>""
        };
        internal static string Benefit(this RepairPart p)=>p switch
        {
            RepairPart.Altar=>"Attune staff cores and inscribe weapons with a rune.",
            RepairPart.Hammer=>"Temper metal weapons at the anvil.",
            RepairPart.Mortar=>"Brew potions and prepare tonics for the depths.",
            RepairPart.Wheel=>"Drink once per expedition for 35 health and 40 mana.",
            RepairPart.Signet=>"Refine ember crystals, frost crystals and guardian runes.",
            _=>""
        };
        internal static int Count
        {
            get
            {
                int n=Campaign.Run?.gear?.reinforced==true?1:0;
                foreach(var p in Tools)if(p.Installed())n++;
                return n;
            }
        }
        internal static int Total=>Tools.Length+1;
        internal const int DisplayAt=4;
        internal static bool CanDisplay=>Campaign.Run?.Bound==true && Count>=DisplayAt;
        internal static string Stage=>Campaign.Run?.Bound!=true?"Abandoned":
            Count==Total?"Consecrated":CanDisplay?"Restored":Count>0?"Reclaimed":"Awakened";

        internal static bool Installed(this RepairPart p)=>Campaign.Run?.gear is GearLedger g && p switch
        {
            RepairPart.Altar=>g.enchanting, RepairPart.Hammer=>Campaign.Run.smith, RepairPart.Mortar=>g.mill,
            RepairPart.Wheel=>g.flowing, RepairPart.Signet=>g.orra, _=>false
        };
        internal static bool Secured(this RepairPart p)=>Campaign.Run?.gear is GearLedger g && (g.securedParts&p)==p;
        internal static bool Carried(this RepairPart p,Equipment bag)=>p==RepairPart.Signet ?
            bag.pack.Exists(i=>i.key==TradeGoods.Ring) : (bag.parts&p)!=0;
        internal static string Prompt(this RepairPart p)
        {
            if(!Campaign.Run.Bound)return "Bind at the shrine first";
            if(!p.Installed())return p.Secured()?"Fit the "+p.Tool():"Inspect   ·   "+p.Station();
            return p switch
            {
                RepairPart.Altar=>"Use the enchanting altar",
                RepairPart.Hammer=>"Use the forge",
                RepairPart.Signet=>"Use the assayer’s scales",
                RepairPart.Mortar=>"Brew potions and tonics",
                _=>Campaign.Run.springSpent?"Spring   ·   Already drank this expedition":"Drink   ·   +35 health   +40 mana"
            };
        }
    }

    internal sealed partial class CampaignInventory
    {
        const string CacheLimit="Cache full. Reinforce the chest with two iron fragments.";
        internal static readonly Portion[] Hinges={new(Ingredient.Iron,2)};
        internal static readonly Pattern GroundRemedy=new(0,new Portion(Ingredient.Glowcap,2));

        internal string Reinforce()
        {
            if(!AtStash || !Open || Ledger.reinforced)return "";
            if(!Ledger.stock.Has(Hinges))return "Missing "+Ledger.stock.Missing(Hinges)+". Salvage metal at the workbench.";
            Ledger.stock.Adjust(Hinges,-1);
            Ledger.reinforced=true;
            if(!Commit())
            {
                Ledger.reinforced=false;
                Ledger.stock.Adjust(Hinges,1);
                return "Repair cancelled. Checkpoint unavailable.";
            }
            strongbox.GetComponentInParent<CampaignWing>()?.ReinforceChest();
            Chime();
            tools.PlayOneShot(Resources.Load<AudioClip>("WorldFoley/IronStop2"),.32f);
            return "Hinges reinforced. The stash can hold more than one page of equipment.";
        }

        internal void Recover(CampaignAction source)
        {
            var p=source.part;
            if(!ReadyForRecall || !Campaign.Run.Bound || Home || (p&RepairPart.Portable)==0 ||
                p.Secured() || p.Carried(Items) || p.Installed())return;
            Items.parts|=p;
            source.gameObject.SetActive(false);
            (p==RepairPart.Mortar?Restoration.Ceramic:WorldCue.Latch).Play(source.transform.position,.34f,1.1f);
            PlayerMessage.Show("Recovered "+p.Tool()+"   ·   Return to Sanctuary to secure it");
        }

        internal void UseFixture(CampaignAction target,ForgeStation anvil)
        {
            var p=target.part;
            if(!Campaign.Run.Bound){PlayerMessage.Show("Bind at the shrine first");return;}
            if(!Home || !player.Sheltered || !ReadyForRecall)return;
            if(p.Installed())
            {
                switch(p)
                {
                    case RepairPart.Altar: Show(altar:target.GetComponent<EnchantingAltar>());break;
                    case RepairPart.Hammer: Show(station:anvil);break;
                    case RepairPart.Signet: Show(bench:true);break;
                    case RepairPart.Wheel: DrinkFromSpring();break;
                    case RepairPart.Mortar:
                        Show(apothecary:target.GetComponent<WorkshopFitting>());
                        break;
                }
                return;
            }
            if(!p.Secured()){PlayerMessage.Show(p.Clue());return;}
            void Set(bool value)
            {
                switch(p)
                {
                    case RepairPart.Altar: Ledger.enchanting=value;break;
                    case RepairPart.Hammer: Campaign.Run.smith=value;break;
                    case RepairPart.Mortar: Ledger.mill=value;break;
                    case RepairPart.Wheel: Ledger.flowing=value;break;
                    case RepairPart.Signet: Ledger.orra=value;break;
                }
            }
            Set(true);
            if(!Campaign.Save()){Set(false);return;}
            if(p==RepairPart.Altar)target.GetComponent<EnchantingAltar>().Reveal();
            else target.GetComponent<WorkshopFitting>().Reveal();
            if(p==RepairPart.Hammer)anvil.Strike();
            PlayerMessage.Show(p.Station()+" restored   ·   "+p.Benefit());
        }

        void DrinkFromSpring()
        {
            var run=Campaign.Run;
            if(run.springSpent){PlayerMessage.Show("The spring will renew on your next expedition.");return;}
            var life=GetComponent<Health>();
            var mana=GetComponent<PlayerMana>();
            if(life.Current>=life.max && mana.Current>=PlayerMana.Capacity)
            {
                PlayerMessage.Show("Health and mana are full");
                return;
            }
            float oldLife=run.health,oldMana=run.mana;
            run.health=Mathf.Min(life.max,life.Current+35);
            run.mana=Mathf.Min(PlayerMana.Capacity,mana.Current+40);
            run.springSpent=true;
            if(!Campaign.Save())
            {
                run.health=oldLife;run.mana=oldMana;run.springSpent=false;
                return;
            }
            life.Heal(35);
            mana.RestoreMana(run.mana);
            Chime();
            PlayerMessage.Show("Cool water   ·   Health and mana replenished");
        }
    }
}
