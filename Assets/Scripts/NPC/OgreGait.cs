using UnityEngine;

namespace DungeonGen
{
    public sealed partial class OgreBodyLanguage
    {
        struct Foot
        {
            public Vector3 ground;
            public Quaternion rotation;
            public float lift, pitch;
        }

        readonly Foot[] feet = new Foot[2];
        OgreLocomotion motor;
        OgreFootfall feedback;
        Vector3 previous, takeoff, travel;
        Quaternion previousRotation, startRotation;
        int swing=-1, next;
        float progress, stepTime, load, stride, drag, compression, stopping, priorSpeed;
        float walk, run, search, reverse, turn, motionTime, swingHeight;
        bool wasMoving;
        float impactAge, impactStrength, filteredYaw;
        Vector3 landing;
        Quaternion landingRotation;
        public float Moving => walk;
        public float Pursuit => run;
        public float Investigating => search;
        public float Retreating => reverse;

        void OnEnable()
        {
            ListenForHits();
            motor=GetComponent<OgreLocomotion>();
            feedback=GetComponent<OgreFootfall>();
            ResetFeet();
        }

        Vector3 Rest(int i) => new Vector3(i==0?-.137f:.137f,0,-.049f)*height;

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
            filteredYaw=0;
            wasMoving=false;
        }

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
            if(cavernTroll)
            {
                filteredYaw=Mathf.Lerp(filteredYaw,angular,1-Mathf.Exp(-14*dt));
                angular=filteredYaw;
            }
            float k=1-Mathf.Exp(-9*dt);
            travel=Vector3.Lerp(travel,actual,1-Mathf.Exp(-26*dt));
            bool moving=speed>.035f || Mathf.Abs(angular)>4;
            if (moving && !wasMoving && (!cavernTroll || swing<0)) next=angular<0?0:1;
            wasMoving=moving;
            var mode=motor ? motor.Intent : OgreLocomotion.Mode.Idle;
            float backwards=Vector3.Dot(actual,transform.forward)/scale;
            reverse=Mathf.Lerp(reverse,backwards<-.09f ? 1:0,k);
            run=Mathf.Lerp(run,Ease(.62f,1.36f,speed),k);
            search=Mathf.Lerp(search,moving && mode==OgreLocomotion.Mode.Investigate ? 1:0,k);
            turn=Mathf.Lerp(turn,Mathf.Clamp(angular/118,-1,1),k);
            stopping=Mathf.Lerp(stopping,Mathf.Clamp01((priorSpeed-speed)/dt*.36f),k);
            priorSpeed=speed;
            impactAge+=dt;
            motionTime+=dt;
            float cadence=Mathf.Max(speed,Mathf.Abs(angular)*.006f);
            float duration=Mathf.Clamp(.72f/(.62f+cadence*1.22f),.278f,.79f);
            if(cavernTroll)
            {
                // Cover more ground per weight transfer. Shorten the reach for
                // backing up and tight turns where the outside leg travels farther.
                float reachLimit=Mathf.Lerp(.397f,.312f,Mathf.Max(reverse,Mathf.Abs(turn)));
                duration=Mathf.Clamp(.86f/(.56f+cadence*1.02f),.34f,.88f);
                duration=Mathf.Min(duration,reachLimit/Mathf.Max(.1f,speed));
            }
            // Resolve heel strike at its actual sub-frame time. The outgoing
            // foot must start its swing in that same frame at high cadence.
            float remaining=dt;
            for(int pass=0;pass<2 && remaining>0;pass++)
            {
                bool newStep=swing<0;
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
                    if (moving || error>.026f)
                    {
                        swing=moving?next:displaced;
                        next=1-swing;
                        takeoff=feet[swing].ground;
                        startRotation=feet[swing].rotation;
                        stepTime=moving?duration:cavernTroll?.39f:.29f;
                        if(cavernTroll)
                        {
                            // The first support foot starts underneath the body, not
                            // half a step ahead like it does in steady locomotion.
                            if(moving && walk<.3f)stepTime*=.53f;
                            landing=takeoff;
                            landingRotation=startRotation;
                        }
                        swingHeight=moving?Mathf.Lerp(.066f,.104f,run):.047f;
                        progress=0;
                    }
                }
                if(swing>=0)
                {
                    if(cavernTroll)
                    {
                        // Keep the phase continuous at speed changes and carry the
                        // fraction of a frame beyond heel strike into the next step.
                        stepTime=Mathf.Lerp(stepTime,Mathf.Min(stepTime,duration),1-Mathf.Exp(-14*dt));
                        float advance=remaining/stepTime;
                        remaining=moving ? Mathf.Max(0,(progress+advance-1)*stepTime) : 0;
                        progress=Mathf.Min(1,progress+advance);
                    }
                    else
                    {
                        remaining=0;
                        stepTime=Mathf.Min(stepTime,duration);
                        progress=Mathf.Min(1,progress+dt/stepTime);
                    }
                    float t=progress;
                    float ahead=moving ? ((cavernTroll?1.5f:1.46f)-t)*stepTime : 0;
                    if(cavernTroll && moving)ahead=(1-t)*stepTime+.5f*duration;
                    Quaternion facing=Quaternion.AngleAxis(Mathf.Clamp(angular*ahead,-43,43),Vector3.up)*transform.rotation;
                    Vector3 dest=transform.position+facing*Vector3.Scale(Rest(swing),transform.lossyScale)
                        +Vector3.ClampMagnitude(travel*ahead,scale*((cavernTroll?1.5f:1.46f)-t)*.405f);
                    // Centre long forward strides under the pelvis at mid-stance.
                    if(cavernTroll && moving)dest+=facing*Vector3.forward*(.029f*scale*run*(1-reverse));
                    // Keep the supporting sole anchored in world space. Only the
                    // free foot can change its landing point when steering.
                    ref Foot foot=ref feet[swing];
                    float blend=Ease(0,1,t);
                    // Commit to a landing before contact so abrupt stops cannot snap the foot.
                    float adapt=progress<=dt/stepTime ? 1 : 1-Ease(.64f,.93f,t);
                    if(cavernTroll)
                    {
                        // Broader mid-swing velocity plateau, easing into both contacts.
                        float wave=Mathf.Sin(Mathf.PI*t);
                        blend+=.012f*Mathf.Sin(2*Mathf.PI*t)*wave*wave;
                        adapt=newStep ? 1 : 1-Mathf.Exp(-19*dt*(1-Ease(.38f,.82f,t)));
                    }
                    landing=Vector3.Lerp(landing,dest,adapt);
                    landingRotation=Quaternion.Slerp(landingRotation,facing,adapt);
                    if(cavernTroll)
                    {
                        // A wall or sudden stop can invalidate the planned landing.
                        // Limit only the free foot, leaving the planted one alone.
                        Vector3 center=transform.TransformPoint(Rest(swing));
                        Vector3 gap=landing-center;
                        gap.y=0;
                        float limit=scale*(.228f+.405f*(1-t));
                        landing+=Vector3.ClampMagnitude(gap,limit)-gap;
                    }
                    foot.ground=Vector3.Lerp(takeoff,landing,blend);
                    foot.rotation=Quaternion.Slerp(startRotation,landingRotation,blend);
                    float arc=Hold(t,0,.48f,.50f,1);
                    foot.lift=swingHeight*arc;
                    foot.pitch=(16-27*t)*arc*(1-2*reverse);
                    if(cavernTroll)
                    {
                        float roll=Mathf.Sin(Mathf.PI*t);
                        float length=Vector3.Distance(landing,takeoff)/scale;
                        float arcScale=Mathf.SmoothStep(.25f,1,Mathf.InverseLerp(.02f,.28f,length));
                        foot.lift=swingHeight*.76f*roll*roll*arcScale;
                        foot.pitch=16*roll*roll*Mathf.Cos(Mathf.PI*t)*arcScale*(1-2*reverse);
                    }
                    if(t>=1)
                    {
                        float strength=Mathf.Clamp(.36f+.32f*Mathf.Clamp01(cadence*1.9f)+.32f*run,.35f,1);
                        impactAge=0;
                        impactStrength=strength;
                        if(feedback && (moving || Vector3.Distance(takeoff,foot.ground)>.15f*scale))feedback.Land(foot.ground,foot.rotation,strength,swing);
                        swing=-1;
                    }
                }
                if(swing>=0 || !moving)break;
            }
            compression=impactStrength*Hold(impactAge,0,.065f,.072f,.195f);
            float want=moving||swing>=0?1:0;
            walk=Mathf.Lerp(walk,want,1-Mathf.Exp(-dt*(moving?11:7)));
            if(walk<.001f)walk=0;
            float balance=swing<0?0:(swing==0?1:-1)*Mathf.Sin(Mathf.PI*progress);
            load=Mathf.Lerp(load,balance,1-Mathf.Exp((cavernTroll?-11:-16)*dt));
            float reach=transform.InverseTransformVector(feet[0].ground-feet[1].ground).z/height;
            stride=Mathf.Lerp(stride,Mathf.Clamp(reach/(cavernTroll?.37f:.258f),-1,1),1-Mathf.Exp((cavernTroll?-13:-29)*dt));
            drag=Mathf.Lerp(drag,stride,1-Mathf.Exp(-12*dt));
        }

        Vector3 Ankle(int i,float idleLift)
        {
            Vector3 ground=transform.InverseTransformPoint(feet[i].ground)/height;
            ground.y=.105f+feet[i].lift;
            Vector3 rest=Rest(i)/height+new Vector3(0,.105f+.108f*idleLift,.055f*idleLift);
            Vector3 target=Vector3.Lerp(rest,ground,Mathf.Min(1,walk*3));
            if(cavernTroll && Attacking && i==0)
            {
                float t=ThrowTime;
                float start=CurrentAttack switch{Attack.Hurl=>1.86f,Attack.Slam=>.58f,Attack.Hook=>.28f,_=>-1};
                if(start>=0)
                {
                    float step=Hold(t,start,start+.36f,ContactTime+.31f,AttackDuration-.06f)*attackWeight;
                    target.z+=.139f*step;
                    target.x-=.028f*step;
                    target.y+=.048f*Mathf.Sin(Mathf.PI*step);
                }
            }
            return target;
        }

        // Limit pelvis height to the shorter reach of the two leg chains.
        void Plant(float idleLift)
        {
            if(walk==0 && !Attacking && !Staggered)return;
            float down=0;
            for(int i=0;i<2;i++)
            {
                int leg=14+3*i;
                Vector3 goal=Ankle(i,i==0?idleLift:0);
                if(i==1) goal+=stompOffset;
                if(i==braceFoot) goal+=catchStep;
                Vector3 v=transform.InverseTransformPoint(bones[leg].position)-goal*height;
                float len=bones[leg+1].localPosition.magnitude+bones[leg+2].localPosition.magnitude-.002f;
                float y=Mathf.Sqrt(Mathf.Max(.04f*height*height,len*len-v.x*v.x-v.z*v.z));
                float limit=v.y-y;
                if(cavernTroll && !Attacking && !Staggered)
                {
                    // Ease into the reach limit before the knee can lock.
                    float margin=.045f*walk;
                    limit=.5f*(limit+Mathf.Sqrt(limit*limit+margin*margin));
                }
                down=Mathf.Max(down,limit);
            }
            bones[0].localPosition-=Vector3.up*down;
        }
    }
}
