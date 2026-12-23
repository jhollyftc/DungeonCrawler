using UnityEngine;

namespace DungeonGen
{
    [DisallowMultipleComponent]
    public sealed class PlayerMana : MonoBehaviour
    {
        public const float Capacity = 100, Potion = 50;
        public float Current { get; private set; } = Capacity;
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
            Current = Mathf.MoveTowards(Current, Capacity, 3 * Time.deltaTime);
        }

        internal bool Ready(float cost, bool notify = true)
        {
            if (Current >= cost) return true;
            if (notify && Time.time >= nextMessage)
            {
                warnUntil = Time.time+.45f;
                nextMessage = Time.time+1.3f;
                PlayerMessage.Show($"Need {cost:0} mana" + (belt && belt.ManaCount>0 ? "    [J] Drink" : ""));
            }
            return false;
        }

        internal bool Spend(float cost)
        {
            if (!Ready(cost)) return false;
            Current -= cost;
            resume = Time.time+4;
            return true;
        }

        internal float Refill()
        {
            float before = Current;
            Current = Mathf.Min(Capacity,Current+Potion);
            restoredUntil = Time.time+.72f;
            warnUntil = 0;
            return Current-before;
        }
    }
}
