using UnityEngine;

public sealed partial class KoboldBodyLanguage
{
    internal Transform pike;
    public enum Attack { None, Rake, Feint, Snap }
    public Attack CurrentAttack { get; private set; }
    public bool Attacking => CurrentAttack != Attack.None;
    public event System.Action<Attack> Contact;
    public float ContactTime => CurrentAttack switch
    {
        Attack.Rake => pike?.74f:.56f, Attack.Feint => .81f, Attack.Snap => .70f, _ => 0
    };
    public float AttackDuration => CurrentAttack switch
    {
        Attack.Rake => pike?1.65f:1.29f, Attack.Feint => 1.68f, Attack.Snap => 1.88f, _ => 0
    };

    // World-space samples are taken after both arms have finished posing.
    internal static event System.Action<Vector3, Vector3, Vector3, Vector3, float> ClawSweep;
    internal static event System.Action<Vector3, Vector3> JawSnap;
    Vector3 lastClaw, priorClaw;
    bool trackingClaw;

    void TraceClaw()
    {
        if (pike || Bite || cancelling || ClawSweep == null) return;
        float t = age - ContactTime;
        if (t < -.21f || t > .23f) return;
        Transform fingers = bones[Low ? 8 : 13];
        float scale = height * transform.lossyScale.y;
        Vector3 tip = fingers.position + fingers.right * ((Low ? -.065f : .065f) * scale);
        if (trackingClaw && Time.deltaTime > 0)
        {
            float intensity = Beat(t, -.21f, -.08f, .06f, .23f);
            Vector3 spread = (transform.up + transform.right * (Low ? .78f : -.78f)) * (.030f * scale);
            ClawSweep(priorClaw, lastClaw, tip, spread, intensity);
        }
        priorClaw = trackingClaw ? lastClaw : tip;
        lastClaw = tip;
        trackingClaw = true;
    }

    double attackStart;
    bool contacted, cancelling;
    float cancelAge, age, weight, gather, thrust, follow, feint, recoil, strideOut;
    bool Bite => CurrentAttack == Attack.Snap;
    bool Low => CurrentAttack == Attack.Feint;

    public bool TryAttack(Attack move)
    {
        if (!isActiveAndEnabled || Locked || Attacking || (int)move < 1 || (int)move > (int)Attack.Snap)
            return false;
        trackingClaw = false;
        age = 0;
        attackStart = Time.timeAsDouble;
        CurrentAttack = move;
        contacted = cancelling = false;
        if (motor && motor.isActiveAndEnabled) motor.BrakeForAttack();
        return true;
    }

    public void CancelAttack()
    {
        if (!Attacking || cancelling) return;
        cancelling = true;
        // Suppress contact immediately, but let an airborne bite reach the ground.
        cancelAge = Bite && age >= ContactTime + Takeoff && age < ContactTime + Landing
            ? ContactTime + Landing : age;
    }

    void OnDisable()
    {
        UnbindReactions();
    }

    void AdvanceAttack()
    {
        if (!Attacking) return;
        float elapsed = (float)(Time.timeAsDouble - attackStart);
        float fade = cancelling ? 1 - Ease(0, .23f, elapsed - cancelAge) : 1;
        float previousAge = age;
        age = cancelling ? Mathf.Min(cancelAge, elapsed) : elapsed;
        if (fade <= 0 || (contacted && age >= AttackDuration))
        {
            CurrentAttack = Attack.None;
            weight = 0;
            return;
        }
        // Follow the pose clock even when a cancelled leap still has to land.
        float t = age - ContactTime;
        float prior = previousAge - ContactTime;
        if (!cancelling && prior < -.31f && t >= -.31f) SoundCue?.Invoke(Sound.Exertion);
        if (!cancelling && !Bite && prior < -.105f && t >= -.105f) SoundCue?.Invoke(Sound.Swipe);
        if (Bite && prior < Landing && t >= Landing) SoundCue?.Invoke(Sound.Land);
        weight = Beat(age, 0, .20f, AttackDuration - .39f, AttackDuration) * fade;
        feint = Low ? Beat(age, .06f, .24f, .28f, .53f) : 0;
        gather = Beat(t, Low ? -.51f : -.49f, -.23f, -.18f, .01f);
        thrust = Beat(t, Bite ? -.265f : -.18f, .012f, .074f, .49f);
        if(pike && !Low && bones.Length>=62)thrust=Beat(t,-.228f,.012f,.074f,.49f);
        follow = Beat(t, -.025f, .148f, .208f, .51f);
        if (Bite) gather = Beat(t, -.55f, -.34f, -.32f, Takeoff);
        recoil = Beat(t, .08f, .215f, .24f, .57f);
        strideOut = Beat(t, -.25f, 0, .31f, .65f);
    }

    void CheckContact()
    {
        if (!Attacking || contacted || cancelling || age + .00001f < ContactTime) return;
        contacted = true;
        if (Bite)
        {
            SoundCue?.Invoke(Sound.Bite);
            JawSnap?.Invoke(bones[22].position + transform.forward * (.106f * height * transform.lossyScale.y),
                transform.forward);
        }
        Contact?.Invoke(CurrentAttack);
    }

    void Pose(int bone, float x, float y, float z)
    {
        var joint = bones[bone];
        joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(x,y,z), weight);
    }

    void AttackTorso()
    {
        float s = Low ? -1 : 1;
        float twist = Bite ? 7 * gather - 6 * thrust :
            s * (34 * gather - 28 * thrust - 19 * follow) - 18 * feint;
        if(pike && !Low)twist=-16-22*thrust+14*gather;
        float tilt = 23 + 8 * gather + 8 * feint + (Bite ? 32 : Low ? 15 : 9) * thrust
            + 12 * recoil - (Low ? 23 * follow : 0);
        float dip = .056f + .006f * Mathf.Sin(age * 12) + (Low ? .09f : .036f) * gather
            + .054f * recoil + (Low ? .04f * thrust - .062f * follow : 0);
        float forward = -.028f - .065f * gather + .048f * feint
            + .142f * thrust + .061f * strideOut - .035f * recoil;
        if(pike && !Low && bones.Length>=62)forward-=.052f*thrust;
        if (Bite)
        {
            float t = age - ContactTime;
            dip = .439f - LeapHeight(t);
            forward = -.028f - .055f * gather + .076f * Ease(-.33f, -.095f, t)
                + .178f * Ease(-.18f, .20f, t) - .254f * Ease(.20f, .81f, t);
        }
        bool braced=pike && !Low && bones.Length>=62;
        if(braced){
            twist=-49-9*thrust+2*gather;
            tilt=13+6*gather+7*thrust+4*recoil;
        }
        var offset = new Vector3(braced?.079f:s * (.048f * gather - .038f * follow) + .04f * feint, -dip, forward);
        bones[0].localPosition = Vector3.Lerp(bones[0].localPosition, hips + height * offset, weight);
        Pose(0, 4, twist * .24f, braced?-6:-4 * s * gather);
        Pose(1, tilt * .46f, twist * .34f, braced?-9:s * (9 * gather - 8 * follow));
        Pose(2, tilt * .54f - 4, twist * .42f, braced?-3:s * (6 * gather - 7 * thrust));
        Pose(3, -tilt + (Bite ? 15 * thrust - 13 * gather : 4 * recoil),
            (braced?-.95f:-.82f) * twist + 13 * feint, braced?11:s * (-9 * gather + 11 * follow));
        float gape = Bite ? Beat(age, .21f, .53f, .605f, .705f) : .55f * thrust;
        Pose(22, 3 + 25 * gape + 6 * recoil, 0, 0);
        Pose(23, -5 * gape, 0, 0);
        for (int i = 0; i < 2; i++)
        {
            skin.SetBlendShapeWeight(i, Mathf.Lerp(skin.GetBlendShapeWeight(i),
                i == 0 ? 25 * gather + 19 * recoil : 15 + 68 * feint, weight));
            if (!gazeTarget) Pose(24+i, 0, -.16f * twist, 0);
        }
        skin.SetBlendShapeWeight(2, Mathf.Lerp(skin.GetBlendShapeWeight(2), 32 + 65 * gape, weight));
    }

    // Headings are measured from the outstretched bind arm toward the front.
    void Aim(int index, int sideSign, float heading, float elevation, float roll)
    {
        Quaternion target = transform.rotation * Quaternion.AngleAxis(-sideSign * heading, Vector3.up)
            * Quaternion.AngleAxis(sideSign * elevation, Vector3.forward)
            * Quaternion.AngleAxis(-roll, Vector3.right);
        bones[index].rotation = Quaternion.Slerp(bones[index].rotation, target, weight);
    }

    // Place each elbow on the two-bone reach circle. The hands close
    // around one rigid shaft, even as the shoulders turn independently.
    // Joint angles fitted to the wrapped front grip and the narrower bare shaft.
    void ScoutFingers(int side,float grip)
    {
        bool front=side==1;
        int start=front?48:36;
        void Curl(int i,float baseAngle,float mid,float tip,float spread)
        {
            int b=start+3*i;
            bones[b].localRotation=Quaternion.Euler(0,-side*Mathf.Lerp(12,baseAngle,grip),side*spread*grip);
            bones[b+1].localRotation=Quaternion.Euler(0,-side*Mathf.Lerp(16,mid,grip),0);
            bones[b+2].localRotation=Quaternion.Euler(0,-side*Mathf.Lerp(9,tip,grip),0);
        }
        if(front)
        {
            Curl(0,24,51,62,-4);
            Curl(1,37,48,63,-2);
            Curl(2,39,47,61,12);
        }
        else
        {
            Curl(0,41,48,62,1);
            Curl(1,36,48,64,-1);
            Curl(2,33,44,64,3);
        }
        bones[start+9].localRotation=Quaternion.Euler(-93*grip,-side*Mathf.Lerp(12,front?50:54,grip),-side*(front?13:17)*grip);
        bones[start+10].localRotation=Quaternion.Euler(0,-grip,side*(front?19:24)*grip);
        bones[start+11].localRotation=Quaternion.Euler(0,-side*15*grip,side*59*grip);
    }

    internal static Vector3 ScoutSocket(int side)=>new Vector3(side*.059f,0,.061f);

    const int StrikeKeys=32, StrideKeys=12;
    readonly int[] activeHem={-1,-1,-1,-1,-1,-1,-1,-1};
    void SampleHem(float drive)
    {
        const int first=3; // blink, brow, snarl
        int count=skin.sharedMesh.blendShapeCount-first;
        if(count<StrikeKeys)return;
        int used=0;
        foreach(int key in activeHem)
            if(key>=0)skin.SetBlendShapeWeight(first+key,0);

        void Apply(int key,float w)
        {
            if(w<=0)return;
            activeHem[used++]=key;
            skin.SetBlendShapeWeight(first+key,100*w);
        }
        if(drive>0){
            float time=age*20;
            int k=Mathf.FloorToInt(time);
            if(k>0 && k<=StrikeKeys)Apply(k-1,drive*(1-(time-k)));
            if(k<StrikeKeys)Apply(k,drive*(time-k));
        }
        if(count>=StrikeKeys+3*StrideKeys){
            float phase=HemPhase*StrideKeys;
            int step=Mathf.FloorToInt(phase);
            float t=phase-step;
            void Cycle(int mode,float amount){
                int start=StrikeKeys+mode*StrideKeys;
                Apply(start+step%StrideKeys,amount*(1-t));
                Apply(start+(step+1)%StrideKeys,amount*t);
            }
            float moving=walk*(1-weight);
            Cycle(0,moving*(1-reverse)*(1-run));
            Cycle(1,moving*(1-reverse)*run);
            Cycle(2,moving*reverse);
        }
        while(used<activeHem.Length)activeHem[used++]=-1;
    }

    // Pin the shaft to the lead palm, then solve back from the two wrist targets.
    void ScoutThrust()
    {
        float drive=Attacking && CurrentAttack==Attack.Rake ? weight : 0;

        float plant=drive*thrust,load=drive*gather,free=Attacking && Low ? weight : 0;
        // Low travelling guard. Unroll the rear palm as the shaft levels for contact.
        float carry=(1-drive)*(1-free);
        float unit=height/1.608f*transform.lossyScale.y;
        Vector3 forward=transform.forward, right=transform.right, up=Vector3.up;
        Vector3 middle=(bones[5].position+bones[10].position)*.5f;
        var aim=transform.rotation*Quaternion.Euler(-12*carry-6*load-41*free,68*carry+2*free,0);
        var dir=aim*Vector3.forward;
        Vector3 lead=middle+unit*(forward*(.31f+.111f*plant-.09f*load)+
            right*(-.226f+.016f*drive+.361f*free)-up*(.18f-.025f*drive-.033f*plant+.004f*load));
        // Keep the grip on the same attack line through the lunge.
        lead+=right*((.025f*plant-.043f*(drive-plant))*unit);
        lead+=(right*.311f-up*.094f-forward*.085f)*(carry*unit);
        for(int side=1;side>=-1;side-=2)
        {
            int a=side==1?10:5;
            var upper=bones[a];var fore=bones[a+1];var hand=bones[a+2];
            float blend=side==1?1:1-free;
            // The lead hand supports the shaft. The rear hand closes around its side.
            var palm=Quaternion.AngleAxis(side<0?-46+5*drive-87*carry:33,dir)*
                Quaternion.LookRotation(aim*up,dir)*Quaternion.Euler(0,0,side<0?-8-6*plant:6);
            Vector3 socket=palm*ScoutSocket(side)*unit;
            Vector3 target=lead-socket;
            if(side<0)
            {
                // Slide the rear palm along the wood as the leading shoulder advances.
                target-=dir*(unit*(.27f+.041f*drive+.109f*plant+.02f*carry));
            }
            float first=Vector3.Distance(upper.position,fore.position);
            float second=Vector3.Distance(fore.position,hand.position);
            Vector3 offset=target-upper.position;
            Vector3 ray=offset.normalized;
            float limit=first+second-.009f*unit;
            float soft=.055f*unit;
            float d=offset.magnitude;
            if(side<0)soft=.022f*unit;
            if(d>limit-soft)d=limit-soft*Mathf.Exp((limit-soft-d)/soft);
            d=Mathf.Max(d,Mathf.Abs(first-second)+.012f*unit);
            // Keep the back elbow outside the ribs and biased toward the
            // palm's natural line. The pole follows the weapon through the turn.
            Vector3 hint=side<0 ? palm*Vector3.right*.66f-right*.54f-up*.55f-forward*(.18f-.17f*plant)
                                : right-up*.44f-forward*.60f;
            if(side<0)hint=Vector3.Lerp(hint,-right*.44f-up-forward*.96f,carry);
            Vector3 pole=Vector3.ProjectOnPlane(hint,ray).normalized;
            float along=(first*first+d*d-second*second)/(2*d);
            var elbow=upper.position+ray*along+pole*Mathf.Sqrt(Mathf.Max(0,first*first-along*along));
            var wrist=upper.position+ray*d;
            void Turn(Transform joint,Transform end,Vector3 p){
                var axis=transform.rotation*end.localPosition;
                var q=Quaternion.FromToRotation(axis,p-joint.position)*transform.rotation;
                joint.rotation=Quaternion.Slerp(joint.rotation,q,blend);
            }
            Turn(upper,fore,elbow);
            var reach=Quaternion.FromToRotation(palm*hand.localPosition,wrist-fore.position)*palm;
            // Carry pronation along the forearm instead of corkscrewing the elbow.
            // Rotate about the solved wrist line to keep the palm on the shaft.
            var relative=Quaternion.Inverse(upper.rotation)*reach;
            float roll=Mathf.DeltaAngle(0,2*Mathf.Rad2Deg*Mathf.Atan2(relative.x,relative.w));
            // Rear palm rolls through 180 degrees on a running stride.
            // Select its continuous range before splitting twist across bones.
            if(side<0)roll=90f+Mathf.DeltaAngle(90f,roll);
            reach=Quaternion.AngleAxis(-side*.66f*roll,wrist-fore.position)*reach;
            fore.rotation=Quaternion.Slerp(fore.rotation,reach,blend);
            bones[side<0?60:61].localRotation=Quaternion.Slerp(Quaternion.identity,
                Quaternion.Inverse(fore.rotation)*palm,.5f*blend);
            hand.rotation=Quaternion.Slerp(hand.rotation,palm,blend);
            if(side==1)lead=hand.position+socket;
            ScoutFingers(side,blend);
        }
        // Lift the drooping ear away from the rising elbow.
        bones[20].localRotation*=Quaternion.Euler(0,0,-21*drive);
        pike.position=lead;
        pike.rotation=aim*Quaternion.Euler(90,0,0);
    }

    void SpearGrip()
    {
        float drive=Attacking && CurrentAttack==Attack.Rake ? weight : 0;
        float plant=drive*thrust;
        float load=drive*gather;
        float free=Attacking && Low ? weight : 0;
        float unit=height/1.61f*transform.lossyScale.y;
        Vector3 forward=transform.forward, right=transform.right;
        Vector3 middle=(bones[5].position+bones[10].position)*.5f;
        var aim=transform.rotation*Quaternion.Euler(-24+24*drive-7*load-25*free,17-5*drive,0);
        var dir=aim*Vector3.forward;
        Vector3 goal=middle+unit*(forward*(.346f+.082f*plant-.10f*load)+
            right*(-.105f-.055f*plant+.115f*free)-Vector3.up*(.206f-.135f*plant+.052f*load));
        Vector3 Grip(int a,int side,Vector3 target,float blend)
        {
            var upper=bones[a];var fore=bones[a+1];var hand=bones[a+2];var fingers=bones[a+3];
            float first=Vector3.Distance(upper.position,fore.position);
            float second=Vector3.Distance(fore.position,hand.position);
            Vector3 offset=target-upper.position;
            Vector3 ray=offset.normalized;
            float d=Mathf.Clamp(offset.magnitude-.074f*unit,Mathf.Abs(first-second)+.005f,first+second-.002f);
            Vector3 pole=Vector3.ProjectOnPlane(right*side*.85f-Vector3.up-forward*.35f,ray).normalized;
            float along=(first*first+d*d-second*second)/(2*d);
            var elbow=upper.position+ray*along+pole*Mathf.Sqrt(Mathf.Max(0,first*first-along*along));
            var wrist=upper.position+ray*d;
            void Turn(Transform joint,Transform end,Vector3 p){
                var delta=Quaternion.FromToRotation(end.position-joint.position,p-joint.position);
                joint.rotation=Quaternion.Slerp(joint.rotation,delta*joint.rotation,blend);
            }
            Turn(upper,fore,elbow);
            Turn(fore,hand,wrist);
            Turn(hand,fingers,target);
            fingers.localRotation=Quaternion.Slerp(fingers.localRotation,Quaternion.Euler(0,side*16,-side*87),blend);
            return hand.position+ray*(.074f*unit);
        }
        var lead=Grip(10,1,goal,1);
        var rear=Grip(5,-1,lead-dir*(unit*(.32f+.066f*plant)),1-free);
        var shaft=Vector3.Slerp((lead-rear).normalized,dir,free);
        pike.position=lead;
        pike.rotation=Quaternion.LookRotation(shaft,Vector3.up)*Quaternion.Euler(90,0,0);
    }

    void AttackArm(int a, int s)
    {
        bool lead = !Bite && (Low ? s < 0 : s > 0);
        float reach = lead ? thrust : 0;
        Pose(s < 0 ? 20 : 21, 0, s * (22 + 24 * thrust), s * (15 * feint - 20 * gather - 14 * thrust + 14 * recoil));
        Pose(a, 0, -s * (7 + 18 * reach), s * (8 * gather - 5 * follow));
        if (lead && pike && s>0)
        {
            Aim(a+1,s,28-64*gather+49*thrust,-48+32*thrust,17);
            Aim(a+2,s,85+24*gather+6*thrust,7+12*gather,36);
            return;
        }
        if (lead)
        {
            float sweep = Beat(age - ContactTime, -.17f, .025f, .16f, .505f);
            float high = Low ? -24 * gather - 31 * thrust + 12 * follow : 63 * gather + 35 * thrust - 9 * follow;
            Aim(a+1, s, 28 - 44 * gather + 55 * sweep + (Low ? -12 : 24) * follow,
                -55 + high + 38 * sweep, 22);
            Aim(a+2, s, 92 - 55 * gather + 12 * sweep + (Low ? 7 : 23) * follow,
                -3 + (Low ? -39 * gather - 12 * thrust + 16 * follow : 34 * gather - 5 * thrust - 33 * follow), 50 + 24 * reach);
        }
        else
        {
            float back = thrust + .35f * follow;
            Aim(a+1, s, 27 - 62 * back + 38 * feint, -60 + 26 * back + 53 * feint, 15);
            Aim(a+2, s, 95 - (Bite ? 118 : 64) * back - 17 * feint, -22 - 14 * back + 46 * feint, 48);
        }
        Pose(a+3, 0, -s * (4 + 11 * follow), s * (-10 + 19 * gather));
        Pose(a+4, 0, 0, s * (-32 + 21 * reach - 19 * follow + 10 * feint));
    }

    // Times relative to the bite. Heights and distances are fractions of bind height.
    const float Takeoff = -.15f;
    const float Landing = .15f;

    static float LeapHeight(float t)
    {
        if (t < -.33f) return .383f - .105f * Ease(-.58f, -.33f, t);
        if (t < Takeoff)
        {
            float u = Mathf.InverseLerp(-.33f, Takeoff, t);
            // Match the launch velocity while the hips rise over the planted toes.
            return .278f + u * u * (.678f - .411f * u);
        }
        if (t < Landing)
        {
            float u = Mathf.InverseLerp(Takeoff, Landing, t);
            return .545f - .067f * u + .27f * u * (1 - u);
        }
        float settle = Mathf.InverseLerp(Landing, .31f, t);
        return .478f - .184f * settle * (1 + settle - settle * settle)
            + .089f * Ease(.31f, .72f, t);
    }

    float ToePitch(int i)
    {
        if (!Bite) return 0;
        float t = age - ContactTime;
        float roll = 18 * Ease(-.235f, -.13f, t);
        float extension = (i == 1 ? 9 : 22) * Ease(Takeoff, -.042f, t);
        return (roll + extension) * (1 - Ease(i == 1 ? -.06f : .012f, .215f, t));
    }

    Vector3 AttackStep(int i)
    {
        if (!Attacking) return Vector3.zero;
        bool lead = Low ? i == 0 : i == 1;
        if(pike && !Low && bones.Length>=62)
        {
            float brace=Beat(age,0,.25f,1.35f,1.65f);
            float lunge=Beat(age,.48f,.74f,.96f,1.34f);
            float rise=Beat(age,0,.11f,.13f,.25f)+Beat(age,1.35f,1.48f,1.51f,1.65f);
            if(lead)rise+=Beat(age,.48f,.59f,.61f,.74f)+Beat(age,.96f,1.13f,1.16f,1.34f);
            return height*weight*new Vector3((lead?.047f:.021f)*brace,.048f*rise,
                lead?.076f*brace+.119f*lunge:-.062f*brace);
        }
        if (!lead && !Bite) return Vector3.zero;
        float t = age - ContactTime;
        float start = Bite ? lead ? .52f : .29f : .31f;
        float end = Bite ? start + (lead ? .29f : .23f) : .65f;
        float reset = Beat(t, start, Mathf.Lerp(start, end, .46f), Mathf.Lerp(start, end, .54f), end);
        if (!Bite)
        {
            float step = Beat(t, -.25f, 0, start, end);
            float lift = Beat(t, -.25f, -.13f, -.105f, 0) + reset;
            return height * weight * new Vector3((i == 0 ? -1 : 1) * .025f * step, .072f * lift, .197f * step);
        }

        // Roll the heel up around the claw tips before releasing the foot.
        float pitch = ToePitch(i) * Mathf.Deg2Rad;
        // Use the sole and claw contact points from the bind mesh.
        float sin = Mathf.Sin(pitch), cos = Mathf.Cos(pitch);
        float pivot = .227f * (1 - cos) + .096f * sin;
        float heel = Mathf.Max(.1611f * sin + .1f * cos, .2271f * sin + .0959f * cos) - .1f;
        float flight = Mathf.InverseLerp(Takeoff, Landing, t);
        float advance = Beat(t, lead ? Takeoff : -.045f, Landing, start, end);
        float liftOff = flight * (1 - flight) * (lead ? .40f : .17f);
        return height * weight * new Vector3((lead ? .025f : -.025f) * advance,
            heel + liftOff + .065f * reset, pivot + (lead ? .274f : .118f) * advance);
    }
}
