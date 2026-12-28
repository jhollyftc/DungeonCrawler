using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Registered loops and pooled voices follow the listener. Short impacts
    // sample the same propagation model once at their contact point.
    public static class AudioOcclusion
    {
        /// <summary>
        /// A source counts as positional (and therefore occludable) above this blend. Below it
        /// the sound is in your head or in your hands, and muffling it as you stand behind a
        /// wall would be muffling YOU.
        /// </summary>
        public const float PositionalBlend = 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => manager = null;

        static AudioOcclusionManager manager;

        public static AudioOcclusionManager Manager
        {
            get
            {
                if (manager == null) manager = Object.FindFirstObjectByType<AudioOcclusionManager>();
                if (manager == null)
                {
                    // Auto-install, same as OneShotAudioPool: nothing should have to remember
                    // to place this, and a scene-authored one wins if there is one to tune.
                    var go = new GameObject("AudioOcclusion");
                    Object.DontDestroyOnLoad(go);
                    manager = go.AddComponent<AudioOcclusionManager>();
                }
                return manager;
            }
        }

        /// <summary>
        /// How blocked `worldPos` is from the listener, 0 (clear) to 1 (fully blocked).
        /// Callers that need this every frame should register instead.
        /// </summary>
        public static float Sample(Vector3 worldPos) => Manager.SampleAt(worldPos);

        /// <summary>
        /// Play a one-shot with occlusion applied. Returns immediately if there is no clip.
        ///
        /// The volume ARGUMENT is scaled and the source's lowpass is set for this shot, so
        /// nothing here writes `source.volume` and no ownership is taken. `at` is where the
        /// sound happens, which for a source that follows a moving object is its own position
        /// but for an impact is the contact point.
        /// </summary>
        public static void PlayOneShot(AudioSource source, AudioClip clip, float volume, Vector3 at)
        {
            if (source == null || clip == null) return;

            var m = Manager;
            if (!m.occlude || source.spatialBlend < PositionalBlend)
            {
                m.ApplyLowpass(source,0);
                source.PlayOneShot(clip, volume);
                return;
            }

            float o = m.SampleAt(at);
            m.ApplyLowpass(source, o);
            source.PlayOneShot(clip, volume * m.VolumeScale(o));
        }

        /// <summary>Overload for a source that IS at the sound's position.</summary>
        public static void PlayOneShot(AudioSource source, AudioClip clip, float volume) =>
            PlayOneShot(source, clip, volume, source != null ? source.transform.position : Vector3.zero);

        /// <summary>
        /// Register a LOOPING source. From here on this owns its volume, flickering it around
        /// `baseVolume` as occlusion changes — the same "one owner per property" contract
        /// TorchFlicker has with Light.intensity, and for the same reason.
        /// </summary>
        public static void Register(AudioSource source, float baseVolume) =>
            Manager.Register(source, baseVolume, true);

        /// <summary>
        /// Register a loop for MUFFLING ONLY, leaving its volume to whoever already drives it.
        ///
        /// For sources whose `volume` is their own state — PhysicsDoorAudio and HangingCageAudio
        /// MoveTowards on it each frame and then read it back to decide whether to play at all —
        /// so a second writer would not merely fight them, it would corrupt the accumulator and
        /// the play/stop threshold with it.
        ///
        /// Muffling alone is a perfectly good result here, and arguably the better half: losing
        /// the highs is what reads as BLOCKED, where attenuation alone just reads as further
        /// away.
        /// </summary>
        public static void RegisterFilterOnly(AudioSource source) =>
            Manager.Register(source, 0f, false);

        /// <summary>Change the volume a registered loop is scaled FROM.</summary>
        public static void SetBaseVolume(AudioSource source, float baseVolume) =>
            Manager.SetBaseVolume(source, baseVolume);

        public static void Unregister(AudioSource source)
        {
            if (manager != null) manager.Unregister(source);
        }
    }

    /// <summary>
    /// Authorable occlusion tuning. Lives on DungeonVisualizer beside FogSettings and
    /// TorchSettings and is pushed into the runtime manager at generation — the manager
    /// auto-installs on first use and so cannot be configured in the inspector before play,
    /// which is exactly the gap this closes.
    /// </summary>
    [System.Serializable]
    public class OcclusionSettings
    {
        [Tooltip("Master switch. Off = every source plays unoccluded.")]
        public bool occlude = true;

        [Tooltip("What blocks sound. MUST exclude the NPC layer — a goblin standing between you and a torch is not a wall, and a crowd walking through the line would make every sound behind it flutter. Exclude Viewmodel too. Same rule as FootstepSurface.probeMask and NpcFootIK.groundMask.")]
        public LayerMask blockerMask = ~0;

        [Tooltip("Volume multiplier at FULL occlusion. Not 0 on purpose: a sound that vanishes behind a wall reads as the game switching it off, and it removes the cue that something is happening nearby.")]
        [Range(0f, 1f)] public float occludedVolume = 0.4f;

        [Tooltip("Lowpass cutoff (Hz) at full occlusion. THIS is what reads as 'through a wall' — attenuation alone just sounds further away, losing the highs sounds BLOCKED. 700-1200 is stone. Tune this before touching the volume.")]
        public float occludedCutoff = 900f;

        [Tooltip("Metres of the path next to the SOURCE that are ignored, so a sound emitted from a surface - an impact at its contact point, a torch 0.3m off a wall - is not occluded by that surface. 0.5-1.0.")]
        public float sourceSkin = 0.75f;

        [Tooltip("Seconds for a registered LOOP to ease between states. Stops a body crossing the line of sight making a door creak stutter. One-shots ignore it — they resolve once, when they play.")]
        public float smoothing = 0.25f;

        [Tooltip("Registered loops re-tested per frame, round-robin. Silent sources are skipped, so this only has to keep up with the ones actually sounding.")]
        public int checksPerFrame = 4;

        public void ApplyTo(AudioOcclusionManager m)
        {
            if (m == null) return;
            m.occlude = occlude;
            m.blockerMask = blockerMask;
            m.occludedVolume = occludedVolume;
            m.occludedCutoff = occludedCutoff;
            m.sourceSkin = sourceSkin;
            m.smoothing = smoothing;
            m.checksPerFrame = checksPerFrame;
        }
    }

    /// <summary>
    /// The registry and the raycast budget behind <see cref="AudioOcclusion"/>. A MANAGER
    /// rather than a component per source, matching TorchCullingManager: a shared round-robin
    /// keeps the per-frame cost flat regardless of how many sources exist, where per-source
    /// Update methods would scale with them.
    /// </summary>
    [DisallowMultipleComponent]
    public partial class AudioOcclusionManager : MonoBehaviour
    {
        [Tooltip("Master switch. Off = every source plays unoccluded, and registered loops are restored to their base volume.")]
        public bool occlude = true;

        [Tooltip("What blocks sound. Should be the world's solid geometry and NOT the NPC layer — a goblin standing between you and a torch is not a wall, and a crowd would make every sound behind it flutter. Also exclude Viewmodel and triggers.")]
        public LayerMask blockerMask = ~0;

        [Tooltip("Volume multiplier at FULL occlusion. Not 0: a sound you cannot hear at all through a wall reads as the game switching it off, and it removes the directional cue that tells you something is happening nearby. 0.3-0.5 keeps presence while making the wall obvious.")]
        [Range(0f, 1f)] public float occludedVolume = 0.4f;

        [Tooltip("Lowpass cutoff (Hz) when clear. 22000 is effectively no filtering.")]
        public float clearCutoff = 22000f;
        [Tooltip("Lowpass cutoff (Hz) at full occlusion. THIS is what actually reads as 'through a wall' — attenuation alone just sounds further away, while losing the highs sounds BLOCKED. 700-1200 is a stone wall.")]
        public float occludedCutoff = 900f;

        [Tooltip("Metres of the path NEXT TO THE SOURCE that are ignored. Sound is emitted from surfaces constantly here - an impact plays AT its contact point, and a wall torch sits only 0.3m off a wall the greybox collider may be inset in front of - so a ray run all the way to the source hits the geometry the sound is coming off and reads as fully blocked. 0.5-1.0; walls are a 3m cell thick, so nothing legitimate hides inside it.")]
        public float sourceSkin = 0.75f;

        [Tooltip("Seconds for a registered LOOP to ease between occlusion states. Stops a body crossing the line of sight from making a door creak stutter. One-shots ignore this — they resolve once, at the instant they play.")]
        public float smoothing = 0.25f;

        [Tooltip("Registered loops re-tested per frame, round-robin. Torches and doors do not move, so this only has to keep up with the LISTENER walking.")]
        public int checksPerFrame = 4;

        class Entry
        {
            public AudioSource src;
            public bool detached;
            public Vector3 origin, bearing;
            public float baseVolume;
            public bool ownsVolume;
            public float current;      // smoothed occlusion 0..1
            public float target;
        }

        readonly List<Entry> entries = new List<Entry>();
        readonly Dictionary<AudioSource, Entry> bySource = new Dictionary<AudioSource, Entry>();
        int cursor;

        // Extra transmission loss for the low frequencies that survive filtering.
        public float VolumeScale(float occlusion) =>
            Mathf.Lerp(1f, occludedVolume, occlusion) * (1f - .43f*occlusion*occlusion);

        public void ApplyLowpass(AudioSource src, float occlusion)
        {
            if (src == null) return;


            // Add the filter LAZILY, and only once a source is actually occluded. Most sources
            // never are, and an AudioLowPassFilter on every one is DSP paid for nothing.
            var lp = src.GetComponent<AudioLowPassFilter>();
            if (lp == null)
            {
                if (occlusion <= 0.001f) return;      // nothing to do, don't add the component
                lp = src.gameObject.AddComponent<AudioLowPassFilter>();
            }
            lp.cutoffFrequency = clearCutoff * Mathf.Pow(occludedCutoff / clearCutoff, occlusion);
        }

        public void Register(AudioSource src, float baseVolume, bool ownsVolume)
        {
            if (src == null || bySource.ContainsKey(src)) return;
            var e = new Entry { src = src, baseVolume = baseVolume, ownsVolume = ownsVolume, current = 0f, target = 0f };
            entries.Add(e);
            bySource[src] = e;
        }

        public void SetBaseVolume(AudioSource src, float baseVolume)
        {
            if (src != null && bySource.TryGetValue(src, out var e)) e.baseVolume = baseVolume;
        }

        /// <summary>
        /// Hand a registered voice a fresh sound: set what it should be scaled from, and SNAP
        /// its occlusion rather than easing.
        ///
        /// SNAPPING IS THE POINT. A pooled voice carries the smoothed state of whatever it
        /// played last, so a drip starting in the open would audibly un-muffle over the
        /// smoothing window because the previous user of that voice was behind a wall. Easing
        /// is right for a CONTINUING sound whose occlusion changes; it is wrong for a NEW one,
        /// which should simply start correct.
        /// </summary>
        public void BeginDetached(AudioSource src, float gain, Vector3 point)
        {
            Vector3 bearing=point;
            float loss=src.spatialBlend>=AudioOcclusion.PositionalBlend ? Trace(point,out bearing) : 0;
            Begin(src,gain,loss);
            if (!bySource.TryGetValue(src,out var e)) return;
            e.detached=true;
            e.origin=point;
            e.bearing=src.transform.position=bearing;
        }

        public void Begin(AudioSource src, float baseVolume, float occlusion)
        {
            if (src == null || !bySource.TryGetValue(src, out var e)) return;
            e.detached = false;
            e.baseVolume = baseVolume;
            e.current = occlusion;
            e.target = occlusion;
            if (e.ownsVolume) src.volume = baseVolume * VolumeScale(occlusion);
            ApplyLowpass(src, occlusion);
        }

        public void Unregister(AudioSource src)
        {
            if (src == null || !bySource.TryGetValue(src, out var e)) return;
            bySource.Remove(src);
            entries.Remove(e);
        }

        void Update()
        {
            if (entries.Count == 0) return;

            // Round-robin a slice, so cost is flat in the number of registered loops.
            if (occlude)
            {
                int remaining=checksPerFrame;
                for(int i=0;i<entries.Count && remaining>0;i++)
                {
                    cursor=(cursor+1)%entries.Count;
                    var e=entries[cursor];
                    if (!e.src || !e.src.isPlaying) continue;
                    if (e.src.spatialBlend<AudioOcclusion.PositionalBlend)
                    {
                        e.target=0;
                        if(e.detached)e.bearing=e.origin;
                        continue;
                    }
                    remaining--;
                    e.target=Trace(e.detached ? e.origin : e.src.transform.position,out e.bearing);
                }
            }

            float step = smoothing > 0.0001f ? Time.deltaTime / smoothing : 1f;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.src == null)    // the dungeon regenerated out from under it
                {
                    if (!ReferenceEquals(e.src,null)) bySource.Remove(e.src);
                    entries.RemoveAt(i);
                    continue;
                }

                if(e.detached && e.src.isPlaying)
                {
                    var t=e.src.transform;
                    t.position=Vector3.Lerp(t.position,occlude ? e.bearing : e.origin,Mathf.Clamp01(step*2));
                }
                float want = occlude ? e.target : 0f;
                bool changed = e.current != want;
                e.current = Mathf.MoveTowards(e.current, want, step);
                if (e.ownsVolume) e.src.volume = e.baseVolume * VolumeScale(e.current);
                if (changed) ApplyLowpass(e.src, e.current);
            }
        }
    }
}
