using UnityEngine;

namespace DungeonGen
{
    // Read decisions after Update and pose the humanoid before head tracking,
    // facial motion and flinch. The Animator supplies a fresh pose each frame.
    [DefaultExecutionOrder(-50), DisallowMultipleComponent, RequireComponent(typeof(NpcBrain))]
    public sealed class GoblinBodyLanguage : MonoBehaviour
    {
        [Tooltip("Use the full-body performance. Switch off to compare the original additive layer.")]
        public bool fullBody = true;
        [Header("Combat")]
        public bool expressiveCombat = true;
        public bool expressiveReactions = true;
        [Tooltip("Varied assigns one disposition at spawn. Choose a specific one for authored encounters.")]
        public GoblinDisposition disposition = GoblinDisposition.Varied;
        internal GoblinPersonality Personality { get; private set; }
        internal readonly GoblinDialogue Dialogue = new();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal string FallVariation => reactions.Variation;
#endif
        readonly GoblinReactions reactions = new GoblinReactions();
        GoblinCombat.Pose lastPose;
        float fatigue;
        bool collapsing;
        internal bool CanReact => isActiveAndEnabled && expressiveReactions && fullBody && intensity > 0 &&
            performance != null && performance.Valid && anim.isActiveAndEnabled && !body.IsPlowed;
        [Range(0f,1f)] public float feintChance = 0.18f;
        [Range(0f,1f)] public float dodgeChance = 0.42f;
        [Range(0,1)] public float shieldChance=.36f, parryChance=.34f;
        // Seeing a target changes the expression. Only a landed blow or
        // another goblin's distress call can raise aggression.
        internal enum Aggression : byte { Calm, Provoked, Furious }
        internal Aggression Temper { get; private set; }
        float coolAt;

        internal PatrolGuard Defense {get; private set;}
        internal GoblinCombat Combat { get; private set; }
        internal bool UsesCombat => isActiveAndEnabled && fullBody && expressiveCombat &&
            intensity > 0f && performance != null && performance.Valid && Combat != null;
        [Header("Movement")]
        [Tooltip("Directional strides and AI pacing. Turn off to retain the original movement with the new stationary poses.")]
        public bool expressiveMovement = true;
        [Range(0.4f, 2f)] public float patrolSpeed = 1.16f;
        [Range(0.35f, 1.6f)] public float stalkSpeed = 0.78f;
        [Range(0.6f, 2.5f)] public float shuffleSpeed = 1.45f;
        [Range(0.6f, 2.5f)] public float retreatSpeed = 1.8f;
        float originalSpeed;
        bool pacing;
        NpcFootsteps footsteps;
        internal bool DrivesStride => isActiveAndEnabled && fullBody && expressiveMovement &&
            intensity >= 0.99f && performance != null && performance.Valid &&
            !body.IsPlowed && Time.time >= quietUntil;
        GoblinPerformance performance;
        readonly TravelCloth hem = new();
        [Range(0f, 1.5f)] public float intensity = 1f;
        [Range(0f, 20f)] public float stalkingLean = 11f;
        [Range(0f, 25f)] public float listeningTilt = 14f;
        [Range(0f, 1f)] public float guardStrength = 1f;

        NpcBrain brain;
        NpcLocomotion body;
        Health health;
        MeleeAttack attack;
        Animator anim;
        Transform spine, chest, neck, head, leftArm, forearm, hand, leftShoulder, rightShoulder;
        SkinnedMeshRenderer skin;
        float breath, tempo, side, alert, listen, guard, bank, glance, startle, weight;
        float quietUntil, nextStartle;
        bool wasAlert;
        float attackBlend, alertRate, listenRate, guardRate;

        void Awake()
        {
            brain = GetComponent<NpcBrain>();
            body = GetComponent<NpcLocomotion>();
            footsteps = GetComponent<NpcFootsteps>();
            health = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
            anim = GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) { enabled = false; return; }
            skin = anim.GetComponentInChildren<SkinnedMeshRenderer>();
            spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            leftArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            forearm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            hand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            leftShoulder = anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
            rightShoulder = anim.GetBoneTransform(HumanBodyBones.RightShoulder);
            Defense=gameObject.AddComponent<PatrolGuard>();
            performance = new GoblinPerformance(anim, transform);
            Personality = new GoblinPersonality(disposition);
            // Start clear of the hip while the spawn pose blends in.
            if (fullBody && performance.Valid) weight = 0.1f;
            if (attack != null) Combat = new GoblinCombat(attack, GetComponent<NpcMeleeAudio>());
            breath = Random.value * 2f * Mathf.PI;
            tempo = Random.Range(0.88f, 1.12f);
            side = Random.value < 0.5f ? -1f : 1f;
        }

        void OnEnable()
        {
            Combat?.Subscribe();
            if (health != null) health.OnDamaged += OnHit;
        }

        void OnDisable()
        {
            Personality?.Stop(true);
            Combat?.Unsubscribe();
            RestorePace();
            if (health != null) health.OnDamaged -= OnHit;
        }

        void RestorePace()
        {
            if (pacing && body != null && body.Agent != null) body.Agent.speed = originalSpeed;
            pacing = false;
        }

        void Update()
        {
            Personality.SetStyle(disposition);
            if (Combat != null && (Combat.Active || Combat.CurrentPose.amount > 0f))
            {
                if (!UsesCombat || !brain.isActiveAndEnabled || !anim.isActiveAndEnabled ||
                    body.IsPlowed || (health != null && health.IsDead)) Combat.Interrupt();
                else Combat.Tick();
            }
            // Vary the navigation speed ceiling, leaving knockback, injury and
            // stagger multipliers under the control of NpcLocomotion.
            if (!fullBody || !expressiveMovement || !brain.isActiveAndEnabled ||
                !body.isActiveAndEnabled || body.Agent == null || !body.Agent.isActiveAndEnabled)
            {
                RestorePace();
                return;
            }
            var agent = body.Agent;
            if (!pacing) { originalSpeed = agent.speed; pacing = true; }
            float pace = brain.Disarmed ? originalSpeed : brain.IsEscaping ? retreatSpeed : brain.IsRepositioning ? shuffleSpeed :
                brain.IsAlerted || brain.PursuingTrail ? originalSpeed : brain.IsInvestigating ? stalkSpeed : patrolSpeed;
            agent.speed = Mathf.MoveTowards(agent.speed, Mathf.Min(originalSpeed, pace),
                Mathf.Max(1f, agent.acceleration) * Time.deltaTime);
        }

        void OnHit(DamageInfo info)
        {
            if (health.LastDamage > 0 && health.LastOutcome == DamageOutcome.None &&
                (info.type is DamageType.Melee or DamageType.Projectile or DamageType.Thrown) &&
                info.instigator && (FactionMember.Of(info.instigator.transform) == Faction.Player ||
                    info.instigator.GetComponentInParent<FirstPersonController>()))
                Provoke(Temper == Aggression.Calm ? Aggression.Provoked : Aggression.Furious);
            Personality.Stop(true);
            if (!CanReact) quietUntil = Time.time + 0.35f;
        }

        internal void Provoke(Aggression level)
        {
            if (CoopSession.Guest || brain.Disarmed || brain.IsEscaping || health.Current <= 0) return;
            coolAt = Time.time + 6f;
            SetTemper(level);
        }

        internal void SetTemper(Aggression level)
        {
            if (Temper == level) return;
            Temper = level;
            CoopSession.GoblinTemper(health, level);
        }

        void UpdateTemper()
        {
            if (Temper == Aggression.Calm || CoopSession.Guest) return;
            if (brain.Disarmed || brain.IsEscaping || health.IsDead)
                SetTemper(Aggression.Calm);
            else if (brain.IsAlerted)
                coolAt = Time.time + 6f;
            else if (Time.time >= coolAt)
            {
                SetTemper(Temper == Aggression.Furious ? Aggression.Provoked : Aggression.Calm);
                coolAt = Time.time + 2f;
            }
        }

        internal float React(DamageInfo info, bool major, bool dying)
        {
            Personality.Stop(true);
            if (major || dying) Combat?.Interrupt();
            quietUntil = 0;
            startle = 0;
            nextStartle = Time.time + 1f;
            collapsing = dying;
            return reactions.Begin(transform, info, health.max, lastPose, major, dying);
        }

        internal void ReleaseToPhysics() => collapsing = false;

        float checkStarted, riseAt;
        internal bool Examining => Time.time < riseAt;
        internal void CheckBody(float seconds)
        {
            checkStarted = Time.time;
            riseAt = checkStarted + seconds + .27f;
        }
        internal void StopChecking() => riseAt = 0;
        internal void CallOver()
        {
            StopChecking();
            Personality.Display(GoblinPersonality.Gesture.Signal);
        }

        GoblinCombat.Pose Kneel()
        {
            float t = Time.time - checkStarted;
            float down = Mathf.SmoothStep(0,1,t/.48f) * Mathf.SmoothStep(0,1,(riseAt-Time.time)/.47f);
            float reach = Mathf.SmoothStep(0,1,(t-.26f)/.42f) * Mathf.SmoothStep(0,1,(riseAt-Time.time)/.68f);
            // Stagger the feet and lean over the forward knee. The weapon
            // stays outside the right leg, with its point clear of the floor.
            var pose = new GoblinCombat.Pose(.19f, 28+10*reach, 12, 7,
                new Vector3(.235f,-.17f,-.08f), new Vector3(.65f,.06f,.85f),
                Defense.Shield ? new Vector3(-.28f,-.13f,.22f) :
                new Vector3(-.08f+.085f*reach,-.19f-.13f*reach,.27f));
            pose.amount = down;
            pose.shift = new Vector3(-.04f,0,-.055f);
            pose.leftStep = new Vector3(-.058f,0,.14f)*down;
            pose.step = new Vector3(.075f,0,-.15f)*down;
            pose.headPitch = 24;
            pose.headRoll = -9*reach;
            return pose;
        }

        void LateUpdate()
        {
            // Read this frame's retreat decision even when the mesh is off camera.
            UpdateTemper();
            if ((!collapsing && (!brain.isActiveAndEnabled || (health != null && health.IsDead))) ||
                !anim.isActiveAndEnabled || !anim.isInitialized ||
                (anim.cullingMode != AnimatorCullingMode.AlwaysAnimate && skin != null && !skin.isVisible)) return;

            // Keep the fingers closed even when an impact temporarily owns the arm.
            if (fullBody && intensity > 0f && !brain.Disarmed) performance.PoseGrip();
            float dt = Time.deltaTime;
            bool fighting = !collapsing && brain.IsAlerted;
            bool hurt = health != null && health.Health01 <= brain.woundedThreshold;
            float strain = health && expressiveReactions ? Mathf.Lerp(health.Strain,health.WoundSeverity,.31f) : 0;
            fatigue = Mathf.MoveTowards(fatigue, hurt && expressiveReactions ? Mathf.Max(.65f,strain) : strain, dt * 2f);
            if (fighting && !wasAlert && Time.time >= nextStartle)
            {
                startle = 1f;
                nextStartle = Time.time + 3f;
            }
            wasAlert = fighting;
            startle = Mathf.MoveTowards(startle, 0f, dt * 2.6f);
            float blend = 1f - Mathf.Exp(-9f * dt);
            alert = Mathf.SmoothDamp(alert, fighting ? 1f : 0f, ref alertRate, 0.14f, Mathf.Infinity, dt);
            listen = Mathf.SmoothDamp(listen, brain.IsListening ? 1f : brain.IsCheckingCover ? .58f :
                brain.IsSearching ? .86f : brain.IsInvestigating ? .55f : 0f,
                ref listenRate, 0.16f, Mathf.Infinity, dt);
            glance = Mathf.Lerp(glance, brain.IsGlancing ? 1f : 0f, blend);
            bool recovering = attack != null && attack.Suppressed;
            guard = Mathf.SmoothDamp(guard, brain.IsEscaping || (hurt && recovering) ? 1f : hurt && fighting ? 0.58f : 0f,
                ref guardRate, 0.14f, Mathf.Infinity, dt);
            bank = Mathf.Lerp(bank, Mathf.Clamp(body.LocalVelocity.x / 2f, -1f, 1f), blend);
            breath += dt * tempo * (2.6f + 2.2f * alert + (hurt ? 1.4f : 0f) + fatigue * 1.6f);
            // The initial flinch owns the pose. Attack suppression lasts much
            // longer, so let the injured goblin cover up during that interval.
            bool swinging = (attack != null && attack.IsSwinging && !attack.PoseDriven) ||
                (anim.layerCount > 1 && anim.GetLayerWeight(1) > 0f &&
                 anim.GetCurrentAnimatorStateInfo(1).IsName("Armature|Sword_Slash"));
            if (Time.time < quietUntil || (swinging && !fullBody))
            {
                weight = 0f;
                return;
            }
            weight = Mathf.MoveTowards(weight, 1f, dt * 4f);
            attackBlend = Mathf.MoveTowards(attackBlend, swinging ? 1f : 0f, dt * (swinging ? 8f : 5f));
            float w = weight * intensity;
            if (w <= 0f) return;
            if (fullBody && performance.Valid)
            {
                Dialogue.Sample(transform, collapsing ? null : brain.TalkingTo, Personality, dt);
                var action = Combat != null ? Combat.CurrentPose : default;
                if (fighting || collapsing || body.IsPlowed) StopChecking();
                if (action.amount <= 0 && Examining) action = Kneel();
                if (action.amount <= 0 && !collapsing && Personality.Current != GoblinPersonality.Gesture.None)
                    action = Personality.Sample();
                if(!collapsing)Defense.Pose(ref action);
                lastPose = expressiveReactions ? reactions.Sample(action) : action;
                performance.Play(dt, w, breath, alert, listen, guard * guardStrength, glance,
                    startle, bank, collapsing ? Vector2.zero : body.LocalVelocity, stalkingLean, listeningTilt,
                    expressiveMovement && !body.IsPlowed, collapsing ? null : footsteps,
                    Mathf.SmoothStep(1f, 0f, attackBlend), lastPose, fatigue, Dialogue);
                if (collapsing && TryGetComponent<NpcRagdollReaction>(out var ragdoll))
                    ragdoll.SampleFall(dt);
                var feet=performance.Stride;
                float phase=Mathf.Atan2(feet.load,feet.stride)/(2*Mathf.PI);
                hem.Play(skin,phase,feet.blend*(.52f+.48f*feet.run)*(1-attackBlend)*w);
                return;
            }
            float inhale = Mathf.Sin(breath);
            float twitch = Mathf.Sin(breath * 0.51f);
            float recoil = Mathf.Sin(startle * Mathf.PI);
            float lean = stalkingLean * alert + 5f * listen - 13f * recoil - 8f * guard - 1.8f * inhale;
            float tilt = side * (glance * 8f + listen * listeningTilt + 2f * twitch);
            float twist = -bank * 13f + side * (glance * 7f + listen * 5f + guard * 12f);
            Pose(spine, lean * 0.45f, twist * 0.4f, -bank * 5f, w);
            Pose(chest, lean * 0.55f, twist * 0.6f, tilt * 0.25f - bank * 4f, w);
            Pose(neck, -lean * 0.8f + 6f * guard, -twist * 0.55f, tilt * 0.75f, w);
            float shrug = 2f * inhale + 10f * recoil + 4f * alert;
            Pose(leftShoulder, 0f, 0f, -shrug - 9f * guard, w);
            Pose(rightShoulder, 0f, 0f, shrug, w);

            // Fold the off arm toward the cheek without stretching the skeleton.
            float cover = w * guardStrength * guard;
            if (cover > 0.001f && chest && leftArm && forearm && hand && head)
            {
                Vector3 elbow = chest.position + transform.TransformDirection(new Vector3(-0.26f, -0.12f, 0.23f));
                Vector3 cheek = head.position + transform.TransformDirection(new Vector3(-0.14f, -0.08f, 0.24f));
                Aim(leftArm, forearm, elbow, 44f * cover);
                Aim(forearm, hand, cheek, 70f * cover);
            }
        }

        void Pose(Transform bone, float pitch, float yaw, float roll, float strength)
        {
            if (bone == null) return;
            Quaternion delta = Quaternion.Euler(pitch * strength, yaw * strength, roll * strength);
            bone.rotation = transform.rotation * delta * Quaternion.Inverse(transform.rotation) * bone.rotation;
        }

        static void Aim(Transform bone, Transform child, Vector3 point, float degrees)
        {
            Quaternion delta = Quaternion.FromToRotation(child.position - bone.position, point - bone.position);
            bone.rotation = Quaternion.RotateTowards(Quaternion.identity, delta, degrees) * bone.rotation;
        }
    }
}
