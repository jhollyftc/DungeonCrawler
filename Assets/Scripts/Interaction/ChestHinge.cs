using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Simple chest lid.
    /// Assign the lid transform (pivot should be on the hinge).
    /// The lid rotates around a chosen LOCAL axis.
    /// </summary>
    public class ChestHinge : MonoBehaviour, IInteractable
    {
        public enum RotationAxis
        {
            X,
            Y,
            Z
        }

        [Header("Lid")]
        public Transform lid;
        public bool treasure;
        internal bool BehindWaterfall;
        internal bool OutOfReach(Vector3 p)=>BehindWaterfall && (p-transform.position).sqrMagnitude>3.1f*3.1f;
        internal bool Locked { get; private set; }
        internal bool Disguised { get; set; }
        TreasureChest contents;
        bool mimicActive;
        internal bool HasTreasureGlint => contents && !contents.Empty && !isOpen && !mimicActive && currentAngle == 0;

        internal void Stock(TreasureChest loot, bool locked)
        {
            contents = loot;
            Locked = locked;
        }

        internal void Unlock()
        {
            mimicActive = false;
            Locked = false;
            Toggle();
        }
        public RotationAxis rotationAxis = RotationAxis.X;

        [Header("Movement")]
        public float openAngle = -110f;
        public float rotationSpeed = 180f;
        public bool startOpen;

        [Header("Source (auto-added 3D if empty)")]
        [Tooltip("One-shot source. Left empty, a 3D source (linear rolloff, 15m) is added at Awake.")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Mixer group this component's audio routes to. Set it HERE rather than on the AudioSource: the source is created at RUNTIME when the prefab has none, and an Output assigned in the inspector would cover only the authored case. Empty = straight to Master, i.e. today's behaviour.")]
        [SerializeField] private UnityEngine.Audio.AudioMixerGroup mixerGroup;

        [Header("Audio (optional)")]
        public AudioClip openClip;
        public AudioClip closeClip;

        bool isOpen, breached;
        // A reclosed or awakened chest is no longer an undiscovered cache.
        internal bool Unopened => contents && !breached && !startOpen && !contents.Empty;
        float currentAngle;
        float targetAngle;

        Quaternion lidRestRotation;

        internal bool Opened=>isOpen;
        internal bool Breached=>breached;
        internal void RestoreLid(bool locked,bool open,bool visited)
        {
            Locked=locked;
            breached=visited;
            isOpen=open;
            currentAngle=targetAngle=open ? openAngle : 0;
            ApplyRotation();
            if(contents && open)contents.Reveal(true);
        }
        internal bool Stash;
        internal void SetStashOpen(bool value)
        {
            if(Stash && value!=isOpen) Toggle();
        }
        public string Prompt => Stash ? (Campaign.Run.Bound?"Open Sanctuary stash":"Bind at the shrine first") : Locked ? "Pick chest lock · 1 lockpick" :
            isOpen ? "Close" : contents && contents.Empty ? "Open empty chest" : treasure ? "Open chest" : "Open";

        void Awake()
        {
            if (lid == null)
            {
                Debug.LogWarning($"Chest '{name}' has no lid assigned.", this);
                enabled = false;
                return;
            }

            lidRestRotation = lid.localRotation;

            isOpen = startOpen;
            currentAngle = targetAngle = startOpen ? openAngle : 0f;

            ApplyRotation();
        }

        public void Interact(Transform interactor)
        {
            if (Stash)
            {
                if(interactor)interactor.GetComponentInParent<CampaignInventory>()?.Show(this);
                return;
            }
            if (BehindWaterfall && (!interactor || OutOfReach(interactor.position)))return;
            if (Disguised)
            {
                breached = true;
                Disguised = false;
                mimicActive = true;
                CoopSession.Publish(this,2);
                ChestMimic.Wake(this,interactor);
                return;
            }
            if (Locked)
            {
                var belt = interactor.GetComponentInParent<PotionBelt>();
                if (!belt || belt.Lockpicks == 0)
                {
                    PlayerMessage.Show("Locked chest · Requires a lockpick");
                    return;
                }
                Vector3 front = -transform.right;
                PlayerLockpicking.Begin(belt, this, transform.position + front*.323f + Vector3.up*.316f, front);
                return;
            }
            Toggle();
        }

        internal void SyncOpen(float state,Transform opener)
        {
            if(state==2){if(Disguised)Interact(opener);return;}
            Locked=false;
            if(isOpen!=(state==1))Toggle();
        }
        void Toggle()
        {
            breached = true;
            isOpen = !isOpen;
            targetAngle = isOpen ? openAngle : 0f;

            CoopSession.Publish(this,isOpen?1:0);
            if (contents) contents.Reveal(isOpen);
            Play(isOpen ? openClip : closeClip);
        }

        void Update()
        {
            if (Mathf.Approximately(currentAngle, targetAngle))
                return;

            currentAngle = Mathf.MoveTowards(
                currentAngle,
                targetAngle,
                rotationSpeed * (Stash ? Time.unscaledDeltaTime : Time.deltaTime));

            ApplyRotation();
        }

        void ApplyRotation()
        {
            Vector3 axis = rotationAxis switch
            {
                RotationAxis.X => Vector3.right,
                RotationAxis.Y => Vector3.up,
                RotationAxis.Z => Vector3.forward,
                _ => Vector3.right
            };

            lid.localRotation =
                Quaternion.AngleAxis(currentAngle, axis) * lidRestRotation;
        }

        void Play(AudioClip clip)
        {
            if (clip == null)
                return;

            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.spatialBlend = 1f;
                audioSource.maxDistance = 15f;
            }

            if(Stash)audioSource.ignoreListenerPause=true;
            AudioBus.Route(audioSource, mixerGroup);
            audioSource.PlayOneShot(clip);
        }
    }
}
