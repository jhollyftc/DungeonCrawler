using UnityEngine;

using DungeonGen;
public sealed partial class KoboldBodyLanguage
{
    struct Foot
    {
        public Vector3 ground;
        public Quaternion rotation;
        public float lift, pitch;
    }

    readonly Foot[] feet = new Foot[2];
    KoboldLocomotion motor;

    Vector3 previous, takeoff, travel;
    Quaternion previousRotation, startRotation;
    int swing=-1, next;
    float progress, stepTime, load, stride, drag, compression, stopping, priorSpeed;
    float walk, run, search, reverse, turn, motionTime, swingHeight;
    bool wasMoving;
    float impactAge, impactStrength;
    Vector3 landing;
    Quaternion landingRotation;
    public float Moving => walk;
    public float Pursuit => run;
    public float Investigating => search;
    public float Retreating => reverse;

    void OnEnable()
    {

        BindReactions();
        motor=GetComponent<KoboldLocomotion>();

        ResetFeet();
    }

    Vector3 Rest(int i) => new Vector3(i==0?-.124f:.124f,0,-.092f)*height;

    void ResetFeet()
    {
        previous=transform.position;
        previousRotation=transform.rotation;
        for(int i=0;i<2;i++)
            feet[i]=new Foot{ground=transform.TransformPoint(Rest(i)),rotation=transform.rotation};
        swing=-1;
        progress=walk=run=search=reverse=turn=priorSpeed=load=stride=drag=compression=stopping=0;
        travel=Vector3.zero;
        impactStrength=0;
        impactAge=1;
        wasMoving=false;
    }

    // One cycle begins with the left foot leaving the floor.
    internal float HemPhase => swing<0 ? next*.5f : (swing+progress)*.5f;

    void AdvanceFeet(float dt)
    {
        if(dt<=0) return;
        Vector3 delta=transform.position-previous;
        float yaw=Mathf.DeltaAngle(previousRotation.eulerAngles.y,transform.eulerAngles.y);
        previous=transform.position;
        previousRotation=transform.rotation;
        float scale=Mathf.Max(.001f,height*transform.lossyScale.y);
        if(delta.sqrMagnitude>scale*scale*.36f || Mathf.Abs(yaw)>65 || dt>.3f){ ResetFeet();return; }
        delta.y=0;
        Vector3 actual=delta/dt;
        float speed=actual.magnitude/scale;
        float angular=yaw/dt;
        float k=1-Mathf.Exp(-9*dt);
        travel=Vector3.Lerp(travel,actual,1-Mathf.Exp(-26*dt));
        bool moving=speed>.035f || Mathf.Abs(angular)>4;
        if (moving && !wasMoving)
        {
            next=angular<0?0:1;
            if (swing < 0 && walk < .33f)
                for(int i=0;i<2;i++)
                {
                    Vector3 previousRest = transform.TransformPoint(Rest(i)) - delta;
                    feet[i].ground = Vector3.Lerp(previousRest, feet[i].ground, walk * 3);
                }
        }
        wasMoving=moving;
        var mode=motor ? motor.Intent : KoboldLocomotion.Mode.Idle;
        float backwards=Vector3.Dot(actual,transform.forward)/scale;
        reverse=Mathf.Lerp(reverse,backwards<-.09f ? 1:0,k);
        run=Mathf.Lerp(run,Ease(.62f,1.36f,speed),k);
        search=Mathf.Lerp(search,moving && mode==KoboldLocomotion.Mode.Investigate ? 1:0,k);
        turn=Mathf.Lerp(turn,Mathf.Clamp(angular/118,-1,1),k);
        stopping=Mathf.Lerp(stopping,Mathf.Clamp01((priorSpeed-speed)/dt*.36f),k);
        priorSpeed=speed;
        impactAge+=dt;
        motionTime+=dt;
        float cadence=Mathf.Max(speed,Mathf.Abs(angular)*.006f);
        float duration=Mathf.Clamp(.39f/(.72f+cadence*.80f),.158f,.455f);
        if (swing<0)
        {
            float error=0;
            int displaced=-1;
            for(int i=0;i<2;i++)
            {
                Vector3 diff=feet[i].ground-transform.TransformPoint(Rest(i));diff.y=0;
                float offset=diff.magnitude/scale+Quaternion.Angle(feet[i].rotation,transform.rotation)*.001f;
                if(offset>error){error=offset;displaced=i;}
            }
            if (moving || error>.008f)
            {
                swing=moving?next:displaced;
                next=1-swing;
                takeoff=feet[swing].ground;
                startRotation=feet[swing].rotation;
                stepTime=moving?duration:.29f;
                swingHeight=moving?Mathf.Lerp(.064f,.112f,run):.041f;
                progress=0;
            }
        }
        if(swing>=0)
        {
            stepTime=Mathf.Min(stepTime,duration);
            progress=Mathf.Min(1,progress+dt/stepTime);
            float t=progress;
            float ahead=moving ? (1.49f-t)*stepTime : 0;
            Quaternion facing=Quaternion.AngleAxis(Mathf.Clamp(angular*ahead,-43,43),Vector3.up)*transform.rotation;
            Vector3 dest=transform.position+facing*Vector3.Scale(Rest(swing),transform.lossyScale)
                +Vector3.ClampMagnitude(travel*ahead,scale*(1.49f-t)*.37f);
            // Keep the supporting sole anchored in world space. Only the
            // free foot can change its landing point when steering.
            ref Foot foot=ref feet[swing];
            float blend=Ease(0,1,t);
            // Commit to a landing before contact so abrupt stops cannot snap the foot.
            float adapt=progress<=dt/stepTime ? 1 : 1-Ease(.64f,.93f,t);
            landing=Vector3.Lerp(landing,dest,adapt);
            landingRotation=Quaternion.Slerp(landingRotation,facing,adapt);
            foot.ground=Vector3.Lerp(takeoff,landing,blend);
            foot.rotation=Quaternion.Slerp(startRotation,landingRotation,blend);
            float arc=Beat(t,0,.48f,.50f,1);
            foot.lift=swingHeight*arc;
            foot.pitch=(19-29*t)*arc*(1-2*reverse)*Mathf.Min(1, swingHeight/.076f);
            if(t>=1)
            {
                float strength=Mathf.Clamp(.36f+.32f*Mathf.Clamp01(cadence*1.9f)+.32f*run,.35f,1);
                impactAge=0;
                impactStrength=strength;
                SoundCue?.Invoke(Sound.Step);

                swing=-1;
            }
        }
        compression=impactStrength*Beat(impactAge,0,.044f,.052f,.148f);
        float want=moving||swing>=0?1:0;
        walk=Mathf.Lerp(walk,want,1-Mathf.Exp(-dt*(moving?11:7)));
        if(walk<.001f)walk=0;
        float balance=swing<0?0:(swing==0?1:-1)*Mathf.Sin(Mathf.PI*progress);
        load=Mathf.Lerp(load,balance,1-Mathf.Exp(-16*dt));
        float reach=transform.InverseTransformVector(feet[0].ground-feet[1].ground).z/height;
        stride=Mathf.Lerp(stride,Mathf.Clamp(reach/.277f,-1,1),1-Mathf.Exp(-29*dt));
        drag=Mathf.Lerp(drag,stride,1-Mathf.Exp(-21*dt));
    }


    Vector3 Ankle(int i)
    {
        Vector3 point = transform.InverseTransformPoint(feet[i].ground);
        point.y = anchors[i].y + feet[i].lift * height;
        return Vector3.Lerp(anchors[i], point, swing >= 0 ? 1 : Mathf.Min(1, walk * 3)) + AttackStep(i)
            + (i == braceLeg ? height * brace : Vector3.zero);
    }

    void MoveTorso()
    {
        float bob = load * load;
        float glance = Mathf.Sin(motionTime * 2.65f);
        float shift = load * (.034f - .019f * run);
        float dip = .046f + .053f * search + .033f * run + .025f * reverse + .035f * stopping;
        float rise = (.019f + .026f * run - .011f * search) * bob - .013f * compression;
        float lean = 17 + 13 * search + 19 * run - 14 * reverse - 9 * stopping;
        float roll = -5 * load - 9 * turn;
        float twist = stride * (8 + 6 * run);
        bones[0].localPosition = Vector3.Lerp(bones[0].localPosition, hips + height *
            new Vector3(shift, rise - dip, -.032f - .018f * search - .025f * stopping), walk);
        Blend(0, 4, twist, roll * .35f);
        Blend(1, lean * .46f, -twist, roll * .45f);
        Blend(2, lean * .54f - 4, -twist, roll * .2f);
        Blend(3, -lean + 2 + 3 * compression + 4 * search * glance,
            twist + 29 * turn + glance * (11 + 10 * search - 9 * run - 8 * reverse),
            -roll * .78f + 8 * search * glance);

        if (!Attacking && reaction == 0) LimitLegReach();
    }

    void LimitLegReach()
    {
        // Lower both hips together if the supporting leg is close to full extension.
        float down = 0;
        for (int i = 0; i < 2; ++i)
        {
            int leg = 14 + 3 * i;
            Vector3 gap = transform.InverseTransformPoint(bones[leg].position) - Ankle(i);
            float reach = bones[leg+1].localPosition.magnitude + bones[leg+2].localPosition.magnitude - .003f;
            float limit = Mathf.Sqrt(Mathf.Max(0, reach * reach - gap.x * gap.x - gap.z * gap.z));
            down = Mathf.Max(down, gap.y - limit);
        }
        bones[0].localPosition -= Vector3.up * down;
    }

    void Blend(int index, float pitch, float yaw, float roll)
    {
        var bone = bones[index];
        bone.localRotation = Quaternion.Slerp(bone.localRotation, Quaternion.Euler(pitch, yaw, roll), walk);
    }

    void SwingArm(int a, int s)
    {
        float swingAmount = s * drag;
        float pump = swingAmount * (23 + 26 * run - 11 * search - 13 * reverse);
        float guard = reverse * (s > 0 ? 1 : .48f);
        Blend(a, 0, -s * (7 + pump * .22f), s * (3 * compression + 6 * guard));
        Blend(a+1, -12 - pump - 17 * guard - 13 * search,
            s * (5 - 9 * guard), s * (-69 + 13 * reverse + 8 * run));
        Quaternion forearm = Quaternion.AngleAxis(-15 - pump * .92f - 22 * guard
            - 10 * run + 13 * search + 6 * s, Vector3.right)
            * Quaternion.AngleAxis(-s * (94 + 8 * swingAmount - 21 * run - 12 * guard), Vector3.up)
            * Quaternion.AngleAxis(-52 + 17 * search + 19 * guard, Vector3.right);
        bones[a+2].rotation = Quaternion.Slerp(bones[a+2].rotation, bones[2].rotation * forearm, walk);
        Blend(a+3, 0, -s * 5, s * (-12 - 10 * search + 7 * swingAmount));
        Blend(a+4, 0, 0, s * (-29 - 11 * run + 15 * reverse));
        Blend(s < 0 ? 20 : 21, 0, s * (30 * run - 10 * search),
            s * (11 * search - 16 * run + 8 * load + 13 * compression));
    }
}
