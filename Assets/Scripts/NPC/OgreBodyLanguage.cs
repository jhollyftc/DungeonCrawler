using UnityEngine;

namespace DungeonGen
{
    // Poses use the Ogre's bind space (+Z forward) and fractions of standing height.
    [DisallowMultipleComponent]
    public sealed partial class OgreBodyLanguage : MonoBehaviour
    {
        public SkinnedMeshRenderer skin;
        public bool cavernTroll;
        [Range(0.6f,1.4f)] public float tempo = 1;
        const float Cycle = 14;
        Transform[] bones;
        float clock, height;
        float strain, pant, injury, breathOffset;
        public float IdleTime => clock;
        Vector3 pelvis;
        Quaternion basis;
        NpcPerception perception;
        Vector3 gaze;
        float focus;

        void Awake()
        {
            if (!skin || (bones = skin.bones).Length is not (20 or 22 or 24 or 26 or 30 or 36)) { enabled = false; return; }
            perception = GetComponent<NpcPerception>();
            pelvis = bones[0].localPosition;
            if(cavernTroll){leftClavicle=bones[4].localPosition;rightClavicle=bones[9].localPosition;}
            height = pelvis.y/0.454f;
            clock = ((uint)GetEntityId().GetHashCode() % 4)*3.5f;
            breathOffset = clock;
            ResetFeet();
            Pose(clock);
        }

        void LateUpdate()
        {
            if (Falling) { DropBoulder(); AdvanceFall(); SupportKnees(); return; }
            AdvanceFeet(Time.deltaTime);
            AdvanceAttack();
            AdvanceReactions();
            injury=Mathf.MoveTowards(injury,vitality ? Mathf.Lerp(vitality.Strain,vitality.WoundSeverity,.31f) : 0,Time.deltaTime*2.3f);
            strain=injury*(1-attackWeight)*(1-recoilWeight)*(1-Mathf.Clamp01(pain));
            float cycle=motionTime*4.4f+breathOffset+2.2f*injury*Mathf.Sin(motionTime*.68f);
            pant=.5f+.5f*Mathf.Sin(cycle+.39f*Mathf.Sin(cycle*.47f));
            float priorClock=clock;
            if (recoilWeight>=1 || attackWeight>=1 || walk>.995f) clock=0;
            else if (!Attacking && !Staggered) clock = Mathf.Repeat(clock+Time.deltaTime*tempo*(1-walk),Cycle);
            if (!Staggered && !Attacking && injury<.5f && priorClock<12.04f && clock>=12.04f && walk<.05f && feedback)
                feedback.Land(transform.TransformPoint(Rest(0)),transform.rotation,.96f,0);

            if (skin.isVisible || skin.updateWhenOffscreen || CurrentAttack==Attack.Hurl) Pose(clock);
            if(cavernTroll) UpdateBoulder();
            CheckContact();
        }

        void SupportKnees()
        {
            if(!cavernTroll || bones.Length<24)return;
            CorrectLift();
            for(int i=0;i<2;i++)
            {
                if(bones.Length==36)SupportArm(i);
                int thigh=14+i*3;
                if(bones.Length>=26)bones[24+i].rotation=Quaternion.Slerp(bones[0].rotation,bones[thigh].rotation,.5f);
                bones[22+i].rotation=Quaternion.Slerp(bones[thigh].rotation,bones[thigh+1].rotation,.5f);
                if(bones.Length>=30)
                {
                    // Slide the side leathers over each flexed thigh without moving the belt.
                    var panel=bones[26+i];
                    panel.rotation=Quaternion.Slerp(bones[0].rotation,bones[thigh].rotation,.94f);
                    float bend=Mathf.Clamp01(Quaternion.Angle(bones[0].rotation,panel.rotation)/54f);
                    panel.localPosition=new Vector3((i*2-1)*(.21488f+.05f*bend),.96228f-pelvis.y+.026f*bend,.0082f+.029f*bend);
                }
            }
            if(bones.Length>=30)
            {
                float flex=Mathf.Max(Quaternion.Angle(bones[0].rotation,bones[14].rotation),
                    Quaternion.Angle(bones[0].rotation,bones[17].rotation));
                float sway=Falling?0:load*5;
                bones[28].localRotation=Quaternion.Euler(-5-.15f*flex,0,sway);
                bones[29].localRotation=Quaternion.Euler(5+.09f*flex,0,-sway);
            }
        }

        static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Hold(float t,float a,float b,float c,float d) => Ease(a,b,t)*(1-Ease(c,d,t));

        void TrackPlayer()
        {
            if (!perception) return;
            Transform target = perception.VisibleTargetEye;
            Transform head = bones[3];
            float dt = Time.deltaTime;
            float goal = 0;
            if (target)
            {
                Vector3 local = transform.InverseTransformDirection(target.position - head.position);
                float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
                goal = 1 - Ease(53, 83, Mathf.Abs(yaw));
                if (goal > 0)
                {
                    // A slight chin lift keeps the eyes clear of the heavy brow.
                    Vector3 aim = basis * Quaternion.Euler(-Mathf.Clamp(pitch+2.5f, -42, 38),
                        Mathf.Clamp(yaw, -56, 56), 0) * Vector3.forward;
                    gaze = focus < .001f ? aim : Vector3.Slerp(gaze, aim, 1 - Mathf.Exp(-21 * dt));
                }
            }
            focus = Mathf.MoveTowards(focus, goal, dt * (goal > focus ? 4 : 3));
            if (focus < .001f) return;

            // Let the head follow the downward drive, then reacquire on recovery.
            float slam = CurrentAttack == Attack.Slam ? drive * attackWeight : 0;
            float blend = Mathf.SmoothStep(0,1,focus) * (1-slam);
            Quaternion delta = Quaternion.FromToRotation(head.forward, gaze);
            Quaternion aligned = Quaternion.RotateTowards(Quaternion.identity, delta, 58) * head.rotation;
            Quaternion limited = Quaternion.RotateTowards(head.parent.rotation, aligned, 74);
            head.rotation = Quaternion.Slerp(head.rotation, limited, blend);
        }

        void Pose(float t)
        {
            if(cavernTroll){bones[4].localPosition=leftClavicle;bones[9].localPosition=rightClavicle;}
            basis = transform.rotation;
            float phase = t*(Mathf.PI*2/Cycle);
            float breath = Mathf.Sin(4*phase-0.35f*Mathf.Cos(4*phase));
            float sway = Mathf.Sin(phase*2);
            float glance = Hold(t,0.43f,1.04f,1.62f,2.41f)-0.62f*Hold(t,1.95f,2.53f,2.78f,3.49f);
            float reach = Hold(t,3.51f,4.36f,5.94f,6.94f);
            float scratch = Mathf.Sin((t-4.34f)*11.4f)*Hold(t,4.2f,4.53f,5.72f,6.03f);
            float stretch = Hold(t,7.22f,8.44f,9.17f,10.28f);
            float shrug = Hold(t,7.04f,7.67f,7.97f,8.7f);
            float shift = Hold(t,10.64f,11.45f,12.04f,13.24f);
            float lift = Hold(t,11.23f,11.73f,11.84f,12.04f);
            float land = Hold(t,11.89f,12.14f,12.19f,12.76f);
            float settle = Hold(t,12.16f,12.49f,12.55f,13.24f);
            float idle=(1-walk)*(1-attackWeight)*(1-recoilWeight)*(1-injury);
            reach*=idle; stretch*=idle; shrug*=idle; glance*=idle;
            if(cavernTroll)
            {
                // Track a scent with the shoulders instead of the ogre's belly scratch.
                glance+=reach*(.3f*scratch-.52f);
                shrug+=reach*.68f;
                reach=scratch=0;
            }
            shift*=idle; lift*=idle; land*=idle; settle*=idle; sway*=idle;
            float drop = 0.023f-0.01f*breath+0.013f*reach-0.01f*stretch+0.042f*land-0.008f*settle;
            bones[0].localPosition = pelvis + height*new Vector3(0.022f*sway+0.084f*shift,-drop,-0.012f*reach-0.02f*land);
            bones[0].localRotation = Quaternion.Euler(0,3*sway,2*sway-5*shift);
            bones[1].localRotation = Quaternion.Euler(5-3*breath+6*reach-10*stretch+9*land,7*glance-9*reach,-4*sway+5*shift);
            bones[2].localRotation = Quaternion.Euler(3-3*breath-9*stretch+5*land-6*settle,6*glance-6*reach,-5*reach+4*shift);
            bones[3].localRotation = Quaternion.Euler(-6+3*breath+18*reach+8*land-10*settle,37*glance-14*reach,8*glance+17*shrug-18*stretch);
            float scan=search*Mathf.Sin(motionTime*2.7f);
            float lean=5+15*run+9*search-12*reverse+11*stopping;
            float twist=stride*(10+7*run);
            if(cavernTroll)twist+=stride*5;
            // Lower the pelvis into a long stride before the supporting knee reaches full extension.
            float brace=run*Mathf.Max(swing>=0 ? Ease(.59f,1,progress) : 0,1-Ease(0,.065f,impactAge));
            Vector3 hips=new Vector3(load*(.054f-.033f*run),-.048f-.014f*run-.026f*compression-.025f*brace
                +.026f*Mathf.Abs(load)-.017f*reverse-.017f*stopping, -.023f+.03f*run+.026f*stopping);
            bones[0].localPosition=Vector3.Lerp(bones[0].localPosition,pelvis+hips*height,walk);
            bones[0].localRotation*=Quaternion.Euler(0,twist*.71f,load*4);
            bones[1].localRotation*=Quaternion.Euler(lean*.62f*walk,-twist+turn*9,-load*7-turn*6);
            bones[2].localRotation*=Quaternion.Euler((lean*.38f+6*compression)*walk,-twist*.72f+scan*9,-load*3);
            bones[3].localRotation*=Quaternion.Euler((-lean*.81f+4*search-4*compression)*walk,twist+scan*24+turn*20,load*4+scan*8);
            // Sink on the loaded leg before solving the feet. The head
            // counter-rotates so the ogre can still watch its opponent.
            float injuredSide=vitality && vitality.Wear ? Mathf.Sign(vitality.Wear.Side):1;
            float heave=Mathf.Pow(Mathf.Max(0,Mathf.Sin(motionTime*1.72f)),6)*strain*strain;
            float sag=strain*(.68f+.38f*pant+.49f*Mathf.Max(0,injuredSide*load)*walk);
            sag+=heave*(cavernTroll?.14f:.38f)*(1-walk);
            bones[2].localRotation*=Quaternion.Euler(-4*heave,0,4*injuredSide*strain);
            bones[0].localPosition+=height*new Vector3(-.022f*strain,-.048f*sag,0);
            bones[1].localRotation*=Quaternion.Euler(14*sag,-6*strain,9*sag);
            bones[2].localRotation*=Quaternion.Euler(10*sag-5*strain*(1-pant),0,4*strain);
            bones[3].localRotation*=Quaternion.Euler(-13*sag+4*strain*pant,6*strain,-5*strain);
            if(cavernTroll)
            {
                // Roll through contact, avoiding a sharp second dip from the ogre's brace.
                float roll=load*load;
                float rise=.017f*roll-.006f*compression;
                float offset=.026f*compression+.025f*brace-.026f*Mathf.Abs(load);
                bones[0].localPosition+=height*new Vector3(.009f*load,walk*(-.021f-.016f*run+offset+rise),-.014f*walk);
                bones[1].localRotation*=Quaternion.Euler(8+5*walk+4*compression,-6*stride,-7*load);
                bones[3].localRotation*=Quaternion.Euler(-10-5*walk-4*breath,6*stride,3*load);
            }
            if (Attacking) CombatTorso(ref lift);
            if(CurrentAttack!=Attack.Hurl || ThrowTime>1.36f)TrackPlayer();
            ReactTorso();
            Plant(lift);
            if(CurrentAttack==Attack.Hurl)PrepareLift();
            for (int i=0;i<2;i++)
            {
                int sign = i==0 ? -1 : 1;
                int arm = 4+i*5;
                float active = i==1 ? reach : 0;
                float roll = 12*shrug+8*stretch+5*breath;
                bones[arm].localRotation = Quaternion.Euler(0,sign*(14*stretch-8*shrug),sign*roll);
                float spread = 0.295f+0.015f*breath+0.15f*stretch+0.04f*lift+0.043f*land;
                Vector3 wrist = new Vector3(sign*spread,0.493f+0.013f*breath+0.103f*stretch-0.026f*land,
                    0.104f+0.029f*sign*sway-0.173f*stretch+0.073f*land);
                if(cavernTroll) wrist+=new Vector3(.026f*sign,-.045f,.055f);
                wrist = Vector3.Lerp(wrist,new Vector3(0.115f,0.675f+0.031f*scratch,0.189f),active);
                bones[arm].localRotation*=Quaternion.Euler(0,-drag*7,sign*4*compression);
                if(walk<1)
                    Solve(arm+1,bones[2].TransformPoint((wrist-new Vector3(0,0.65f,-0.025f))*height),
                        new Vector3(sign*0.52f,-0.76f,-0.65f+0.85f*active));
                if(walk>0) SwingArm(arm,sign);
                if(strain>0 && sign<0)
                {
                    // Tuck one forearm across the ribs, leaving the striking arm free.
                    var elbow=bones[arm+2].rotation;
                    AimArmBone(arm+1,-.32f,17,bones[arm+1].rotation,strain);
                    AimArmBone(arm+2,1.2f,107+9*pant,elbow,strain);
                }
                bones[arm+3].localRotation = Quaternion.Euler(0,-sign*(9+14*active),-sign*(15+13*active+6*scratch));
                bones[arm+4].localRotation = Quaternion.Euler(0,0,-sign*(32+9*breath+24*stretch+12*scratch+25*run+18*reverse));
                if (Attacking) CombatArm(arm,sign);
                if (Staggered) ReactArm(arm,sign);
                if(cavernTroll)TrollHand(arm,sign,breath);
                int leg = 14+i*3;
                float step = i==0 ? lift : 0;
                var ankle = Ankle(i,step);
                if(i==1) ankle+=stompOffset;
                if(i==braceFoot) ankle+=catchStep;
                Solve(leg,transform.TransformPoint(ankle*height),new Vector3(sign*(cavernTroll?.16f:.32f),0,1));
                bones[leg+2].rotation = Quaternion.Slerp(basis,feet[i].rotation,Mathf.Min(1,walk*3))
                    *Quaternion.Euler(14*step+feet[i].pitch+(i==1?stompPitch:0),0,0);
            }
            SupportKnees();
        }

        // Swing from the shoulder in chest space. A free hand follows the elbow
        // through the backswing without crossing an IK pole or locking at full reach.
        void SwingArm(int arm, int side)
        {
            float swing=side*(.35f*stride+.65f*drag);
            float arc=21+14*run-10*search-12*reverse;
            float upper=1+10*run+arc*swing+search*(12+6*side)+reverse*(14-9*side)+9*stopping;
            float fore=39+45*run+arc*.82f*side*drag+search*(32+10*side)
                +reverse*(39-14*side)+11*stopping;
            float spread=.49f+.08f*run-.05f*reverse;
            if(cavernTroll)
            {
                upper=12+32*swing+8*search;
                fore=39+29*side*drag+15*search;
                spread=.37f+.06f*run;
            }
            // Save both idle rotations before moving the parent.
            Quaternion elbow=bones[arm+2].rotation;
            AimArmBone(arm+1,side*spread,upper,bones[arm+1].rotation,walk);
            AimArmBone(arm+2,side*(.24f-.16f*run-.18f*search-.33f*reverse),fore,elbow,walk);
        }

        void AimArmBone(int index,float outward,float angle,Quaternion idle,float weight)
        {
            float radians=angle*Mathf.Deg2Rad;
            Vector3 direction=new Vector3(outward,-Mathf.Cos(radians),Mathf.Sin(radians));
            Quaternion target=bones[2].rotation*Quaternion.FromToRotation(bones[index+1].localPosition,direction);
            bones[index].rotation=Quaternion.Slerp(idle,target,weight);
        }

        // Solve both joints from bind directions each frame, keeping elbows and knees
        // on the intended side of the bend and avoiding accumulated rotation error.
        void Solve(int index, Vector3 target, Vector3 pole)
        {
            Transform upper=bones[index], lower=bones[index+1], end=bones[index+2];
            Vector3 a=lower.localPosition, b=end.localPosition;
            Vector3 delta=transform.InverseTransformVector(target-upper.position);
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a.magnitude-b.magnitude)+0.0001f,a.magnitude+b.magnitude-0.0001f);
            Vector3 axis=delta.normalized;
            float along=(a.sqrMagnitude-b.sqrMagnitude+d*d)/(2*d);
            Vector3 joint=axis*along+Vector3.ProjectOnPlane(pole,axis).normalized*Mathf.Sqrt(Mathf.Max(0,a.sqrMagnitude-along*along));
            upper.rotation=basis*Quaternion.FromToRotation(a,joint);
            lower.rotation=basis*Quaternion.FromToRotation(b,axis*d-joint);
        }
    }
}
