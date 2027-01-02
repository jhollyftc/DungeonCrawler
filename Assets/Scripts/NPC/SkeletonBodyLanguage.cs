using UnityEngine;

namespace DungeonGen
{
    // Work from the incoming clip before head tracking, facial animation and flinches.
    [DefaultExecutionOrder(-50), DisallowMultipleComponent]
    public sealed partial class SkeletonBodyLanguage : MonoBehaviour
    {
        [Range(0,1)] public float intensity = 1;
        [Range(0.6f,1.5f)] public float tempo = 1;

        NpcBrain brain;
        SkeletonCombat combat;
        NpcLocomotion body;
        NpcPerception senses;
        Health health;
        Animator animator;
        SkinnedMeshRenderer skin;
        Transform spine, ribs, chest, neck, skull, left, elbowL, handL, right, elbowR, handR;
        Transform footL, footR;
        Transform hips, thighL, thighR, shinL, shinR;
        Vector3 hipStart;
        Vector3 plantedHips;
        bool shifting;
        float impactTime = -10, wound;
        bool collapsing;
        Impact impact;
        const float CollapseTime = 0.32f;
        public bool CanReact => isActiveAndEnabled && animator && animator.enabled && intensity > 0;
        internal float InspectCurl { get; private set; }
        Vector3 gait;
        float moving, movingRate, stride, trailing, watch;
        int leadingFoot;
        float unseenTravel;
        Transform[] bones;
        Quaternion[] incoming, displayed;
        int displayedFrame = -2;
        bool applied;
        float time, weight, pauseUntil, rate, side, fade;
        bool playing;
        Quaternion basis, inverse;
        const float Cycle = 10.8f;

        ShrineNecromancer caster;
        void Awake()
        {
            caster = GetComponent<ShrineNecromancer>();
            brain = GetComponent<NpcBrain>();
            combat = GetComponent<SkeletonCombat>();
            body = GetComponent<NpcLocomotion>();
            senses = GetComponent<NpcPerception>();
            tracking = GetComponent<NpcHeadTrack>();
            interestMask = LayerMask.GetMask("Props","Destructible");
            health = GetComponent<Health>();
            animator = GetComponent<Animator>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            var rig = GetComponentsInChildren<Transform>(true);
            Transform Find(string key) => System.Array.Find(rig, b => b.name == "mixamorig:" + key);
            footL = Find("LeftFoot");
            footR = Find("RightFoot");
            bones = new[] {
                spine=Find("Spine"), ribs=Find("Spine1"), chest=Find("Spine2"),
                neck=Find("Neck"), skull=Find("Head"),
                left=Find("LeftArm"), elbowL=Find("LeftForeArm"), handL=Find("LeftHand"),
                right=Find("RightArm"), elbowR=Find("RightForeArm"), handR=Find("RightHand"),
                hips=Find("Hips"),
                thighL=Find("LeftUpLeg"), thighR=Find("RightUpLeg"),
                shinL=Find("LeftLeg"), shinR=Find("RightLeg")
            };
            if (!animator || !skin || !health || !brain || !body || !senses || !footL || !footR ||
                System.Array.Exists(bones,b=>!b))
            {
                enabled = false;
                return;
            }
            incoming = new Quaternion[bones.Length];
            displayed = new Quaternion[bones.Length];
            uint seed = unchecked((uint)GetEntityId().GetHashCode()*2654435761u);
            time = ((seed >> 8) % 3) * 3.6f;
            side = (seed & 256) == 0 ? 1 : -1;
            rate = 0.93f + 0.14f*(seed & 255)/255f;
        }

        void OnEnable()
        {
            health.OnDamaged += Hit;
            senses.OnHeard += Listen;
            senses.OnSpotted += Notice;
            nextScan = Time.time + (rate-0.9f)*3;
        }

        void OnDisable()
        {
            if (health) health.OnDamaged -= Hit;
            if (senses)
            {
                senses.OnHeard -= Listen;
                senses.OnSpotted -= Notice;
            }
            if (tracking) tracking.GestureBlend = 0;
            attention = default;
            cue = Cue.None;
            sawTarget = false;
            Restore();
        }

        void Hit(DamageInfo hit)
        {
            if (hit.amount > 0) pauseUntil = Time.time + 0.95f;
        }

        public void React(DamageInfo hit, bool broken)
        {
            bool guarded = !broken && (health.LastOutcome == DamageOutcome.Blocked || health.LastOutcome == DamageOutcome.Parried);
            impact.Set(transform,hit,side,broken,guarded);
            impactTime = Time.time;
        }

        public float BeginCollapse(DamageInfo hit)
        {
            React(hit,true);
            // Damage in Update can arrive after Restore removed the previous
            // frame's gestures. Start from the last visible pose in that case.
            animator.enabled = false;
            applied = false;
            collapsing = true;
            hipStart = hips.position;
            if (displayedFrame >= Time.frameCount-1)
                System.Array.Copy(displayed,incoming,bones.Length);
            else
                for (int i=0; i<bones.Length; ++i) incoming[i] = bones[i].localRotation;
            return CollapseTime;
        }

        public void ReleaseToPhysics()
        {
            Collapse(CollapseTime);
            collapsing = false;
        }

        void Collapse(float t)
        {
            for (int i=0; i<bones.Length; ++i) bones[i].localRotation = incoming[i];
            basis = transform.rotation;
            inverse = Quaternion.Inverse(basis);
            weight = 1;
            float fold = Ramp(0.06f,0.39f,t);
            float snap = Pose(t,0,0.1f,0.12f,0.33f);
            float crush = impact.compression*snap;
            hips.position = hipStart + basis * new Vector3(impact.lateral*0.14f,-0.21f,impact.forward*0.12f)*fold
                - Vector3.up*(.055f*crush);
            Turn(thighL,-30*fold,0,-4*fold);
            Turn(thighR,-36*fold,0,5*fold);
            Turn(shinL,65*fold,0,0);
            Turn(shinR,69*fold,0,0);
            Turn(spine,impact.forward*19*snap+23*fold+24*crush,18*impact.twist*fold,-16*impact.lateral*fold);
            Turn(chest,13*impact.forward*snap+11*fold,12*impact.twist*snap,-10*impact.twist*fold);
            Turn(skull,-24*snap+29*fold+36*crush,0,15*impact.twist*fold);
            Turn(left,-30*snap,0,-26*snap);
            Turn(right,-19*snap,0,33*snap);
        }

        void Restore()
        {
            if (!applied) return;
            applied = false;
            if (!animator || !animator.enabled || !health || health.IsDead) return;
            if (shifting)
            {
                hips.localPosition = plantedHips;
                shifting = false;
            }
            for (int i=0; i<bones.Length; ++i)
                bones[i].localRotation = incoming[i];
        }

        void Update()
        {
            Restore();
            if (health.IsDead) return;
            bool attacking = combat && combat.Active;
            wound = Mathf.MoveTowards(wound,attacking ? 0 : 1-Ramp(0.18f,0.75f,health.Health01),
                Time.deltaTime*(attacking ? 5 : 1.6f));
            bool free = animator.enabled && !health.IsDead && !body.IsPlowed && Time.time >= pauseUntil &&
                !(combat && combat.Active);
            UpdateAttention(free);
            bool idle = free && !brain.IsInvestigating && !brain.IsAlerted && !senses.SeesTarget &&
                body.CurrentSpeed < 0.09f;
            float dt = Time.deltaTime;
            Vector2 velocity = body.LocalVelocity;
            float pace = free ? Ramp(0.11f,0.38f,velocity.magnitude) : 0;
            // Walk reads animated feet only while the pose is being evaluated.
            // Keep audible pursuit behind the listener without forcing skinning.
            if (pace>0 && !skin.isVisible && !skin.updateWhenOffscreen)
            {
                unseenTravel+=body.CurrentSpeed*dt;
                float strideLength=Mathf.Lerp(.64f,1.12f,Mathf.InverseLerp(.7f,3.5f,body.CurrentSpeed));
                if (unseenTravel>=strideLength)
                {
                    unseenTravel=0;
                    if (TryGetComponent<CreatureAudio>(out var sound)) sound.Step();
                }
            }
            else unseenTravel=0;
            moving = Mathf.SmoothDamp(moving,pace,ref movingRate,0.11f,Mathf.Infinity,dt);
            Vector3 target = Vector3.zero;
            if (brain.IsRepositioning || velocity.y < -0.16f) target.z = 1;
            else if (brain.IsAlerted) target.y = 1;
            else if (brain.IsInvestigating) target.x = 1;
            gait = Vector3.Lerp(gait,target,1-Mathf.Exp(-9*dt));
            watch += dt*rate*tempo;
            fade = Mathf.MoveTowards(fade, idle ? 1 : 0, dt*(idle ? 3.8f : 4.6f));
            weight = Mathf.SmoothStep(0,1,fade)*intensity*(1-attention.focus);
            if (idle) playing = true;
            else if (playing && fade == 0)
            {
                // Start the next gesture at rest after walking or a hit.
                time = Mathf.Repeat((Mathf.Floor(time/3.6f)+1)*3.6f,Cycle);
                playing = false;
            }
            if (idle) time = Mathf.Repeat(time + dt*tempo*rate,Cycle);
        }

        static float Ramp(float start, float end, float t) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        static float Pose(float t, float start, float peak, float release, float end) =>
            Ramp(start,peak,t)*(1-Ramp(release,end,t));

        // Use character axes for both arms, including the mirrored shoulder frames.
        void Turn(Transform bone, float pitch, float yaw, float roll)
        {
            bone.rotation = basis * Quaternion.Euler(pitch*weight,yaw*weight,roll*weight)
                * inverse * bone.rotation;
        }

        void LateUpdate()
        {
            InspectCurl = 0;
            float elapsed = Time.time-impactTime;
            if (collapsing) { Collapse(elapsed); return; }
            bool attacking = combat && combat.Active;
            bool armed = combat && combat.Guard;
            bool casting = caster && caster.Casting;
            if ((!casting && !armed && !attacking && weight <= 0 && moving < 0.001f && elapsed > 1 && wound <= 0 && attention.focus < 0.001f) || !animator.enabled || health.IsDead ||
                (!skin.isVisible && !skin.updateWhenOffscreen)) return;
            for (int i=0; i<bones.Length; ++i) incoming[i] = bones[i].localRotation;
            applied = true;
            basis = transform.rotation;
            inverse = Quaternion.Inverse(basis);
            if (weight > 0) Idle();
            if (moving > 0.001f)
            {
                float idleWeight = weight;
                weight = moving*intensity;
                Walk();
                weight = idleWeight;
            }
            if (armed)
            {
                float prior = weight;
                weight = 1;
                Equipped(attacking);
                weight = prior;
            }
            else if (attacking)
            {
                float prior = weight;
                Attack();
                weight = prior;
            }
            weight = intensity;
            if (casting)
            {
                CastPose(basis,caster.Pose,caster.Phase,caster.Raising,chest,skull,left,elbowL,handL,right,elbowR,handR);
                weight=intensity;
            }
            else if (attention.focus >= 0.001f) Gesture(armed);
            if (wound > 0)
            {
                // The damaged joints give briefly under load, followed by
                // a loose skull and wrist. Leave the hit reaction in control.
                float wear = wound*Ramp(.27f,.68f,elapsed);
                float slip = wear * Pose(Mathf.Repeat(watch+side,3.4f),.1f,.24f,.35f,.92f);
                float dip = wear*(1 + moving*0.55f*stride*side) + .47f*slip;
                Turn(spine,14*dip,0,9*side*dip);
                Turn(chest,7*wear,0,4*side*dip);
                Turn(skull,-10*dip+18*slip,0,-11*side*wear+5*slip*Mathf.Sin(watch*36));
                Turn(armed ? right : left,16*dip,0,0);
                Turn(armed ? handR : handL,13*wear+15*slip,0,side*8*slip);
            }
            if (elapsed < 1) impact.Apply(elapsed,basis,weight,spine,chest,skull,left,right,elbowR,handR,handL);
            for (int i=0; i<bones.Length; ++i) displayed[i] = bones[i].localRotation;
            displayedFrame = Time.frameCount;
        }

        internal static void CastPose(Quaternion basis,float weight,float phase,bool raising,
            Transform chest,Transform skull,Transform left,Transform elbowL,Transform handL,Transform right,Transform elbowR,Transform handR)
        {
            void Turn(Transform bone,float x,float y,float z) =>
                bone.rotation=basis*Quaternion.Euler(x*weight,y*weight,z*weight)*Quaternion.Inverse(basis)*bone.rotation;
            void Aim(Transform joint,Transform end,float angle,float outward){
                float rad=angle*Mathf.Deg2Rad;
                var goal=basis*new Vector3(outward,-Mathf.Cos(rad),Mathf.Sin(rad));
                var delta=Quaternion.FromToRotation(end.position-joint.position,goal);
                joint.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*joint.rotation;
            }
            float lift=Ramp(.14f,.85f,phase);
            float snap=Ramp(.86f,1.03f,phase);
            float reach=raising ? 30+98*lift : 70+30*lift;
            Turn(chest,10-22*lift+28*snap,12*(1-snap),0);
            Turn(skull,-12+20*lift-16*snap,0,7);
            // Hold the seal beyond the shoulder so the chanting skull
            // stays visible. Whip the wrist inward on the final syllable.
            Aim(right,elbowR,reach-28*snap,.94f-.73f*snap);
            Aim(elbowR,handR,123+35*lift-65*snap,.48f-.66f*snap);
            Aim(left,elbowL,reach-22*snap,-.62f);
            Aim(elbowL,handL,128+27*lift-42*snap,.14f);
            Turn(handR,-32+59*snap,0,18);
            Turn(handL,-34+40*snap,0,-18);
        }

        internal struct Impact
        {
            internal float lateral, forward, twist, compression;
            internal bool heavy;
            bool blocked;
            float force;

            internal void Set(Transform root,DamageInfo hit,float side,bool broken=false,bool guarded=false)
            {
                Vector3 dir = root.InverseTransformDirection(hit.direction);
                Vector2 push = new Vector2(dir.x,dir.z).normalized;
                lateral = push.x;
                forward = push.sqrMagnitude > 0 ? push.y : -1;
                float offset = root.InverseTransformPoint(hit.point).x;
                twist = Mathf.Abs(lateral) > 0.25f ? lateral : Mathf.Abs(offset) > 0.06f ? Mathf.Sign(offset) : side;
                blocked = guarded;
                compression = blocked ? 0 : hit.DownwardStrike;
                heavy = broken || (!blocked && (hit.amount >= 11 || hit.poiseDamage >= 38));
                force = heavy ? 1 : blocked ? 0.38f : 0.62f;
            }

            internal void Apply(float elapsed,Quaternion basis,float weight,Transform spine,Transform chest,
                Transform skull,Transform left,Transform right,Transform elbowR,Transform handR,Transform handL)
            {
                var inverse=Quaternion.Inverse(basis);
                void Turn(Transform bone,float pitch,float yaw,float roll) =>
                    bone.rotation=basis*Quaternion.Euler(pitch*weight,yaw*weight,roll*weight)*inverse*bone.rotation;
                float t = elapsed*(heavy ? 1 : blocked ? 1.95f : 1.55f);
                if (t >= 1) return;
                // The rib cage leads. The loose skull and wrists catch up, then overshoot.
                float kick = force*Pose(t,0,0.105f,0.14f,0.41f);
                float lag = force*Pose(t,0.045f,0.17f,0.19f,0.45f);
                float slump = force*Pose(t,0.19f,0.43f,0.54f,1);
                float shake = force*Mathf.Sin(43*t)*Pose(t,0.08f,0.17f,0.2f,0.67f);
                Turn(spine,18*forward*kick+16*slump+21*compression*kick,twist*(15*kick-7*slump),-18*lateral*kick);
                Turn(chest,14*forward*kick+9*slump,twist*(13*lag+3*shake),-13*lateral*lag+8*twist*slump);
                Turn(skull,forward*(28*lag-18*kick)+12*slump+7*shake+25*compression*lag,twist*12*lag,twist*8*shake);
                Turn(left,blocked ? 44*kick : -23*lag,0,-30*kick);
                Turn(right,-17*lag+9*slump,0,35*kick);
                Turn(elbowR,-19*lag+7*shake,0,0);
                Turn(handR,10*shake,0,6*twist*shake);
                Turn(handL,-8*shake,0,0);
            }
        }

        void Equipped(bool attacking)
        {
            float ready = combat.Guard.Raised;
            float gaitSwing = stride*moving;
            float study = Pose(time,3.75f,4.62f,5.9f,6.85f)*fade*(1-attention.focus);
            float upper = 6 + 13*ready + 26*study + 12*gaitSwing;
            float lower = 54 + 25*ready + 43*study + 10*gaitSwing;
            float outArm = 0.36f, outHand = 0.21f-0.33f*study;
            float pitch = 12 + 44*ready + 57*study + 9*gaitSwing;
            float yaw = 34 - 24*ready - 35*study;
            float shield = ready + .33f*combat.Guard.BracePose;
            if (attacking)
            {
                float t = combat.PoseTime, s = t-combat.Impact;
                bool cleave = combat.Current == SkeletonCombat.Move.Cleave;
                float release = cleave ? 0.31f : 0.23f;
                float power = combat.Strength * Pose(t,0,combat.Impact-release-0.06f,
                    combat.Impact+0.2f,combat.Impact+combat.ReturnTime);
                float lead = Ramp(-release-0.10f,-0.03f,s);
                float reach = Ramp(-release,0,s);
                float arc = Ramp(-release+0.04f,0.04f,s);
                float follow = Ramp(0,cleave ? 0.26f : 0.18f,s);
                weight = power;
                switch (combat.Current)
                {
                    case SkeletonCombat.Move.Sweep:
                        Torso(-5+38*lead,55-84*lead-24*follow,-12+23*lead);
                        upper = Mathf.Lerp(upper,42+32*reach-12*follow,power);
                        lower = Mathf.Lerp(lower,105-24*reach-8*follow,power);
                        outArm = Mathf.Lerp(outArm,1.63f-1.7f*reach-0.22f*follow,power);
                        outHand = Mathf.Lerp(outHand,0.97f-1.15f*reach-0.41f*follow,power);
                        pitch = Mathf.Lerp(pitch,44-43*arc-18*follow,power);
                        yaw = Mathf.Lerp(yaw,126-137*arc-51*follow,power);
                        break;
                    case SkeletonCombat.Move.Lunge:
                        Torso(7+28*lead-5*follow,24-50*lead,5*lead);
                        upper = Mathf.Lerp(upper,-24+104*reach-18*follow,power);
                        lower = Mathf.Lerp(lower,102-17*reach-18*follow,power);
                        outHand = Mathf.Lerp(outHand,-0.25f,power);
                        outArm = Mathf.Lerp(outArm,0.53f-0.62f*reach,power);
                        pitch = Mathf.Lerp(pitch,24-22*lead-8*follow,power);
                        yaw = Mathf.Lerp(yaw,-14+13*reach,power);
                        break;
                    default:
                        Torso(-18+64*lead+12*follow,27-44*lead,10-15*lead);
                        upper = Mathf.Lerp(upper,139-63*reach-44*follow,power);
                        lower = Mathf.Lerp(lower,158-79*reach-41*follow,power);
                        outArm = Mathf.Lerp(outArm,0.47f-0.48f*reach,power);
                        outHand = Mathf.Lerp(outHand,-0.3f,power);
                        pitch = Mathf.Lerp(pitch,124-127*arc-55*follow,power);
                        yaw = Mathf.Lerp(yaw,11-13*lead,power);
                        break;
                }
                float drawBack = combat.Current == SkeletonCombat.Move.Sweep ? -0.83f : -0.40f;
                shield = Mathf.Lerp(ready,drawBack,Mathf.Min(1,power*1.65f));
                weight = 1;
            }
            float catchBlade=combat.Guard.Blade;
            float brace=combat.Guard.Block;
            upper=Mathf.Lerp(upper,47,catchBlade);
            lower=Mathf.Lerp(lower,99,catchBlade);
            outArm=Mathf.Lerp(outArm,.17f,catchBlade);
            outHand=Mathf.Lerp(outHand,-.48f,catchBlade);
            pitch=Mathf.Lerp(pitch,38,catchBlade);
            yaw=Mathf.Lerp(yaw,-80,catchBlade);
            shield=Mathf.Lerp(shield,.38f,catchBlade);
            shield=Mathf.Lerp(shield,1.42f,brace);
            if (!attacking && body.DoorBrace>0)
            {
                float push=body.DoorBrace;
                shield=Mathf.Lerp(shield,1.12f,push);
                upper=Mathf.Lerp(upper,-18,push);
                lower=Mathf.Lerp(lower,38,push);
                pitch=Mathf.Lerp(pitch,76,push);
                yaw=Mathf.Lerp(yaw,40,push);
                Torso(9*push,13*push,-4*push);
            }
            if(health.Wear && health.Wear.Broken)shield*=.19f;
            Aim(right,elbowR,upper,outArm);
            Aim(elbowR,handR,lower,outHand);
            handR.rotation = basis * Quaternion.Euler(-pitch,yaw,0) * Quaternion.Euler(152,0,0);
            Aim(left,elbowL,8+31*shield-6*gaitSwing,-0.55f+0.28f*shield);
            Aim(elbowL,handL,66+27*shield,0.1f+0.56f*shield-.56f*brace);
            handL.rotation = basis * Quaternion.Euler(-7,-43+35*shield,0) * Quaternion.Euler(90,0,0);
        }

        void Attack()
        {
            float t = combat.PoseTime, s = t-combat.Impact, end = combat.ReturnTime;
            bool heavy = combat.Current == SkeletonCombat.Move.Smash;
            float release = heavy ? 0.25f : combat.Current==SkeletonCombat.Move.Pounce ? .22f : combat.Wide?.29f:.19f;
            float drive = Ramp(-release-0.08f,-0.015f,s);
            float arm = Ramp(-release,0,s);
            float follow = Ramp(0,impact.heavy ? 0.21f : 0.15f,s);
            float settle = Ramp(end*0.28f,end,s);
            weight = combat.Strength * Ramp(0,combat.Impact-release-0.055f,t) * (1-settle);
            if (weight <= 0) return;
            if(combat.Wide)
            {
                // Uncoil from the pelvis. The fingertips pass centre on the hit
                // frame and carry across the opposite shoulder before recovery.
                bool useRight=combat.Current==SkeletonCombat.Move.Rake;
                if(health.Wear && health.Wear.MissingArm(useRight))useRight=!useRight;
                float sign=useRight?1:-1;
                var upper=useRight?right:left;
                var fore=useRight?elbowR:elbowL;
                var palm=useRight?handR:handL;
                float unwind=Ramp(-.36f,.04f,s);
                float cut=Ramp(-.245f,.19f,s);
                float high= combat.Current==SkeletonCombat.Move.Rake?1:-1;
                plantedHips=hips.localPosition;
                shifting=true;
                hips.position+=basis*new Vector3(sign*(.048f-.095f*drive),-.045f-.035f*arm,
                    -.055f+.147f*drive-.06f*follow)*weight;
                Torso(-9+58*unwind+7*follow,sign*(66-95*unwind-32*follow),sign*(-11+25*arm));
                float azimuth=sign*Mathf.Lerp(109,-81,cut);
                void Reach(Transform a,Transform b,float yaw,float vertical)
                {
                    Vector3 goal=basis*Quaternion.Euler(vertical,yaw,0)*Vector3.forward;
                    a.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(b.position-a.position,goal),weight)*a.rotation;
                }
                Reach(upper,fore,azimuth,8-high*(27-46*cut));
                Reach(fore,palm,azimuth+sign*(22-39*cut),-9-high*(32-54*cut)+19*follow);
                Turn(palm,-17+36*arm,sign*(24-52*arm),-sign*18);
                Aim(useRight?left:right,useRight?elbowL:elbowR,64-99*drive,-sign*(.23f+1.18f*drive));
                Aim(useRight?elbowL:elbowR,useRight?handL:handR,109-85*drive,sign*(.51f-.74f*drive));
                return;
            }
            switch (combat.Current)
            {
                case SkeletonCombat.Move.Pounce:
                    // Fold low, flare both elbows and throw the ribcage forward.
                    // The trailing leg pushes off as the opposite knee comes up.
                    plantedHips=hips.localPosition;
                    shifting=true;
                    float stride=Ramp(-.23f,-.06f,s)*(1-Ramp(-.06f,.12f,s));
                    float plant=Ramp(-.055f,.07f,s)*(1-Ramp(.07f,.32f,s));
                    hips.position+=basis*new Vector3(0,-.105f+.15f*stride-.032f*plant,
                        -.105f+.24f*drive-.08f*follow)*weight;
                    Turn(thighL,-28-10*stride+9*follow,0,-6);
                    Turn(thighR,-20+42*drive-14*follow,0,5);
                    Turn(shinL,47-19*stride-24*follow,0,0);
                    Turn(shinR,41-33*drive+13*follow+9*plant,0,0);
                    Torso(-12+66*drive+9*plant-14*follow,19-34*drive+8*follow,-6+12*arm);
                    Aim(left,elbowL,58+28*arm-43*follow,-1.33f+1.12f*arm);
                    Aim(right,elbowR,72+18*arm-36*follow,1.47f-1.31f*arm);
                    Aim(elbowL,handL,140-56*arm-30*follow,.38f-.25f*arm+.44f*follow);
                    Aim(elbowR,handR,152-62*arm-34*follow,-.26f+.19f*arm-.63f*follow);
                    Turn(handL,-27+47*arm,-18,14);
                    Turn(handR,-31+49*arm,18,-14);
                    break;
                case SkeletonCombat.Move.Rake:
                    // The ribs unwind before the hand sweeps across the centre line.
                    Torso(-5+62*drive-10*follow,54-82*drive-24*follow,-12+25*drive);
                    Aim(left,elbowL,45-62*drive,-0.45f);
                    Aim(elbowL,handL,92-60*drive,0.24f-0.32f*drive);
                    Aim(right,elbowR,50+31*arm-37*follow,1.85f-1.90f*arm-0.83f*follow);
                    Aim(elbowR,handR,105-18*arm-35*follow,0.89f-1.12f*arm-1.42f*follow);
                    Turn(handR,-8,22-37*arm,-13);
                    Turn(handL,10,0,8);
                    break;
                case SkeletonCombat.Move.Thrust:
                    Torso(-6+60*drive-11*follow,-34+65*drive,-4-7*drive);
                    Aim(left,elbowL,-28+108*arm-18*follow,-0.48f+0.54f*arm);
                    Aim(elbowL,handL,113-25*arm-12*follow,0.6f-0.4f*arm);
                    Aim(right,elbowR,28-62*drive,0.42f);
                    Aim(elbowR,handR,90-75*drive,-0.34f+0.57f*drive);
                    Turn(handL,-11+18*follow,0,-8);
                    Turn(handR,22,0,10);
                    break;
                default:
                    // Drive the two-handed strike from the ankles. Tip both
                    // legs about the planted feet without advancing the agent.
                    plantedHips = hips.localPosition;
                    shifting = true;
                    var lean = Quaternion.AngleAxis(4.5f * weight * drive * (1-.45f*follow), basis * Vector3.right);
                    Vector3 pivot = (footL.position + footR.position) * .5f;
                    hips.position = pivot + lean * (hips.position-pivot);
                    thighL.rotation = lean * thighL.rotation;
                    thighR.rotation = lean * thighR.rotation;
                    Torso(-15+65*drive+10*follow,-6+9*drive,3-7*drive);
                    float upper = 136-75*arm-33*follow+(combat.Bare?19*(1-arm)-13*follow:0);
                    float lower = 156-87*arm-28*follow+(combat.Bare?26*(1-arm)-12*follow:0);
                    float flare=.34f-.29f*arm+(combat.Bare?.49f*(1-arm)+.44f*follow:0);
                    Aim(left,elbowL,upper,-flare);
                    Aim(right,elbowR,upper+3,flare);
                    Aim(elbowL,handL,lower,0.43f-0.19f*arm);
                    Aim(elbowR,handR,lower+2,-0.43f+0.19f*arm);
                    Turn(handL,-15*arm+32*follow,0,-10);
                    Turn(handR,-15*arm+32*follow,0,10);
                    break;
            }
        }

        void Torso(float pitch, float yaw, float tilt)
        {
            Turn(spine,pitch*0.45f,yaw*0.3f,tilt*0.3f);
            Turn(ribs,pitch*0.35f,yaw*0.4f,tilt*0.4f);
            Turn(chest,pitch*0.2f,yaw*0.3f,tilt*0.3f);
            Turn(neck,-pitch*0.28f,-yaw*0.34f,0);
            Turn(skull,-pitch*0.36f,-yaw*0.46f,-tilt*0.5f);
        }

        // Steer each segment from its animated direction so the shoulder and
        // elbow stay connected even during the forward/backward blend.
        void Aim(Transform joint, Transform end, float angle, float outward)
        {
            float radians = angle*Mathf.Deg2Rad;
            Vector3 goal = basis * new Vector3(outward,-Mathf.Cos(radians),Mathf.Sin(radians));
            Quaternion delta = Quaternion.FromToRotation(end.position-joint.position,goal);
            joint.rotation = Quaternion.Slerp(Quaternion.identity,delta,weight)*joint.rotation;
        }

        void Walk()
        {
            // Read the feet after the Animator. The wrists trail a change of
            // lead foot, even if pathing changes speed halfway through a step.
            float lead = Mathf.Clamp((inverse*(footL.position-footR.position)).z/0.84f,-1,1);
            int foot = lead > .21f ? 1 : lead < -.21f ? -1 : leadingFoot;
            if (foot != leadingFoot)
            {
                leadingFoot = foot;
                if (TryGetComponent<CreatureAudio>(out var sound)) sound.Step();
            }
            stride = Mathf.Lerp(stride,lead,1-Mathf.Exp(-22*Time.deltaTime));
            trailing = Mathf.Lerp(trailing,stride,1-Mathf.Exp(-8*Time.deltaTime));
            float search = gait.x, chase = gait.y, back = gait.z;
            float patrol = Mathf.Max(0,1-search-chase-back);
            float scan = Mathf.Sin(watch*2.6f)*search;
            float lean = 3*patrol + 11*search + 17*chase - 9*back;
            float drop = stride*stride;
            float twist = -stride*(5+6*chase) + 6*scan;
            Turn(spine,lean*0.42f,twist*0.4f,2*stride);
            Turn(ribs,lean*0.38f,twist*0.35f,3*patrol*side);
            Turn(chest,lean*0.2f+3*drop,twist*0.25f,4*back);
            Turn(neck,7*search-5*chase,9*scan,-3*stride);
            Turn(skull,5*patrol-lean*0.7f-4*drop,15*scan-twist,7*scan-4*back);

            float swing = stride*(24*patrol + 10*search + 22*chase + 6*back);
            float loose = trailing*(30*patrol+14*search+18*chase+9*back);
            float spread = 0.24f + 0.12f*chase + 0.11f*back;
            Aim(left,elbowL,2*patrol+21*search+38*chase+18*back-swing,-spread);
            Aim(elbowL,handL,14*patrol+60*search+77*chase+98*back-loose,0.03f+0.13f*back);
            Aim(right,elbowR,6*patrol-5*search+30*chase+32*back+swing,spread);
            Aim(elbowR,handR,18*patrol+20*search+84*chase+125*back+loose,-0.03f-0.17f*back);
            Turn(handL,16+4*chase-47*back+9*trailing,0,-8);
            Turn(handR,15+7*chase-38*back-9*trailing,0,9);
        }

        void Idle()
        {
            float t = time;
            // Skull leads. The ribs arrive late and the second glance is shorter.
            float scan = side*(Pose(t,0.35f,0.72f,1.54f,2.04f) - 0.74f*Pose(t,1.6f,2.1f,2.66f,3.33f));
            float follow = side*(Pose(t,0.62f,1.16f,1.72f,2.33f) - 0.58f*Pose(t,1.91f,2.41f,2.74f,3.49f));
            float cock = side*Pose(t,0.88f,1.27f,1.52f,1.91f);
            float inspect = Pose(t,3.82f,4.63f,6.05f,6.87f);
            float raise = Pose(t,3.75f,4.58f,6.03f,6.86f);
            float fold = Pose(t,3.96f,4.76f,5.97f,6.69f);
            float turn = Pose(t,4.83f,5.26f,5.68f,6.03f);
            float curl = Pose(t,4.86f,5.07f,5.24f,5.46f) + Pose(t,5.48f,5.65f,5.74f,5.98f);
            // The stack gives way from the top. Reassemble from the pelvis up.
            float sag = Pose(t,7.64f,8.62f,9.02f,9.41f);
            float slump = Pose(t,7.47f,8.39f,9.17f,9.58f);
            float droop = Pose(t,7.28f,8.12f,9.35f,9.77f);
            float catchUp = Pose(t,9.55f,9.83f,9.88f,10.32f);
            float loose = Pose(t,7.81f,8.72f,9.44f,9.94f);

            Turn(spine,3 + 9*sag,5*follow,2*sag*side);
            Turn(ribs,4 + 10*slump - 4*catchUp,7*follow - 5*inspect,3*slump*side);
            Turn(chest,2 + 6*slump - 5*catchUp,6*follow - 4*inspect,-4*inspect);
            Turn(neck,5 + 12*droop - 8*catchUp,13*scan + 8*inspect,6*cock);
            Turn(skull,7 - 13*Mathf.Abs(scan) + 11*inspect - 13*fold + 13*droop - 14*catchUp,
                42*scan + 31*inspect,14*cock - 13*turn + 12*droop*side);

            Turn(left,-11 - 22*slump + 7*loose,-4*follow,-6 - 6*loose);
            Turn(elbowL,-12 - 9*inspect + 8*loose,0,3);
            Turn(handL,12 + 11*loose,0,-7);
            Turn(right,-12 - 20*slump + 6*loose - 45*raise,0,5 + 9*raise);
            Turn(elbowR,-13 + 8*loose - 78*fold,-22*fold,-2);
            Turn(handR,13 - 42*fold,45*turn,-12*fold);
            InspectCurl = weight * curl;
        }
    }
}
