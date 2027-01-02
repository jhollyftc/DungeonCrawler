using UnityEngine;

namespace DungeonGen
{
    // Pose targets are expressed in the goblin's facing frame, in metres on
    // Goblin_New. The prop hand has its own pose independent of the idle clip.
    internal sealed class GoblinPerformance
    {
        readonly Transform root, hips, spine, chest, neck, head, shoulder;
        readonly Limb left, right, legL, legR;
        float still, idleTime, listenTime, scale;
        readonly Vector3 gripAxis;
        readonly Transform[] gripBones;
        readonly MeshRenderer slimProp;
        static readonly Quaternion[] GripPose = {
            // Goblin_New local rotations, proximal to distal, thumb to pinky.
            Quaternion.Euler(49,0,22), Quaternion.Euler(24,0,-42), Quaternion.Euler(4,0,-27),
            Quaternion.Euler(71,0,0), Quaternion.Euler(54,0,0), Quaternion.Euler(34,0,0),
            Quaternion.Euler(73,0,0), Quaternion.Euler(55,0,0), Quaternion.Euler(36,0,0),
            Quaternion.Euler(74,0,0), Quaternion.Euler(55,0,0), Quaternion.Euler(38,0,0),
            Quaternion.Euler(65,0,0), Quaternion.Euler(54,0,0), Quaternion.Euler(38,0,0)
        };
        static readonly Quaternion[] SlimGripPose = {
            Quaternion.Euler(41,0,20), Quaternion.Euler(27,0,-43), Quaternion.Euler(14,0,-28),
            Quaternion.Euler(79,0,0), Quaternion.Euler(66,0,0), Quaternion.Euler(45,0,0),
            Quaternion.Euler(82,0,0), Quaternion.Euler(67,0,0), Quaternion.Euler(46,0,0),
            Quaternion.Euler(82,0,0), Quaternion.Euler(67,0,0), Quaternion.Euler(46,0,0),
            Quaternion.Euler(69,0,0), Quaternion.Euler(63,0,0), Quaternion.Euler(45,0,0)
        };
        readonly Vector3 fingerAxis;
        readonly Transform[] leftFingers;
        readonly GoblinGait gait;
        internal GoblinGait Stride => gait;
        readonly PatrolGuard defense;
        readonly Health vitality;
        Vector3 freePath, clubPath, freeVelocity, clubVelocity;
        int lastArmFrame = -2;
        public bool Valid { get; }

        public GoblinPerformance(Animator animator, Transform owner)
        {
            root = owner;
            defense=owner.GetComponent<PatrolGuard>();
            vitality=owner.GetComponent<Health>();
            gait = new GoblinGait(root);
            Transform Bone(HumanBodyBones id) => animator.GetBoneTransform(id);
            hips = Bone(HumanBodyBones.Hips);
            spine = Bone(HumanBodyBones.Spine);
            chest = Bone(HumanBodyBones.Chest);
            neck = Bone(HumanBodyBones.Neck);
            head = Bone(HumanBodyBones.Head);
            shoulder = Bone(HumanBodyBones.LeftShoulder);
            left = new Limb(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand));
            right = new Limb(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand));
            legL = new Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot));
            legR = new Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));
            Valid = hips && spine && chest && neck && head && left.Valid && right.Valid && legL.Valid && legR.Valid;
            Transform knuckle = Bone(HumanBodyBones.LeftMiddleProximal);
            if (Valid && knuckle)
            {
                fingerAxis = left.tip.InverseTransformDirection(knuckle.position - left.tip.position).normalized;
                leftFingers = new Transform[12];
                for (int i = 0; i < leftFingers.Length; i++)
                    leftFingers[i] = Bone((HumanBodyBones)((int)HumanBodyBones.LeftIndexProximal + i));
            }
            // All three meshes share a socket. Its local -Z is the prop axis.
            // The vector from wrist to bounds center includes the palm offset.
            if (Valid && owner.TryGetComponent<RandomMeshSelector>(out var selector) &&
                selector.meshObjects != null && selector.meshObjects.Length > 0 &&
                selector.meshObjects[0] && selector.meshObjects[0].transform.parent == right.tip)
            {
                gripAxis = selector.meshObjects[0].transform.localRotation * Vector3.back;
                // Goblin_New's third variant has a slimmer handle. Selection
                // can change on re-enable, so read the renderer state per pose.
                if (selector.meshObjects.Length > 2 && selector.meshObjects[2])
                    slimProp = selector.meshObjects[2].GetComponent<MeshRenderer>();
                gripBones = new Transform[GripPose.Length];
                for (int i = 0; i < gripBones.Length; i++)
                    gripBones[i] = Bone((HumanBodyBones)((int)HumanBodyBones.RightThumbProximal + i));
            }
            idleTime = Random.Range(0f, 0.7f);
        }

        public void PoseGrip()
        {
            if (gripBones == null) return;
            var pose = slimProp && slimProp.enabled ? SlimGripPose : GripPose;
            for (int i = 0; i < gripBones.Length; i++)
                if (gripBones[i]) gripBones[i].localRotation = pose[i];
        }

        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        public void Play(float dt, float weight, float phase, float alert, float listen, float guard,
            float glance, float startle, float bank, Vector2 velocity, float lean, float tilt,
            bool expressiveMovement, NpcFootsteps footsteps, float upperWeight, GoblinCombat.Pose action, float fatigue,
            GoblinDialogue talk)
        {
            scale = Mathf.Abs(hips.parent.lossyScale.y);
            gait.Tick(dt, velocity, expressiveMovement, scale, listen, guard, footsteps);
            float moving = gait.blend;
            float tired = fatigue * (1 - action.amount);
            float hurtSide=vitality && vitality.Wear && vitality.Wear.Side<0?-1:1;
            float limp = tired * moving * Mathf.Max(0, hurtSide*gait.load);
            still = expressiveMovement ? 1f - moving :
                Mathf.MoveTowards(still, 1f - Ease(0.05f, 0.65f, velocity.magnitude), 6f * dt);
            float idle = (1f - Mathf.Max(alert, Mathf.Max(listen, guard))) * still;
            glance *= 1 - talk.focus;
            // Don't restart the same nose wipe on both partners as they part.
            idleTime = talk.focus == 1 ? 3.8f + Mathf.Sin(phase) :
                idle > .4f ? (idleTime + dt) % 6.4f : 0f;
            listenTime = listen > 0.1f ? listenTime + dt : 0f;
            float inhale = Mathf.Sin(phase);
            float wince = tired * tired * Ease(.48f,.98f,inhale);
            float shift = Mathf.Sin(phase * 0.61f);
            // Raise the free hand, wipe the nose twice, then drop it with a lag.
            float wipe = idle * (1-talk.focus) * Ease(0.62f, 1.04f, idleTime) * (1f - Ease(1.72f, 2.24f, idleTime));
            float rub = wipe * Mathf.Sin((idleTime - 1.04f) * 16f);
            float cock = listen * (1f - 1.65f * Ease(1.4f, 1.95f, listenTime));
            // Quick recoil, held apex, then a slower fall into the fighting pose.
            float surprise = Ease(0f, 0.55f, startle) * (1f - Ease(0.7f, 1f, startle));
            float fight = alert * (1f - surprise) * (1f - guard);
            float breath = inhale * (1f + guard * 0.65f);
            float sway = (shift * idle * (1-.67f*talk.focus) + 0.6f * glance) * (1f - wipe);
            float bend = 0.024f + 0.012f * breath + 0.045f * listen + 0.065f * fight
                       + 0.086f * guard - 0.06f * surprise;
            Vector3 pelvis = new Vector3(0.058f * sway - 0.045f * cock + 0.042f * fight,
                -Mathf.Max(0f, bend), -0.032f * listen - 0.048f * guard);
            pelvis.y = Mathf.Lerp(pelvis.y, -0.045f - action.drop, action.amount);
            pelvis += action.shift * action.amount;
            pelvis.y -= 0.033f * tired + .019f * wince;
            // Blend from the clip's feet into world-space contacts. Save both
            // targets before moving the pelvis, so the feet never inherit its bob.
            if (still > 0f || moving > 0f)
            {
                Vector3 a = legL.tip.position, b = legR.tip.position;
                a += World(action.leftStep * (still * weight));
                b += World(action.step * (still * weight));
                hips.position += World(pelvis * (weight * still));
                float step = Mathf.Clamp01(moving * weight);
                if (step > 0f)
                {
                    hips.position = Vector3.Lerp(hips.position, root.position + World(gait.pelvis), step);
                    hips.position -= World(Vector3.up * (action.drop * action.amount * step));
                    hips.position -= World(Vector3.up * (0.018f * tired + 0.034f * limp) * step);
                    hips.rotation = Quaternion.Slerp(hips.rotation, root.rotation * gait.hipsRotation, step);
                    a = Vector3.Lerp(a, gait.left.position, step);
                    b = Vector3.Lerp(b, gait.right.position, step);
                    // On a sudden reversal, flex the supporting knee rather than
                    // dragging a planted foot when the hip runs ahead of it.
                    float drop = Mathf.Max(legL.DropForReach(a), legR.DropForReach(b));
                    hips.position -= Vector3.up * Mathf.Min(drop, 0.06f * scale) * step;
                }
                if (action.amount > 0f && still > 0f)
                {
                    float sink = Mathf.Max(legL.DropForReach(a), legR.DropForReach(b));
                    hips.position -= Vector3.up * Mathf.Min(sink, 0.06f * scale) * still * action.amount;
                }
                legL.Plant(a, World(new Vector3(-0.4f, 0, 1f)), (still + moving) * weight);
                legR.Plant(b, World(new Vector3(0.4f, 0, 1f)), (still + moving) * weight);
                if (step > 0f)
                {
                    legL.tip.rotation = Quaternion.Slerp(legL.tip.rotation, gait.left.rotation, step);
                    legR.tip.rotation = Quaternion.Slerp(legR.tip.rotation, gait.right.rotation, step);
                }
            }

            weight *= upperWeight;
            if (weight <= 0f) return;
            float pitch = 4f + listen * 18f + fight * (lean + 5f) - 29f * surprise
                        - 11f * guard - 3.2f * breath + 7f * wipe;
            float twist = 12f * sway + 21f * cock + 28f * fight - 13f * guard - 15f * bank + 23f * wipe;
            float roll = -10f * sway + 10f * cock + 10f * guard - 9f * bank;
            float drive = moving * gait.stride * (1f - gait.sideways) * (1f - 2f * gait.backward);
            pitch += moving * (4f + 6f * gait.run - 9f * gait.backward);
            twist += -drive * (14f + 7f * gait.run) + moving * gait.turn * 11f;
            roll += moving * (-gait.turn * 8f + gait.load * 3f);
            pitch += talk.torso.x;
            twist += talk.turn + talk.torso.y;
            roll += talk.torso.z;
            pitch = Mathf.Lerp(pitch, action.pitch, action.amount) + tired * (13f + 4f * breath) + 9f * limp + 6f * wince;
            twist = Mathf.Lerp(twist, action.twist, action.amount);
            roll = Mathf.Lerp(roll, action.roll, action.amount) + hurtSide*(6f*tired+7f*limp);
            Rotate(spine, pitch * 0.42f, twist * 0.42f, roll * 0.45f, weight);
            Rotate(chest, pitch * 0.58f, twist * 0.58f, roll * 0.55f, weight);
            Rotate(neck, -pitch * 0.85f + 13f * guard + 3f * rub - 4f * wipe, -twist * 0.8f * (1-talk.focus) + 14f * glance + 5f * wipe,
                tilt * cock + 8f * wipe - roll * 0.4f, weight);
            Rotate(head, action.headPitch + tired * (8f + 4f * breath), action.headYaw, action.headRoll, weight);

            // Independent wrist paths make each intention readable in silhouette.
            // Advance the clavicle first. The wrist alone cannot clear the
            // projecting chin without exceeding the lengths of the arm bones.
            if (shoulder) Rotate(shoulder, 0f, 35f * wipe + 15f * guard + 9f*talk.arm, -9f * wipe - 11f*talk.lift, weight);
            Vector3 free = new Vector3(-0.17f, -0.305f, 0.125f + 0.04f * shift);
            free.z -= drive * 0.14f;
            free.x -= moving * 0.035f;
            free.y += moving * (0.08f + 0.055f * gait.run);
            Vector3 toHead = Local(head.position - left.baseBone.position);
            // Bring the wrist forward before lifting it. The knuckles, rather
            // than the wrist joint, should pass across the tip of the nose.
            free = Vector3.Lerp(free, toHead + new Vector3(-0.188f + 0.041f * rub, -0.048f, 0.39f), wipe);
            free.z += 0.14f * 4f * wipe * (1f - wipe);
            // Carry the hand in front of the ribs on approach. Only arch
            // around the ear once the goblin actually stops to listen.
            float cup = Ease(0.56f, 1f, listen);
            float stalk = Ease(0f, 0.55f, listen);
            free = Vector3.Lerp(free, new Vector3(-0.10f, -0.16f + 0.025f * drive, 0.265f - 0.035f * drive), stalk);
            free = Vector3.Lerp(free, toHead + new Vector3(-0.405f, -0.055f, 0.115f), cup);
            free.x -= 0.105f * 4f * cup * (1f - cup);
            free = Vector3.Lerp(free, new Vector3(-0.04f - moving * 0.085f - gait.run * 0.055f,
                -0.085f + breath * 0.026f, 0.36f - gait.run * (0.16f + 0.145f * drive)), fight);
            free = Vector3.Lerp(free, new Vector3(-0.28f, 0.16f, 0.14f), surprise);
            free = Vector3.Lerp(free, new Vector3(-0.105f - 0.06f * moving, 0.06f, 0.317f), guard);
            // Sweep outside the chin before bringing the hand across the ribs.
            free = Vector3.Lerp(free, new Vector3(-0.045f, -0.192f + 0.01f * breath, 0.298f), fatigue);
            free.x -= 0.12f * fatigue * action.amount;
            Vector3 club = new Vector3(0.09f, -0.32f, 0.15f + 0.045f * inhale);
            club.z += drive * 0.13f;
            club.y += moving * 0.05f;
            club = Vector3.Lerp(club, new Vector3(0.24f, -0.21f, -0.07f), listen);
            club = Vector3.Lerp(club, new Vector3(0.22f, 0.07f + 0.035f * breath - 0.14f * gait.run,
                0.12f + drive * gait.run * 0.15f), fight);
            float shuffle = gait.sideways * moving * fight;
            club = Vector3.Lerp(club, new Vector3(0.16f, -0.05f, 0.22f), shuffle);
            club = Vector3.Lerp(club, new Vector3(0.34f, 0.025f, 0.08f), surprise);
            club = Vector3.Lerp(club, new Vector3(0.09f, -0.11f, 0.28f), guard);
            club = Vector3.Lerp(club, new Vector3(0.268f, -0.145f + 0.022f * breath - .034f*wince, 0.115f), tired);
            club.y+=.014f*tired*tired*Mathf.Sin(Time.time*36);
            bool shield = defense && defense.Shield;
            if(shield)free.y-=.081f*tired;
            float gesture = talk.arm * (1-action.amount);
            Quaternion facing = gesture > 0 ? Quaternion.AngleAxis(Mathf.Clamp(talk.turn*1.7f,-46,46), Vector3.up)
                                            : Quaternion.identity;
            if (talk.focus > 0)
            {
                // Keep the prop low. A shield carrier can shrug or beat time
                // with the haft, but must never open the hand around the grip.
                Vector3 gestureTarget = shield ? new Vector3(-.18f,-.16f+.05f*talk.lift,.24f) : talk.wrist;
                free = Vector3.Lerp(free, facing * gestureTarget, gesture);
                club += new Vector3(.07f, shield ? .135f : .036f, .055f) * gesture;
                club += new Vector3(.087f,.10f,0)*talk.lift;
            }
            // Filter wrist paths before solving the elbows. Reversals keep a
            // continuous velocity without delaying planted feet.
            if (lastArmFrame != Time.frameCount - 1 || moving < 0.001f || upperWeight < 1f)
            {
                freePath = free;
                clubPath = club;
                freeVelocity = clubVelocity = Vector3.zero;
            }
            else
            {
                float time = Mathf.Lerp(0.025f, 0.088f, moving);
                free = freePath = Vector3.SmoothDamp(freePath, free, ref freeVelocity, time, Mathf.Infinity, dt);
                club = clubPath = Vector3.SmoothDamp(clubPath, club, ref clubVelocity, time, Mathf.Infinity, dt);
            }
            lastArmFrame = Time.frameCount;
            float arms = Mathf.Clamp01(weight * Mathf.Max(still + moving, Mathf.Max(alert, Mathf.Max(listen, Mathf.Max(guard, surprise)))));
            free = Vector3.Lerp(free, action.offHand, action.amount);
            if(shield)
            {
                var target=free;
                free.x=Mathf.Min(free.x,-.095f);
                free.y=Mathf.Clamp(free.y,-.32f,-.09f);
                free.z=Mathf.Max(free.z,.21f);
                if(defense.Defending)free=Vector3.Lerp(free,target,action.amount);
            }
            float gripWeight = action.amount + action.armLag;
            club = Vector3.Lerp(club, action.wrist, gripWeight);
            Vector3 pole = Vector3.Lerp(new Vector3(-1f, -1f, -0.34f),
                new Vector3(-1.25f, -0.8f, 0.6f), Mathf.Max(guard, listen));
            pole = Vector3.Lerp(pole, new Vector3(-1f, -0.22f, 0.35f), wipe);
            pole = Vector3.Lerp(pole, facing * new Vector3(-.75f,-1f,-.28f), gesture);
            left.Reach(World(free), World(pole), arms);
            if (fingerAxis != Vector3.zero)
            {
                Vector3 fingers = new Vector3(1f, 0.43f, 0.22f) * wipe +
                    new Vector3(-0.08f, 1f, 0.1f) * cup + new Vector3(0.12f, 1f, 0.55f) * guard;
                fingers = Vector3.Lerp(fingers, new Vector3(1f, -0.08f, 0.31f), tired);
                float influence = arms * Mathf.Max(tired, Mathf.Max(wipe, Mathf.Max(cup, guard))) * (1f - action.amount);
                if (influence > 0.001f)
                {
                    Quaternion aim = Quaternion.FromToRotation(left.tip.TransformDirection(fingerAxis), World(fingers));
                    left.tip.rotation = Quaternion.RotateTowards(Quaternion.identity, aim, 82f * influence) * left.tip.rotation;
                }
                if (!shield && gesture > .001f)
                {
                    Vector3 along = World(facing * talk.fingers);
                    Vector3 normal = Vector3.ProjectOnPlane(World(facing * talk.palm),along);
                    Quaternion pose = Quaternion.LookRotation(normal,along);
                    left.tip.rotation = Quaternion.Slerp(left.tip.rotation,pose,gesture*arms);
                    for (int i=0; i<leftFingers.Length; i++)
                    {
                        var finger = leftFingers[i];
                        if (!finger) continue;
                        float curl = Mathf.Lerp(9f + 2f*(i/3),i<3 ? 2f : (i%3==2 ? 37f : 65f),talk.point);
                        finger.localRotation = Quaternion.Slerp(finger.localRotation,Quaternion.Euler(curl,0,0),gesture*arms);
                    }
                }
            }
            right.Reach(World(club), World(new Vector3(1f, -1f, -0.6f)), arms);
            if (gripAxis != Vector3.zero && arms > 0f)
            {
                Vector3 shaft = new Vector3(0.32f, -0.15f, 1f);
                shaft = Vector3.Lerp(shaft, new Vector3(0.45f, 0.8f, 0.55f), Mathf.Max(fight, surprise));
                shaft = Vector3.Lerp(shaft, new Vector3(0.82f, 0.55f, 0.42f), guard);
                shaft.y += (shield ? .52f : .15f)*gesture + .29f*talk.lift;
                shaft = Vector3.Slerp(shaft, action.shaft, gripWeight);
                Quaternion adjust = Quaternion.FromToRotation(right.tip.TransformDirection(gripAxis), World(shaft));
                float limit = (65f + 90f * gripWeight) * arms;
                // Ease across the wrist limit during attack transitions. A hard
                // clamp switches angular speed abruptly as the elbow unfolds.
                float band = 32f * arms * Mathf.Clamp01(5f * Mathf.Min(gripWeight, 1f - gripWeight));
                if (band > 0.001f)
                {
                    float angle = Quaternion.Angle(Quaternion.identity, adjust);
                    float delta = Mathf.Max(0f, band - Mathf.Abs(angle - limit));
                    limit = Mathf.Min(angle, limit) - delta * delta / (4f * band);
                }
                right.tip.rotation = Quaternion.RotateTowards(Quaternion.identity, adjust, limit) * right.tip.rotation;
            }
        }

        Vector3 World(Vector3 point) => root.TransformDirection(point) * scale;
        Vector3 Local(Vector3 point) => root.InverseTransformDirection(point) / Mathf.Max(0.001f, scale);
        void Rotate(Transform bone, float pitch, float yaw, float roll, float weight)
        {
            Quaternion q = root.rotation;
            bone.rotation = q * Quaternion.Euler(pitch * weight, yaw * weight, roll * weight)
                            * Quaternion.Inverse(q) * bone.rotation;
        }

        readonly struct Limb
        {
            public readonly Transform baseBone, tip;
            readonly Transform joint;
            public bool Valid => baseBone && joint && tip;
            public Limb(Transform a, Transform b, Transform c) { baseBone = a; joint = b; tip = c; }

            public float DropForReach(Vector3 point)
            {
                Vector3 delta = baseBone.position - point;
                float span = (Vector3.Distance(baseBone.position, joint.position) +
                    Vector3.Distance(joint.position, tip.position)) * 0.995f;
                float maxHeight = Mathf.Sqrt(Mathf.Max(0f, span * span - delta.x * delta.x - delta.z * delta.z));
                return Mathf.Max(0f, delta.y - maxHeight);
            }

            public void Plant(Vector3 target, Vector3 pole, float strength)
            {
                Quaternion rotation = tip.rotation;
                Vector3 axis = target - baseBone.position;
                Vector3 original = Vector3.ProjectOnPlane(joint.position - baseBone.position, axis);
                Reach(axis, Vector3.Lerp(original.normalized, pole, Mathf.Clamp01(strength)), 1f);
                tip.rotation = rotation;
            }

            // Two-bone solve with an explicit knee/elbow plane. Clamp the
            // triangle to the measured limb lengths instead of scaling bones.
            public void Reach(Vector3 offset, Vector3 pole, float blend)
            {
                if (blend <= 0f || offset.sqrMagnitude < 0.000001f) return;
                Vector3 first = joint.position - baseBone.position;
                float a = first.magnitude, b = Vector3.Distance(tip.position, joint.position);
                float d = Mathf.Clamp(offset.magnitude, Mathf.Abs(a - b) + 0.0001f, a + b - 0.0001f);
                Vector3 axis = offset.normalized;
                float along = (a * a - b * b + d * d) / (2f * d);
                Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
                Vector3 elbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                Quaternion upper = baseBone.localRotation, lower = joint.localRotation;
                baseBone.rotation = Quaternion.FromToRotation(first, elbow) * baseBone.rotation;
                joint.rotation = Quaternion.FromToRotation(tip.position - joint.position,
                    axis * d - elbow) * joint.rotation;
                baseBone.localRotation = Quaternion.Slerp(upper, baseBone.localRotation, blend);
                joint.localRotation = Quaternion.Slerp(lower, joint.localRotation, blend);
            }
        }
    }
}
