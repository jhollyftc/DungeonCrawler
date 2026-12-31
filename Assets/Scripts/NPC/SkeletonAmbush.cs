using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // Only the presentation is taken apart. Keep the original rig, hit points,
    // ragdoll joints and population slot throughout the ambush.
    [DefaultExecutionOrder(160)]
    public sealed class SkeletonAmbush : MonoBehaviour
    {
        public enum Rest { Seated, Fallen, Scattered }
        public Rest Pose { get; private set; }
        public bool Rising { get; private set; }
        internal static event System.Action<Vector3,float> Gathering;
        const int Walls=1; // dungeon shell
        PlayerRoomTracker tracker;
        Health hp;
        NpcPerception senses;
        Animator animator;
        SkeletonBreakup parts;
        Mesh skin;
        // While scattered, the renderer uses the ragdoll skin. A blade can
        // remove bones before the ambush has finished assembling.
        internal Mesh Reassembling=>!joined && !finished?skin:null;

        void JoinSkin()
        {
            if(!skin)return;
            parts.body.sharedMesh=parts.Brittle && hp.Wear ? hp.Wear.FallenSkin(skin) : skin;
            skin=null;
        }
        CreatureAudio sounds;
        AudioClip wakeSound;
        SkeletonEyes eyes;
        CharacterController capsule;
        Vector3 centre;
        float height, start, check, radius;
        readonly List<Behaviour> paused=new();
        readonly List<JointPose> joints=new();
        readonly List<(Rigidbody body,RigidbodyInterpolation mode)> interpolation=new();
        Transform hips;
        Transform spine, head;
        readonly Transform[] thighs=new Transform[2], knees=new Transform[2], feet=new Transform[2];
        readonly Vector3[] planted=new Vector3[2], sitting=new Vector3[2];
        AnimatorCullingMode culling;
        bool posed, joined, finished;
        Dictionary<string,PoseSnapshot> remains;
        readonly struct PoseSnapshot
        {
            internal readonly Vector3 point;
            internal readonly Quaternion rotation;
            internal PoseSnapshot(Transform bone){point=bone.position;rotation=bone.rotation;}
        }

        // Detached limbs are reparented during death. Capture world transforms
        // before retiring the corpse, then rebuild the living joint hierarchy.
        internal void Recall(SkeletonBreakup source)
        {
            remains=new Dictionary<string,PoseSnapshot>();
            foreach(var bone in source.body.bones)
                if(bone)remains[bone.name]=new PoseSnapshot(bone);
        }
        struct JointPose
        {
            public Transform joint;
            public Quaternion standing, seated, fallen, scattered;
            public Vector3 home, seat, ground, pieces;
        }

        internal static bool ClearForRemains(Vector3 p,Quaternion rotation,int solids)
        {
            foreach(var c in Physics.OverlapBox(p+Vector3.up*.43f,new Vector3(.56f,.31f,1.04f),
                rotation,solids,QueryTriggerInteraction.Ignore))
                if(!IgnoresSkeleton(c))return false;
            return true;
        }

        // A discarded sword or shield can share floor space with the bones.
        internal static bool IgnoresSkeleton(Collider c) =>
            (c.excludeLayers.value & (1<<LayerMask.NameToLayer("NPC")))!=0 && c.GetComponent<DebrisCleanup>();

        internal static bool Place(GameObject mob, PlayerRoomTracker player, Rest pose, float range, bool recalling=false)
        {
            if (!player || !mob.TryGetComponent<SkeletonBreakup>(out var bones) || !bones.body) return false;
            var body=mob.GetComponent<NpcLocomotion>();
            Vector3 p=mob.transform.position;
            int mask=LayerMask.GetMask("Default","Props","Destructible","Doors","DoorBarred","NPC");
            if (pose==Rest.Seated)
            {
                // Find solid masonry at both shoulder and pelvis height, clear of props.
                bool found=false;
                for(int i=0;i<4;i++)
                {
                    Vector3 dir=Quaternion.AngleAxis(i*90,Vector3.up)*Vector3.forward;
                    if (!Physics.Raycast(p+Vector3.up*.83f,dir,out var wall,2.3f,Walls,QueryTriggerInteraction.Ignore)
                        || Vector3.Dot(wall.normal,-dir)<.92f ||
                        !Physics.Raycast(p+Vector3.up*.23f,dir,wall.distance+.08f,Walls,QueryTriggerInteraction.Ignore) ||
                        !Physics.Raycast(p+Vector3.up*1.7f,dir,wall.distance+.08f,Walls,QueryTriggerInteraction.Ignore)) continue;
                    Vector3 goal=p+dir*(wall.distance-.43f);
                    if (!NavMesh.SamplePosition(goal,out var at,.28f,body.NavFilter) ||
                        NavMesh.Raycast(p,at.position,out _,body.NavFilter)) continue;
                    if (Physics.CheckCapsule(at.position+Vector3.up*.38f,at.position+Vector3.up*1.55f,.33f,
                        mask & ~LayerMask.GetMask("NPC"),QueryTriggerInteraction.Ignore)) continue;
                    // A free pelvis alone can hide the legs under a cot and block the
                    // entire sightline that wakes the sleeper.
                    if(Physics.CheckBox(at.position-dir*.64f+Vector3.up*.43f,new Vector3(.32f,.31f,.59f),
                        Quaternion.LookRotation(-dir),mask & ~LayerMask.GetMask("NPC"),QueryTriggerInteraction.Ignore))continue;
                    bool occupied=false;
                    foreach (Transform other in mob.transform.parent)
                        if(other!=mob.transform && (other.position-at.position).sqrMagnitude<3.24f) occupied=true;
                    if (occupied || !body.WarpToNavMesh(at.position,.15f)) continue;
                    mob.transform.rotation=Quaternion.LookRotation(-dir);
                    found=true;
                    break;
                }
                if (!found) return false;
            }
            else
            {
                int solids=mask & ~LayerMask.GetMask("NPC");
                if (recalling ? !ClearForRemains(p,mob.transform.rotation,solids) :
                    Physics.CheckBox(p+Vector3.up*.43f,new Vector3(.56f,.31f,1.04f),
                    mob.transform.rotation,solids,QueryTriggerInteraction.Ignore)) return false;
                if (pose==Rest.Scattered && !bones.separatedSkin) pose=Rest.Fallen;
            }
            var ambush=mob.AddComponent<SkeletonAmbush>();
            ambush.Setup(player,pose,range,bones);
            return true;
        }

        void Pause(Behaviour component)
        {
            if (!component || !component.enabled) return;
            paused.Add(component);
            component.enabled=false;
        }

        void Setup(PlayerRoomTracker player,Rest pose,float range,SkeletonBreakup bones)
        {
            tracker=player; Pose=pose; radius=range; parts=bones;
            hp=GetComponent<Health>();
            animator=GetComponent<Animator>();
            senses=GetComponent<NpcPerception>();
            sounds=GetComponent<CreatureAudio>();
            wakeSound=Resources.Load<AudioClip>(pose==Rest.Scattered ? "BoneGather" : "BoneStir");
            eyes=GetComponent<SkeletonEyes>();
            capsule=GetComponent<CharacterController>();
            centre=capsule.center; height=capsule.height;
            culling=animator.cullingMode;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            Pause(GetComponent<NpcBrain>()); Pause(senses);
            Pause(GetComponent<NpcHeadTrack>()); Pause(GetComponent<NpcAnimatorDriver>());
            Pause(GetComponent<SkeletonBodyLanguage>()); Pause(GetComponent<SkeletonGuard>());
            Pause(sounds); Pause(eyes);
            GetComponent<NpcLocomotion>().Stop();
            hp.OnDamaged+=Struck;
        }

        void Struck(DamageInfo hit)
        {
            if (hp.Current<=0) { Finish(false); return; }
            Wake();
        }

        internal void RestoreAwake()=>Finish(false);

        internal void Wake()
        {
            if (finished || Rising) return;
            Rising=true; start=Time.time;
            if (eyes) eyes.enabled=true;
            if (remains==null && sounds && wakeSound) OneShotAudioPool.Play(wakeSound,transform.position+Vector3.up*.35f,
                .48f,1,sounds.stepBus,AudioSpatial.Default);
        }

        void OnDestroy() { if (hp) hp.OnDamaged-=Struck; }

        void Finish(bool alert)
        {
            if (finished) return;
            finished=true;
            foreach(var entry in interpolation)
                if(entry.body) entry.body.interpolation=entry.mode;
            hp.OnDamaged-=Struck;
            JoinSkin();
            capsule.height=height; capsule.center=centre;
            animator.cullingMode=culling;
            animator.enabled=true;
            foreach(var component in paused) if(component) component.enabled=true;
            if (alert && tracker && tracker.player) senses.ForceAlert(CoopSession.Closest(transform.position,tracker.player).position,1);
            Destroy(this);
        }

        void LateUpdate()
        {
            if (finished) return;
            if (!posed) Arrange();
            if (finished) return;
            if (!Rising)
            {
                // A single displaced spine or thigh can stretch the skin while
                // the pelvis stays exactly where it was placed.
                RestPose();
                if (Time.time<check || !tracker || !tracker.player) return;
                check=Time.time+.16f;
                Vector3 delta=CoopSession.Closest(transform.position,tracker.player).position-transform.position;
                if (Mathf.Abs(delta.y)>1.85f || delta.sqrMagnitude>radius*radius) return;
                if (CreatureSight.Clear(transform.position+Vector3.up*.55f,CoopSession.Closest(transform.position,tracker.player).position+Vector3.up*.4f,
                    LayerMask.GetMask("Default","Doors","Props","Destructible"))) Wake();
                return;
            }
            float age=Time.time-start;
            float gather=Pose==Rest.Scattered ? 1.12f : 0;
            float sit=Pose==Rest.Seated ? 0 : .58f;
            if (!joined && age>=gather)
            {
                JoinSkin();
                joined=true;
            }
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(gather+sit+.12f,gather+sit+1.12f,age));
            float curl=sit==0 ? 1 : Mathf.SmoothStep(0,1,Mathf.InverseLerp(gather,gather+sit,age));
            for(int i=0;i<joints.Count;i++)
            {
                var j=joints[i];
                float u=gather==0 ? 1 : Mathf.SmoothStep(0,1,Mathf.InverseLerp(.045f*(i%6),gather-.035f*(i%4),age));
                var rot=Quaternion.Slerp(j.scattered,j.fallen,u);
                var pos=Vector3.Lerp(j.pieces,j.ground,u);
                if (j.joint==hips) pos+=hips.parent.InverseTransformVector(Vector3.up*
                    (Mathf.Sin(u*Mathf.PI)*.38f+Mathf.Sin(lift*Mathf.PI)*.065f));
                j.joint.localPosition=Vector3.Lerp(Vector3.Lerp(pos,j.seat,curl),j.home,lift);
                j.joint.localRotation=Quaternion.Slerp(Quaternion.Slerp(rot,j.seated,curl),j.standing,lift);
            }
            // The skull leads, then the ribs fold over the knees before the pelvis rises.
            float brace=Mathf.Sin(lift*Mathf.PI);
            spine.localRotation*=Quaternion.Euler(25*brace,0,0);
            head.localRotation*=Quaternion.Euler(-22*brace,0,0);
            if (lift>0 && lift<1)
            {
                for(int i=0;i<2;i++)
                {
                    Vector3 goal=transform.TransformPoint(Vector3.Lerp(sitting[i],planted[i],Mathf.Min(1,lift*1.6f)));
                    FoldLeg(thighs[i],knees[i],feet[i],goal,i==0 ? -1 : 1);
                }
            }
            if (age<gather && Gathering!=null)
                foreach(var seam in parts.seams)
                    if (seam) Gathering.Invoke(seam.transform.position,age/gather);
            capsule.height=Mathf.Lerp(restHeight,height,lift);
            capsule.center=centre-Vector3.up*((height-capsule.height)*.5f);
            if (lift>=1) Finish(true);
        }

        float restHeight;
        void FoldLeg(Transform thigh,Transform knee,Transform foot,Vector3 goal,int side)
        {
            var axis=goal-thigh.position;
            float a=Vector3.Distance(thigh.position,knee.position), b=Vector3.Distance(knee.position,foot.position);
            float d=Mathf.Clamp(axis.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            float along=(a*a-b*b+d*d)/(2*d);
            var bend=Vector3.ProjectOnPlane(transform.forward+side*.3f*transform.right,axis).normalized;
            var target=axis.normalized*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            var rotation=foot.rotation;
            thigh.rotation=Quaternion.FromToRotation(knee.position-thigh.position,target)*thigh.rotation;
            knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,goal-knee.position)*knee.rotation;
            foot.rotation=rotation;
        }
        // Pose a render-only copy for permanent remains. Never register a living NPC.
        internal void SeatRemains()
        {
            animator = GetComponent<Animator>();
            enabled = false;
            Arrange(true);
        }

        void Arrange(bool permanent = false)
        {
            posed=true;
            animator.enabled=false;
            foreach(var rb in GetComponentsInChildren<Rigidbody>(true))
            {
                if(!rb.isKinematic || rb.interpolation==RigidbodyInterpolation.None) continue;
                interpolation.Add((rb,rb.interpolation));
                rb.interpolation=RigidbodyInterpolation.None;
            }
            var rig=GetComponentsInChildren<Transform>(permanent);
            Transform Bone(string key)=>System.Array.Find(rig,x=>x.name=="mixamorig:"+key);
            hips=Bone("Hips");
            if (!hips) { Finish(true); return; }
            spine=Bone("Spine");
            head=Bone("Head");
            foreach(var t in rig)
                if (t.name.StartsWith("mixamorig:") && (!t.name.Contains("Hand") || t.name.EndsWith("Hand")))
                    joints.Add(new JointPose{joint=t,home=t.localPosition,standing=t.localRotation});
            void Aim(string a,string b,Vector3 axis)
            {
                Transform t=Bone(a), tip=Bone(b);
                if (t && tip) t.rotation=Quaternion.FromToRotation(tip.position-t.position,transform.TransformDirection(axis))*t.rotation;
            }
            void Store(int stage)
            {
                for(int i=0;i<joints.Count;i++)
                {
                    var j=joints[i]; var t=j.joint;
                    if (stage==0) { j.seat=t.localPosition; j.seated=t.localRotation; }
                    if (stage==1) { j.ground=t.localPosition; j.fallen=t.localRotation; }
                    if (stage==2) { j.pieces=t.localPosition; j.scattered=t.localRotation; }
                    if (stage==0) { t.localPosition=j.home; t.localRotation=j.standing; }
                    joints[i]=j;
                }
            }
            hips.position=transform.TransformPoint(0,.155f,0);
            Aim("Hips","Spine",new Vector3(-.08f,1,-.25f));
            Aim("Spine","Spine1",new Vector3(-.08f,1,-.16f));
            Aim("Spine1","Spine2",Vector3.up);
            Aim("Spine2","Neck",new Vector3(.07f,1,.25f));
            Aim("Neck","Head",new Vector3(.07f,.6f,.72f));
            Bone("Head").rotation=transform.rotation*Quaternion.Euler(38,14,-12);
            for(int i=0;i<2;i++)
            {
                string s=i==0?"Left":"Right"; int d=2*i-1;
                thighs[i]=Bone(s+"UpLeg"); knees[i]=Bone(s+"Leg"); feet[i]=Bone(s+"Foot");
                Aim(s+"UpLeg",s+"Leg",new Vector3(.36f*d,i==0?.59f:.17f,1));
                Aim(s+"Leg",s+"Foot",new Vector3(.19f*d,i==0?-.64f:-.23f,1));
                Aim(s+"Foot",s+"ToeBase",new Vector3(.41f*d,.72f,.65f));
                Aim(s+"Arm",s+"ForeArm",new Vector3(.45f*d,-1,.25f));
                Aim(s+"ForeArm",s+"Hand",new Vector3(.08f*d,-.81f,.7f));
                sitting[i]=transform.InverseTransformPoint(feet[i].position);
            }
            if (permanent) return;
            Store(0);
            for(int i=0;i<2;i++) planted[i]=transform.InverseTransformPoint(feet[i].position);
            hips.position=transform.TransformPoint(0,.166f,0);
            hips.rotation=transform.rotation*Quaternion.Euler(-90,0,0);
            Aim("Spine","Spine1",Vector3.back);
            Aim("Spine1","Spine2",Vector3.back);
            Aim("Spine2","Neck",Vector3.back);
            Bone("Head").rotation=transform.rotation*Quaternion.Euler(-76,0,49);
            for(int i=0;i<2;i++)
            {
                string s=i==0?"Left":"Right"; int d=2*i-1;
                Aim(s+"UpLeg",s+"Leg",new Vector3(.23f*d,.12f,1));
                Aim(s+"Leg",s+"Foot",new Vector3(.08f*d,-.24f,1));
                Aim(s+"Arm",s+"ForeArm",new Vector3(.55f*d,-.19f,1));
                Aim(s+"ForeArm",s+"Hand",new Vector3(-.1f*d,-.13f,1));
            }
            Store(1);
            if (Pose==Rest.Scattered)
            {
                skin=parts.body.sharedMesh;
                parts.body.sharedMesh=parts.separatedSkin;
                if(remains!=null)
                {
                    foreach(var j in joints)
                        if(remains.TryGetValue(j.joint.name,out var pose))
                            j.joint.SetPositionAndRotation(pose.point,pose.rotation);
                    remains=null;
                }
                else
                // Spread the chains across separate patches of floor. Each forearm
                // and shin stays with its hand or foot as the pieces fly back.
                foreach(var seam in parts.seams)
                {
                    if (!seam) continue;
                    var joint=seam.transform;
                    int side=joint.name.Contains("Left") ? -1 : 1;
                    bool thigh=joint.name.EndsWith("UpLeg"), shin=joint.name.EndsWith("Leg")&&!thigh;
                    bool skull=joint.name.EndsWith("Head"), fore=joint.name.EndsWith("ForeArm");
                    Vector3 offset=skull ? new Vector3(-.42f,.15f,-.87f) :
                        thigh ? new Vector3(side*.1f,.08f,.29f) :
                        shin ? new Vector3(side*.69f,.125f,.55f) :
                        fore ? new Vector3(side*.67f,.095f,-.39f) :
                        new Vector3(side*.37f,.12f,-.69f);
                    joint.position=transform.TransformPoint(offset);
                    float yaw=skull ? 76 : side*(thigh ? 21 : shin ? -48 : fore ? -15 : -32);
                    joint.rotation=Quaternion.AngleAxis(yaw,Vector3.up)*joint.rotation;
                }
            }
            Store(2);
            RestPose();
            restHeight=Pose==Rest.Seated ? 1.13f : Mathf.Max(.57f,capsule.radius*2);
            capsule.height=restHeight;
            capsule.center=centre-Vector3.up*((height-restHeight)*.5f);
        }

        void RestPose()
        {
            foreach(var j in joints)
            {
                var pos=Pose==Rest.Seated ? j.seat : j.pieces;
                var rot=Pose==Rest.Seated ? j.seated : j.scattered;
                j.joint.GetLocalPositionAndRotation(out var p,out var q);
                if((p-pos).sqrMagnitude>1e-10f || Mathf.Abs(Quaternion.Dot(q,rot))<.999999f)
                    j.joint.SetLocalPositionAndRotation(pos,rot);
            }
        }
    }
}
