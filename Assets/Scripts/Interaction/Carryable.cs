using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Marks a prop as something the player can pick up, carry, and throw.
    ///
    /// Opt-in by design, exactly like PushableProp: a Rigidbody makes a prop
    /// SHOVABLE, but only a Carryable is LIFTABLE. That keeps "what can I take"
    /// an authored decision rather than an accident of which props happened to
    /// get a Rigidbody.
    ///
    /// IMPORTANT — TIER: a carryable prop must be authored as PropTier.FullGameObject.
    /// The instanced tiers bake the MESH into a static matrix in
    /// InstancedDungeonRenderer and only give the prop a collider GameObject, so
    /// picking up a StaticCollider barrel moves the collider while the barrel you
    /// can SEE stays welded to the floor. Carryables are low-count by nature, so
    /// the batching loss is irrelevant.
    ///
    /// Tuning lives HERE, per object, so nothing you do to a barrel can un-tune
    /// the player's carry rig — the same split that keeps PushableProp from
    /// disturbing the doors.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class Carryable : MonoBehaviour, IInteractable
    {
        [Tooltip("Name shown in the interaction prompt (\"[E] Pick up Barrel\").")]
        public string displayName = "Barrel";

        [Tooltip("Metres in front of the eye this object floats while carried. Big objects need more room or they push into the camera's near plane — size this to the prop, which is exactly why it lives on the prop and not on the player.")]
        public float holdDistance = 1.3f;

        [Tooltip("Speed (m/s) this object leaves your hands at. AUTHORED per object rather than derived from mass: mass already decides what a thrown prop does in flight and what it hits like, and deriving launch speed from it as well made heavy props read as BROKEN rather than heavy.")]
        public float throwSpeed = 9f;

        [Tooltip("Spin (rad/s) imparted on release, about the camera's right axis. A barrel tumbling end-over-end reads as THROWN; one that flies dead flat reads as slid.")]
        public float throwSpin = 4f;

        /// <summary>The body the carry rig drives. Cached — carried props are queried every FixedUpdate.</summary>
        public Rigidbody Body { get; private set; }

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            CoopSession.Created(this);
            sleeper = GetComponent<PropPhysicsSleep>();
        }
        PropPhysicsSleep sleeper;

        void Start()
        {
            // Wait for authored PushableProp/grate setup and runtime loot naming.
            if(!Body || TryGetComponent<PropFoley>(out _))return;
            var kind=displayName switch {
                "Sapphire" or "Ruby" or "Emerald" or "Gem"=>PropFoley.Kind.Gem,
                "Spellbook Stand"=>PropFoley.Kind.Tome,
                "Shield"=>PropFoley.Kind.Shield,
                "Skull"=>PropFoley.Kind.Bone,
                _=>PropFoley.Kind.Furniture
            };
            PropFoley.Attach(Body,kind);
        }

        internal bool Jewel=>displayName=="Sapphire";
        public string Prompt => Jewel ? "Take sapphire   ·   Alchemy" : $"Pick up {displayName}";

        public void Interact(Transform interactor)
        {
            if (interactor == null) return;

            // Picking a prop up hands it to physics, same as pushing it. The carry rig drives
            // a DYNAMIC body deliberately (§10 — a kinematic carry would walk props through
            // walls), so a still-sleeping prop must wake before the rig takes hold of it.
            if(Jewel)
            {
                var bag=interactor.GetComponentInParent<CampaignInventory>();
                if(!bag || !FieldMaterials.Outside){PlayerMessage.Show("Collectible during an expedition");return;}
                if(gameObject.activeSelf && bag.Gather(new[]{new Portion(Ingredient.Sapphire)}))
                {
                    gameObject.SetActive(false);
                    Destroy(gameObject);
                }
                return;
            }
            if (sleeper != null) sleeper.Wake();

            // The interactor component may live on the player root OR on the eye,
            // depending on how the prefab is rigged, so look both up and out.
            PlayerCarry carry = interactor.GetComponentInParent<PlayerCarry>();
            if (carry == null) carry = interactor.root.GetComponentInChildren<PlayerCarry>();
            if (carry == null) return;

            carry.TryPickUp(this);
        }
    }
}
