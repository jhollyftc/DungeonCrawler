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
        public AudioClip[] heave, armedSteps;
        public AudioClip[] fractures;
        public AudioClip stoneBreak, stoneImpact;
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
        AudioClip previous, lastStep, lastSwing, lastContact;
        bool attacking;
        bool goblin, hadSight;
        float spotAt, searchAt, heardAt;
        GoblinVoice Voice => existing ? existing.Goblin : null;

        void Awake()
        {
            random = new System.Random(GetEntityId().GetHashCode());
            health = GetComponent<Health>();
            movement = GetComponent<NpcLocomotion>();
            senses = GetComponent<NpcPerception>();
            existing = GetComponent<NpcCombatAudio>();
            goblin=TryGetComponent<GoblinBodyLanguage>(out _);
            melee = GetComponent<MeleeAttack>();
            // Share the same foot-plant timing, with loose armour in the armed takes.
            if (armedSteps != null && armedSteps.Length>0 && TryGetComponent<SkeletonGuard>(out _))
                steps=armedSteps;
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
            if (goblin && senses) senses.OnHeard += Heard;
            if (goblin && melee) melee.OnHitLanded += Boast;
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
            if (goblin && senses) senses.OnHeard -= Heard;
            if (goblin && melee) melee.OnHitLanded -= Boast;
            hadSight = false;
            spotAt = searchAt = heardAt = 0;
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
            if (health.Wear && health.Wear.Voiceless)
            {
                if(voice)voice.Stop();
                if(bank==attack || bank==hurt || bank==stagger)
                    Emit(fractures,combatBus,gain*contactLevel);
                return;
            }
            var clip = Pick(bank, previous);
            if (!clip) return;
            if (goblin && existing)
            {
                if (bank == alert) gain *= AmbientDirector.Recognition(transform.position);
                var cue = bank == stagger ? GoblinVoice.Cue.Stagger : GoblinVoice.Cue.Effort;
                if (Voice?.Play(clip, gain * voiceLevel, cue) == true) previous = clip;
                return;
            }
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
                    if(fractures is {Length:>0} && TryGetComponent<NpcFace>(out var face) && !face.voiceSource)
                        face.voiceSource=voice;
                }
            }
            if (!voice || (voice.isPlaying && !interrupt)) return;
            if (existing && !interrupt && !existing.ReserveCall(clip)) return;
            if (interrupt) voice.Stop();
            if (bank==alert) gain*=AmbientDirector.Recognition(transform.position);
            previous = clip;
            voice.pitch = .96f + .08f * (float)random.NextDouble();
            if(ogre && ogre.cavernTroll) voice.pitch*=.94f;
            voice.priority=(bank==attack || bank==heave) && !AudioCull.TooFar(transform,5) ? AudioPriority.NearbyWarning : AudioPriority.NpcVoice;
            AudioOcclusion.PlayOneShot(voice, clip, gain * voiceLevel * AmbientDirector.Crowd(transform.position));
        }

        internal void PatrolReply()
        {
            if(!isActiveAndEnabled || !health || health.IsDead || Time.time<nextAlert) return;
            nextAlert=Time.time+4;
            nextIdle=Time.time+9;
            Speak(idle,.6f);
        }

        // The mage's incantation takes the place of an alert bark or taunt.
        // Hurt and death sounds are still free to interrupt the cast.
        internal void BeginChant(float duration)
        {
            if (voice && voice.isPlaying) voice.Stop();
            float until = Time.time + duration;
            nextAlert = Mathf.Max(nextAlert, until);
            nextTaunt = Mathf.Max(nextTaunt, until + 1f);
            nextIdle = Mathf.Max(nextIdle, until);
        }

        void Spotted(Transform target)
        {
            if (goblin && brain) brain.BreakConversation();
            if (health.IsDead || (brain && brain.Disarmed) || Time.time < nextAlert) return;
            nextAlert = Time.time + 14;
            nextTaunt = Time.time + random.Next(7, 15);
            if (goblin)
            {
                // Let the brain's initial ally warning take precedence over a solo call.
                spotAt = Time.time + .18f;
                return;
            }
            Speak(alert, .9f);
        }

        internal void WarnPack()
        {
            spotAt = 0;
            Voice?.Either(GoblinLine.CutThemOff, GoblinLine.RoundTheBack);
        }

        internal void GestureCall()
        {
            nextTaunt = Time.time + random.Next(13, 25);
            if (Voice?.Taunt() != true) Speak(taunt, .75f);
        }

        void Heard(NoiseEvent noise)
        {
            if (noise.faction == Faction.Player && noise.kind == NoiseKind.Step &&
                senses.Awareness01 >= senses.investigateThreshold && heardAt == 0)
                heardAt = Time.time + .34f;
        }

        void GoblinPerception()
        {
            var voice = Voice;
            if (voice == null || CoopSession.Guest) return;
            if (senses.SeesTarget)
            {
                hadSight = true;
                searchAt = heardAt = 0;
                if (spotAt == 0 || Time.time < spotAt) return;
                spotAt = 0;
                var victim = senses.CurrentTarget.GetComponent<Health>();
                if (victim && victim.IsDead) return;
                bool spoke = !voice.Wary && victim && victim.Health01 < .55f
                    ? voice.Say(GoblinLine.SmellBlood)
                    : voice.Wary ? voice.Say(GoblinLine.FoundYou)
                    : voice.Either(GoblinLine.FoundYou, GoblinLine.LostAreWe);
                if (!spoke) Speak(alert, .9f);
                return;
            }

            // A glimpse or a patrol signal alone doesn't mean we lost the player.
            spotAt = 0;
            if (hadSight) searchAt = Time.time + .85f;
            hadSight = false;
            if (!senses.HasLastKnown)
            {
                searchAt = heardAt = 0;
                return;
            }
            if (heardAt > 0 && Time.time >= heardAt)
            {
                searchAt = heardAt = 0;
                voice.Say(GoblinLine.HearYou);
            }
            else if (searchAt > 0 && Time.time >= searchAt && heardAt == 0)
            {
                searchAt = 0;
                voice.Either(GoblinLine.WhereDidYouGo, GoblinLine.SmellYou);
            }
        }

        void Boast(IDamageable victim, DamageInfo blow)
        {
            if (victim is Health h && h.LastDamage > 0 && h.Health01 < .32f &&
                h.TryGetComponent<FirstPersonController>(out _) && Voice is { Wary: false } voice)
                voice.Say(GoblinLine.DownYouGo);
        }

        void Attack()
        {
            if (!existing) AmbientDirector.Telegraph(transform.position);
            if (!existing && !health.IsDead && !(ogre && ogre.cavernTroll)) Speak(attack, 1, true);
        }

        internal void TrollEffort(bool throwing)
        {
            AmbientDirector.Telegraph(transform.position);
            if (isActiveAndEnabled && !health.IsDead) Speak(throwing ? heave : attack, 1, true);
        }

        void Hurt(DamageInfo hit)
        {
            if(health.Wear && health.Wear.Voiceless && this.voice)this.voice.Stop();
            if (goblin && brain) brain.BreakConversation();
            if (goblin && health.Current > 0 && Voice is { Wary: false } voice)
            {
                if (health.LastOutcome == DamageOutcome.Parried)
                    voice.Either(GoblinLine.TooSlow, GoblinLine.MissedMe);
                else if (health.LastOutcome == DamageOutcome.Blocked)
                    voice.Say(GoblinLine.TryAgain);
            }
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
            if(health.Wear && health.Wear.Voiceless)Emit(fractures,combatBus,contactLevel);
            else Emit(death, voiceBus, voiceLevel);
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

        internal void SpitSound(Vector3 point, bool contact)
        {
            Emit(contact ? lunge : lash,combatBus,contactLevel*(contact ? .83f : .72f),point);
        }
        void SlimeContact(SlimeCombat.Move move, Vector3 point, Mitigation result)
        {
            if (result.overrideSurface && surfaces)
                SurfaceImpact.Spawn(surfaces, result.surface, point, transform.forward,
                    outcome: result.outcome, victim: slime.Victim);
            else if (move == SlimeCombat.Move.Spit) SpitSound(point,true);
            else Emit(move == SlimeCombat.Move.Slam ? slam :
                    move == SlimeCombat.Move.Lash ? lash : lunge, combatBus, contactLevel);
        }
        void Contact(OgreBodyLanguage.Attack move)
        {
            if (move == OgreBodyLanguage.Attack.Hook) Emit(hook, combatBus, contactLevel);
            else Emit(move == OgreBodyLanguage.Attack.Slam ? slam : stomp,
                combatBus, contactLevel, ogre.GroundContact + Vector3.up * .12f);
        }

        void Emit(AudioClip[] bank, AudioMixerGroup group, float level, Vector3? origin = null)
        {
            if (AudioCull.TooFar(transform, 15)) return;
            var clip = Pick(bank, bank==swing ? lastSwing : bank==steps ? lastStep : lastContact);
            if (!clip) return;
            if (bank == steps) lastStep = clip;
            else if (bank == swing) lastSwing = clip;
            else lastContact = clip;
            float pitch=.95f + .1f * (float)random.NextDouble();
            if(ogre && ogre.cavernTroll) pitch*=bank==death ? .93f : .96f;
            OneShotAudioPool.Play(clip, origin ?? transform.position, level, pitch, group, AudioSpatial.Default);
        }

        internal void Exhaustion()
        {
            if(attacking || (melee && melee.IsSwinging) || (ogre && ogre.Attacking) ||
               (voice && voice.isPlaying) || !isActiveAndEnabled || health.IsDead)return;
            if(!GetComponent<SkeletonBodyLanguage>())Speak(hurt,.26f);
        }

        void Update()
        {
            if (health.IsDead || (brain && brain.Disarmed)) return;
            if (goblin && senses) GoblinPerception();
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
                if (goblin) GestureCall();
                else
                {
                    nextTaunt = Time.time + random.Next(13, 25);
                    Speak(taunt, .75f);
                }
            }
            else if (Time.time >= nextIdle)
            {
                nextIdle = Time.time + random.Next(17, 36);
                if (!AudioCull.TooFar(transform, 8)) Speak(idle, .43f);
            }
        }
    }
}
