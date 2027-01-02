using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// A weapon lying in the world, waiting to be taken. Deliberate pickup only: you look at
    /// it and press the interact key, never walk over it.
    ///
    /// NOT A <see cref="Carryable"/>, and that is a hard constraint rather than a preference.
    /// `Carryable.Interact()` hard-codes `PlayerCarry`, and `PlayerInteractor` stands down
    /// entirely while something is carried — so a weapon routed through the carry rig would be
    /// hauled around in both hands like a barrel and could never reach the loadout. This is its
    /// own IInteractable, which is exactly the gap CLAUDE.md's roadmap 26 flags with "a dropped
    /// weapon is NOT a Carryable".
    ///
    /// THE INSTANCE IS WHERE PER-COPY STATE BELONGS. The <see cref="WeaponDefinition"/> holds
    /// everything shared by every copy of this weapon — numbers, viewmodel, world prefab — and
    /// is immutable and shared with NPCs. Anything true of THIS sword and not of all iron
    /// swords (wear, an enchantment, a previous owner) goes on this component, which is the one
    /// thing a ScriptableObject structurally cannot carry.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponPickup : MonoBehaviour, IInteractable
    {
        [Tooltip("Which weapon this is. Required — without it there is nothing to equip, and the pickup refuses rather than silently vanishing.")]
        public WeaponDefinition weapon;
        [System.NonSerialized] internal string identity;
        [System.NonSerialized] internal Workmanship make;
        [System.NonSerialized] internal WeaponRoll roll;
        internal bool Restored => weapon && weapon.name==Craftsmanship.LostBlade &&
            Campaign.Run?.gear?.Mark(new Possession{id=identity,key=weapon.name}).rank>0;

        internal void Dress(Workmanship quality)
        {
            make=quality;
            Craftsmanship.Finish(GetComponent<Renderer>(),make,Restored);
        }

        [Tooltip("Log pickups and refusals.")]
        public bool debugPickup = false;

        public string Prompt => !weapon ? "Pick up weapon" : Restored ?
            "Last Oath   ·   "+Craftsmanship.Oath : roll.depth>0 ? roll.Title(weapon)+"   "+roll.Description : Craftsmanship.Prefix(make)+weapon.Summary;

        void OnEnable()=>CoopSession.Created(this);
        public void Interact(Transform interactor)
        {
            if (!isActiveAndEnabled || Campaign.Prisoner) return;
            if (weapon == null)
            {
                Debug.LogWarning($"[WeaponPickup] '{name}' has no WeaponDefinition assigned — " +
                                 "nothing to equip.", this);
                return;
            }

            var slots = interactor != null ? interactor.GetComponentInParent<PlayerWeaponSlots>() : null;
            if (slots == null)
            {
                Debug.LogWarning("[WeaponPickup] No PlayerWeaponSlots on the interactor — " +
                                 "add it to the player rig beside PlayerLoadout.", this);
                return;
            }

            if (debugPickup) Debug.Log($"[WeaponPickup] taking {weapon.Label}.", this);

            // The slot spawns the replaced weapon's world form itself, so this object is simply
            // consumed. Destroying LAST means a refusal upstream leaves the weapon on the floor
            // rather than deleting it into nothing.
            var hand = slots.melee;
            if (!slots.weaponSocket || (hand && (hand.IsSwinging || hand.IsCharging || hand.IsBashing || hand.WindingBash))) return;
            if(Campaign.Active && !Campaign.Prisoner)
            {
                if(!slots.TryGetComponent<CampaignInventory>(out var bag) || !bag.Take(this))return;
                gameObject.SetActive(false);
            }
            else slots.EquipFind(this);
            enabled = false;
            CoopSession.Taken(this);
            Destroy(gameObject);
        }
    }
}
