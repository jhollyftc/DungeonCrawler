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
        float impactAge, impactStrength;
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
            float k=1-Mathf.Exp(-9*dt);
            travel=Vector3.Lerp(travel,actual,1-Mathf.Exp(-26*dt));
            bool moving=speed>.035f || Mathf.Abs(angular)>4;
            if (moving && !wasMoving) next=angular<0?0:1;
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
                    stepTime=moving?duration:.29f;
                    swingHeight=moving?Mathf.Lerp(.066f,.104f,run):.047f;
                    progress=0;
                }
            }
            if(swing>=0)
            {
                stepTime=Mathf.Min(stepTime,duration);
                progress=Mathf.Min(1,progress+dt/stepTime);
                float t=progress;
                float ahead=moving ? (1.46f-t)*stepTime : 0;
                Quaternion facing=Quaternion.AngleAxis(Mathf.Clamp(angular*ahead,-43,43),Vector3.up)*transform.rotation;
                Vector3 dest=transform.position+facing*Vector3.Scale(Rest(swing),transform.lossyScale)
                    +Vector3.ClampMagnitude(travel*ahead,scale*(1.46f-t)*.405f);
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
                float arc=Hold(t,0,.48f,.50f,1);
                foot.lift=swingHeight*arc;
                foot.pitch=(16-27*t)*arc*(1-2*reverse);
                if(t>=1)
                {
                    float strength=Mathf.Clamp(.36f+.32f*Mathf.Clamp01(cadence*1.9f)+.32f*run,.35f,1);
                    impactAge=0;
                    impactStrength=strength;
                    if(feedback && (moving || Vector3.Distance(takeoff,foot.ground)>.15f*scale))feedback.Land(foot.ground,foot.rotation,strength,swing);
                    swing=-1;
                }
            }
            compression=impactStrength*Hold(impactAge,0,.065f,.072f,.195f);
            float want=moving||swing>=0?1:0;
            walk=Mathf.Lerp(walk,want,1-Mathf.Exp(-dt*(moving?11:7)));
            if(walk<.001f)walk=0;
            float balance=swing<0?0:(swing==0?1:-1)*Mathf.Sin(Mathf.PI*progress);
            load=Mathf.Lerp(load,balance,1-Mathf.Exp(-16*dt));
            float reach=transform.InverseTransformVector(feet[0].ground-feet[1].ground).z/height;
            stride=Mathf.Lerp(stride,Mathf.Clamp(reach/.258f,-1,1),1-Mathf.Exp(-29*dt));
            drag=Mathf.Lerp(drag,stride,1-Mathf.Exp(-12*dt));
        }

        Vector3 Ankle(int i,float idleLift)
        {
            Vector3 ground=transform.InverseTransformPoint(feet[i].ground)/height;
            ground.y=.105f+feet[i].lift;
            Vector3 rest=Rest(i)/height+new Vector3(0,.105f+.108f*idleLift,.055f*idleLift);
            return Vector3.Lerp(rest,ground,Mathf.Min(1,walk*3));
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
                down=Mathf.Max(down,v.y-y);
            }
            bones[0].localPosition-=Vector3.up*down;
        }
    }
}
