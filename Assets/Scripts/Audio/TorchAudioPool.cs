using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace DungeonGen
{
    /// <summary>
    /// Authoring for the per-torch crackle. Lives on TorchSettings and is copied onto the
    /// runtime pool, the same way TorchCullingManager's dials are.
    /// </summary>
    [System.Serializable]
    public class TorchAudioSettings
    {
        [Tooltip("Looping fire crackle. Several = the torches in one corridor don't sound cloned. Empty disables the whole system.")]
        public AudioClip[] loopClips;

        [Tooltip("Mixer group. Ambient/Proximity is the right home: a torch is a continuously-present POSITIONAL part of the room, not a physics impact and not a flat bed.")]
        public AudioMixerGroup mixerGroup;

        [Tooltip("One voice plays the nearest unobstructed flame. A second allows crossfading.")]
        [Range(1, 2)] public int voices = 2;
        [Tooltip("Fade out quiet tails of the distance curve below this fraction of full volume.")]
        [Range(0f, .5f)] public float minimumGain = .08f;

        [Tooltip("Maximum hearing range in metres. Minimum gain can shorten this range further.")]
        public float maxDistance = 9f;
        [Tooltip("Full volume within this radius (m). IGNORED when a custom rolloff curve is used — Unity's custom curve spans 0..maxDistance on its own, so shape the flat near-field into the curve instead.")]
        public float minDistance = 1.5f;

        [Tooltip("Use the authored rolloff curve below instead of Unity's built-in linear falloff.")]
        public bool customRolloff = false;

        [Tooltip("Volume against distance: x = distance / maxDistance (so x=1 IS maxDistance), y = volume multiplier. The flat section at the left is the near field — widen it to keep a torch at full volume as you walk right past it, then let it fall away.\n\nIT MUST REACH 0 AT x=1. A voice is reassigned to a nearer torch at exactly that range, and the switch is inaudible ONLY because the source is silent there. A curve ending above zero puts a click on every steal, which will read as a bad loop point rather than a rolloff setting. Warned once at startup if it doesn't.")]
        public AnimationCurve rolloff = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f));
        [Range(0f, 1f)] public float volume = 0.5f;
        [Tooltip("Stereo spread. A little stops a torch collapsing to a hard point as you brush past it.")]
        [Range(0f, 180f)] public float spread = 35f;

        [Tooltip("Random pitch per voice, so two torches near each other don't comb-filter into a phasing whine.")]
        public Vector2 pitchRange = new Vector2(0.92f, 1.08f);

        [Tooltip("Seconds between reassignment passes. This does not need to be fast — torches don't move, and only the LISTENER's travel changes the answer.")]
        public float reassignInterval = 0.25f;

        [Tooltip("A nearer torch must beat the one holding a voice by this many metres before it steals it.\n\nWITHOUT THIS THE POOL FLAPS. Two torches at near-equal distance swap rank on the smallest movement, and a looping source jumping between them stutters audibly — the same oscillation NpcBrain's approachHysteresis and investigateRadius exist to stop. Shadow casters need no equivalent because a shadow popping between two distant torches is invisible; audio is not.")]
        public float stealMargin = 2f;
    }

    /// <summary>
    /// Per-torch fire crackle, from a POOL of voices reassigned to whichever torches are
    /// nearest — never one AudioSource per torch.
    ///
    /// WHY POOLED. A looping source holds its voice for as long as it plays, unlike a
    /// one-shot that frees its slot when the clip ends. A dungeon carries dozens to hundreds
    /// of torches, so a source per torch is 100+ permanent voices against a real budget of
    /// 32 — the same shape as the phantom `playOnAwake` voices (§10b), except these ones
    /// actually mix, so it would be worse. The pool bounds the cost by what can be PERCEIVED
    /// rather than by what exists, exactly as maxShadowCasters does for shadow-casting lights.
    ///
    /// WHY POSITIONAL AND NOT AN AMBIENT BED. A bed cannot pan. Walking a corridor past a
    /// sconce and hearing it swing across you and fall behind is the entire effect, and it is
    /// corridors — where torches are sparse enough to locate individually — that sell it.
    ///
    /// ONE CHILD GAMEOBJECT PER VOICE, because an AudioSource is positioned by its transform;
    /// a shared object cannot place several sounds. Same reason OneShotAudioPool is built that
    /// way.
    /// </summary>
    [DisallowMultipleComponent]
    public class TorchAudioPool : MonoBehaviour
    {
        public TorchAudioSettings settings = new TorchAudioSettings();

        readonly List<Vector3> torches = new List<Vector3>();

        readonly List<Behaviour> flames = new List<Behaviour>();
        int nearest = -1;

        class Voice
        {
            public AudioSource src;
            public int torch = -1;      // index into `torches`, -1 = idle
            public float gain;
        }
        readonly List<Voice> voices = new List<Voice>();
        float timer;

        /// <summary>
        /// Called by TorchPlacer per torch. Positions are STATIC and cached — a torch never
        /// moves, so only the listener's travel changes which are nearest.
        /// </summary>
        public void Register(Vector3 worldPos, Behaviour flame)
        {
            torches.Add(worldPos);
            flames.Add(flame);
        }

        void Start()
        {
            if (settings.loopClips == null || settings.loopClips.Length == 0 || torches.Count == 0)
            {
                enabled = false;
                return;
            }

            int n = Mathf.Min(Mathf.Clamp(settings.voices, 1, 2), torches.Count);
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject($"TorchVoice{i}");
                go.transform.SetParent(transform, false);

                var src = go.AddComponent<AudioSource>();
                src.clip = settings.loopClips[Random.Range(0, settings.loopClips.Length)];
                src.loop = true;
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.minDistance = settings.minDistance;
                src.maxDistance = settings.maxDistance;
                if (settings.customRolloff && settings.rolloff != null && settings.rolloff.length > 0)
                {
                    src.rolloffMode = AudioRolloffMode.Custom;
                    // AFTER maxDistance: the curve's x axis is normalized against it, so
                    // setting the curve first would bake in the wrong range.
                    src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, settings.rolloff);
                }
                else
                {
                    src.rolloffMode = AudioRolloffMode.Linear;
                }
                src.spread = settings.spread;
                src.volume = 0f;
                src.dopplerLevel = 0f;
                src.pitch = Random.Range(settings.pitchRange.x, settings.pitchRange.y);
                src.priority = AudioPriority.AmbientPoint;
                AudioBus.Assign(src, settings.mixerGroup);

                // This pool fades blocked flames to silence itself.
                voices.Add(new Voice { src = src });
            }
        }

        void Update()
        {
            var listener = AudioCull.Listener;
            timer -= Time.deltaTime;
            if (!listener) nearest = -1;
            else if (timer <= 0f || (nearest >= 0 && (!flames[nearest] ||
                !flames[nearest].isActiveAndEnabled || !AudioOcclusion.Manager.Direct(torches[nearest]))))
            {
                timer = Mathf.Max(0f, settings.reassignInterval);
                nearest = FindNearest(listener.transform.position);
            }

            Voice idle = null;
            bool playing = false;
            foreach (var v in voices)
            {
                if (v.torch >= 0)
                {
                    bool selected = v.torch == nearest;
                    playing |= selected;
                    v.gain = Mathf.MoveTowards(v.gain, selected ? 1f : 0f, Time.deltaTime / (selected ? .16f : .08f));
                    v.src.volume = settings.volume * v.gain;
                    if (!selected && v.gain <= 0f)
                    {
                        v.src.Stop();
                        v.torch = -1;
                    }
                }
                if (v.torch < 0) idle = v;
            }
            if (nearest < 0 || playing || idle == null) return;
            idle.torch = nearest;
            idle.src.transform.position = torches[nearest];
            idle.src.time = Random.Range(0f, Mathf.Max(.01f, idle.src.clip.length - .01f));
            idle.src.Play();
        }

        int FindNearest(Vector3 ear)
        {
            float range = settings.maxDistance;
            float best = range;
            int winner = -1;
            for (int i = 0; i < torches.Count; i++)
            {
                float sqr = (torches[i] - ear).sqrMagnitude;
                if (sqr >= range * range || !flames[i] || !flames[i].isActiveAndEnabled) continue;
                float distance = Mathf.Sqrt(sqr);
                float gain = settings.customRolloff && settings.rolloff != null && settings.rolloff.length > 0
                    ? settings.rolloff.Evaluate(distance / range)
                    : Mathf.InverseLerp(range, settings.minDistance, distance);
                if (gain < settings.minimumGain) continue;

                // Retain a small bias for the current flame, even on legacy
                // scenes with a steal margin intended for five simultaneous loops.
                float score = i == nearest ? distance - Mathf.Min(settings.stealMargin, .4f) : distance;
                if (score >= best || !AudioOcclusion.Manager.Direct(torches[i])) continue;
                best = score;
                winner = i;
            }
            return winner;
        }

        void OnDisable()
        {
            nearest = -1;
            timer = 0;
            foreach (var v in voices)
            {
                if (v.src) { v.src.Stop(); v.src.volume = 0f; }
                v.torch = -1;
                v.gain = 0;
            }
        }
    }
}
