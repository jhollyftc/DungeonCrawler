using UnityEngine;

namespace DungeonGen
{
    [DisallowMultipleComponent, RequireComponent(typeof(Health))]
    public sealed class PotionBelt : MonoBehaviour
    {
        public const int Capacity = 3;
        public int Count { get; private set; }
        public int ManaCount { get; private set; }
        internal float DrinkTime=>drinking && !returning?Time.time-started:-1;
        internal bool BlueDrink=>useMana;
        internal bool DrinkingMana => drinking && useMana && !swallowed;
        PlayerMana mana;
        bool useMana, consumed;
        public float LastDrink { get; private set; } = -10;
        Health hp;
        AudioSource sound;
        AudioClip[] drinks;
        int variant;
        int tossIndex;
        PotionDrinkPose pose;
        ViewmodelCamera view;
        PlayerCarry carry;
        PlayerLoadout loadout;
        PlayerGuard guard;
        CameraKick kick;
        float started;
        bool drinking, opened, swallowed, returning;
        float readyAt;

        void Awake()
        {
            hp = GetComponent<Health>();
            if (!TryGetComponent(out mana)) mana=gameObject.AddComponent<PlayerMana>();
            carry = GetComponent<PlayerCarry>();
            loadout = GetComponent<PlayerLoadout>();
            guard = GetComponent<PlayerGuard>();
            view = GetComponentInChildren<ViewmodelCamera>(true);
            kick = GetComponentInChildren<CameraKick>(true);
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0;
            if (TryGetComponent<PlayerMeleeAudio>(out var audio))
                AudioBus.Route(sound, audio.CombatGroup);
        }

        void Update()
        {
            if (Hitstop.Paused || CoopSession.Down) return;
            if (Input.GetKeyDown(KeyCode.H)) Drink();
            else if (Input.GetKeyDown(KeyCode.J)) Drink(true);
            if (!drinking) return;
            if (hp.IsDead || FloorTransition.Active || !pose || !view) { Finish(); return; }
            float t = Time.time - started;
            if (!opened && t >= PotionDrinkPose.Uncork)
            {
                opened = true;
                if (pose.pop) CoopSession.PlayLocal(sound,pose.pop,.57f);
            }
            if (!swallowed && t >= PotionDrinkPose.Swallow)
            {
                swallowed = true;
                Consume();
            }
            if (!returning)
            {
                pose.Pose(Mathf.Min(t,PotionDrinkPose.Lowered),kick);
                if (t >= PotionDrinkPose.Lowered)
                {
                    if (consumed) pose.Toss(view, sound, tossIndex++);
                    RestoreHands();
                }
            }
            if (t >= PotionDrinkPose.Lowered + view.stowRaiseTime) Finish();
        }

        public const int LockpickCapacity = 3;
        public int Lockpicks { get; private set; } = LockpickCapacity;

        internal bool TakeLockpick(AudioClip pickup)
        {
            if(!CanUse)return false;
            if(Lockpicks>=LockpickCapacity)
            {
                PlayerMessage.Show($"Lockpicks full   {Lockpicks}/{LockpickCapacity}");
                return false;
            }
            Lockpicks++;
            if(pickup)CoopSession.PlayLocal(sound,pickup,.48f);
            PlayerMessage.Show($"Lockpick   {Lockpicks}/{LockpickCapacity}   ·   For cells and chests");
            return true;
        }

        internal void RestoreSupplies(int healing, int mana, int picks)
        {
            Count = healing;
            ManaCount = mana;
            Lockpicks = picks;
        }

        internal bool SpendLockpick()
        {
            if(!CanUse || Lockpicks<=0)return false;
            Lockpicks--;
            Campaign.Spent(this);
            PlayerMessage.Show($"Unlocked   ·   Lockpicks   {Lockpicks}/{LockpickCapacity}");
            return true;
        }

        bool CanUse => !hp.IsDead && !FloorTransition.Active && Time.timeScale > 0;

        internal bool Take(HealingFlask flask)
        {
            if (!CanUse) return false;
            if ((flask.isMana ? ManaCount : Count) >= Capacity)
            {
                PlayerMessage.Show(flask.isMana ? "Mana potion belt full" : "Health potion belt full");
                return false;
            }
            if (flask.isMana) ManaCount++;
            else Count++;
            drinks = flask.drinks;
            GetComponentInChildren<PlayerInteractor>()?.Remind(flask.isMana?Lesson.Mana:Lesson.Health);
            if (flask.pickup) CoopSession.PlayLocal(sound,flask.pickup,.42f);
            PlayerMessage.Show(flask.isMana ? $"Mana potion   ·   {ManaCount}/{Capacity}" :
                $"Health potion   ·   {Count}/{Capacity}");
            return true;
        }

        internal void Drink(bool blue = false)
        {
            if (drinking || !CanUse || Time.time < readyAt) return;
            if ((blue ? ManaCount : Count) == 0)
            { PlayerMessage.Show(blue ? "No mana potions" : "No health potions"); return; }
            if (blue ? mana.Current >= PlayerMana.Capacity : hp.Current >= hp.max)
            { PlayerMessage.Show(blue ? "Mana is full" : "Health is full"); return; }
            if ((carry && carry.HandsBusy) || (loadout && !loadout.CanStow) || (guard && guard.IsGuarding))
            {
                PlayerMessage.Show("Free your hands to drink");
                return;
            }
            useMana = blue;
            consumed = false;
            readyAt = Time.time + 1.25f;
            // A simplified player without the first-person rig can still heal.
            if (!view || !carry) { Consume(); return; }
            if (!pose)
            {
                var prefab = Resources.Load<GameObject>("CombatProps/Drink");
                if (!prefab) { Consume(); return; }
                pose = Instantiate(prefab,view.transform,false).GetComponent<PotionDrinkPose>();
                view.AdoptViewmodel(pose.transform);
            }
            started = Time.time;
            opened = swallowed = returning = false;
            drinking = carry.Drinking = true;
            view.SetViewmodelStowed(true);
            if (loadout && loadout.torch) loadout.torch.SetHeld(false);
            pose.gameObject.SetActive(true);
            pose.IsMana=useMana;
            pose.Pose(0,kick);
        }

        void RestoreHands()
        {
            returning = true;
            if (pose) pose.gameObject.SetActive(false);
            if (view) view.SetViewmodelStowed(false);
            if (loadout && loadout.torch)
                loadout.torch.SetHeld(loadout.Current == PlayerLoadout.Slot.Torch);
        }

        void Finish()
        {
            if (!drinking) return;
            if (!returning) RestoreHands();
            if (carry) carry.Drinking = false;
            drinking = false;
        }

        void OnDisable() => Finish();

        void Consume()
        {
            if (hp.IsDead || consumed) return;
            if (useMana)
            {
                if (ManaCount == 0 || mana.Current >= PlayerMana.Capacity) return;
                float restored=mana.Refill();
                ManaCount--;
                GetComponentInChildren<PlayerInteractor>()?.LearnedNow(Lesson.Mana);
                Campaign.Spent(this);
                PlayerMessage.Show($"+{restored:0.#} MP    {ManaCount}/{Capacity} mana potions");
            }
            else
            {
                if (Count == 0 || hp.Current >= hp.max) return;
                float before = hp.Current;
                hp.Heal(HealingFlask.Healing + SoulProgress.Meal + (CampaignInventory.Has(this,GearBook.Heart)?10:0));
                Count--;
                LastDrink = Time.time;
                GetComponentInChildren<PlayerInteractor>()?.LearnedNow(Lesson.Health);
                Campaign.Spent(this);
                PlayerMessage.Show($"+{hp.Current-before:0.#} HP    {Count}/{Capacity} potions");
            }
            consumed=true;
            if (drinks != null && drinks.Length > 0)
            {
                var clip = drinks[variant++ % drinks.Length];
                if (clip) CoopSession.PlayLocal(sound,clip,.68f);
            }
        }
    }
}
