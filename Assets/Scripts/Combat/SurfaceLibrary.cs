using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// The one place that says what each SurfaceType looks and sounds like when
    /// struck — the "surface material" table (flesh: wet slash + blood; stone:
    /// spark + clang; wood: crack + debris). Every attacker (melee, thrown props,
    /// future arrows) reads from a shared instance via SurfaceImpact, so impacts
    /// stay consistent and there's a single asset to author.
    ///
    /// A ScriptableObject, matching the project's authoring convention (RoomStyle,
    /// DepthProfile). Room to grow per entry: decals, per-surface hitstop scale,
    /// damage multiplier, weapon recoil — the doc's #7 fields — as later phases need.
    /// </summary>
    [CreateAssetMenu(fileName = "SurfaceLibrary", menuName = "Dungeon/Surface Library")]
    public class SurfaceLibrary : ScriptableObject
    {
        [Tooltip("Mixer group for POSITIONED impact one-shots — the hits with no AudioSource of their own (a sword striking a wall, debris from a shattered crate). Route to SFX/Physics.\n\nIt lives here rather than on each hit source because those callers have no source to carry a group on; the library is the one thing every impact already goes through. Hits that DO pass an sfxSource keep that source's own routing.\n\nEmpty = straight to Master, i.e. today's behaviour.")]
        public UnityEngine.Audio.AudioMixerGroup impactMixerGroup;

        [Header("Flesh impact variations")]
        public AudioClip[] cuts, heavyCuts, punctures, finishers;
        [Range(0, 1.5f)] public float fleshGain = 1f;
        [Min(0)] public float heavyCutDamage = 14f;

        [Header("Guard impacts")]
        public UnityEngine.Audio.AudioMixerGroup guardMixerGroup;
        public AudioClip[] blockClips, parryClips, breakClips;
        [Range(0, 1)] public float blockVolume = .55f, parryVolume = .68f;

        [Tooltip("3D falloff for those positional impact one-shots. Separate from the ambient one-shot settings on AudioProfile because a sword on stone and a drip in a cistern have no reason to share a curve — the pool used to hardcode one set of values for both.\n\nImpacts generally want to carry further than ambience: a crate shattering across the room is information you want.")]
        public AudioSpatial impactSpatial = new AudioSpatial
        {
            spatialBlend = 1f,
            minDistance = 3f,
            maxDistance = 25f,
            rolloff = AudioRolloffMode.Logarithmic,
            spread = 20f,
        };

        [Serializable]
        public class Entry
        {
            public SurfaceType surface;
            [Tooltip("Spawned at the hit point in WORLD space. A VFX-Graph/particle burst — sparks, blood, wood chips.")]
            public GameObject vfx;
            [Tooltip("Auto-destroy the spawned VFX after this many seconds. 0 = self-terminating VFX cleans up itself.")]
            public float vfxLifetime = 2f;
            [Tooltip("Impact sounds for this surface. Several = free variation.")]
            public AudioClip[] sfx;
            [Range(0f, 1f)] public float volume = 0.9f;
            public Vector2 pitchRange = new Vector2(0.92f, 1.08f);

            [Header("Footsteps")]
            [Tooltip("Walked-on sounds for this surface. Sits here rather than in a separate asset so ONE entry answers what a material does when struck AND when walked on — a wooden bridge cannot then chip like wood but thud like stone.\n\nEmpty = the footstep component falls back to its own authored clips, so leaving this unfilled changes nothing.")]
            public AudioClip[] footsteps;
            [Tooltip("Volume for this surface's footsteps, independent of the impact volume above — a sword striking stone and a boot on stone are not the same loudness.")]
            [Range(0f, 1f)] public float footstepVolume = 0.8f;
            [Tooltip("Random pitch spread per step. Same purpose as the impact jitter: a repeated clip must not sound stamped.")]
            public Vector2 footstepPitchRange = new Vector2(0.92f, 1.08f);
        }

        [Tooltip("One entry per surface. A surface with no entry uses Default Entry.")]
        public List<Entry> entries = new List<Entry>();
        [Tooltip("Fallback for a surface not listed above (e.g. a generic dust puff for stone).")]
        public Entry defaultEntry;

        public Entry For(SurfaceType surface)
        {
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].surface == surface) return entries[i];
            return defaultEntry;
        }
    }
}
