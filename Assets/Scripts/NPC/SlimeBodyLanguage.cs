using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Slime_02 uses a vertical chain through the face and radial chains along
    // the floor. Only those visual bones move. The root belongs to navigation.
    [DisallowMultipleComponent]
    public sealed class SlimeBodyLanguage : MonoBehaviour
    {
        [Range(0, 1.35f)] public float intensity = 1f;
        [Range(0.5f, 1.5f)] public float tempo = 1f;
        [Range(0, 1)] public float movingInfluence = 1f;
        [SerializeField] internal GameObject[] scavengedProps;
        SlimeStomach stomach;

        struct Joint
        {
            public Transform bone;
            public Vector3 rest, scale, animated, animatedScale;
            public Quaternion rotation, animatedRotation;
            public float height, angle, radius;
            public bool rim;
        }

        Joint[] joints;
        NpcLocomotion body;
        NpcBrain brain;
        SlimeCombat combat;
        SlimeAttention attention;
        Vector3 intent;
        Vector2 flow;
        float stride, wound;
        SkinnedMeshRenderer skin;
        Bounds bounds;
        float floorY;
        bool floorFound;
        Transform armature;
        Vector3 rigPosition, rigScale;
        bool pooled;
        float clock, pace, paceRate, squash, springRate;
        Vector2 travel, lag, lagRate;
        bool applied;

        void Awake()
        {
            body = GetComponent<NpcLocomotion>();
            brain = GetComponent<NpcBrain>();
            combat = GetComponent<SlimeCombat>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            Transform hub = transform.Find("Armature/Bone");
            if (!hub || !hub.Find("Bone.Neck") || !skin)
            {
                enabled = false;
                return;
            }

            bounds = skin.localBounds;
            armature = hub.parent;
            if (combat && !TryGetComponent(out stomach))
                stomach = gameObject.AddComponent<SlimeStomach>();
            var rig = new List<Joint>();
            foreach (Transform bone in hub.GetComponentsInChildren<Transform>(true))
            {
                if (bone.childCount == 0) continue;
                Vector3 p = transform.InverseTransformPoint(bone.position);
                float radius = new Vector2(p.x, p.z).magnitude;
                rig.Add(new Joint {
                    bone = bone, rest = bone.localPosition, rotation = bone.localRotation,
                    scale = bone.localScale, rim = radius > 0.1f,
                    height = Mathf.Clamp01(p.y / 0.447f), radius = radius,
                    angle = Mathf.Atan2(p.x, p.z)
                });
            }
            joints = rig.ToArray();
            // Offset each slime without changing dungeon generation's random stream.
            int id = GetEntityId().GetHashCode();
            if (brain && TryGetComponent(out NpcPerception senses))
                attention = new SlimeAttention(senses,id);
            clock = (id & 1023) * 0.618034f;
            stride = clock;
        }

        void OnEnable()
        {
            if (joints == null) return;
            attention?.Enable();
            var expanded = bounds;
            expanded.Expand(bounds.size * 1.25f);
            skin.localBounds = expanded;
        }

        void OnDisable()
        {
            attention?.Disable();
            Restore();
            if (skin && joints != null) skin.localBounds = bounds;
        }

        // Some bones have no keyed scale or rotation. Restore the incoming
        // clip before Animator evaluation so offsets never feed back.
        void Restore()
        {
            if (pooled)
            {
                armature.localPosition = rigPosition;
                armature.localScale = rigScale;
                pooled = false;
            }
            if (!applied) return;
            for (int i = 0; i < joints.Length; ++i)
            {
                ref Joint j = ref joints[i];
                j.bone.SetLocalPositionAndRotation(j.animated, j.animatedRotation);
                j.bone.localScale = j.animatedScale;
            }
            applied = false;
        }

        void Update()
        {
            Restore();
            float dt = Time.deltaTime;
            if (combat && combat.DeathAge < 0)
                wound = Mathf.Lerp(wound, combat.Wound, 1-Mathf.Exp(-4*dt));
            clock += dt * tempo * (attention?.Rhythm ?? 1);
            Vector2 v = body && body.isActiveAndEnabled ? body.LocalVelocity : Vector2.zero;
            float last = pace;
            pace = Mathf.SmoothDamp(pace, Mathf.InverseLerp(0.015f, 0.19f, v.magnitude),
                ref paceRate, 0.15f, Mathf.Infinity, dt);
            // Accelerating leaves the crown behind. On stopping it catches up,
            // overshoots and sends a compression wave back down the body.
            Vector2 current = Vector2.ClampMagnitude(v / 0.25f, 1);
            // Keep one continuous pulse through turns and changes of intent.
            // The unweighted remainder is the relaxed wandering gait.
            Vector3 target = Vector3.zero;
            if (brain && brain.IsInvestigating) target = Vector3.right;
            else if (brain && brain.IsAlerted)
                target = brain.IsRepositioning ? Vector3.forward : Vector3.up;
            float follow = 1 - Mathf.Exp(-10 * dt);
            intent = Vector3.Lerp(intent, target, follow);
            flow = Vector2.Lerp(flow, current, follow);
            float frequency = 0.61f + 0.10f*Mathf.Sin(clock*2) + 0.17f*intent.x
                + 0.64f*intent.y + 1.16f*intent.z;
            float priorPulse = Mathf.Repeat(stride, 2*Mathf.PI);
            stride = Mathf.Repeat(stride + dt * tempo * frequency * 2*Mathf.PI *
                Mathf.Clamp(v.magnitude / 0.25f, 0, 1.5f), 4*Mathf.PI);
            if (Mathf.Repeat(stride, 2*Mathf.PI) < priorPulse && TryGetComponent<CreatureAudio>(out var sound))
                sound.Step();
            lagRate -= (current - travel) * 2.4f;
            travel = current;
            springRate += (pace - last) * 2.7f;
            for (float left = Mathf.Min(dt,0.15f); left > 0; left -= 1f/120f)
            {
                float h = Mathf.Min(left,1f/120f);
                springRate -= (squash * 154f + springRate * 7.3f) * h;
                squash += springRate * h;
                lagRate -= (lag * 97f + lagRate * 6.3f) * h;
                lag += lagRate * h;
            }
        }

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,t));

        // Keep impacts in world space while the slime turns. The wave starts
        // at the struck edge and reaches the opposite lobes last.
        struct Wave
        {
            public Vector2 direction;
            public float age, strength, recoil, squeeze;

            public float Rim(float x, float z, float radius)
            {
                if (strength == 0) return 0;
                float along = x*direction.x + z*direction.y;
                float s = age - 0.105f*(1+along) - 0.16f*radius;
                return s <= 0 ? 0 : strength*0.30f*Mathf.Sin(25*s)*Mathf.Exp(-5.5f*s);
            }
        }

        Wave Sample(SlimeCombat.Impact hit)
        {
            float age = Time.time - hit.time;
            if (hit.strength <= 0 || age >= 1.35f) return default;
            Vector3 dir = transform.InverseTransformDirection(hit.direction);
            float strength = hit.strength*(1-Ease(1,1.35f,age));
            float decay = Mathf.Exp(-(hit.heavy ? 3.3f : 5.5f)*age);
            return new Wave {
                direction = new Vector2(dir.x,dir.z), age = age, strength = strength,
                recoil = strength*Mathf.Sin(17*age)*decay*(1-.45f*hit.compression),
                squeeze = strength*Mathf.Sin(21*age)*decay*(1+.44f*hit.compression)
            };
        }

        void LateUpdate()
        {
            if (intensity <= 0 || (!skin.isVisible && !skin.updateWhenOffscreen)) return;
            float t = clock;
            bool busy = combat && (combat.Active || combat.Staggered || combat.DeathAge >= 0 ||
                (combat.Latest.strength > 0 && Time.time-combat.Latest.time < 0.55f));
            var notice = attention?.Evaluate(brain,busy) ?? default;
            float search = intent.x, chase = intent.y, flee = intent.z;
            float idle = (1f - pace) * Mathf.Max(0, 1-search-chase-flee)*(1-notice.focus);
            float blend = Mathf.Clamp01(intensity) * Mathf.Lerp(1, movingInfluence, pace);
            float amplitude = Mathf.Max(1, intensity);
            float breath = Mathf.Sin(t * 2.84f + 0.42f * Mathf.Sin(1.31f*t));
            float beat = Mathf.Repeat(t, 10.8f);
            float peek = Ease(1.55f,2.35f,beat) * (1-Ease(3.25f,3.92f,beat));
            float melt = Ease(5.4f,6.62f,beat) * (1-Ease(7.35f,7.77f,beat));
            float rebound = Mathf.Max(0, beat-7.56f);
            float bounce = Mathf.Sin(12*rebound) * Mathf.Exp(-3.6f*rebound)
                * Ease(0,0.09f,rebound) * (1-Ease(9,10,beat));
            float lift = amplitude * (0.076f*breath + idle*(0.154f*peek - 0.244f*melt + 0.18f*bounce)
                + Mathf.Clamp(squash,-0.17f,0.14f));
            // Gather low, send the crown forward, then draw the skirt in.
            // A second harmonic shortens the release during pursuit.
            float pulse = stride + 0.48f*chase*Mathf.Sin(stride);
            float drive = Mathf.Sin(pulse);
            float gather = Mathf.Cos(pulse);
            float sway = Mathf.Sin(0.5f*stride);
            lift += amplitude * (0.215f*search - 0.09f*chase - 0.275f*flee
                + pace*(0.108f + 0.095f*chase - 0.04f*flee)*drive);
            lift = Mathf.Clamp(lift, -0.46f, 0.48f);
            float look = idle*peek * Mathf.Cos(3.5f*(beat-2.18f)) * Mathf.Cos(Mathf.Floor(t/10.8f)*Mathf.PI)
                + search*Mathf.Sin(3.4f*t)*(1-notice.focus);
            float lean = 10 + 11*chase + (12 + 13*chase)*gather;
            float bend = 5.5f*idle*Mathf.Sin(1.43f*t) + 11f*look + 50f*lag.x
                + lean*flow.x + pace*(10*sway + 7*flee*drive);
            float pitch = idle*(4.5f*Mathf.Sin(1.7f*t+0.8f) + 9*peek) + 48f*lag.y
                + lean*flow.y + 10*search + 8*chase + 14*flee;
            lift = Mathf.Clamp(lift + notice.lift,-0.46f,0.48f);
            bend += notice.lean.x;
            pitch += notice.lean.y;
            float thrust = 0, lash = 0, curl = 0, splash = 0;
            float ageDead = combat ? combat.DeathAge : -1;
            float death = Ease(0.16f,0.54f,ageDead);
            // Pull the face beneath the separate pool while its leading edge spreads.
            float drain = Ease(.37f,.72f,ageDead);
            if (ageDead >= 0 && !floorFound)
            {
                floorFound = true;
                floorY = Physics.Raycast(transform.position+Vector3.up*.3f,Vector3.down,out var hit,
                    1.15f,1,QueryTriggerInteraction.Ignore) ? hit.point.y : transform.position.y;
            }
            float weak = wound*wound;
            float limp = wound*(0.45f + 0.55f*pace);
            float stagger = Mathf.Sin(5.2f*t + 1.1f*Mathf.Sin(3.1f*t));
            lift -= limp*(0.18f + 0.115f*stagger) + weak*(.19f + .06f*stagger);
            bend += limp*(15 + 18*Mathf.Sin(4.3f*t));
            pitch += limp*(7 + 11*stagger);
            float hold = 0;
            if (combat && combat.Pose != SlimeCombat.Move.None)
            {
                float age = combat.PoseAge, impact = combat.ImpactTime;
                float s = age - impact;
                hold = combat.PoseWeight * Ease(0, 0.23f, age) * (1-Ease(combat.Recovery-0.34f,combat.Recovery,s));
                float coil = Ease(0,impact-0.19f,age) * (1-Ease(-0.19f,0,s));
                float ring = Mathf.Max(0,s-0.13f);
                float wobble = Mathf.Sin(14*ring)*Mathf.Exp(-4*ring);
                float height, tilt;
                switch (combat.Pose)
                {
                    case SlimeCombat.Move.Spit:
                        // Draw the skirt inward, balloon up and then recoil.
                        float drawIn=Ease(0,.18f,age)*(1-Ease(.18f,.44f,age));
                        float vent=Ease(-.14f,0,s)*(1-Ease(.045f,.32f,s));
                        height=.44f*coil-.32f*drawIn-.34f*vent+.19f*wobble;
                        tilt=-19*coil+26*vent-12*wobble;
                        thrust=.33f*vent;
                        break;
                    case SlimeCombat.Move.Lunge:
                        thrust = Ease(-0.2f,0,s)*(1-Ease(0.065f,0.48f,s));
                        height = -0.46f*coil - 0.11f*thrust - 0.25f*wobble;
                        tilt = -24*coil + 9*thrust - 16*wobble;
                        break;
                    case SlimeCombat.Move.Lash:
                        curl = coil;
                        lash = Ease(-0.145f,0,s)*(1-Ease(0.055f,0.38f,s));
                        height = 0.19f*coil - 0.13f*lash + 0.18f*wobble;
                        tilt = 8*coil - 18*lash;
                        break;
                    default:
                        splash = Ease(-0.17f,0,s)*(1-Ease(0.18f,0.66f,s));
                        height = 0.83f*coil - 0.57f*splash + 0.26f*Mathf.Sin(13*s)*Ease(0.32f,0.65f,s);
                        tilt = -8*coil + 9*splash;
                        break;
                }
                lift = Mathf.Lerp(lift,height,hold);
                pitch = Mathf.Lerp(pitch,tilt,hold);
                bend = Mathf.Lerp(bend,24*curl - 21*lash,hold);
                look *= 1-hold;
                thrust *= combat.PoseWeight;
                curl *= combat.PoseWeight;
                lash *= combat.PoseWeight;
                splash *= combat.PoseWeight;
            }
            Wave a = combat ? Sample(combat.Latest) : default;
            Wave b = combat ? Sample(combat.Earlier) : default;
            float response = (1-death)*(1-0.78f*hold);
            // Pool around the pickup, pull it inward and send a pulse up the face.
            float gulp = 0, reachLoot = 0;
            Vector3 food = Vector3.zero;
            if (stomach && stomach.MealAge < .96f && ageDead < 0)
            {
                float age = stomach.MealAge;
                food = stomach.FoodDirection;
                reachLoot = Ease(0,.21f,age)*(1-Ease(.25f,.48f,age))*(1-hold);
                gulp = Ease(.26f,.48f,age)*(1-Ease(.49f,.69f,age))*(1-hold);
                float settle = Ease(.5f,.67f,age)*(1-Ease(.67f,.94f,age))*(1-hold);
                lift += -.32f*reachLoot + .45f*gulp - .16f*settle;
                bend += food.x*(22*reachLoot-10*gulp);
                pitch += food.z*(22*reachLoot-10*gulp);
            }
            Vector2 kick = Vector2.ClampMagnitude(a.direction*a.recoil+b.direction*b.recoil, 0.85f)*response;
            bend += 46*kick.x;
            pitch += 46*kick.y;
            lift = Mathf.Clamp(lift - response*0.44f*(a.squeeze+b.squeeze), -0.62f,0.86f);
            lift = Mathf.Lerp(lift,-0.16f,death);
            float spread = Ease(0.28f,0.56f,ageDead) - 0.45f*Ease(0.56f,0.93f,ageDead);
            float width = 1f;
            for (int i = 0; i < joints.Length; ++i)
            {
                ref Joint j = ref joints[i];
                j.bone.GetLocalPositionAndRotation(out j.animated, out j.animatedRotation);
                j.animatedScale = j.bone.localScale;
                Vector3 pos = j.rest, scale = j.scale;
                Vector3 offset = Vector3.zero;
                Quaternion rot = j.rotation;
                if (j.rim)
                {
                    // Each lobe receives the pulse at a different time. Keep
                    // the lower edge on the ground, even at maximum spread.
                    float phase = 4.7f*t - 2*j.angle - 7*j.radius;
                    float ripple = 0.048f*Mathf.Sin(phase) + 0.027f*Mathf.Sin(2.1f*t + 3*j.angle);
                    float along = flow.x*Mathf.Sin(j.angle) + flow.y*Mathf.Cos(j.angle);
                    float side = flow.y*Mathf.Sin(j.angle) - flow.x*Mathf.Cos(j.angle);
                    // Reach first on the leading edge. Alternate the left and
                    // right lobes and let the outer tips trail their roots.
                    float reach = Mathf.Sin(pulse + 1.75f*along - 4*j.radius);
                    float crawl = (0.15f + 0.08f*chase)*reach + side*(0.115f*sway + 0.09f*flee*gather);
                    pos *= 1 - 0.42f*lift + amplitude*(ripple + pace*crawl) + 0.065f*melt*idle;
                    pos *= 1 + splash*0.48f + thrust*(0.28f - 0.15f*Mathf.Cos(j.angle));
                    float x = Mathf.Sin(j.angle), z = Mathf.Cos(j.angle);
                    float towardFood = Mathf.Max(0,food.x*x + food.z*z);
                    pos *= 1 + .34f*reachLoot*towardFood*towardFood - .09f*gulp;
                    if (Mathf.Abs(notice.reach) > 0.001f)
                    {
                        float facing = Mathf.Max(0,notice.direction.x*x + notice.direction.y*z);
                        pos *= 1 + notice.reach*facing*facing*facing;
                    }
                    float shock = a.Rim(x,z,j.radius) + b.Rim(x,z,j.radius);
                    pos *= 1 + response*(shock + limp*x*(0.19f + 0.09f*stagger)
                        + weak*(.13f+.055f*Mathf.Sin(t*4-j.angle*3))) + 0.36f*spread;
                    if (death > 0)
                    {
                        // A last wave reaches the tips. The outer lobes then
                        // recede at different rates before the centre drains.
                        float delay = 0.11f*Mathf.Sin(3*j.angle) + 0.08f*x;
                        float rippleAge = Mathf.Max(0,ageDead - 0.29f - j.radius*0.52f);
                        float ring = Mathf.Sin(21*rippleAge)*Mathf.Exp(-5*rippleAge);
                        float recede = Ease(.31f+delay,.62f+delay,ageDead);
                        pos *= 1 + 0.22f*ring*death - 0.72f*recede;
                    }
                    // The three links down the front lobe form a single whip.
                    if (Mathf.Abs(j.angle) < 0.1f)
                    {
                        offset.z = 0.23f*lash - 0.045f*curl;
                        offset.x = 0.11f*curl;
                        offset.y = 0.15f*curl + (j.radius < 0.3f ? 0.16f : j.radius < 0.38f ? 0.25f : 0.03f)*lash;
                    }
                }
                else if (j.height > 0)
                {
                    float y = j.height;
                    // The first two links also influence vertices underneath
                    // the puddle. Leave the contact patch flat while it spreads.
                    float flex = Ease(0.11f,0.34f,y);
                    offset.z = flex * (1-Ease(0.5f,0.87f,y)) * 0.155f * thrust;
                    offset += new Vector3(kick.x,0,kick.y)*0.047f*flex;
                    float wave = Mathf.Sin(5.7f*t - y*5.5f + 0.65f*breath);
                    float band = 0.047f*wave * (1 - 0.58f*y) * flex;
                    float stretch = lift * flex * 1.18f;
                    pos.y *= 1 + stretch + band;
                    // Cancel inherited width at each slice. A rising bulge
                    // passes through the body without scaling the entire face.
                    float radius = (1 + band) / Mathf.Sqrt(1 + stretch);
                    scale.x *= radius / width;
                    scale.z *= radius / width;
                    width = radius;
                    rot *= Quaternion.Euler((pitch + 2.6f*wave)*flex/7.5f, 2.85f*look*flex, -bend*flex/7.5f);
                }
                else offset.z = 0.57f*thrust;
                j.bone.SetLocalPositionAndRotation(Vector3.Lerp(j.animated,pos,blend),
                    Quaternion.Slerp(j.animatedRotation,rot,blend));
                j.bone.localScale = Vector3.Lerp(j.animatedScale,scale,blend);
                if (offset != Vector3.zero) j.bone.position += transform.TransformDirection(offset)*blend;
            }
            if (death>0 || wound>.001f)
            {
                // Compress the entire skeleton around the floor, including vertices
                // outside the central chain. Keep ejected loot at world scale.
                pooled = true;
                rigPosition = armature.localPosition;
                rigScale = armature.localScale;
                float pool = (1+spread*.085f-.14f*death)*(1-.997f*drain);
                float thickness = (1-.91f*death)*(1-.96f*drain);
                float leak=wound*(1-death);
                pool*=1-.072f*leak;
                thickness*=1-leak*(.29f+.046f*Mathf.Sin(t*8));
                Vector3 vertical = armature.InverseTransformDirection(Vector3.up);
                Vector3 factor = Vector3.one*pool + Vector3.Scale(vertical,vertical)*(thickness-pool);
                armature.localScale = Vector3.Scale(rigScale,factor);
                var foot = transform.position;
                var offset = armature.position-foot;
                armature.position = foot + Vector3.Scale(offset,new Vector3(pool,thickness,pool))
                    + Vector3.up*((floorY-foot.y+.032f)*death);
            }
            applied = true;
        }
    }
}
