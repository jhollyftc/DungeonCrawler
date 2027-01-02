using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // The imported joints reference the straight bind pose. IK changes both
    // the bend plane and the position of sockets such as the clavicles.
    // Build the death constraints once, in the last rendered pose.
    internal sealed class GoblinCollapse
    {
        static SoftJointLimit Limit(float degrees) => new SoftJointLimit { limit = degrees };

        static void Fit(CharacterJoint joint, Vector3 axis, Vector3 along,
            float low, float high, float swing, float lateral)
        {
            var t = joint.transform;
            axis.Normalize();
            var secondary = Vector3.ProjectOnPlane(along, axis);
            if (secondary.sqrMagnitude < .0001f)
                secondary = Vector3.Cross(axis, Mathf.Abs(axis.y)<.9f ? Vector3.up : Vector3.forward);
            joint.axis = t.InverseTransformDirection(axis);
            joint.swingAxis = t.InverseTransformDirection(secondary.normalized);
            joint.lowTwistLimit = Limit(low);
            joint.highTwistLimit = Limit(high);
            joint.swing1Limit = Limit(swing);
            joint.swing2Limit = Limit(lateral);
        }

        static void Hinge(CharacterJoint joint, Transform end, bool knee)
        {
            var pivot = joint.transform;
            var upper = pivot.position - joint.connectedBody.transform.position;
            var lower = end.position - pivot.position;
            var axis = Vector3.Cross(upper.normalized, lower.normalized);
            if (axis.sqrMagnitude < .0001f)
                axis = Vector3.ProjectOnPlane(pivot.right, lower);
            float bend = Vector3.Angle(upper, lower);
            // Zero is the current bend. Allow extension back to straight,
            // and only the flexion still available beyond that bend.
            Fit(joint, axis, lower, -Mathf.Clamp(bend, 2, 155),
                Mathf.Max(2, (knee ? 122 : 138) - bend), knee ? 7 : 16, knee ? 5 : 7);
        }

        readonly Rigidbody[] parts;
        readonly Collider[] cols;
        readonly Transform left, right, leftShin, rightShin;
        readonly Collider leftFore, rightFore, ribBox, pelvis, leftThigh, rightThigh;
        struct Motion
        {
            public Vector3 center, velocity, spin;
            public Quaternion rotation;
        }
        readonly Motion[] samples;
        bool sampled;

        public GoblinCollapse(Animator rig, Rigidbody[] parts, Collider[] cols)
        {
            this.parts = parts;
            this.cols = cols;
            samples = new Motion[parts.Length];
            leftShin = rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightShin = rig.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            left = rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            right = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftFore = rig.GetBoneTransform(HumanBodyBones.LeftLowerArm).GetComponent<Collider>();
            rightFore = rig.GetBoneTransform(HumanBodyBones.RightLowerArm).GetComponent<Collider>();
            leftThigh = rig.GetBoneTransform(HumanBodyBones.LeftUpperLeg).GetComponent<Collider>();
            rightThigh = rig.GetBoneTransform(HumanBodyBones.RightUpperLeg).GetComponent<Collider>();
            pelvis = rig.GetBoneTransform(HumanBodyBones.Hips).GetComponent<Collider>();
            ribBox = left.parent.GetComponentInParent<Rigidbody>().GetComponent<Collider>();
            // Combat hit boxes extend into the shoulders and neighboring
            // spine segments. Fit them inside the silhouette only after death.
            foreach (var part in parts)
            {
                if (part.TryGetComponent<BoxCollider>(out var torso))
                    torso.size = Vector3.Scale(torso.size, new Vector3(.63f,.81f,torso==pelvis ? .82f : .87f));
                if (part.TryGetComponent<CapsuleCollider>(out var limb))
                {
                    limb.radius *= .84f;
                    if (part.transform==left || part.transform==right)
                    {
                        // Leave the shoulder socket to the ribcage.
                        limb.height -= .045f;
                        limb.center += Vector3.up*.0225f;
                    }
                }
                if (part.TryGetComponent<SphereCollider>(out var skull))
                {
                    // Keep the back of the combat sphere out of the neck socket.
                    skull.radius = .175f;
                    skull.center = new Vector3(0,.19f,.175f);
                }
                // Interpolation can restore an older limb pose between IK and release.
                part.interpolation = RigidbodyInterpolation.None;
                part.angularDamping = 2.2f;
                part.maxAngularVelocity = 5.5f;
            }
        }

        // Open the knee around its existing bend axis before the shin can
        // reach the pelvis. Keep the ankle in the original plane of motion.
        void ClearShin(Transform shin)
        {
            var thigh = shin.position - shin.parent.position;
            var c = shin.GetComponent<CapsuleCollider>();
            var lower = shin.TransformVector(c.center);
            var angle = Vector3.Angle(lower,thigh);
            var start = shin.rotation;
            var straighten = Quaternion.FromToRotation(lower,thigh);
            for(float open=Mathf.Max(0,angle-110); ; open+=3)
            {
                shin.rotation = Quaternion.RotateTowards(Quaternion.identity,straighten,open)*start;
                if (open>=angle || Depth(c,pelvis)<=0) break;
            }

            // A crossed leg needs room sideways. Extending the knee alone
            // can snap it straight while leaving the knee itself trapped.
            var other = shin==leftShin ? rightThigh : leftThigh;
            var hip = shin.parent;
            var outward = hip.position-other.transform.position;
            var axis = Vector3.Cross(thigh,outward).normalized;
            for(int i=0; i<10 && Depth(c,other)>0; i++)
            {
                hip.rotation=Quaternion.AngleAxis(2,axis)*hip.rotation;
            }
        }

        // Search around the intended arm direction, favouring an outward
        // swing but allowing the elbow to come forward or back around a knee.
        // Test virtual positions without repeatedly moving the skinned rig.
        void ClearArm(Transform shoulder, Transform opposite)
        {
            var upper = shoulder.GetComponent<CapsuleCollider>();
            var fore = shoulder == left ? leftFore : rightFore;
            var pivot = shoulder.position;
            var outward = (pivot-opposite.position).normalized;
            var along = (fore.transform.position-pivot).normalized;
            var axis = Vector3.Cross(along,outward).normalized;
            if (axis.sqrMagnitude<.01f) axis = shoulder.right;
            var bestTurn = Quaternion.identity;
            float best = float.MaxValue;
            for(int step=0;step<=26;step++)
            {
                int count = step==0 ? 1 : 8;
                for(int j=0;j<count;j++)
                {
                    int spoke = (j+1)/2*(j%2==0 ? -1 : 1);
                    var turn = Quaternion.AngleAxis(step*4,Quaternion.AngleAxis(45*spoke,along)*axis);
                    float penetration=0;
                    foreach(var other in cols)
                    {
                        if(!other || other==upper || other==fore) continue;
                        if(other!=ribBox) penetration+=Test(upper,other,turn);
                        penetration+=Test(fore,other,turn);
                        if(penetration>=best) break;
                    }
                    if(penetration<best)
                    {
                        bestTurn=turn;
                        best=penetration;
                    }
                    if(best==0) break;
                }
                if(best==0) break;
            }
            shoulder.rotation=bestTurn*shoulder.rotation;

            float Test(Collider a, Collider b, Quaternion turn)
            {
                var t=a.transform;
                var u=b.transform;
                return Physics.ComputePenetration(a,pivot+turn*(t.position-pivot),turn*t.rotation,b,u.position,u.rotation,
                    out _,out float depth) ? depth : 0;
            }
        }

        static float Depth(Collider a, Collider b)
        {
            var t=a.transform;
            var u=b.transform;
            return Physics.ComputePenetration(a,t.position,t.rotation,b,u.position,u.rotation,
                out _,out float depth) ? depth : 0;
        }

        public void ClearPose()
        {
            ClearShin(leftShin);
            ClearShin(rightShin);
            ClearArm(left,right);
            ClearArm(right,left);
        }

        public void Sample(float dt)
        {
            if (dt <= 0) return;
            ClearPose();
            float blend = 1-Mathf.Exp(-dt*25);
            for(int i=0;i<parts.Length;i++)
            {
                var t=parts[i].transform;
                ref var s=ref samples[i];
                var center=t.TransformPoint(parts[i].centerOfMass);
                if(sampled)
                {
                    var delta=t.rotation*Quaternion.Inverse(s.rotation);
                    delta.ToAngleAxis(out float angle,out var axis);
                    if(angle>180) angle-=360;
                    s.spin=Vector3.Lerp(s.spin,Vector3.ClampMagnitude(axis*(angle*Mathf.Deg2Rad/dt),5),blend);
                    s.velocity=Vector3.Lerp(s.velocity,Vector3.ClampMagnitude((center-s.center)/dt,3),blend);
                }
                s.center=center;
                s.rotation=t.rotation;
            }
            sampled=true;
        }

        public void Release(Vector3 impulse)
        {
            var drift=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(impulse,Vector3.up)*.085f,.85f);
            for(int i=0;i<parts.Length;i++)
            {
                var b=parts[i];
                var v=samples[i].velocity*.72f + drift;
                v.y=Mathf.Clamp(v.y-.22f,-2.2f,-.15f);
                // NPCs normally pass through each other. Restore limb contact
                // only for the released ragdoll, leaving live actors unchanged.
                if (cols[i])
                {
                    int layer = cols[i].gameObject.layer;
                    cols[i].includeLayers |= 1 << layer;
                }
                b.interpolation = RigidbodyInterpolation.Interpolate;
                b.linearVelocity=v;
                b.angularVelocity=samples[i].spin*.72f;
                b.maxDepenetrationVelocity=.85f;
            }
        }

        public static void Bind(Animator rig, Rigidbody[] parts)
        {
            Transform Bone(HumanBodyBones id) => rig.GetBoneTransform(id);
            var hips = Bone(HumanBodyBones.Hips);
            var chest = Bone(HumanBodyBones.Chest);
            // Joint frames must be created from the same world pose as the mesh.
            Physics.SyncTransforms();
            foreach (var part in parts)
            {
                if (!part.TryGetComponent<CharacterJoint>(out var old) || !old.connectedBody) continue;
                var t = part.transform;
                // The imported head and both upper arms skip two spine segments.
                // Anchor them to the nearest physical ancestor so the neck and
                // shoulder sockets follow the upper ribs as the torso curls.
                var parent = t.parent.GetComponentInParent<Rigidbody>();
                if (!parent || System.Array.IndexOf(parts,parent)<0) parent=old.connectedBody;
                Object.Destroy(old);
                var joint = part.gameObject.AddComponent<CharacterJoint>();
                joint.enablePreprocessing = false;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedBody = parent;
                joint.connectedAnchor = parent.transform.InverseTransformPoint(t.position);
                if (t == Bone(HumanBodyBones.LeftLowerLeg)) Hinge(joint, Bone(HumanBodyBones.LeftFoot), true);
                else if (t == Bone(HumanBodyBones.RightLowerLeg)) Hinge(joint, Bone(HumanBodyBones.RightFoot), true);
                else if (t == Bone(HumanBodyBones.LeftLowerArm)) Hinge(joint, Bone(HumanBodyBones.LeftHand), false);
                else if (t == Bone(HumanBodyBones.RightLowerArm)) Hinge(joint, Bone(HumanBodyBones.RightHand), false);
                else if (t == Bone(HumanBodyBones.LeftUpperLeg) || t == Bone(HumanBodyBones.RightUpperLeg))
                {
                    var knee = Bone(t == Bone(HumanBodyBones.LeftUpperLeg) ?
                        HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                    var thigh = knee.position - t.position;
                    var forward = rig.transform.forward;
                    var right = rig.transform.right;
                    var flexion = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(thigh,forward), -thigh.y)*Mathf.Rad2Deg, -20, 110);
                    Fit(joint, -right, thigh, -25-flexion, 119-flexion, 24, 34);
                }
                else if (t == Bone(HumanBodyBones.LeftUpperArm) || t == Bone(HumanBodyBones.RightUpperArm))
                {
                    var elbow = Bone(t == Bone(HumanBodyBones.LeftUpperArm) ?
                        HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    var arm = elbow.position - t.position;
                    var lower = Vector3.Cross(arm.normalized,Vector3.down);
                    if (lower.sqrMagnitude < .001f) lower = rig.transform.right;
                    Fit(joint, lower, arm, -34, Mathf.Clamp(Vector3.Angle(arm,Vector3.down)+8, 30, 95), 30, 39);
                }
                else if (t == Bone(HumanBodyBones.Head))
                    Fit(joint, rig.transform.right, t.position-chest.position, -18, 13, 22, 13);
                else
                    Fit(joint, rig.transform.right, chest.position-hips.position, -12, 12, 12, 10);
            }
        }

        // Don't let a pair of already overlapping limb colliders eject each
        // other at release. Restore contact as soon as they clear each other.
        public static IEnumerator Separate(Collider[] colliders)
        {
            bool Overlap(Collider a, Collider b) => Physics.ComputePenetration(
                a,a.transform.position,a.transform.rotation,b,b.transform.position,b.transform.rotation,
                out _,out float depth) && depth>.001f;
            List<(Collider a, Collider b)> held = null;
            for (int i=0;i<colliders.Length;i++)
            for (int j=0;j<i;j++)
            {
                var a=colliders[i];
                var b=colliders[j];
                if (!a || !b || Physics.GetIgnoreCollision(a,b)) continue;
                // The close-packed torso boxes make one continuous
                // volume. They cannot collide with each other as the back bends.
                if (a is BoxCollider && b is BoxCollider)
                {
                    Physics.IgnoreCollision(a,b);
                    continue;
                }
                if (!Overlap(a,b)) continue;
                if (a.transform.parent.GetComponentInParent<Rigidbody>() == b.attachedRigidbody ||
                    b.transform.parent.GetComponentInParent<Rigidbody>() == a.attachedRigidbody) continue;
                Physics.IgnoreCollision(a,b);
                (held ??= new()).Add((a,b));
            }
            if (held==null) yield break;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-jointAudit") >= 0)
                Debug.Log($"Initial overlaps {held.Count}");
#endif
            var step=new WaitForFixedUpdate();
            while (held.Count>0)
            {
                yield return step;
                for (int i=held.Count-1;i>=0;i--)
                {
                    var (a,b)=held[i];
                    if (!a || !b || a.attachedRigidbody.isKinematic) yield break;
                    if (Overlap(a,b)) continue;
                    Physics.IgnoreCollision(a,b,false);
                    held.RemoveAt(i);
                }
            }
        }
    }
}
