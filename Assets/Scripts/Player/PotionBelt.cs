using UnityEngine;

namespace DungeonGen
{
    [DisallowMultipleComponent, RequireComponent(typeof(Health))]
    public sealed class PotionBelt : MonoBehaviour
    {
        public const int Capacity = 3;
        public int Count { get; private set; }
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
            if (Input.GetKeyDown(KeyCode.H)) Drink();
            if (!drinking) return;
            if (hp.IsDead || FloorTransition.Active || !pose || !view) { Finish(); return; }
            float t = Time.time - started;
            if (!opened && t >= PotionDrinkPose.Uncork)
            {
                opened = true;
                if (pose.pop) sound.PlayOneShot(pose.pop,.57f);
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
                    if (LastDrink >= started) pose.Toss(view, sound, tossIndex++);
                    RestoreHands();
                }
            }
            if (t >= PotionDrinkPose.Lowered + view.stowRaiseTime) Finish();
        }

        bool CanUse => !hp.IsDead && !FloorTransition.Active && Time.timeScale > 0;

        internal bool Take(HealingFlask flask)
        {
            if (!CanUse) return false;
            if (Count >= Capacity)
            {
                PlayerMessage.Show("Potion belt full");
                return false;
            }
            Count++;
            drinks = flask.drinks;
            if (flask.pickup) sound.PlayOneShot(flask.pickup,.42f);
            PlayerMessage.Show($"Health potion  {Count}/{Capacity}    [H] Drink");
            return true;
        }

        internal void Drink()
        {
            if (drinking || !CanUse || Time.time < readyAt) return;
            if (Count == 0) { PlayerMessage.Show("No health potions"); return; }
            if (hp.Current >= hp.max) { PlayerMessage.Show("Health is full"); return; }
            if ((carry && carry.HandsBusy) || (loadout && !loadout.CanStow) || (guard && guard.IsGuarding))
            {
                PlayerMessage.Show("Free your hands to drink");
                return;
            }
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
            if (Count == 0 || hp.IsDead || hp.Current >= hp.max) return;

            float before = hp.Current;
            hp.Heal(HealingFlask.Healing);
            Count--;
            LastDrink = Time.time;
            if (drinks != null && drinks.Length > 0)
            {
                var clip = drinks[variant++ % drinks.Length];
                if (clip) sound.PlayOneShot(clip,.68f);
            }
            PlayerMessage.Show($"+{hp.Current-before:0.#} HP    {Count}/{Capacity} potions");
        }
    }
}
