using UnityEngine;

namespace DungeonGen
{
    [DisallowMultipleComponent]
    public sealed class PlayerMana : MonoBehaviour
    {
        public const float Potion = 50;
        public static float Capacity=>100+Mathf.Round(40*SoulProgress.Value(AttributePath.Spirit));
        public float Current { get; private set; } = 100;
        internal float Warning => Mathf.Clamp01((warnUntil-Time.time)/.45f);
        internal float Restored => Mathf.Clamp01((restoredUntil-Time.time)/.72f);
        float resume, warnUntil, restoredUntil, nextMessage;
        Health hp;
        PotionBelt belt;

        void Awake() => hp = GetComponent<Health>();

        void Update()
        {
            if (Current >= Capacity || Time.time < resume || (hp && hp.IsDead) || FloorTransition.Active) return;
            if (!belt) belt=GetComponent<PotionBelt>();
            if (belt && belt.DrinkingMana) return;
            Current = Mathf.MoveTowards(Current, Capacity, (CampaignInventory.Has(this,GearBook.Hour)?4:3) * Time.deltaTime);
        }

        internal void RestoreMana(float value) => Current = Mathf.Clamp(value,0,Capacity);

        internal bool Ready(float cost, bool notify = true, bool spell=true)
        {
            if (spell && Alchemy.Active(this,Tonic.Starwell)) cost*=.5f;
            if (Current >= cost) return true;
            if (notify && Time.time >= nextMessage)
            {
                warnUntil = Time.time+.45f;
                nextMessage = Time.time+1.3f;
                PlayerMessage.Show($"Need {cost:0} mana" + (belt && belt.ManaCount>0 ? "    [J] Drink" : ""));
            }
            return false;
        }

        internal bool Spend(float cost,bool spell=true)
        {
            if (!Ready(cost,spell:spell)) return false;
            if (spell && cost>0 && Alchemy.Use(this,Tonic.Starwell)) cost*=.5f;
            Current -= cost;
            resume = Time.time+4;
            return true;
        }

        internal float Refill()
        {
            float before = Current;
            Current = Mathf.Min(Capacity,Current+Potion+(CampaignInventory.Has(this,GearBook.Spring)?15:0));
            restoredUntil = Time.time+.72f;
            warnUntil = 0;
            return Current-before;
        }
    }
}
