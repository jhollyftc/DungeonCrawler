using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Player-side half of interaction. SphereCasts from the camera (a thick
    /// ray — forgiving aim, no prompt strobing on thin colliders), shows a
    /// minimal prompt, fires Interact on the E key.
    /// </summary>
    public partial class PlayerInteractor : MonoBehaviour
    {
        public Transform cam;
        [Tooltip("Meters from the camera. Remember eye-to-target is longer than feet-to-target.")]
        public float range = 4.5f;
        [Tooltip("Thickness of the interaction 'ray'. Bigger = more forgiving aim.")]
        public float castRadius = 0.2f;
        [Tooltip("What the interaction cast can hit. MUST exclude the Viewmodel layer (the swinging sword/shield sit right in front of the camera and would block the cast), and usually the Player's own layer. A closer non-interactable collider blanks the prompt — that's the flicker.")]
        public LayerMask mask = ~0;
        public KeyCode key = KeyCode.E;
        [Tooltip("Log what the cast hits when it ISN'T interactable — names the collider + layer that's blocking the prompt, so you can add it to the exclude mask.")]
        public bool debugInteractor = false;

        // Test Dungeon has no campaign ledger. Keep preview ingredients on
        // this player only so testing a harvest cannot alter a saved run.
        MaterialStock testMaterials;
        internal bool GatherTestGlowcaps(Portion[] reward)
        {
            if(Campaign.Active || CoopSession.Live || Hitstop.Paused)return false;
            testMaterials ??= new MaterialStock();
            if(!testMaterials.CanAdd(reward))return false;
            testMaterials.Adjust(reward,1);
            PlayerMessage.Show("+"+Portion.List(reward)+"   ·   Test dungeon total "+testMaterials[reward[0].kind]);
            return true;
        }

        IInteractable current;
        readonly RaycastHit[] nearbyProps = new RaycastHit[64];
        int potionMask;
        PlayerCarry carry;

        void Awake()
        {
            carry = GetComponentInParent<PlayerCarry>();
            if (carry == null) carry = transform.root.GetComponentInChildren<PlayerCarry>();

            // The viewmodel (sword/shield) sits right in front of the camera and is
            // never interactable — always strip it from the cast so a held item
            // can't block the prompt, no matter how the mask was authored. (Golden
            // rule: world queries exclude the Viewmodel layer.)
            // The player capsule also overlaps the origin when looking down.
            // NonAlloc queries report that overlap as a zero-distance blocker.
            mask &= ~LayerMask.GetMask("Viewmodel","Player","DoorStandoff");
            potionMask = mask & LayerMask.GetMask("Props");
        }

        void Update()
        {
            if (Hitstop.Paused || CoopSession.Down) return;
            current = null;
            if (FloorTransition.Active) return;

            // Hands full: stand down. The carried prop floats right in front of the
            // camera and this SphereCast lands on it every frame (Physics.IgnoreCollision
            // spares the CONTACTS, not the QUERIES), so without this you'd get a
            // "Pick up Barrel" prompt for the barrel already in your arms and E would
            // mean two things at once. While something is held, PlayerCarry owns E.
            if (carry != null && carry.HandsBusy) return;

            if (!cam) return;
            if (Physics.SphereCast(cam.position, castRadius, cam.forward, out RaycastHit hit,
                                   range, mask, QueryTriggerInteraction.Ignore))
            {
                current = hit.collider.GetComponentInParent<IInteractable>();
                if (current == null) current = PrisonMapClue.At(hit.point);
                if (current == null) current = PrisonReading.At(hit.point);

                if (debugInteractor && current == null)
                    Debug.Log($"[Interactor] cast BLOCKED by '{hit.collider.name}' " +
                              $"(layer {hit.collider.gameObject.layer} = '{LayerMask.LayerToName(hit.collider.gameObject.layer)}') " +
                              $"at {hit.distance:0.00}m — nothing to interact with. Exclude that layer from the mask.", hit.collider);
            }

            // Bottles and lockpicks are triggers so they never trip the player, stop arrows
            // or deflect flying crate fragments. Respect the first solid hit.
            float limit = hit.collider ? hit.distance : range;
            // A broken plank can land across a pickup. Look past loose splinters
            // only, retaining the closest floor, wall, gate or other solid.
            if(hit.collider && hit.collider.GetComponentInParent<DebrisCleanup>())
            {
                int solids=Physics.SphereCastNonAlloc(cam.position,castRadius,cam.forward,nearbyProps,
                    range,mask,QueryTriggerInteraction.Ignore);
                if(solids<nearbyProps.Length)
                {
                    limit=range;
                    for(int i=0;i<solids;i++)
                        if(!nearbyProps[i].collider.GetComponentInParent<DebrisCleanup>())
                            limit=Mathf.Min(limit,nearbyProps[i].distance);
                }
            }
            int count = Physics.SphereCastNonAlloc(cam.position,castRadius,cam.forward,nearbyProps,
                limit,potionMask,QueryTriggerInteraction.Collide);
            for (int i=0;i<count;i++)
            {
                var candidate = nearbyProps[i];
                if (candidate.distance <= limit && candidate.collider.isTrigger &&
                    candidate.collider.TryGetComponent<IInteractable>(out var loot) &&
                    (loot is HealingFlask || loot is LockpickPickup || loot is WeaponPickup || loot is RelicPickup || loot is CampaignAction || loot is FuneralEcho || loot is AdaEncounter || loot is StolenVoice || loot is SoulWell || loot is GrottoBloom || loot is GlowcapPatch || loot is SurveyJournal))
                {
                    current = loot;
                    limit = candidate.distance;
                }
            }
            // Several prizes fit inside one interaction sphere. Prefer the item
            // directly under the crosshair, respecting solid occluders.
            if (current is GlowcapPatch && Physics.Raycast(cam.position,cam.forward,out var cap,range,mask,QueryTriggerInteraction.Collide)
                && cap.collider.TryGetComponent<GlowcapPatch>(out var patch))current=patch;
            if ((current == null || current is WeaponPickup) &&
                Physics.Raycast(cam.position,cam.forward,out var aimed,range,mask,QueryTriggerInteraction.Collide) &&
                aimed.collider.TryGetComponent<WeaponPickup>(out var weapon))
                current=weapon;
            if (current is Component item && item.GetComponentInParent<TreasureChest>() is TreasureChest chest &&
                Physics.Raycast(cam.position, cam.forward, out var focus, range, mask, QueryTriggerInteraction.Collide) &&
                focus.transform.IsChildOf(chest.transform) &&
                focus.collider.GetComponentInParent<IInteractable>() is IInteractable exact)
                current = exact;

            if (current is StolenVoice pipe && pipe.Closed)current=null;
            if (current is ChestHinge hinge && hinge.OutOfReach(transform.position))current=null;
            if (current is ArmoryBook book) book.Browse(Input.mouseScrollDelta.y);
            if (current != null && Input.GetKeyDown(key))
                if(!CoopSession.Intercept(current))current.Interact(transform);
        }

    }
}
