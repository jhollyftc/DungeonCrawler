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
            if (chests.Length == 0) return;
            Vector3Int Cell(ChestHinge c) =>
                Vector3Int.FloorToInt((c.transform.position-dungeon.position+Vector3.up*.25f)/size);
            bool Protected(ChestHinge c) => gen.RoomAt(Cell(c)) is { ApproachVault:true } or { SecretVault:true };
            var weapons = Resources.LoadAll<WeaponDefinition>("Arsenal")
                .Where(w => w.worldPrefab && w.worldPrefab.GetComponent<WeaponPickup>())
                .OrderBy(w => w.Label, System.StringComparer.Ordinal).ToList();
            var roll = new HashStream(Vector3Int.zero,gen.DecorSalt(33112));
            // One free and one locked on a two-vault floor. Never consume the
            // prison's supply budget, even on floors without breakable crates.
            var eligible = System.Array.FindAll(chests,c=>!Protected(c));
            var secured = eligible.Length > 0 && (chests.Length > 1 || roll.Next01() < .42f) && placePick()
                ? eligible[roll.Next() % eligible.Length] : null;
            var ambush = new HashStream(Vector3Int.zero,gen.DecorSalt(33114));
            bool mimic = ambush.Next01() < .09f;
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
                WeaponDefinition prize = null;
                if (weapons.Count > 0 && (secret || locked || rng.Next01() < .62f))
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
                loot.Fill(prize,mana,secret || locked || !prize);
                chest.Stock(loot,locked);
                if (!locked && !Protected(chest) && (testChance>=0 ? ambush.Next01()<testChance : mimic))
                {
                    chest.Disguised = true;
                    mimic = false;
                }
            }
        }

        internal static void StockExpedition(ChestHinge chest, System.Random rng,LimestoneGrotto.CavernType layout)
        {
            var prizes=Resources.LoadAll<WeaponDefinition>("Arsenal")
                .Where(w=>w.worldPrefab && w.worldPrefab.GetComponent<WeaponPickup>())
                .OrderBy(w=>w.Label,System.StringComparer.Ordinal).ToArray();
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
            chest.Stock(loot,false);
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
            hit.isTrigger = true;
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
