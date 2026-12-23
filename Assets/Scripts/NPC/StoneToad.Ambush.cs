using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class StoneToad
    {
        LimestoneGrotto pool;
        float waterline,nextRipple,jumpHeight;
        bool emerging;
        float rest,strokeTime,strokeLength,afloat;
        int strokes;
        Vector3 course;
        bool turning;

        void HideInPool(LimestoneGrotto cave)
        {
            pool=cave;
            waterline=cave.PoolHeight;
            phase=Phase.Submerged;
            rest=Random.value<.65f?Random.Range(.45f,1.6f):Random.Range(8f,14f);
            body.radius=.225f;
            body.center=Vector3.up*(waterline-transform.position.y-.11f);
            Surface(1);
        }

        void Surface(float hidden)
        {
            if(hidden<=0){emerging=false;return;}
            // Lower the body, keep the natural brow visible and
            // anchor the eyes to the actual water plane independently of bed depth.
            bones[0].localRotation=Quaternion.Slerp(bones[0].localRotation,Quaternion.Euler(-32,0,0),hidden);
            bones[1].localRotation=Quaternion.Slerp(bones[1].localRotation,Quaternion.Euler(29,0,0),hidden);
            skin.localScale=Vector3.Lerp(skin.localScale,new Vector3(1.36f,1.02f,1.36f),hidden);
            float bob=.006f*Sin(Time.time*2.7f+home.z);
            float dip=phase==Phase.Breach?.065f*SmoothStep(0,1,clock/.33f):phase==Phase.Leap?.065f:0;
            float offset=waterline+.012f+bob-dip-bones[3].position.y;
            if(phase!=Phase.Leap)body.center=Vector3.up*(waterline-transform.position.y-.11f);
            skin.position+=Vector3.up*(offset*hidden);
        }

        void StartBreach()
        {
            Enter(Phase.Breach);
            if(pool)pool.WakePool(transform.position);
            Play(rise,.44f,Random.Range(.94f,1.05f));
        }

        void WaitInPool(Vector3 feet,Vector3 delta,float dist,float dt)
        {
            if(!pool){Enter(Phase.Watch);return;}
            bool visible=target && !target.IsDead && dist<6 && Clear(feet);
            bool frozen=pool.PoolFrozen(transform.position);
            if(PatrolWater(dt,frozen || visible || dist<4.6f || phase!=Phase.Submerged)){
                LookAtPlayer(dt);
                return;
            }
            if(frozen){
                clock=0;
                if(afloat<=0)Surface(1);
                return;
            }
            if(phase==Phase.Submerged && afloat<=0 && Time.time>=nextRipple){
                pool.WakePool(bones[3].position);
                nextRipple=Time.time+Random.Range(2.6f,4.3f);
            }
            if(visible && dist>.05f && (phase==Phase.Submerged || clock<.28f)){
                var goal=Quaternion.LookRotation(delta);
                transform.rotation=Quaternion.RotateTowards(transform.rotation,goal,(phase==Phase.Breach?600:105)*dt);
            }
            if(afloat<=0)Surface(1);
            LookAtPlayer(dt);
            if(phase==Phase.Submerged){
                if(visible && dist<3.65f)StartBreach();
            }else if(clock>=.5f)Launch(delta,true);
        }

        // Keep the agent on the bed so the emerging leap always starts on a
        // reachable patch. Turn before kicking, and coast on the same line.
        bool ChooseStroke()
        {
            var start=transform.position;
            for(int i=0;i<14;i++){
                float yaw=Random.Range(-1f,1f)*(i<4?55:180);
                var step=Quaternion.Euler(0,yaw,0)*transform.forward*Random.Range(1.05f,1.78f);
                if((start+step-home).sqrMagnitude>10 || agent.Raycast(start+step,out _) ||
                   !UnityEngine.AI.NavMesh.SamplePosition(start+step,out var hit,.41f,agent.areaMask) ||
                   !pool.DeepWater(hit.position) || !pool.DeepWater(start+step*.5f))continue;
                var surface=new Vector3(start.x,waterline+.18f,start.z);
                if(Physics.CheckCapsule(surface,surface+step,.42f,walls,QueryTriggerInteraction.Ignore))continue;
                course=step;
                strokeLength=Random.Range(1.29f,1.66f);
                strokeTime=0;
                turning=true;
                return true;
            }
            return false;
        }

        void SettleInPool()
        {
            strokes=0;
            strokeLength=0;
            rest=Random.Range(15f,31f);
        }

        bool PatrolWater(float dt,bool stop)
        {
            if(stop && strokes>0)SettleInPool();
            if(!stop && strokes==0 && (rest-=dt)<=0)strokes=Random.Range(2,4);
            if(strokes>0 && strokeLength<=0 && !ChooseStroke())SettleInPool();
            if(strokes==0 && afloat<=0)return false;
            afloat=MoveTowards(afloat,strokes>0?1:0,dt*(stop?4:1.55f));
            float t=0;
            if(strokes>0){
                if(turning){
                    var face=Quaternion.LookRotation(course);
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,face,dt*132);
                    turning=Quaternion.Angle(transform.rotation,face)>1;
                }else{
                    float previous=Clamp01(strokeTime/strokeLength);
                    strokeTime+=dt;
                    t=Clamp01(strokeTime/strokeLength);
                    float Glide(float a)=>1-Pow(1-SmoothStep(0,1,InverseLerp(.13f,1,a)),3.6f);
                    var step=course*(Glide(t)-Glide(previous));
                    if(!pool.DeepWater(transform.position+step))SettleInPool();
                    else{
                        agent.Move(step);
                        if(previous<.33f && t>=.33f){
                            pool.WakePool(transform.position-transform.forward*.74f);
                            pool.Paddle(transform.position+transform.forward*.32f,1.35f);
                        }
                        if(t>=1){
                            strokeLength=0;
                            if(--strokes==0)SettleInPool();
                        }
                    }
                }
            }
            if(strokes==0 && afloat<=0){
                ToadStroke.SwimPose(bones,0);
                return false;
            }
            if(strokes>0)ToadStroke.SwimPose(bones,t);
            else{
                // A nearby player can interrupt at any point in the stroke.
                for(int k=5;k<bones.Length;k++)if(k!=17)
                    bones[k].localRotation=Quaternion.Slerp(bones[k].localRotation,Quaternion.identity,1-Exp(-19*dt));
            }
            float blend=SmoothStep(0,1,afloat);
            bones[0].localRotation=Quaternion.Euler(Lerp(-32,-4+5*Sin(PI*t),blend),0,0);
            bones[1].localRotation=Quaternion.Euler(29*(1-blend),0,0);
            skin.localScale=new Vector3(1.36f,1.02f+.31f*blend,1.36f);
            skin.position+=Vector3.up*(waterline+.012f+.113f*blend+.012f*Sin(Time.time*4)-bones[3].position.y);
            body.center=Vector3.up*(waterline-transform.position.y-.11f+.113f*blend);
            return !stop;
        }

        void Launch(Vector3 delta,bool ambush)
        {
            heading=transform.forward;
            travel=Clamp(Vector3.Dot(delta,heading)-.68f,0,3.55f);
            if(agent.Raycast(transform.position+heading*travel,out var edge))
                travel=Max(0,edge.distance-.08f);
            emerging=ambush;
            duration=(ambush?.49f:.36f)+.076f*travel;
            jumpHeight=(ambush?.82f:.31f)+.12f*travel;
            Enter(Phase.Leap);
            if(!ambush)Play(spring,.39f,Random.Range(.92f,1.08f));
        }
    }
}
