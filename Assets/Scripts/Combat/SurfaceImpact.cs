using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// The single spawner for a surface impact: instantiate the surface's VFX and
    /// play its SFX at the hit point. Every hit source — melee (MeleeHitEffects),
    /// thrown props, future projectiles — routes through here, so "what an impact
    /// looks/sounds like" is defined once (in SurfaceLibrary) and never duplicated.
    /// </summary>
    public static class SurfaceImpact
    {
        internal static event System.Action<SurfaceType, Vector3, Vector3, DamageOutcome, Health> Contact;
        internal static void GuardFlash(Vector3 p,Vector3 d,DamageOutcome outcome,Health victim)
            =>Contact?.Invoke(SurfaceType.Metal,p,d,outcome,victim);
        internal static event System.Action<Health, DamageInfo> CreatureDamage;
        static AudioClip lastImpact;
        internal static event System.Action<RaycastHit,SurfaceType,Vector3,float,Health> Scenery;

        // Spiders use DungeonRat movement, but their hits, like NPC hits, are
        // drawn by DungeonEffects. Use the same test when skipping the red prefab.
        static bool UsesCreatureVfx(Health target) =>
            target.TryGetComponent<NpcBrain>(out _) || target.TryGetComponent<SpiderHunt>(out _);

        internal static void ReportDamage(Health target, DamageInfo blow)
        {
            if (CreatureDamage != null && blow.amount > 0 && UsesCreatureVfx(target))
                CreatureDamage(target, blow);
        }
        /// <param name="lib">The shared surface table.</param>
        /// <param name="surface">What was struck (Surface.Of(collider)).</param>
        /// <param name="point">World contact point.</param>
        /// <param name="dir">Blow direction; the VFX faces back along it (out of the wound).</param>
        /// <param name="sfxSource">Optional source for PITCHED playback; null = a positioned one-shot at the point.</param>
        /// <param name="playSfx">False = spawn the VFX only (e.g. a thrown prop that already has its own ImpactAudio for sound).</param>
        public static void Spawn(SurfaceLibrary lib, SurfaceType surface, Vector3 point, Vector3 dir,
            AudioSource sfxSource = null, bool playSfx = true, DamageOutcome outcome = DamageOutcome.None,
            Health victim = null, float damage = 0, bool projectile = false, RaycastHit strike = default)
        {
            // The sac emits its own fluid, membrane and wet impact sound.
            if (lib == null || (victim && (victim.TryGetComponent<SpiderEgg>(out _) || victim.TryGetComponent<ShadowSpirit>(out _) || victim.TryGetComponent<AshElemental>(out _)))) return;
            var e = lib.For(surface);
            if (e == null) return;
            bool scenery = Scenery != null && strike.collider && outcome == DamageOutcome.None &&
                (surface == SurfaceType.Stone || surface == SurfaceType.Wood || surface == SurfaceType.Metal);
            if (scenery) Scenery(strike,surface,dir,damage,victim);
            if(victim && (outcome==DamageOutcome.Blocked || outcome==DamageOutcome.Parried) &&
                victim.TryGetComponent<PatrolGuard>(out var guardPose))
                guardPose.Contact(outcome,dir);
            else if (!scenery || surface == SurfaceType.Metal) Contact?.Invoke(surface, point, dir, outcome, victim);

            // A creature's resolved damage supplies its own visuals, including
            // lethal hits. Keep the surface sound and the prefab fallback.
            bool detailed = CreatureDamage != null && victim && UsesCreatureVfx(victim) &&
                            (surface == SurfaceType.Flesh || surface == SurfaceType.Bone);
            bool shieldClash = Contact != null && outcome != DamageOutcome.None;
            if (e.vfx != null && !detailed && !shieldClash && !scenery)
            {
                Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(-dir) : e.vfx.transform.rotation;
                GameObject fx = Object.Instantiate(e.vfx, point, rot);
                if (e.vfxLifetime > 0f) Object.Destroy(fx, e.vfxLifetime);
            }

            if (!playSfx) return;
            // Preserve contact VFX without doubling the player's guard event.
            if ((outcome==DamageOutcome.Blocked || outcome==DamageOutcome.Parried) &&
                victim && victim.TryGetComponent<PlayerMeleeAudio>(out var player) && player.PlayedGuard)return;
            var clips = e.sfx;
            float volume = e.volume;
            var group = lib.impactMixerGroup;
            // Use one mixed impact per hit so multi-target swings don't double
            // the voice count. Keep guard, bone, slime and player cues intact.
            if (surface == SurfaceType.Flesh && outcome == DamageOutcome.None && victim &&
                victim.TryGetComponent<NpcBrain>(out _) && !victim.TryGetComponent<SlimeBodyLanguage>(out _) &&
                !victim.TryGetComponent<SkeletonBodyLanguage>(out _))
            {
                var bank = victim.IsDead ? lib.finishers : projectile ? lib.punctures :
                    damage >= lib.heavyCutDamage ? lib.heavyCuts : lib.cuts;
                if (bank != null && bank.Length > 0)
                {
                    clips = bank;
                    volume *= lib.fleshGain;
                }
            }
            if (outcome == DamageOutcome.Blocked || outcome == DamageOutcome.Parried)
            {
                bool parry = outcome == DamageOutcome.Parried;
                var guard = parry ? lib.parryClips : lib.blockClips;
                if (guard != null && guard.Length > 0) clips = guard;
                volume *= parry ? lib.parryVolume : lib.blockVolume;
                // Keep the contact at the shield and off the physics bus even
                // when the attacker has its own audio source.
                if (lib.guardMixerGroup)
                {
                    group = lib.guardMixerGroup;
                    sfxSource = null;
                }
            }
            if (clips != null && clips.Length > 0)
            {
                int index=clips.Length==1 ? 0 : Random.Range(0,clips.Length);
                if(clips.Length>1 && clips[index]==lastImpact)index=(index+1)%clips.Length;
                AudioClip clip=clips[index];
                lastImpact=clip;
                if (clip == null) return;
                float pitch = Random.Range(e.pitchRange.x, e.pitchRange.y);
                if (clips==lib.heavyCuts || clips==lib.finishers) pitch*=.89f;
                if (clips==lib.cuts) pitch*=.96f;
                if (sfxSource != null)
                {
                    sfxSource.pitch = pitch;
                    AudioOcclusion.PlayOneShot(sfxSource, clip, volume, point);
                }
                else
                {
                    // Was AudioSource.PlayClipAtPoint, which spawns a hidden temporary source
                    // nothing can reach — so those hits bypassed the mixer entirely: no bus,
                    // no volume control, and no DUCKING, despite a surface impact being the
                    // very event the ducking design keys off. The pool is routable, and it
                    // gets pitch variation too, which PlayClipAtPoint could not do.
                    OneShotAudioPool.Play(clip, point, volume, pitch, group, lib.impactSpatial);
                }
            }
        }
    }
}
