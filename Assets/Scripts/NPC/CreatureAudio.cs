using UnityEngine;
using UnityEngine.Audio;

namespace DungeonGen
{
    [DisallowMultipleComponent, RequireComponent(typeof(Health))]
    public sealed class CreatureAudio : MonoBehaviour
    {
        public AudioMixerGroup voiceBus, combatBus, stepBus;
        public AudioClip[] idle, alert, taunt, attack, hurt, stagger, death, steps, hook, slam, stomp, fall;
        [Range(0,1)] public float voiceLevel = .58f, stepLevel = .31f, contactLevel = .8f;
        public AudioClip[] lunge, lash, swing;
        public AudioClip[] heave;
        public AudioClip stoneBreak;
        public SurfaceLibrary surfaces;
        Health health;
        NpcLocomotion movement;
        NpcPerception senses;
        NpcCombatAudio existing;
        MeleeAttack melee;
        SlimeCombat slime;
        OgreBodyLanguage ogre;
        NpcBrain brain;
        KoboldBodyLanguage kobold;
        Poise poise;
        AudioSource voice;
        System.Random random;
        float nextIdle, nextAlert, nextTaunt, nextHurt, nextStep;
        AudioClip previous, lastStep;
        bool attacking;

        void Awake()
        {
            random = new System.Random(GetEntityId().GetHashCode());
            health = GetComponent<Health>();
            movement = GetComponent<NpcLocomotion>();
            senses = GetComponent<NpcPerception>();
            existing = GetComponent<NpcCombatAudio>();
            melee = GetComponent<MeleeAttack>();
            slime = GetComponent<SlimeCombat>();
            ogre = GetComponent<OgreBodyLanguage>();
            brain = GetComponent<NpcBrain>();
            kobold = GetComponent<KoboldBodyLanguage>();
            poise = GetComponent<Poise>();
        }

        void OnEnable()
        {
            nextIdle = Time.time + random.Next(5, 20);
            nextTaunt = Time.time + random.Next(6, 13);
            if (senses) senses.OnSpotted += Spotted;
            if (poise) poise.OnPoiseBreak += Stagger;
            if (kobold) kobold.SoundCue += KoboldCue;
            else if (melee) melee.OnSwingStart += Attack;
            if (slime) slime.Connected += SlimeContact;
            if (ogre) ogre.Contact += Contact;
            health.OnDamaged += Hurt;
            health.OnDied += Death;
        }

        void OnDisable()
        {
            if (senses) senses.OnSpotted -= Spotted;
            if (poise) poise.OnPoiseBreak -= Stagger;
            if (kobold) kobold.SoundCue -= KoboldCue;
            else if (melee) melee.OnSwingStart -= Attack;
            if (slime) slime.Connected -= SlimeContact;
            if (ogre) ogre.Contact -= Contact;
            health.OnDamaged -= Hurt;
            health.OnDied -= Death;
            if (voice && !existing) voice.Stop();
            CancelInvoke();
        }

        AudioClip Pick(AudioClip[] clips, AudioClip last)
        {
            if (clips == null || clips.Length == 0) return null;
            int i = random.Next(clips.Length);
            if (clips[i] == last && clips.Length > 1) i = (i + 1) % clips.Length;
            return clips[i];
        }

        void Speak(AudioClip[] bank, float gain, bool interrupt = false)
        {
            if (AudioCull.TooFar(transform, 19)) return;
            var clip = Pick(bank, previous);
            if (!clip) return;
            if (!voice)
            {
                if (existing) voice = existing.Source;
                else
                {
                    voice = gameObject.AddComponent<AudioSource>();
                    voice.playOnAwake = false;
                    voice.priority = AudioPriority.NpcVoice;
                    voice.dopplerLevel = 0;
                    AudioSpatial.Default.ApplyTo(voice);
                    AudioBus.Route(voice, voiceBus);
                }
            }
            if (!voice || (voice.isPlaying && !interrupt)) return;
            if (existing && !interrupt && !existing.ReserveCall(clip)) return;
            if (interrupt) voice.Stop();
            previous = clip;
            voice.pitch = .96f + .08f * (float)random.NextDouble();
            if(ogre && ogre.cavernTroll) voice.pitch*=.94f;
            AudioOcclusion.PlayOneShot(voice, clip, gain * voiceLevel);
        }

        void Spotted(Transform target)
        {
            if (health.IsDead || (brain && brain.Disarmed) || Time.time < nextAlert) return;
            nextAlert = Time.time + 14;
            nextTaunt = Time.time + random.Next(7, 15);
            Speak(alert, .9f);
        }

        void Attack()
        {
            if (!existing && !health.IsDead && !(ogre && ogre.cavernTroll)) Speak(attack, 1, true);
        }

        internal void TrollEffort(bool throwing)
        {
            if (isActiveAndEnabled && !health.IsDead) Speak(throwing ? heave : attack, 1, true);
        }

        void Hurt(DamageInfo hit)
        {
            if (existing || health.Current <= 0 || hit.amount <= 0 || Time.time < nextHurt) return;
            nextHurt = Time.time + .55f;
            Speak(hurt, .84f, true);
        }

        void Stagger(DamageInfo hit)
        {
            if (health.IsDead) return;
            nextHurt = Time.time + .75f;
            Speak(stagger, 1, true);
        }

        void Death(DamageInfo hit)
        {
            if (existing) return;
            if (voice) voice.Stop();
            Emit(death, voiceBus, voiceLevel);
        }

        internal void Fall() => Emit(fall, combatBus, contactLevel);
        internal void Swing() => Emit(swing, combatBus, contactLevel);

        internal void Step()
        {
            if (!isActiveAndEnabled || health.IsDead || Time.time < nextStep ||
                (slime && slime.Active) || !movement || movement.CurrentSpeed < .05f) return;
            nextStep = Time.time + (kobold ? .34f : .16f);
            Emit(steps, stepBus, kobold ? stepLevel * .73f : stepLevel);
        }

        void KoboldCue(KoboldBodyLanguage.Sound cue)
        {
            switch (cue)
            {
                case KoboldBodyLanguage.Sound.Step: Step(); break;
                case KoboldBodyLanguage.Sound.Exertion: Attack(); break;
                case KoboldBodyLanguage.Sound.Swipe: Swing(); break;
                case KoboldBodyLanguage.Sound.Bite: Emit(lunge, combatBus, contactLevel); break;
                case KoboldBodyLanguage.Sound.Evade: Emit(stomp, stepBus, stepLevel); break;
                case KoboldBodyLanguage.Sound.Land: Emit(stomp, stepBus, stepLevel * 1.55f); break;
                case KoboldBodyLanguage.Sound.Fall: Fall(); break;
            }
        }

        void SlimeContact(SlimeCombat.Move move, Vector3 point, Mitigation result)
        {
            if (result.overrideSurface && surfaces)
                SurfaceImpact.Spawn(surfaces, result.surface, point, transform.forward,
                    outcome: result.outcome, victim: slime.Victim);
            else
                Emit(move == SlimeCombat.Move.Slam ? slam :
                    move == SlimeCombat.Move.Lash ? lash : lunge, combatBus, contactLevel);
        }
        void Contact(OgreBodyLanguage.Attack move) =>
            Emit(move == OgreBodyLanguage.Attack.Slam ? slam :
                move == OgreBodyLanguage.Attack.Stomp ? stomp : hook, combatBus, contactLevel);

        void Emit(AudioClip[] bank, AudioMixerGroup group, float level)
        {
            if (AudioCull.TooFar(transform, 15)) return;
            var clip = Pick(bank, lastStep);
            if (!clip) return;
            if (bank == steps) lastStep = clip;
            float pitch=.95f + .1f * (float)random.NextDouble();
            if(ogre && ogre.cavernTroll) pitch*=bank==death ? .93f : .96f;
            OneShotAudioPool.Play(clip, transform.position, level, pitch, group, AudioSpatial.Default);
        }

        void Update()
        {
            if (health.IsDead || (brain && brain.Disarmed)) return;
            if (slime)
            {
                if (slime.Active && !attacking) Attack();
                attacking = slime.Active;
            }
            float speed = movement ? movement.CurrentSpeed : 0;
            if (ogre && ogre.cavernTroll && (ogre.Attacking || ogre.Moving>.25f)) return;
            if (attacking || (melee && melee.PoseDriven && !(ogre && ogre.cavernTroll)) || speed > .3f) return;
            if (senses && senses.SeesTarget)
            {
                if (Time.time < nextTaunt) return;
                nextTaunt = Time.time + random.Next(13, 25);
                Speak(taunt, .75f);
            }
            else if (Time.time >= nextIdle)
            {
                nextIdle = Time.time + random.Next(17, 36);
                if (!AudioCull.TooFar(transform, 8)) Speak(idle, .43f);
            }
        }
    }
}
