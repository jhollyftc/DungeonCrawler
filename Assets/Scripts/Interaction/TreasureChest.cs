using UnityEngine;
using System.Linq;

namespace DungeonGen
{
    // Only added to furnished vaults. Actual pickup instances own their consumption
    // and inventory checks, so closing the lid never recreates a taken item.
    public sealed class TreasureChest : MonoBehaviour
    {
        Transform tray;
        Light glint;
        float progress;
        bool opening;
        internal bool Empty => tray.childCount == 0;

        internal static bool Allowed(RoomType type) =>
            type == RoomType.Treasury || type == RoomType.ChestVault || type == RoomType.Reliquary;

        internal static void StockFloor(DungeonGenerator gen, Transform dungeon, float size,
            System.Func<bool> placePick,float testChance=-1)
        {
            var chests = dungeon.GetComponentsInChildren<ChestHinge>()
                .Where(c => c.treasure && !c.GetComponent<TreasureChest>()).ToArray();
            var stock=dungeon.GetComponent<DungeonPopulation>();
            var plan=stock?stock.mimics:null;
            plan?.Begin(gen.DecorSalt(61015),stock.Revealed(plan,gen.Config.depth));
            var weapons = Resources.LoadAll<WeaponDefinition>("Arsenal")
                .Where(w => w.worldPrefab && w.worldPrefab.GetComponent<WeaponPickup>())
                .OrderBy(w => w.Label, System.StringComparer.Ordinal).ToList();
            var curve=new DepthBalance(gen.Config.depth);
            if(DepthBalance.Enabled && !Campaign.Active)
                weapons=weapons.Concat(Resources.LoadAll<WeaponDefinition>("Armoury"))
                    .Where(w=>w.worldPrefab && CampaignArsenal.Debut(w)>0 && CampaignArsenal.Debut(w)<=curve.d &&
                        w.name!=Craftsmanship.LostBlade).Distinct().OrderBy(w=>w.name,System.StringComparer.Ordinal).ToList();
            var rewards=gen.Loot=CampaignArsenal.NewLoot ? new ExpeditionLoot(gen.Config.depth,weapons) : null;
            if (chests.Length == 0)
            {
                if(stock)stock.Report("mimics",plan);
                return;
            }
            Vector3Int Cell(ChestHinge c) =>
                Vector3Int.FloorToInt((c.transform.position-dungeon.position+Vector3.up*.25f)/size);
            bool Protected(ChestHinge c) => gen.RoomAt(Cell(c)) is { ApproachVault:true } or { SecretVault:true };
            var roll = new HashStream(Vector3Int.zero,gen.DecorSalt(33112));
            // One free and one locked on a two-vault floor. Never consume the
            // prison's supply budget, even on floors without breakable crates.
            var eligible = System.Array.FindAll(chests,c=>!Protected(c));
            var secured = eligible.Length > 0 && (chests.Length > 1 || roll.Next01() < .42f) && placePick()
                ? eligible[roll.Next() % eligible.Length] : null;
            ChestHinge approach=null;
            if(rewards!=null)
            {
                // Some seeds have no approach vault. Reserve another visible
                // cache before dealing out any ambushes or optional rewards.
                approach=chests.FirstOrDefault(c=>gen.RoomAt(Cell(c))?.ApproachVault==true)
                    ?? eligible.FirstOrDefault(c=>c!=secured && gen.RoomAt(Cell(c))?.Type is RoomType.Armory or RoomType.ChestVault)
                    ?? eligible.FirstOrDefault(c=>c!=secured) ?? secured;
                if(secured==approach)secured=null;
                chests=chests.OrderBy(c=>c==approach ? 0 : Protected(c) ? 1 : c==secured ? 2 : 3)
                    .ThenBy(c=>Cell(c).x).ThenBy(c=>Cell(c).y).ThenBy(c=>Cell(c).z).ToArray();
            }
            var ambush = new HashStream(Vector3Int.zero,gen.DecorSalt(33114));
            bool mimic = ambush.Next01() < .09f;
            bool RollMimic()
            {
                if(plan?.Available==false)return false;
                if(plan?.overrideDefaults==true)return true;
                if(!DungeonPopulation.CampaignEncounters || plan==null)
                    return testChance>=0 ? ambush.Next01()<testChance : mimic;
                bool deep=gen.Config.depth>=3;
                return plan.placed<(deep?2:1) && ambush.Next01()<(deep?.19f:.10f);
            }
            for (int i=0; i<chests.Length; i++)
            {
                var chest = chests[i];
                var cell = Cell(chest);
                var room = gen.RoomAt(cell);
                // Supply caches also use real hinged treasure chests.
                var roomType=room?.Type ?? RoomType.Treasury;
                var rng = new HashStream(cell,gen.DecorSalt(33113));
                bool locked = chest == secured || (testChance>=0 && secured && !Protected(chest) && rng.Next01()<.22f);
                bool secret = room?.SecretVault == true;
                if(rewards!=null)
                {
                    bool safe=chest==approach;
                    bool disguised=!safe && !locked && !Protected(chest) && RollMimic();
                    chest.gameObject.AddComponent<TreasureChest>().StockCampaign(chest,rewards,rng,roomType,
                        gen.Config.depth,safe,secret,!safe && locked,disguised);
                    if(disguised)
                    {
                        chest.Disguised=true;
                        if(plan!=null)plan.placed++;
                        mimic=false;
                    }
                    continue;
                }
                WeaponDefinition prize = null;
                if (weapons.Count > 0 && (secret || locked || rng.Next01() < (DepthBalance.Enabled?curve.Chance(roomType is RoomType.Barracks or RoomType.Armory?FindSource.Armoury:FindSource.Chest):.62f)))
                {
                    var pool = weapons.FindAll(w => roomType switch
                    {
                        RoomType.ChestVault when secret => w.Casts || w.power != WeaponDefinition.Power.None,
                        RoomType.Reliquary => w.Casts,
                        RoomType.Treasury => !w.Casts && w.power != WeaponDefinition.Power.None,
                        _ => true
                    });
                    if (pool.Count == 0) pool = weapons;
                    prize = pool[rng.Next()%pool.Count];
                    weapons.Remove(prize);
                }
                bool mana = rng.Next01() < (roomType == RoomType.Reliquary ? .8f : .4f);
                var loot = chest.gameObject.AddComponent<TreasureChest>();
                loot.Fill(prize,mana,secret || !DepthBalance.Enabled && (locked || !prize));
                if(DepthBalance.Enabled && prize)curve.Dress(loot.tray.GetComponentInChildren<WeaponPickup>(true),rng.Next());
                if(Campaign.Active && (secret || roomType==RoomType.Reliquary || rng.Next01()<.22f))
                    RelicPickup.Place(loot.tray,GearBook.Charms[rng.Next()%GearBook.Charms.Length]);
                if(Campaign.Active && (secret || locked || rng.Next01()<.54f))
                    loot.Prize(secret ? TradeGoods.Cup : locked || roomType==RoomType.Reliquary ? TradeGoods.Gem : TradeGoods.Vase);
                chest.Stock(loot,locked);
                if (!locked && !Protected(chest) && RollMimic())
                {
                    chest.Disguised = true;
                    if(plan!=null)plan.placed++;
                    mimic = false;
                }
            }
            if(stock)stock.Report("mimics",plan);
        }

        void StockCampaign(ChestHinge chest,ExpeditionLoot rewards,HashStream rng,RoomType room,
            int depth,bool approach,bool secret,bool locked,bool disguised)
        {
            bool rich=secret || locked || disguised;
            bool armory=room is RoomType.Armory or RoomType.Barracks;
            bool gear=approach || rich || rng.Next01()<(DepthBalance.Enabled?new DepthBalance(depth).Chance(armory?FindSource.Armoury:FindSource.Chest):armory?.65f:.25f);
            int roll=gear?rng.Next():0;
            var weapon=gear ? rewards.Chest(roll,room,approach,secret,locked) : null;
            bool pair=depth>=2 && (rich || !weapon || weapon.Casts) && (!DepthBalance.Enabled || secret || approach);
            Fill(weapon,!approach && depth>=2 && rng.Next01()<.38f,pair);

            // Leave a clear target for each pickup. A charm or supply bundle
            // uses the same space on the tray as a salvageable treasure.
            if(weapon)rewards.Finish(tray,roll,rich);
            string extra=secret || disguised ? rewards.Charm(rng.Next(),secret) : rich && (uint)roll%4==0 ? rewards.Charm((int)((uint)roll>>2),false) : null;
            if(extra==null && !rich && (approach || armory || rng.Next01()<.52f))
                extra=rng.Next()%2==0 ? FieldMaterials.Supplies : FieldMaterials.Fuel;
            if(extra!=null)
            {
                var point=tray.position+tray.rotation*new Vector3(pair?0:.20f,.625f,-.21f);
                RelicPickup.Make(point,extra).transform.SetParent(tray,true);
            }
            else Prize(!rich || depth==1 ? TradeGoods.Vase : depth==2 ? TradeGoods.Gem : TradeGoods.Cup);
            chest.Stock(this,locked);
        }

        internal static void StockExpedition(ChestHinge chest, System.Random rng,LimestoneGrotto.CavernType layout,
            ExpeditionLoot rewards,bool den=false)
        {
            if(rewards!=null)
            {
                var cache=chest.gameObject.AddComponent<TreasureChest>();
                int roll=rng.Next();
                cache.Fill(rewards.Cavern(roll,layout,den),rng.Next(2)==0,true);
                rewards.Finish(cache.tray,roll,den);
                cache.Prize(den || layout==LimestoneGrotto.CavernType.Cathedral ? TradeGoods.Cup : TradeGoods.Gem);
                chest.Stock(cache,false);
                return;
            }
            var prizes=Resources.LoadAll<WeaponDefinition>("Arsenal")
                .Where(w=>w.worldPrefab && w.worldPrefab.GetComponent<WeaponPickup>())
                .OrderBy(w=>w.Label,System.StringComparer.Ordinal).ToArray();
            var world=chest.GetComponentInParent<DungeonVisualizer>();
            if(DepthBalance.Enabled && world)prizes=System.Array.FindAll(prizes,w=>CampaignArsenal.Debut(w)>0 && CampaignArsenal.Debut(w)<=world.config.depth);
            var themed=System.Array.FindAll(prizes,w=>layout switch {
                LimestoneGrotto.CavernType.Flooded=>w.power is WeaponDefinition.Power.Storm or WeaponDefinition.Power.Frost,
                LimestoneGrotto.CavernType.Cathedral=>w.power is WeaponDefinition.Power.Flame or WeaponDefinition.Power.Rupture,
                LimestoneGrotto.CavernType.Gallery=>w.Casts,
                LimestoneGrotto.CavernType.Chambers=>w.power==WeaponDefinition.Power.Bloom,
                LimestoneGrotto.CavernType.Ravine=>w.power is WeaponDefinition.Power.Pierce or WeaponDefinition.Power.Execution,
                _=>w.power is WeaponDefinition.Power.Siphon or WeaponDefinition.Power.Rally or WeaponDefinition.Power.Frost
            });
            if(themed.Length>0)prizes=themed;
            var loot=chest.gameObject.AddComponent<TreasureChest>();
            loot.Fill(prizes.Length>0 ? prizes[rng.Next(prizes.Length)] : null,rng.Next(2)==0,true);
            if(DepthBalance.Enabled && world)new DepthBalance(world.config.depth).Dress(loot.tray.GetComponentInChildren<WeaponPickup>(true),rng.Next());
            if(Campaign.Active)loot.Prize(layout==LimestoneGrotto.CavernType.Cathedral?TradeGoods.Cup:TradeGoods.Gem);
            chest.Stock(loot,false);
        }

        void Prize(string key)
        {
            // Keep pre-existing pickups at their authored positions. Their
            // coordinates are also save keys in suspended expeditions.
            bool pair=tray.GetComponentsInChildren<HealingFlask>(true).Length>1;
            bool relic=tray.GetComponentInChildren<RelicPickup>(true);
            float x=pair ? 0 : .195f;
            var pos=tray.position+tray.rotation*new Vector3(x,relic && pair ? .666f : .585f,
                relic && pair ? -.05f : -.21f);
            var piece=TradeGoods.Find(pos,key);
            piece.transform.SetParent(tray,true);
            piece.transform.localScale*=key==TradeGoods.Gem?.88f:.67f;
        }

        void Fill(WeaponDefinition prize, bool mana, bool pair)
        {
            tray = new GameObject("Treasure").transform;
            tray.SetParent(transform,false);
            tray.rotation = Quaternion.LookRotation(transform.right);
            glint = new GameObject("Amber reflection").AddComponent<Light>();
            glint.transform.SetParent(transform,false);
            glint.transform.position = transform.position + Vector3.up*.69f - transform.right*.21f;
            glint.color = new Color(1,.64f,.26f);
            glint.range = 1.55f;
            glint.enabled = false;
            GameObject Bottle(bool blue) => Resources.Load<GameObject>(blue ? "CombatProps/ManaFlask" : "CombatProps/HealingFlask");
            Add(Bottle(mana),new Vector3(pair ? -.196f : 0,.56f,-.11f),false);
            if (pair) Add(Bottle(!mana),new Vector3(.196f,.56f,-.11f),false);
            if (prize) Add(prize.worldPrefab,new Vector3(0,.845f,.015f),true);
            tray.gameObject.SetActive(false);
            enabled = false;
        }

        void Add(GameObject prefab, Vector3 center, bool weapon)
        {
            if (!prefab) return;
            var rot = tray.rotation;
            var go = Instantiate(prefab,transform.position,weapon ? rot * Quaternion.Euler(-6,90,32) : rot);
            if (go.TryGetComponent<Rigidbody>(out var body))
            {
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
                Destroy(body); // The tray drives motion until the pickup is consumed.
            }
            var hit = go.GetComponent<Collider>();
            go.layer = gameObject.layer;
            // Long weapons use separate physics shapes for the haft and head.
            foreach(var shape in go.GetComponents<Collider>())shape.isTrigger=true;
            if (weapon && hit is BoxCollider box)
                go.transform.localScale *= .74f / Mathf.Max(.01f,Vector3.Scale(box.size,go.transform.lossyScale).magnitude);
            var origin = hit is BoxCollider bounds ? go.transform.TransformPoint(bounds.center) : hit.bounds.center;
            go.transform.position += transform.position + rot*center - origin;
            go.transform.SetParent(tray,true);
        }

        internal void Reveal(bool open)
        {
            opening = open;
            enabled = true;
        }

        void Update()
        {
            if (progress == 1 && opening && !Empty) return;
            progress = Mathf.MoveTowards(progress,opening ? 1 : 0,Time.deltaTime*(opening ? 1.15f : 3.8f));
            float lift = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1,progress));
            tray.position = transform.position - Vector3.up*((1-lift)*.33f);
            tray.gameObject.SetActive(lift > 0 && !Empty);
            glint.enabled = !Empty && progress > 0;
            glint.intensity = progress*(1.45f + 2.4f*Mathf.Sin(progress*Mathf.PI));
            if (Empty || progress == 0) enabled = false;
        }
    }
}
