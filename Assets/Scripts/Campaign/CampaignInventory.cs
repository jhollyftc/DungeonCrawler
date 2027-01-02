using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignInventory : MonoBehaviour
    {
        internal Equipment Items {get;private set;}
        internal GearLedger Ledger => Campaign.Run.gear;
        internal bool Connected => player.Walkable;
        internal bool Home => Campaign.Run.stage==Campaign.Stage.Sanctuary;
        internal bool AtStash => strongbox && Home && player.Sheltered;
        internal bool AtBench {get;private set;}
        internal bool Routes {get;private set;}
        internal bool Retiring {get;private set;}
        internal bool ReadyForRecall => Ready && !Open;
        internal bool Open => panel!=null;
        internal bool ShieldStowed => loadout && loadout.WeaponParry;
        internal bool SwordGuard => guard && guard.SwordGuard;
        internal PotionBelt Belt {get;private set;}
        internal int SecuredCount(int type)
        {
            var kit=Campaign.Run.secured;
            return type==0 ? kit.healing : type==1 ? kit.mana : kit.picks;
        }

        CampaignPlayer player;
        PlayerWeaponSlots slots;
        PlayerLoadout loadout;
        PlayerCarry hands;
        PlayerGuard guard;
        PauseMenu pause;
        ChestHinge strongbox;
        GearPanel panel;
        float switchAfter;

        void Awake()
        {
            player=GetComponent<CampaignPlayer>();
            slots=GetComponent<PlayerWeaponSlots>();
            loadout=GetComponent<PlayerLoadout>();
            hands=GetComponent<PlayerCarry>();
            guard=GetComponent<PlayerGuard>();
            Belt=GetComponent<PotionBelt>();
        }

        internal static bool Has(Component owner,string relic) =>
            Campaign.Active && owner.TryGetComponent<CampaignInventory>(out var bag) && bag.Items!=null && bag.Items.Wears(relic);

        // Banking empties the pouch and repair parts. Keep the live weapon and its animation.
        internal void AfterRecallBank()=>Items=Ledger.home.Copy();

        internal void Restore()
        {
            Items=(Home ? Ledger.home : Ledger.landing).Copy();
            if(Items.gaolerShield)GaolerShield.Fit(loadout);
            loadout.SetPrisoner(false);
            slots.Wear(Items.main.Weapon,Items.bow.Weapon,PlayerLoadout.Slot.Melee);
        }

        bool Ready => Campaign.Active && Items!=null && player.HandsFree && loadout.CanStow &&
            !(hands && hands.HandsBusy) && !(guard && guard.IsGuarding);

        void Update()
        {
            if(!Campaign.Active || Hitstop.Paused || Time.timeScale<=0 || Open || !Ready)return;
            if(Input.GetKeyDown(KeyCode.Alpha4) && Time.time>=switchAfter)
            {
                if(Items.spare.Empty){PlayerMessage.Show("No second weapon   ·   I for inventory");return;}
                switchAfter=Time.time+.54f;
                Equip(Items.spare,false);
                PlayerMessage.Show(WorkedName(Items.main));
            }
        }

        internal bool Show(ChestHinge chest=null,bool retire=false,bool bench=false,bool routes=false,ForgeStation station=null,EnchantingAltar altar=null,WorkshopFitting apothecary=null,bool shrine=false)
        {
            if(!Ready || Open || Hitstop.Paused || Time.timeScale<=0)
            {
                if(!Open && !Hitstop.Paused) PlayerMessage.Show(Items==null ? "Nothing to carry yet" : "Free your hands first");
                return false;
            }
            if(apothecary && (!Home || !player.Sheltered || !Ledger.mill || !apothecary.Tool || altar || station || bench || routes || chest || retire))return false;
            if(altar && (!Home || !player.Sheltered || !Ledger.enchanting || station || bench || routes || chest || retire))return false;
            if(station && (!Home || !player.Sheltered || !Campaign.Run.smith || bench || routes || chest || retire))return false;
            if(routes && (!Home || !player.Sheltered || Campaign.Run.linked))return false;
            if(bench && (!Home || !player.Sheltered || routes || chest || retire))return false;
            if(chest && (!Home || !player.Sheltered))return false;
            if(shrine && (!Home || !player.Sheltered))return false;
            if(!TryGetComponent(out pause) || !pause.OpenBag(this))return false;
            if(!apothecary && !altar && !station && !routes && !retire && !bench && !chest)
                GetComponentInChildren<PlayerInteractor>()?.LearnedNow(Lesson.Pack);
            Shrine=shrine;
            Apothecary=apothecary;
            Altar=altar;
            Station=station;
            AtBench=bench;
            Routes=routes;
            Retiring=retire;
            strongbox=chest;
            if(chest)chest.SetStashOpen(true);
            panel=new GearPanel(this);
            return true;
        }

        internal void Dismiss()
        {
            if(strongbox)strongbox.SetStashOpen(false);
            Shrine=Routes=Retiring=AtBench=false;
            if(Station && Station.Sequence)Station.Sequence.Finish(false);
            if(BowSequence)BowSequence.Finish(false);
            if(Ritual)Ritual.Finish(false);
            if(Brewing)Brewing.Finish(false);
            Apothecary=null;
            Altar=null;
            Station=null;
            strongbox=null;
            panel?.Dispose();
            panel=null;
        }
        internal void Close()=>pause.CloseBag();
        internal void Choose(int depth)
        {
            if(!Routes || !Campaign.Run.CanStart(depth))return;
            Close();
            player.Launch(depth);
        }
        internal void RetireLink()
        {
            if(!Retiring || !Home || !Campaign.Run.linked)return;
            Close();
            SoulTravel.Abandon();
        }
        void OnDisable() { if(Open && pause)Close(); }
        internal bool Protected(Possession item) => Home || Ledger.home.Holds(item.id);

        internal bool TakeShield()
        {
            if(!Ready || Hitstop.Paused || Open)return false;
            if(Items.missingShield)
            {
                Items.missingShield=false;
                Items.gaolerShield=true;
                GaolerShield.Fit(loadout);
                loadout.SetPrisoner(false);
                PlayerMessage.Show("Gaoler’s shield   ·   Tap Q to push, hold to charge");
            }
            else
            {
                if(Items.pouch[Ingredient.Iron]>=int.MaxValue-Ledger.stock[Ingredient.Iron])return false;
                Items.pouch.units[(int)Ingredient.Iron]++;
                PlayerMessage.Show("Salvaged shield   ·   1 iron fragment");
            }
            return Commit();
        }

        internal bool Take(WeaponPickup pickup)
        {
            if(!Ready || Hitstop.Paused || Open || !pickup.isActiveAndEnabled)return false;
            var weapon=pickup.weapon;
            if(!weapon || !weapon.viewmodelPrefab || !GearBook.Lookup(weapon.name))return false;
            if(Items.Holds(pickup.identity) || Ledger.stored.Exists(a=>a.id==pickup.identity))return false;
            var item=string.IsNullOrEmpty(pickup.identity) ? Possession.New(weapon.name) :
                new Possession {key=weapon.name,id=pickup.identity};
            item.make=pickup.make;
            item.roll=pickup.roll;
            bool bow=weapon.BowSlot;
            string message;
            if(bow && Items.bow.Empty)
            {
                Items.bow=item;
                slots.Wear(Items.main.Weapon,weapon,loadout.Current);
                message="2 to draw";
            }
            else if(!bow && weapon.name!="GaolKnife" && Items.main.key=="GaolKnife" && Campaign.Run.Prison && !Campaign.Run.trial)
            {
                if(!slots.DropBagItem(Items.main))
                {
                    PlayerMessage.Show("Make room to drop the dagger");
                    return false;
                }
                Items.main=item;
                slots.Wear(weapon,Items.bow.Weapon,PlayerLoadout.Slot.Melee);
                message="Dagger dropped";
            }
            else if(!bow && Items.spare.Empty)
            {
                Items.spare=item;
                message="4 to swap";
                GetComponentInChildren<PlayerInteractor>()?.Remind(Lesson.Pack);
            }
            else
            {
                if(Items.Full){PlayerMessage.Show("Pack full   ·   I to manage");return false;}
                Items.pack.Add(item);
                message="I to inspect";
            }
            pickup.identity=item.id;
            PlayerMessage.Show(WorkedName(item)+"   ·   "+message);
            Commit();
            return true;
        }

        internal bool TakeCharm(string key,string identity)
        {
            if(!Ready || Open || Hitstop.Paused || (!GearBook.Relic(key) && TradeGoods.Model(key)==null))return false;
            if(Items.Full){PlayerMessage.Show("Pack full   ·   I to manage");return false;}
            if(Items.Holds(identity) || Ledger.stored.Exists(i=>i.id==identity))return false;
            Items.pack.Add(string.IsNullOrEmpty(identity)?Possession.New(key):new Possession{key=key,id=identity});
            PlayerMessage.Show(key+(key==TradeGoods.Ring?"   ·   Bring the ring home to take an impression":
                GearBook.Relic(key)?"   ·   I to attune":"   ·   Salvage at the workbench"));
            Commit();
            return true;
        }

        // During an expedition, only landing snapshots are persisted. Rebuilding
        // the current floor must not duplicate its chests via mid-floor autosaves.
        // Displays reference the copy in storage. They never own equipment.
        internal static MeshFilter DisplaySource(Possession item)
        {
            if(item.Empty || !item.Weapon || !item.Weapon.worldPrefab)return null;
            var source=item.Weapon.worldPrefab.GetComponentInChildren<MeshFilter>();
            return source && source.sharedMesh && source.GetComponent<MeshRenderer>()?source:null;
        }

        internal string Display(Possession item,bool east)
        {
            if(!AtStash || !Open || !Restoration.CanDisplay || !Ledger.stored.Contains(item) || !DisplaySource(item))
                return "Select a stored weapon in the restored Sanctuary.";
            var g=Ledger;
            string oldWest=g.westDisplay, oldEast=g.eastDisplay;
            if(east)g.eastDisplay=oldEast==item.id?null:item.id;
            else g.westDisplay=oldWest==item.id?null:item.id;
            if(g.westDisplay==g.eastDisplay)
            {
                if(east)g.westDisplay=null;
                else g.eastDisplay=null;
            }
            if(Commit())return (east?g.eastDisplay:g.westDisplay)==null?"Display cleared.":"On display in the nave. Withdraw to remove.";
            g.westDisplay=oldWest;
            g.eastDisplay=oldEast;
            return "Could not save the display.";
        }

        bool Commit()
        {
            if(!Home)return true;
            Arrange();
            SyncHome();
            string west=Ledger.westDisplay, east=Ledger.eastDisplay;
            if(Ledger.Exhibit(west).Empty)Ledger.westDisplay=null;
            if(Ledger.Exhibit(east).Empty)Ledger.eastDisplay=null;
            if(Campaign.Save())return true;
            Ledger.westDisplay=west;
            Ledger.eastDisplay=east;
            return false;
        }

        void SyncHome()
        {
            Ledger.home=Items.Copy();
            Ledger.landing=Items.Copy();
            Campaign.Run.secured=Campaign.Kit.Read(gameObject);
        }

        internal string Equip(Possession selected,bool reserve)
        {
            if(selected.Empty || !Items.Holds(selected.id)) return "Select a carried item.";
            if(selected.Valuable)return "Salvage treasure at Sanctuary.";
            var bag=Items.pack;
            int index=bag.FindIndex(i=>i.id==selected.id);
            if(selected.Relic)
            {
                if(index<0)return Pack(selected);
                if(Items.Wears(selected.key))return "That relic is already attuned.";
                if(Items.relics.Count>=Equipment.CharmSlots)return "Remove a relic first.";
                bag.RemoveAt(index);
                Items.relics.Add(selected);
                Commit();
                return "";
            }

            bool bow=selected.Weapon.BowSlot;
            if(index>=0)
            {
                var old=bow?Items.bow : reserve?Items.spare:Items.main;
                if(old.Empty)bag.RemoveAt(index);
                else bag[index]=old;
                if(bow) Items.bow=selected;
                else if(reserve) Items.spare=selected;
                else Items.main=selected;
            }
            else if(Items.spare.id==selected.id || (Items.main.id==selected.id && reserve))
            {
                if(Items.spare.Empty)return "Keep one weapon ready.";
                (Items.main,Items.spare)=(Items.spare,Items.main);
            }
            slots.Wear(Items.main.Weapon,Items.bow.Weapon,bow?PlayerLoadout.Slot.Bow:PlayerLoadout.Slot.Melee);
            Commit();
            return "";
        }

        bool Remove(Possession item)
        {
            if(item.Empty)return false;
            if(Items.main.id==item.id)
            {
                if(Items.spare.Empty)return false;
                Items.main=Items.spare;
                Items.spare=default;
                slots.Wear(Items.main.Weapon,Items.bow.Weapon,PlayerLoadout.Slot.Melee);
            }
            else if(Items.spare.id==item.id)Items.spare=default;
            else if(Items.bow.id==item.id)
            {
                Items.bow=default;
                slots.Wear(Items.main.Weapon,null,loadout.Current);
            }
            else return Items.pack.Remove(item) || Items.relics.Remove(item);
            return true;
        }

        internal string Pack(Possession item)
        {
            if(Items.Full)return "Pack full.";
            if(!Remove(item))return "Keep one weapon ready.";
            Items.pack.Add(item);
            Commit();
            return "";
        }

        internal string Drop(Possession item)
        {
            if(Home || !Items.Holds(item.id) || item.Empty)return "Use the Sanctuary stash.";
            if(Items.main.id==item.id && Items.spare.Empty)return "Keep one weapon ready.";
            if(!(item.Relic || item.Valuable ? RelicPickup.Drop(transform,item) : slots.DropBagItem(item)))return "Find a clear space to drop this item.";
            Remove(item);
            return "";
        }

        internal string Transfer(Possession item)
        {
            if(!AtStash || item.Empty)return "Visit the Sanctuary stash.";
            if(Ledger.stored.Contains(item))
            {
                if(Items.Full)return "Pack full.";
                Ledger.stored.Remove(item);
                Items.pack.Add(item);
            }
            else
            {
                if(Ledger.CacheFull)return CacheLimit;
                if(!Remove(item))return "Keep one weapon ready.";
                Ledger.stored.Add(item);
            }
            Commit();
            return "";
        }

        internal int Quantity(int type,bool storage) => type switch {
            0=>storage ? Ledger.remedies : Belt.Count,
            1=>storage ? Ledger.tonics : Belt.ManaCount,
            _=>storage ? Ledger.picks : Belt.Lockpicks };

        internal string Supply(int type,bool withdraw)
        {
            if(!AtStash || type<0 || type>2)return "Visit the Sanctuary stash.";
            if(Quantity(type,withdraw)<1)return "None left.";
            int max=type==2?PotionBelt.LockpickCapacity:PotionBelt.Capacity;
            if(withdraw && Quantity(type,false)>=max)return "Belt full.";
            int delta=withdraw?1:-1;
            if(type==0)Ledger.remedies-=delta;
            if(type==1)Ledger.tonics-=delta;
            if(type==2)Ledger.picks-=delta;
            Belt.RestoreSupplies(Belt.Count+(type==0?delta:0),Belt.ManaCount+(type==1?delta:0),Belt.Lockpicks+(type==2?delta:0));
            Commit();
            return "";
        }
    }
}
