using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Solo campaign checkpoints. One suspended route can exist while at home.
    internal static class Campaign
    {
        internal static int Summit=>DepthAtlas.CampaignLimit;
        internal const int SaveVersion=26;
        internal static readonly bool GateDemo=(Application.isEditor || Debug.isDebugBuild) &&
            Array.IndexOf(Environment.GetCommandLineArgs(),"-gateDemo")>=0;
        internal enum Stage { Cell, Pick, Escape, Sanctuary, Expedition }

        [Serializable]
        internal struct Kit
        {
            public string weapon;
            public int healing, mana, picks;

            internal static Kit Read(GameObject player)
            {
                var belt = player.GetComponent<PotionBelt>();
                var weapon = player.GetComponent<PlayerWeaponSlots>().CurrentMelee;
                return new Kit { weapon = weapon ? weapon.name : "", healing = belt.Count,
                    mana = belt.ManaCount, picks = belt.Lockpicks };
            }

            internal void Apply(GameObject player)
            {
                player.GetComponent<PotionBelt>().RestoreSupplies(healing, mana, picks);
            }
        }

        [Serializable]
        internal class Record
        {
            public int version, seed, depth, charge;
            public Stage stage;
            [NonSerialized] internal string originalPath;
            public Kit secured, carried;
            public GearLedger gear;
            // Story belongs to this campaign, independent of the active expedition.
            // A pre-24 save starts with no witnessed scenes and keeps its earned routes.
            public StoryBeat story;
            internal bool Saw(StoryBeat beat)=>(story & beat)==beat;
            // Old campaigns which have already reached a deeper landing keep that route.
            internal bool NeedsRegister=>gear!=null && gear.wardenSlain && gear.highestLanding<=DepthAtlas.WardenDepth &&
                !Saw(StoryBeat.WetInk);
            internal bool OwesRegister(int destination)=>destination>DepthAtlas.WardenDepth && NeedsRegister;
            internal bool OwesAnswer(int destination)=>stage==Stage.Expedition && !trial &&
                depth==2 && destination==3 && gear!=null && gear.highestLanding<3 &&
                !Saw(StoryBeat.Answer);
            public float health, mana, explorationSeconds;
            internal void Report(string milestone)
            {
                if(stage==Stage.Expedition)
                    Debug.Log($"[Ascent] {milestone} | Depth {depth} | seed {seed} | {explorationSeconds:F1}s active exploration | {brokenSeals} seals broken");
            }
            public ExpeditionMemory memory;
            // Current landing stays separate for recall, Continue and old checkpoints.
            public ExpeditionMemory adjacent; // version 22 and earlier, read once
            public List<ExpeditionMemory> visited=new();

            internal ExpeditionMemory Landing(int id)=>id==depth?memory:visited.Find(m=>m.depth==id);
            [NonSerialized] internal bool courtSealed;
            internal bool CanTravel(int id)=>stage==Stage.Expedition && !trial && !courtSealed && depth>=2 &&
                id>=2 && Math.Abs(id-depth)==1 && gear!=null && gear.RouteClear(id) && !OwesRegister(id);

            internal bool RestoreLandings()
            {
                visited??=new();
                if(adjacent?.depth>0)
                {
                    if(version>=23 || depth is not (2 or 3) || adjacent.depth!=5-depth)return false;
                    visited.Add(adjacent);
                }
                adjacent=null;
                if(visited.Count==0)return true;
                if(depth<2 || gear==null || visited.Count>Summit-2)return false;
                int seen=1<<depth;
                foreach(var slot in visited)
                {
                    if(slot==null || slot.depth<2 || slot.depth>gear.highestLanding ||
                       !gear.RouteClear(slot.depth) || (seen & (1<<slot.depth))!=0 ||
                       !slot.Valid(slot.depth,slot.seed))return false;
                    seen|=1<<slot.depth;
                }
                return true;
            }

            // The caller checkpoints the source before unloading it. Never give a
            // neighbour a second record or reuse the outgoing floor's well.
            internal void Exchange(int destination,int newSeed)
            {
                bool shortcut=onFoot && depth>=2 && destination!=depth && CanStart(destination);
                if(OwesRegister(destination) || OwesAnswer(destination) || (!shortcut && !CanTravel(destination)) || memory==null || !memory.Valid(this))
                    throw new InvalidOperationException("Invalid expedition crossing");
                var next=Landing(destination);
                if(next!=null)
                {
                    if(next.seed!=newSeed)throw new InvalidOperationException("Landing seed changed");
                    visited.Remove(next);
                }
                visited.Add(memory);
                memory=next;
                wellPoint=next?.wellPoint??default;
                wellFacing=next?.wellFacing??default;
                wellSpent=next?.wellSpent==true;
                legacyAscent=next?.legacyAscent==true;
                if(stage==Stage.Expedition && destination>depth)gear.FinishRoute(depth);
                depth=destination;
                seed=newSeed;
                gear.highestLanding=Mathf.Max(destination,gear.highestLanding);
            }

            internal void Bank(Equipment items)
            {
                // Bound gear left on a different floor returns to the stash once.
                foreach(var saved in visited)
                    saved.loose.RemoveAll(drop=>!string.IsNullOrEmpty(drop.identity) && gear.home.Holds(drop.identity));
                gear.Bank(items);
            }
            public bool legacyAscent, legacyRegions;
            // ExpeditionMemory identifies spawned actors by hierarchy. Keep a suspended
            // expedition on its original placement rules until the next fresh run.
            public bool legacyPopulation;
            public bool legacyCombat, legacyLoot, legacyArmoury, legacyTwoHanded, legacyWorkshop;
            // Trial is an expedition without a bound spirit. Arrival is its short,
            // safe interval between crossing the ward and touching the shrine.
            public bool trial, arrived, collapsed, stairOpen;
            public bool naveCleared, bellHeard, brothersDefeated;
            internal bool Prison => !Bound && !arrived;
            internal bool LegacyWalk => depth==1 && Bound && (stage==Stage.Expedition || onFoot || linked);
            internal int MapDepth => depth==1 && !Prison && !LegacyWalk ? 2 : depth;
            public bool linked, wellSpent, smith, onFoot, sawGate;
            public bool springSpent;
            public Tonic tonic;
            public int doses;
            public float tonicSeconds;
            public int learnedTonics;
            public int learnedControls;
            public bool heardStillness, heardWell;
            // Per expedition. Preserve these through recall, even while at home.
            public int brokenOnDepth;
            internal int brokenSeals=>((brokenOnDepth>>1)&1)+((brokenOnDepth>>2)&1);
            internal bool Guarded => depth==DepthAtlas.WardenDepth && gear!=null && !gear.wardenSlain;
            internal bool CanStart(int landing) => stage==Stage.Sanctuary && !linked && landing>=2 &&
                DepthAtlas.Current.Playable(landing) && gear!=null && landing<=gear.highestLanding && gear.RouteClear(landing);
            public Vector3 wellPoint, wellFacing;
            internal bool CanOpen => Bound && stage==Stage.Expedition && charge==100 && !linked && !courtSealed;
            internal bool CanCharge => Bound && stage==Stage.Expedition && charge<100 && !wellSpent;
            internal bool Draw()
            {
                if(!CanCharge)return false;
                charge=100;
                wellSpent=true;
                return true;
            }

            internal void KeepLanding(Equipment items,Kit kit,float hp,float mp,ExpeditionMemory snapshot)
            {
                memory=snapshot;
                gear.landing=items.Copy();
                carried=kit;
                health=hp;
                mana=mp;
            }

            internal bool Suspend()
            {
                if(!CanOpen || memory==null || !memory.Valid(this))return false;
                linked=true;
                charge=0;
                Bank(gear.landing);
                secured=carried;
                stage=Stage.Sanctuary;
                return true;
            }

            internal bool Rejoin(Equipment items,Kit kit)
            {
                if(!linked || stage!=Stage.Sanctuary || memory==null || !memory.Valid(this))return false;
                secured=carried=kit;
                gear.home=items.Copy();
                gear.landing=items.Copy();
                linked=false;
                stage=Stage.Expedition;
                return true;
            }

            internal void ClearDepth()
            {
                memory=null;
                visited.Clear();
                legacyAscent=legacyRegions=false;
                legacyPopulation=false;
                legacyCombat=legacyLoot=legacyArmoury=legacyTwoHanded=legacyWorkshop=false;
                wellPoint=wellFacing=default;
                linked=wellSpent=onFoot=false;
            }

            internal Record AfterDeath() => new Record
            {
                originalPath=originalPath,version=SaveVersion,depth=1,brokenOnDepth=Bound?brokenOnDepth&2:0,collapsed=Bound,stairOpen=stairOpen,smith=smith,sawGate=sawGate,
                learnedTonics=learnedTonics,learnedControls=learnedControls,heardStillness=heardStillness,heardWell=heardWell,gear=Bound?gear:null,seed=Bound?Guid.NewGuid().GetHashCode():seed,
                story=story,stage=Bound?Stage.Sanctuary:Stage.Cell, secured=Bound?secured:default
            };

            internal bool Bound => stage >= Stage.Sanctuary && !trial;
            internal string Place => stage == Stage.Expedition ? Region(depth) + "  ·  " + depth :
                Bound ? "Sanctuary" : arrived ? "The broken passage" : stage == Stage.Escape ? "The guard post" : "The forgotten cell";
        }

        internal static Record Run { get; private set; }
        static bool chapelPractice;
        internal static bool OfficePractice {get;private set;}
        static bool Practice => chapelPractice || OfficePractice;
        internal static bool Active => Run != null && !CoopSession.Live;
        internal static bool Prisoner => Active && Run.Prison && !Run.trial && !armed;
        static bool armed;
        static string SavePath=>Application.isBatchMode ?
            Path.GetFullPath("Library/FirstBinding/Playtest.json") :
            Path.Combine(Application.persistentDataPath, "Forgotten.campaign.json");
        internal static string FileName
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(DepthReviewProbe.Active)return DepthReviewProbe.SaveFile;
#endif
                return GateDemo?SavePath+".gateDemo":SavePath;
            }
        }
        internal static bool LaterSave {get;private set;}

        internal static string Region(int depth)=>DepthAtlas.Current.For(DepthAtlas.Current.At(depth))?.title??"The Dungeon";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Leave() { Run = null; armed = false; OfficePractice = chapelPractice = false; }

        // Exercise the actual playable route, with no writes or reads of the campaign slot.
        internal static bool RehearseChapel()
        {
            if(!Debug.isDebugBuild || Run!=null || CoopSession.Live || FloorTransition.Active)return false;
            var kit=new Kit{weapon="Weapon_Sword_01"};
            var r=new Record{version=SaveVersion,stage=Stage.Escape,arrived=true,seed=12345,
                depth=1,health=100,mana=PlayerMana.Capacity,secured=kit,carried=kit,
                story=StoryBeat.Awakening|StoryBeat.MetTom};
            r.gear=GearLedger.Begin(r);
            chapelPractice=true;
            Run=r;
            return true;
        }

        internal static bool RehearseOffice(bool fight=false)
        {
            if(!Debug.isDebugBuild || Run!=null || CoopSession.Live || FloorTransition.Active)return false;
            var kit=new Kit{weapon="Weapon_Sword_01",healing=fight?3:0};
            var r=new Record{version=SaveVersion,stage=Stage.Expedition,collapsed=true,seed=12345,
                depth=DepthAtlas.WardenDepth,health=100,mana=PlayerMana.Capacity,secured=kit,carried=kit,
                story=StoryBeat.Awakening|StoryBeat.MetTom|StoryBeat.Answer|StoryBeat.Transfer|StoryBeat.Promise};
            r.gear=GearLedger.Begin(r);
            r.gear.highestLanding=r.depth;
            for(int d=1;d<r.depth;d++)r.gear.FinishRoute(d);
            if(!fight)
            {
                if(!r.gear.Defeat(r.depth))return false;
                r.gear.ruskFallen=r.gear.ruskKeysTaken=true;
            }
            OfficePractice=true;
            Run=r;
            return true;
        }

        static bool Valid(Kit k) => k.healing >= 0 && k.healing <= PotionBelt.Capacity &&
            k.mana >= 0 && k.mana <= PotionBelt.Capacity && k.picks >= 0 && k.picks <= PotionBelt.LockpickCapacity;

        internal static Record Load()
        {
            if(Practice)return null;
            LaterSave=false;
            foreach (var path in new[] { FileName, FileName + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    var r = JsonUtility.FromJson<Record>(File.ReadAllText(path));
                    // Do not fall back onto a shallower backup over a newer campaign.
                    if(r!=null && (r.version>SaveVersion || r.depth>Summit || r.gear?.highestLanding>Summit ||
                        r.adjacent?.depth>Summit || r.memory?.depth>Summit || r.visited?.Exists(m=>m?.depth>Summit)==true || (r.gear?.completedDepths??0)>>Summit!=0))
                    {
                        LaterSave=true;
                        return null;
                    }
                    // Inline serialized classes in older Unity saves may deserialize as
                    // empty instances instead of null. No depth zero exists.
                    if(r!=null && r.memory!=null && r.memory.depth==0 && !r.linked)r.memory=null;
                    if(r==null || !r.RestoreLandings())continue;
                    if(r?.gear!=null && r.version<26)r.gear.soul=new SoulProgress();
                    if(r!=null && r.version<21 && r.tonic==Tonic.Stoneblood && r.doses is 1 or 2)
                    {
                        r.tonicSeconds=r.doses*Alchemy.Duration/2;
                        r.doses=0;
                    }
                    if(r!=null && r.version<10 && r.memory!=null)r.legacyAscent=true;
                    if (r != null && r.version >= 1 && r.version <= SaveVersion && r.depth >= 1 && DepthAtlas.Current.Playable(r.depth) &&
                        Enum.IsDefined(typeof(Stage), r.stage) && (r.stage == Stage.Expedition || r.depth == 1 || r.linked || r.onFoot)
                        && (!r.onFoot || r.stage==Stage.Sanctuary && r.depth<=2 && r.memory!=null && !r.linked)
                        && (!r.trial || r.stage==Stage.Expedition && r.depth==1 && !r.arrived && r.gear!=null)
                        && (!r.arrived || r.stage==Stage.Escape && r.gear!=null)
                        && (!r.linked || r.stage==Stage.Sanctuary && r.memory!=null && r.charge==0)
                        && (r.memory==null || r.memory.Valid(r))
                        && r.explorationSeconds>=0 && float.IsFinite(r.explorationSeconds) &&
                        r.charge >= 0 && r.charge <= 100 && (r.Bound || r.charge == 0)
                        && (r.stage != Stage.Expedition || r.health > 0 && float.IsFinite(r.health) &&
                            r.mana >= 0 && r.mana <= 140)
                        && Alchemy.Valid(r) && Valid(r.secured) && Valid(r.carried))
                    {
                        if(r.version==1 && r.Bound)r.gear=GearLedger.Begin(r);
                        if(r.gear!=null && r.version<6)r.gear.work=new();
                        if(r.gear!=null && r.version<5)r.gear.highestLanding=Mathf.Min(Summit,r.depth);
                        if(r.version<9 && r.Bound && r.gear!=null)
                        {
                            r.collapsed=true;
                            r.gear.highestLanding=Mathf.Max(2,r.gear.highestLanding);
                        }
                        if(r.Bound && (r.gear==null || r.version>=22 && !r.gear.RouteClear(r.depth) || r.gear.highestLanding<Mathf.Min(Summit,r.depth) ||
                            r.gear.highestLanding>Summit || (r.brokenOnDepth & ~6)!=0))continue;
                        if(r.Bound && r.version<8 && r.version!=1 && !r.gear.ConvertStores())continue;
                        if(r.version<25 && (r.memory!=null || r.visited.Count>0))r.legacyCombat=true;
                        if(r.version<11 && (r.memory!=null || r.visited.Count>0))r.legacyPopulation=true;
                        if(r.version<14 && (r.memory!=null || r.visited.Count>0))r.legacyArmoury=true;
                        if(r.version<15 && (r.memory!=null || r.visited.Count>0))r.legacyTwoHanded=true;
                        if(r.version<16 && (r.memory!=null || r.visited.Count>0))r.legacyWorkshop=true;
                        if(r.version<12 && (r.memory!=null || r.visited.Count>0))r.legacyLoot=true;
                        if(r.version<13 && r.gear!=null && r.Bound)
                        {
                            r.gear.reinforced=true;
                            if(r.smith)r.gear.securedParts|=RepairPart.Hammer;
                            if(r.gear.orra || r.gear.stored?.Exists(i=>i.key==TradeGoods.Ring)==true ||
                                r.gear.home?.pack?.Exists(i=>i.key==TradeGoods.Ring)==true)
                                r.gear.securedParts|=RepairPart.Signet;
                        }
                        if(r.version<22)
                        {
                            r.legacyRegions=r.memory!=null || r.visited.Count>0;
                            if(r.gear!=null && !GateDemo)r.gear.MigratePrison(r.Bound);
                            r.originalPath=path;
                        }
                        r.version=SaveVersion;
                        if(!r.Bound && !r.trial && !r.arrived || r.gear!=null && r.gear.Valid())return r;
                    }
                    Debug.LogWarning("Invalid campaign checkpoint " + path);
                }
                catch (Exception e) { Debug.LogWarning("Cannot read campaign: " + e.Message); }
            }
            return null;
        }

        internal static bool Begin(bool resume)
        {
            Leave();
            if(!resume && Load()==null && LaterSave)return false;
            Run = resume ? Load() : new Record { version=SaveVersion, seed = Guid.NewGuid().GetHashCode(), depth = 1 };
            if (Run == null || (!resume && !Save())) { Leave(); return false; }
            return true;
        }

        internal static bool Save()
        {
            if(DepthCrossing.Streaming)return false;
            if (!Active) return false;
            if(Practice)return true;
            try
            {
                var path = FileName;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if(Run.originalPath!=null)
                {
                    if(!File.Exists(path+".pre-regions"))File.Copy(Run.originalPath,path+".pre-regions");
                    Run.originalPath=null;
                }
                File.WriteAllText(path + ".tmp", JsonUtility.ToJson(Run));
                if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak");
                else File.Move(path + ".tmp", path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("Campaign save failed: " + e.Message);
                PlayerMessage.Show("Checkpoint could not be saved");
                return false;
            }
        }

        internal static void Arm(PlayerLoadout gear)
        {
            armed = true;
            gear.SetPrisoner(false);
        }

        internal static void TakeKnife(GameObject player)
        {
            var run=Run;
            run.secured=new Kit{weapon="GaolKnife"};
            run.gear=GearLedger.Begin(run);
            var kit=run.gear.landing;
            kit.missingShield=kit.missingTorch=kit.missingBow=true;
            run.gear.home=kit.Copy();
            armed=true;
            player.GetComponent<CampaignInventory>().Restore();
        }

        internal static void EnterCells(GameObject player)
        {
            var run=Run;
            var bag=player.GetComponent<CampaignInventory>();
            // Carry the real cell block inventory into the first checkpoint.
            bag.Items.missingTorch=false;
            run.secured=Kit.Read(player);
            run.gear.home=bag.Items.Copy();
            run.trial=true;
            Depart(player,1,run.seed);
        }

        internal static void ReachSanctuary(GameObject player)
        {
            var run=Run;
            if(!run.trial || player.GetComponent<Health>().IsDead)return;
            run.gear.Bank(player.GetComponent<CampaignInventory>().Items);
            run.secured=run.carried=Kit.Read(player);
            run.health=player.GetComponent<Health>().Current;
            run.mana=player.GetComponent<PlayerMana>().Current;
            run.ClearDepth();
            run.stage=Stage.Escape;
            run.trial=false;
            run.arrived=true;
            Save();
        }

        internal static void Bind(GameObject player)
        {
            if (Run.stage != Stage.Escape) return;
            Run.stage = Stage.Sanctuary;
            Run.charge = 100;
            Arm(player.GetComponent<PlayerLoadout>());
            Run.secured = Kit.Read(player);
            if(Run.arrived)
            {
                var kit=player.GetComponent<CampaignInventory>().Items;
                kit.missingBow=false;
                Run.gear.Bank(kit);
            }
            Run.arrived=false;
            Run.collapsed=true;
            Run.gear ??= GearLedger.Begin(Run);
            Run.gear.FinishRoute(1);
            if(!Run.gear.soul.bound){Run.gear.soul.fragments+=8;Run.gear.soul.bound=true;}
            Run.gear.highestLanding=Mathf.Max(2,Run.gear.highestLanding);
            player.GetComponent<CampaignInventory>().Restore();
            player.GetComponent<Health>().Heal(float.MaxValue);
            player.GetComponent<PlayerMana>().RestoreMana(PlayerMana.Capacity);
            Save();
        }

        internal static void Depart(GameObject player, int depth, int seed)
        {
            var live=player.GetComponent<CampaignInventory>().Items;
            if(Run.onFoot && Run.depth>=2 && Run.CanStart(depth) && depth!=Run.depth)
            {
                Run.Exchange(depth,seed);
                Run.onFoot=false;
                Run.gear.home=live.Copy();
                Run.secured=Kit.Read(player);
            }
            else if(Run.stage==Stage.Sanctuary)
            {
                Run.ClearDepth();
                Run.brokenOnDepth&=2; // keep the one-time Lower Cells treasury reward
                Run.springSpent=false;
                Run.explorationSeconds=0;
                Run.gear.home=live.Copy();
                Run.secured=Kit.Read(player);
            }
            else Run.ClearDepth(); // Leaving the prison cell block.
            Run.gear.highestLanding=Mathf.Max(depth,Run.gear.highestLanding);
            Run.gear.landing=live.Copy();
            Run.stage = Stage.Expedition;
            Run.seed = seed;
            Run.depth = depth;
            Run.carried = Kit.Read(player);
            Run.health = player.GetComponent<Health>().Current;
            Run.mana = player.GetComponent<PlayerMana>().Current;
            Save();
        }

        // Spend unsecured finds first. Record depletion even between landings.
        internal static void Spent(PotionBelt belt)
        {
            if (!Active || !Run.Bound && !Run.trial) return;
            bool changed = false;
            void Clamp(ref int count, int max)
            {
                if (count <= max) return;
                count = max;
                changed = true;
            }
            void Reduce(ref Kit kit)
            {
                Clamp(ref kit.healing, belt.Count);
                Clamp(ref kit.mana, belt.ManaCount);
                Clamp(ref kit.picks, belt.Lockpicks);
            }
            Reduce(ref Run.secured);
            Reduce(ref Run.carried);
            if (changed) Save();
        }

        internal static void Died()
        {
            // Arrival has already banked the prison run. Preserve that inventory and the funeral checkpoint.
            if(Run.arrived)
            {
                Run.gear.landing=Run.gear.home.Copy();
                Run.health=Mathf.Max(Run.health,100);
                Save();
                return;
            }
            Run.Report("Defeated");
            bool bound = Run.Bound;
            if(bound){Run.gear.soul.Fall();Run.gear.landing=Run.gear.home.Copy();}
            Run=Run.AfterDeath();
            armed = false;
            Save();
        }
    }
}
