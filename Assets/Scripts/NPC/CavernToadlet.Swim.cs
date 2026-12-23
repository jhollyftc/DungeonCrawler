using UnityEngine;
using static UnityEngine.Mathf;
using UnityEngine.AI;

namespace DungeonGen
{
    public sealed partial class CavernToadlet
    {
        bool diving,swimming;
        float leave,stroke,period;
        AudioClip plop;

        static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));

        void SwimPose(float t)
        {
            transform.localScale=Vector3.one*size;
            ToadStroke.SwimPose(joints,t);
        }

        bool ClearArc(Vector3 a,Vector3 b)
        {
            var pad=Vector3.up*.1f;
            var apex=(a+b)*.5f+Vector3.up*height;
            return !Physics.CheckCapsule(a+pad,apex+pad,.085f,solid,QueryTriggerInteraction.Ignore)
                && !Physics.CheckCapsule(apex+pad,b+pad,.085f,solid,QueryTriggerInteraction.Ignore);
        }

        bool FindWater(Vector3 away)
        {
            start=transform.position;
            away.y=0;
            if(away.sqrMagnitude<.001f)away=transform.forward;
            away.Normalize();
            float offset=R(-12,12);
            for(int i=0;i<14;i++){
                var dir=Quaternion.Euler(0,offset+(i%2==0?1:-1)*((i+1)/2)*25,0)*away;
                for(float d=1.18f;d<3.1f;d+=.6f){
                    if(!cave.SwimSurface(start+dir*d,out var water) || Abs(water.y-start.y)>.85f ||
                        (water-observer.player.position).sqrMagnitude<1.6f)continue;
                    goal=water-Vector3.up*(size*.29f);
                    height=.24f+d*.16f;
                    if(!ClearArc(start,goal) || Physics.CheckSphere(water,.09f,solid,QueryTriggerInteraction.Ignore))continue;
                    diving=true;
                    flight=Sqrt(8*height/13);
                    age=0;
                    return true;
                }
            }
            return false;
        }

        bool TryBeach()
        {
            var p=transform.position;
            var toward=Vector3.ProjectOnPlane(home-p,Vector3.up).normalized;
            for(int i=0;i<12;i++){
                var probe=p+Quaternion.Euler(0,30*i,0)*toward*R(1.3f,2.35f);
                if(!NavMesh.SamplePosition(probe,out var hit,.53f,filter) ||
                    !Physics.Raycast(hit.position+Vector3.up*.4f,Vector3.down,out var floor,.8f,1,QueryTriggerInteraction.Ignore)
                    || floor.normal.y<.86f || cave.UnderWater(floor.point) || Abs(floor.point.y-p.y)>.6f ||
                    (floor.point-observer.player.position).sqrMagnitude<8)continue;
                height=.53f;
                if(!ClearArc(p,floor.point))continue;
                cave.Paddle(p);
                home=goal=floor.point;
                start=p;
                age=0;
                flight=.58f;
                next=R(.7f,2.1f);
                swimming=false;
                hopping=true;
                return true;
            }
            return false;
        }

        void Swim(Vector3 away,bool flee)
        {
            var p=transform.position;
            if(cave.PoolFrozen(p)){
                period=0;
                SwimPose(0);
                return;
            }
            if(period<=0){
                if(Time.time<next){SwimPose(0);return;}
                if(!flee && Time.time>=leave && TryBeach())return;
                var heading=Vector3.ProjectOnPlane(flee?away:transform.forward,Vector3.up).normalized;
                if(heading.sqrMagnitude<.01f)heading=transform.forward;
                next=Time.time+.32f;
                for(int i=0;i<10;i++){
                    var dir=Quaternion.Euler(0,R(-1,1)*(i<3?46:178),0)*heading;
                    float distance=R(.43f,.83f)*(flee?1.28f:1);
                    if(!cave.SwimSurface(p+dir*distance,out var end) ||
                       !cave.SwimSurface(p+dir*(distance*.5f),out _) ||
                       Physics.CheckCapsule(p+Vector3.up*.06f,end,.08f,solid,QueryTriggerInteraction.Ignore))continue;
                    start=p;
                    goal=end-Vector3.up*(size*.29f);
                    stroke=0;
                    period=flee?.64f:R(.8f,1.12f);
                    break;
                }
                if(period<=0)return;
            }
            stroke+=Time.deltaTime;
            float t=Clamp01(stroke/period);
            var axis=Vector3.ProjectOnPlane(goal-start,Vector3.up);
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(axis),Time.deltaTime*565);
            if(t>=.34f && stroke-Time.deltaTime<period*.34f)
                cave.Paddle(p-transform.forward*(size*.81f));
            float glide=1-Pow(1-Ease(t,.13f,1),3.6f);
            var point=Vector3.Lerp(start,goal,glide);
            if(!cave.SwimSurface(point,out var surface)){period=0;SwimPose(0);return;}
            transform.position=surface-Vector3.up*size*(.29f+.046f*Sin(PI*t));
            SwimPose(t);
            if(t>=1){
                period=0;
                next=Time.time+(flee?0:R(.02f,.44f));
            }
        }
    }
}
