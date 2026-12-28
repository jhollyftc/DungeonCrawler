using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Distance-based footsteps for a CharacterController: a step fires every
    /// `stepDistance` meters of grounded horizontal travel, so cadence scales
    /// with speed automatically (sprint = faster steps, no extra logic).
    /// Random clip choice avoids immediate repeats; slight pitch jitter keeps
    /// it from sounding like a metronome. Also plays a landing thump when
    /// touching down from a fall.
    ///
    /// GAIT-AWARE: the stride LENGTH itself scales with speed, so sprinting takes
    /// longer strides and a crouched sneak takes short careful ones. Cadence was
    /// already proportional to speed for free (distance-based); scaling the stride
    /// on top is what stops a sprint reading as the walk cycle played at 2x. Volume
    /// scales the same way, matching PlayerNoiseEmitter so what you hear agrees with
    /// what NPCs hear.
    ///
    /// SURFACE-AWARE: each step probes downward and picks its clip from the
    /// SurfaceLibrary, so a wooden bridge over a pit sounds wooden with no
    /// authoring beyond the Surface the bridge already carries for sword hits.
    /// `clips` below remains the fallback for any surface the library doesn't
    /// answer for, so leaving the library empty keeps today's behaviour exactly.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerFootsteps : MonoBehaviour
    {
        [Header("Surface")]
        [Tooltip("Resolves the clip from what is underfoot. Leave its Library empty to use the fallback clips below for everything.")]
        public FootstepSurface surface = new FootstepSurface();

        [Header("Fallback clips (used when the surface has none authored)")]
        public AudioClip[] clips;
        public AudioClip[] stoneSteps;
        [SerializeField] AudioClip[] harness, turns, breaths;
        AudioSource gear, breath, flame;
        PlayerTorch torch;
        AudioClip flare, fall;
        float nextFlare;
        void TorchFoley(float speed)
        {
            if (!torch || !torch.IsHeld || speed<.6f || !flare || Time.time<nextFlare || flame.isPlaying) return;
            float rush=Mathf.Clamp01(speed/4);
            flame.pitch=.86f+.26f*rush+.06f*Mathf.Sin(Time.time);
            CoopSession.PlayLocal(flame,flare,.044f+.084f*rush);
            nextFlare=Time.time+Mathf.Lerp(4.2f,1.6f,rush)+Mathf.Abs(Mathf.Sin(Time.time*3));
        }

        void Fallen(DamageInfo hit)
        {
            flame.Stop();
            gear.Stop();
            gear.pitch=1;
            if (fall) CoopSession.PlayLocal(gear,fall,.49f);
        }
        Health health;
        MeleeStamina stamina;
        float nextGear, nextBreath, lastYaw, strain, turnTravel;
        int lastGear=-1, lastTurn=-1, lastBreath=-1, left=-1, right=-1;
        readonly System.Random variations = new();

        internal AudioSource Voice()
        {
            var voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.spatialBlend=0;
            AudioBus.Route(voice,mixerGroup);
            return voice;
        }

        static bool Has(AudioClip[] bank)=>bank!=null && bank.Length>0;
        int Pick(int count,int last)
        {
            if(count<2)return 0;
            int n=variations.Next(last<0?count:count-1);
            return last>=0 && n>=last?n+1:n;
        }

        void Rustle(AudioClip[] bank, ref int last, float volume)
        {
            if(!Has(bank) || Time.time<nextGear || gear.isPlaying)return;
            last=Pick(bank.Length,last);
            if(!bank[last])return;
            gear.pitch=.93f+.14f*(float)variations.NextDouble();
            gear.PlayOneShot(bank[last],volume);
            nextGear=Time.time+1.05f+.85f*(float)variations.NextDouble();
        }

        void Presence(float speed)
        {
            float dt=Time.deltaTime;
            float yaw=transform.eulerAngles.y;
            float angle=Mathf.Abs(Mathf.DeltaAngle(lastYaw,yaw));
            lastYaw=yaw;
            // Ignore instant orientation changes from warping.
            turnTravel=angle>85 ? 0 : Mathf.Max(0,turnTravel + angle - 65*dt);
            if(turnTravel>48)
            {
                turnTravel=0;
                if(cc.isGrounded && !controller.IsCrouching)Rustle(turns,ref lastTurn,.032f);
            }

            if(!stamina || !Has(breaths))return;
            // Let a short dash or one isolated sword strike pass silently.
            float effort=Mathf.InverseLerp(57,12,stamina.Current);
            bool running=speed>controller.walkSpeed*1.13f;
            strain=Mathf.MoveTowards(strain,effort,dt*(effort>strain?1.6f:.28f));
            if(strain<.26f || Time.time<nextBreath || breath.isPlaying)return;
            lastBreath=Pick(breaths.Length,lastBreath);
            if(!breaths[lastBreath])return;
            breath.pitch=.91f+.11f*(float)variations.NextDouble();
            breath.PlayOneShot(breaths[lastBreath],Mathf.Lerp(.017f,.059f,strain));
            nextBreath=Time.time+Mathf.Lerp(2.65f,1.58f,strain)+(running?0:.22f);
        }
        public AudioClip landClip;
        [Tooltip("Meters of ground travel per step at WALK speed. Crouch and sprint scale off this via the strides below.")]
        public float stepDistance = 2.4f;

        [Header("Gait — stride length by speed")]
        [Tooltip("Scale stride length with how fast you're actually moving. A sprinter covers ground in LONGER strides, so cadence rises less than linearly with speed; a crouched sneak takes short careful ones. Off = one stride length at every speed, i.e. cadence purely proportional to speed.")]
        public bool scaleStrideBySpeed = true;
        [Tooltip("Stride (m) while crouched. Shorter than walking on purpose: crouching is a deliberate posture, not just a slow walk, and short quick steps are most of what sells it.")]
        public float crouchStride = 1.2f;
        [Tooltip("Stride (m) at full sprint. Longer than stepDistance. If this equals stepDistance, sprinting just machine-guns the walk cadence, which is the thing that reads as wrong.")]
        public float sprintStride = 3.2f;
        [Range(0f, 1f)] public float volume = 0.8f;

        [Header("Gait — loudness by speed")]
        [Tooltip("Scale volume with speed, so a sprint lands hard and a creep is faint. 0 = every step at full volume.\n\nDeliberately the SAME SHAPE as PlayerNoiseEmitter's step loudness, which already scales by speed and multiplies down when crouched: what you HEAR and what NPCs hear must agree, or 'quiet means unheard' stops being legible to the player.")]
        [Range(0f, 1f)] public float speedVolumeInfluence = 0.55f;
        [Tooltip("Speed (m/s) treated as full volume. Leave 0 to use the controller's sprintSpeed, which keeps it correct if that is retuned.")]
        public float fullVolumeSpeed = 0f;
        [Tooltip("Extra volume multiplier while crouched, ON TOP of the fact that crouching already slows you. This is the deliberate stealth reward — mirrors PlayerNoiseEmitter.crouchMultiplier and should roughly match it.")]
        [Range(0f, 1f)] public float crouchVolumeMultiplier = 0.55f;
        [Tooltip("Random pitch variation per step (+/-).")]
        public float pitchJitter = 0.08f;
        [Tooltip("Downward speed (m/s) required for a landing thump.")]
        public float landVelocityThreshold = 4f;
        [Tooltip("Keep counting as grounded for this long after losing contact. Walking DOWN stairs or a ramp makes CharacterController.isGrounded flicker false — the capsule leaves the lip of every step — and without this grace the stride accumulator was reset every other frame, so no footstep ever fired going downstairs (it worked going up, where the controller is pressed into each step).")]
        public float groundedGrace = 0.2f;

        CharacterController cc;
        // Optional: supplies crouch state and the authored speed bands. Absent, gait scaling
        // stands down and behaviour is exactly the old fixed-stride one - the same graceful
        // degradation as an unfilled SurfaceLibrary.
        FirstPersonController controller;
        AudioSource src;
        [Tooltip("Mixer group this component's audio routes to. Set it HERE rather than on the AudioSource: the source is created at RUNTIME when the prefab has none, and an Output assigned in the inspector would cover only the authored case. Empty = straight to Master, i.e. today's behaviour.")]
        [SerializeField] private UnityEngine.Audio.AudioMixerGroup mixerGroup;
        float traveled;
        bool wasGrounded = true;
        float lastYVelocity;
        float airTime;
        int lastClipIndex = -1;

        /// <summary>Fired every stride, even with no audio clips assigned (viewmodel sway hooks this).</summary>
        public System.Action OnStep;
        /// <summary>Fired on hard touchdown, with the downward impact speed in m/s.</summary>
        public System.Action<float> OnLand;
        AudioClip pitSplash;
        float splashUntil;

        internal void PitImpact(float drop)
        {
            if (!pitSplash) return;
            splashUntil = Time.time + .15f;
            PlayClip(pitSplash, volume * Mathf.Lerp(.72f, 1.08f, Mathf.InverseLerp(1.4f, 6f, drop)));
        }

        /// <summary>Completed steps this session. Its parity (even/odd) is which foot is landing — head bob sways left/right off it.</summary>
        public int StepCount { get; private set; }
        /// <summary>How far into the current stride, 0→1, where 1 fires the next step. Head bob reads this so a foot-plant (the sound) lands exactly on the bob's dip.</summary>
        public float StrideProgress => Mathf.Clamp01(traveled / Mathf.Max(0.0001f, currentStride));

        /// <summary>
        /// The stride this step is being measured against, LATCHED at the start of each one.
        ///
        /// IT MUST NOT BE SAMPLED PER FRAME. HeadBob reads StrideProgress, which is
        /// traveled/stride — changing the denominator mid-stride makes the progress jump
        /// backwards the instant you press sprint, and the head snaps with it. Latching also
        /// means a stride is a coherent unit: it began as a walk and finishes as one, and the
        /// NEXT step picks up the new gait. Same reasoning as caching a velocity each
        /// FixedUpdate rather than reading it at the moment you need it.
        /// </summary>
        float currentStride;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            controller = GetComponent<FirstPersonController>();
            currentStride = stepDistance;
            pitSplash = Resources.Load<AudioClip>("DungeonAtmosphere/PitPlunge");
            src=Voice();
            gear=Voice();
            flame=Voice();
            torch=GetComponent<PlayerTorch>();
            flare=Resources.Load<AudioClip>("DungeonAtmosphere/Flare");
            fall=Resources.Load<AudioClip>("DungeonAtmosphere/FinalFall");
            breath=Voice();
            health=GetComponent<Health>();
            lastYaw=transform.eulerAngles.y;
        }

        void OnEnable()
        {
            if(health)health.OnDied+=Fallen;
            if(health)health.OnDamaged+=WindKnockedOut;
        }

        void OnDisable()
        {
            if(health)health.OnDied-=Fallen;
            if(flame)flame.Stop();
            if(health)health.OnDamaged-=WindKnockedOut;
            if(breath)breath.Stop();
            if(gear)gear.Stop();
        }

        void WindKnockedOut(DamageInfo hit)
        {
            if(health.IsDead || hit.amount<health.max*.14f || !Has(breaths) ||
                health.LastOutcome==DamageOutcome.Blocked || health.LastOutcome==DamageOutcome.Parried ||
                breath.isPlaying || Time.time<nextBreath)return;
            // The last take is a single exhale, with no trailing intake.
            if(!breaths[^1])return;
            breath.pitch=.84f;
            breath.PlayOneShot(breaths[^1],.085f);
            nextBreath=Time.time+2.4f;
        }

        void Start()=>stamina=GetComponent<MeleeStamina>();

        void Update()
        {
            if(CoopSession.Live && (FloorTransition.Active || CoopSession.Waiting || CoopSession.Down || !cc.enabled))return;
            if(Time.deltaTime<=0 || !cc.enabled || FloorTransition.Active)return;
            if(health && health.IsDead)
            {
                if(breath.isPlaying)breath.Stop();
                strain=0;
                return;
            }
            Vector3 v = cc.velocity;
            float speed=controller ? controller.StrideSpeed : new Vector2(v.x,v.z).magnitude;
            if(controller)Presence(speed);
            TorchFoley(speed);
            if(CoopSession.Live && v.sqrMagnitude>400)return;

            // Coyote-time grounding. cc.isGrounded is unreliable on descents:
            // going DOWN stairs the capsule pops off each step's lip, so raw
            // isGrounded strobes false and the stride below never accumulates.
            // A short grace keeps the stride alive across those gaps while a
            // real jump/fall (longer than the grace) still reads as airborne.
            if (cc.isGrounded) airTime = 0f;
            else airTime += Time.deltaTime;
            bool grounded = cc.isGrounded || airTime < groundedGrace;

            // Landing thump on hard touchdowns.
            if (grounded && !wasGrounded && lastYVelocity < -landVelocityThreshold)
            {
                OnLand?.Invoke(-lastYVelocity);
                if (Time.time >= splashUntil)
                {
                    if(surface.TryPick(transform,out _,out _,out _) && surface.LastSurface==SurfaceType.Wood)
                        PlayClip(WoodStep(),volume*1.05f);
                    else if (landClip != null)
                        PlayClip(landClip, volume);
                    else if(Has(stoneSteps) && surface.LastSurface==SurfaceType.Stone)
                        PlayClip(stoneSteps[variations.Next(stoneSteps.Length)],volume*1.12f);
                    Rustle(turns,ref lastTurn,.062f);
                }
                traveled = 0f;
            }

            if (grounded)
            {
                if (speed > 0.5f)
                {
                    // Starting from rest: adopt the current gait now rather than serving out
                    // a stale stride from before you stopped.
                    if (traveled <= 0f) currentStride = StrideFor(speed);

                    traveled += speed * Time.deltaTime;
                    if (traveled >= currentStride)
                    {
                        traveled = 0f;
                        StepCount++;
                        OnStep?.Invoke();
                        PlayStep(speed);
                        // Latch the NEXT stride from the gait as it is right now.
                        currentStride = StrideFor(speed);
                    }
                }
                else
                {
                    traveled = 0f; // standing still resets the stride
                }
            }
            else
            {
                // Airborne: prime a quick step shortly after landing.
                traveled = currentStride * 0.5f;
            }

            wasGrounded = grounded;
            lastYVelocity = v.y;
        }

        /// <summary>
        /// Stride length for the gait you are in right now.
        ///
        /// Interpolated against the CONTROLLER'S OWN authored speed bands rather than a
        /// separate set of thresholds here, so retuning walkSpeed or sprintSpeed cannot
        /// silently desync the cadence from the movement it is describing.
        ///
        /// Below walk speed the stride shortens toward the crouch value, which also handles
        /// a case nobody has to author: carrying something heavy slows you (CarrySpeedMultiplier),
        /// so a laden walk gets shorter, more laboured steps for free — the same "one mass
        /// signal drives everything that means heavy" idea as encumbrance.
        /// </summary>
        float StrideFor(float speed)
        {
            if (!scaleStrideBySpeed || controller == null) return stepDistance;
            if (controller.IsCrouching) return crouchStride;

            if (speed <= controller.walkSpeed)
                return Mathf.Lerp(crouchStride, stepDistance,
                                  Mathf.InverseLerp(controller.crouchSpeed, controller.walkSpeed, speed));

            return Mathf.Lerp(stepDistance, sprintStride,
                              Mathf.InverseLerp(controller.walkSpeed, controller.sprintSpeed, speed));
        }

        /// <summary>
        /// How loud this step is. Same shape as PlayerNoiseEmitter's loudness so the sound you
        /// hear and the noise NPCs hear cannot disagree about how quietly you are moving.
        /// </summary>
        float VolumeFor(float speed)
        {
            float vol = volume;
            if (controller == null) return vol;

            if (speedVolumeInfluence > 0f)
            {
                float full = fullVolumeSpeed > 0.01f ? fullVolumeSpeed : controller.sprintSpeed;
                float t = Mathf.Clamp01(speed / Mathf.Max(0.01f, full));
                vol *= Mathf.Lerp(1f - speedVolumeInfluence, 1f, t);
            }

            if (controller.IsCrouching) vol *= crouchVolumeMultiplier;
            return vol;
        }

        int lastWood=-1;
        readonly AudioClip[] woodSteps=new AudioClip[8];
        AudioClip WoodStep()
        {
            lastWood=Pick(woodSteps.Length,lastWood);
            if(!woodSteps[lastWood])woodSteps[lastWood]=Resources.Load<AudioClip>("Playtest/Wood/Boot"+lastWood);
            return woodSteps[lastWood];
        }

        void PlayStep(float speed)
        {
            float stepVolume = VolumeFor(speed);
            if(controller && !controller.IsCrouching && variations.NextDouble() < (speed>controller.walkSpeed*1.1f ? .75 : .32))
                Rustle(harness,ref lastGear,.21f*stepVolume);
            stepVolume *= .73f; // Boot contact only. Gear, landings and AI hearing are independent.
            // Surface first; it owns its own volume and pitch, because a boot on gravel and a
            // boot on stone are neither the same loudness nor the same tone.
            if (surface.TryPick(transform, out AudioClip surfaceClip, out float surfaceVol, out float surfacePitch))
            {
                if (surface.LastSurface==SurfaceType.Stone && stoneSteps!=null && stoneSteps.Length>0)
                {
                    int stoneIndex;
                    if(stoneSteps.Length>=4 && stoneSteps.Length%2==0)
                    {
                        bool first=StepCount%2==1;
                        if(first)left=Pick(stoneSteps.Length/2,left);
                        else right=Pick(stoneSteps.Length/2,right);
                        stoneIndex=first?left*2:right*2+1;
                    }
                    else stoneIndex=variations.Next(stoneSteps.Length);
                    surfacePitch=Mathf.Clamp(surfacePitch,.93f,1.06f);
                    if(controller && controller.IsCrouching)surfacePitch*=.94f;
                    if (stoneSteps[stoneIndex]) surfaceClip=stoneSteps[stoneIndex];
                }
                if(surface.LastSurface==SurfaceType.Wood)
                {
                    var plank=WoodStep();
                    if(plank)surfaceClip=plank;
                }
                src.pitch = surfacePitch;
                CoopSession.PlayLocal(src,surfaceClip, surfaceVol * stepVolume);
                return;
            }

            if (clips == null || clips.Length == 0) return;

            int i = 0;
            if (clips.Length > 1)
            {
                do { i = Random.Range(0, clips.Length); }
                while (i == lastClipIndex);
            }
            lastClipIndex = i;

            if (clips[i] != null)
                PlayClip(clips[i], stepVolume);
        }

        void PlayClip(AudioClip clip, float vol)
        {
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            CoopSession.PlayLocal(src,clip, vol);
        }
    }
}
