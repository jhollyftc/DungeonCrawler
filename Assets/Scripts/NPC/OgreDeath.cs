using UnityEngine;

namespace DungeonGen
{
    public sealed partial class OgreBodyLanguage
    {
        public bool Falling { get; private set; }
        public bool Settled { get; private set; }
        public const float FallDuration=2.18f;
        internal float FallAge => (float)(Time.timeAsDouble-fallStart);
        double fallStart;
        bool forwardFall, firstImpact, lastImpact, raisedArms;
        float fallSide;
        Vector3 initialHips, initialShoulder;
        Quaternion[] initialPose;
        Vector3[] initialFeet;

        void BeginFall(DamageInfo hit)
        {
            if(Falling)return;
            Falling=true;
            fallStart=Time.timeAsDouble;
            Vector3 direction=transform.InverseTransformDirection(hit.direction);
            forwardFall=run>.36f || direction.z>.22f || hit.DownwardStrike>.6f;
            fallSide=direction.x<0 ? -1 : 1;
            // Capture the visible pose before cancelling the active gesture.
            raisedArms=CurrentAttack==Attack.Slam && bones[7].position.y>bones[3].position.y;
            initialHips=bones[0].localPosition;
            initialShoulder=bones[4].localPosition;
            initialPose=new Quaternion[bones.Length];
            Quaternion inverse=Quaternion.Inverse(transform.rotation);
            for(int i=0;i<bones.Length;i++)initialPose[i]=inverse*bones[i].rotation;
            initialFeet=new[]{transform.InverseTransformPoint(bones[16].position),
                transform.InverseTransformPoint(bones[19].position)};
            StopReactions(hit);
            var bounds=skin.localBounds;
            bounds.Encapsulate(new Bounds(Vector3.zero,Vector3.one*(height*1.86f)));
            skin.localBounds=bounds;
        }

        void AdvanceFall()
        {
            if(Settled)return;
            float t=FallAge;
            basis=transform.rotation;
            float sign=forwardFall ? 1 : -1;
            float hit=Hold(t,0,.17f,.21f,.54f);
            float drop=Ease(.19f,.68f,t);
            float jolt=Hold(t,.68f,.765f,.785f,.93f);
            float resist=Hold(t,.63f,.93f,1.01f,1.36f);
            float tip=Ease(.96f,1.48f,t);
            float bounce=Hold(t,1.48f,1.57f,1.59f,1.76f);
            float rest=Ease(1.45f,1.99f,t);
            float catchUp=Ease(0,.31f,t);
            float pitch=forwardFall
                ? 8+14*hit+24*drop-22*resist+63*tip-7*bounce
                : 5-21*hit+14*drop-16*resist-125*tip+8*bounce;
            float twist=fallSide*(18*hit+12*drop-10*tip);
            float roll=fallSide*(7*hit+9*drop-8*tip);
            float y=forwardFall ? .417f-.207f*drop-.037f*tip+.015f*tip*(1-tip)+.021f*Hold(t,1.005f,1.16f,1.214f,1.323f) : .417f-.169f*drop-.055f*tip;
            float z=forwardFall ? .106f*drop+.15f*tip : -.221f*drop-.04f*tip;
            Vector3 hips=new Vector3(fallSide*(.031f*hit+.046f*drop),y+.013f*jolt+.01f*bounce,z)*height;
            bones[0].localPosition=Vector3.Lerp(initialHips,hips,catchUp);
            float hipPitch=forwardFall ? 8*drop+78*tip : -66*drop-23*tip;
            FallBone(0,Quaternion.Euler(hipPitch,twist*.22f,roll*.25f),catchUp);
            FallBone(1,Quaternion.Euler(Mathf.Lerp(hipPitch,pitch,.64f),twist*.6f,roll*.62f),catchUp);
            FallBone(2,Quaternion.Euler(pitch,twist,roll),catchUp);
            float nod=14*drop-22*resist+9*jolt-22*tip;
            FallBone(3,Quaternion.Euler(pitch+nod-12*hit,fallSide*(15*hit+42*tip+15*rest),roll+7*rest),Ease(0,.21f,t));
            for(int i=0;i<2;i++)
            {
                int side=i==0?-1:1;
                int leg=14+i*3;
                float lead=side*fallSide;
                float buckle=Ease(.18f+.045f*lead,.68f+.02f*lead,t);
                float heel=forwardFall ? 113+6*tip : -24-51*tip;
                float tilt=buckle*heel;
                float rad=tilt*Mathf.Deg2Rad;
                // Approximate the rolled toe and heel profiles in fractions of bind height.
                float sole=forwardFall ? .105f*Mathf.Cos(rad)+.17f*Mathf.Sin(rad)+.027f*Ease(18,101,tilt)+.0038f*Ease(80,110,tilt)+.003f*tip
                    : .105f+.0155f*Mathf.Sin(-rad*2)-.012f*Ease(37,75,-tilt)+.005f*Hold(-tilt,28,44,61,73);
                Vector3 foot=Vector3.Lerp(initialFeet[i],Rest(i)+Vector3.up*.105f*height,Ease(0,.31f,t));
                foot.y+=(sole-.105f)*height;
                foot.z+=height*buckle*(forwardFall ? -.029f-.026f*tip : .132f+.038f*tip);
                foot.x+=height*buckle*(side*.032f+fallSide*.025f);
                Vector3 pole=new Vector3(side*.19f,forwardFall ? -buckle : buckle,1);
                Solve(leg,transform.TransformPoint(foot),pole);
                bones[leg+2].rotation=basis*Quaternion.Slerp(initialPose[leg+2],
                    Quaternion.Euler(tilt,side*12*buckle,0),Ease(0,.17f,t));

                int arm=4+i*5;
                float reach=Hold(t,.41f,.69f,.87f,1.32f);
                float relax=Ease(1.02f+.07f*lead,1.53f+.05f*lead,t);
                float splay=Ease(1.34f,1.89f,t);
                float blend=Ease(0,.37f+.055f*lead,t);
                FallBone(arm,Quaternion.Euler(pitch,twist,roll+side*12*hit),blend);
                // The heavy left shoulder pad extends behind the shoulder joint.
                if(!forwardFall && side<0)
                    bones[arm].localPosition=initialShoulder+Quaternion.Inverse(bones[2].rotation)*transform.up*(height*.014f*tip);
                Vector3 upper=new Vector3(side*(.48f+.52f*hit),-1,.3f+.57f*reach-.52f*lead*resist);
                Vector3 fore=new Vector3(side*(.1f+.47f*hit),-.42f-.57f*reach,1+.34f*lead);
                Vector3 looseUpper=new Vector3(side*.86f,(forwardFall ? -.65f : -.17f)+.1f*bounce,-sign*.52f+lead*.32f);
                Vector3 looseFore=new Vector3(side*(.62f+.15f*lead),-.19f+.23f*bounce+.04f*splay,sign*(.46f+.58f*lead));
                Vector3 armDir=Vector3.Lerp(upper,looseUpper,relax);
                Vector3 foreDir=Vector3.Lerp(fore,looseFore,relax);
                if(forwardFall)
                {
                    foreDir.y+=(.06f*splay+.047f*Hold(t,1.23f,1.4f,1.49f,1.58f))*(1-lead)*.5f;
                }
                else
                {
                    armDir.y+=(.205f+.098f*lead)*tip+.12f*Hold(t,1.15f,1.34f,1.42f,1.55f);
                    foreDir.y+=(.09f-.039f*lead)*tip+.21f*Hold(t,1.12f,1.29f,1.38f,1.48f);
                }
                if (!forwardFall && side>0 && lead<0) armDir.y+=.066f*splay;
                FallLimb(arm+1,armDir,blend);
                if(raisedArms)
                {
                    float arc=Hold(blend,0,.36f,.56f,1);
                    bones[arm+1].rotation=Quaternion.AngleAxis(side*21*arc,transform.up)*bones[arm+1].rotation;
                }
                FallLimb(arm+2,foreDir,blend);
                bones[arm+3].rotation=Quaternion.Slerp(basis*initialPose[arm+3],
                    bones[arm+2].rotation*Quaternion.Euler(0,-side*14,-side*(11+17*rest)),blend);
                bones[arm+4].rotation=Quaternion.Slerp(basis*initialPose[arm+4],
                    bones[arm+3].rotation*Quaternion.Euler(0,0,-side*(21+36*hit+9*rest)),blend);
            }
            if(!firstImpact && t>=.68f)
            {
                firstImpact=true;
                if(feedback)feedback.Land(transform.TransformPoint(Vector3.forward*(z*height-.12f)),basis,.84f,0,.21f,debris:false);
            }
            if(!lastImpact && t>=1.48f)
            {
                lastImpact=true;
                bool hasFall = TryGetComponent<CreatureAudio>(out var sound) && sound.isActiveAndEnabled
                    && sound.fall != null && sound.fall.Length > 0;
                if (hasFall) sound.Fall();
                if(feedback)feedback.Land(transform.TransformPoint(Vector3.forward*((z+sign*.25f)*height-.12f)),basis,1.18f,1,.4f,!hasFall,debris:false);
            }
            if(t>=FallDuration)
            {
                Settled=true;
                initialPose=null;
                initialFeet=null;
            }
        }

        void FallBone(int i,Quaternion pose,float blend) =>
            bones[i].rotation=basis*Quaternion.Slerp(initialPose[i],pose,blend);

        void FallLimb(int i,Vector3 dir,float blend) =>
            FallBone(i,Quaternion.FromToRotation(bones[i+1].localPosition,dir),blend);

    }
}
