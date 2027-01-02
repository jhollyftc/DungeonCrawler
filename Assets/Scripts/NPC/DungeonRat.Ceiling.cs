using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonRat
    {
        enum Perch { None, Patrol, Coil, Dive, Silk, Fall }
        Perch overhead;
        Vector3 perchA,perchB,anchor,contact,landing;
        Quaternion launch,level;
        float elapsed,restUntil,flight;
        Vector3 silkRoot;
        bool suspended;
        float ambushRange;
        float silkPhase;
        Quaternion silkFacing;

        // The spider tests the thread with alternating short pulls. The
        // abdomen follows through and the strand remains fixed to the roof.
        void TendSilk(float dt)
        {
            silkPhase+=dt*ElementSpeed;
            float t=silkPhase;
            float cycle=Repeat(t,8.7f);
            if(cycle<dt*ElementSpeed && !AudioCull.TooFar(transform,9))
                hunt.Tug(Vector3.Lerp(transform.position,silkRoot,.35f));
            float lift=SmoothStep(0,1,cycle/.63f)+.62f*SmoothStep(0,1,(cycle-.91f)/.52f)
                       -1.62f*SmoothStep(0,1,(cycle-2.26f)/2.85f);
            float sway=Sin(t*1.71f)*(.085f+.057f*Sin(.52f*t));
            float yaw=28*Sin(t*.72f)+11*Sin(1.45f*t)+lift*13;
            var rotation=Quaternion.AngleAxis(yaw,Vector3.up)*silkFacing*Quaternion.Euler(12+lift*7,0,sway*60);
            var offset=silkFacing*new Vector3(sway,0,.07f*Sin(t*1.16f));
            offset.y=.19f*lift-.18f+.037f*Sin(t*3.55f);
            transform.SetPositionAndRotation(perchA+offset,rotation);
            spider.Pose(State.Idle,t,silk:t);
            hunt.Thread(silkRoot,spider.Spinneret);
        }
        void HangFromSilk()
        {
            if(!Physics.Raycast(home+Vector3.up*.7f,Vector3.up,out var roof,16,walls,QueryTriggerInteraction.Ignore)
                || roof.distance<2.65f)return;
            var perch=home+Vector3.up*Min(4.55f,roof.distance-.12f);
            if(!Clear(home+Vector3.up*.44f,perch))return;
            silkRoot=roof.point;
            suspended=true;
            silkPhase=Range(.1f,8.6f);
            silkFacing=Quaternion.LookRotation(transform.forward,Vector3.down);
            perchA=perchB=perch;
            agent.enabled=false;
            transform.SetPositionAndRotation(perch,Quaternion.LookRotation(transform.forward,Vector3.down));
            landing=home;
            overhead=Perch.Patrol;
        }
        bool returning,pounce,attempted;
        const float Belly=.28f;
        Vector3 Body=>transform.position+transform.up*Belly;

        // Keep the original navigable spawn as a guaranteed landing site.
        void TryHang(Vector3 center,float ceilingHeight=0,bool lurker=false)
        {
            bool Roof(Vector3 point,out Vector3 ceiling){
                ceiling=point;
                if(!Physics.Raycast(point+Vector3.up*.65f,Vector3.up,out var h,Max(3.6f,ceilingHeight),walls,QueryTriggerInteraction.Ignore)
                    || h.distance<1.88f || h.normal.y>-.94f)return false;
                if(ceilingHeight>0 && Abs(h.point.y-home.y-ceilingHeight)>.42f)return false;
                ceiling=h.point-Vector3.up*.025f;
                return true;
            }
            if(!Roof(home,out perchA) || !Clear(home+Vector3.up*.4f,perchA-Vector3.up*.45f))return;
            var inward=Flat(center-home).normalized;
            if(inward==Vector3.zero)inward=transform.forward;
            for(int i=0;i<8;i++){
                var dir=Quaternion.Euler(0,i*45,0)*inward;
                if(!Clear(home+Vector3.up*.36f,home+dir*1.28f+Vector3.up*.36f))continue;
                if(!Roof(home+dir*1.28f,out perchB) || Abs(perchB.y-perchA.y)>.06f ||
                   !Roof(home+dir*.64f,out var mid) || Abs(mid.y-perchA.y)>.06f)continue;
                if(Physics.CheckCapsule(perchA-Vector3.up*.47f,perchB-Vector3.up*.47f,.42f,walls,QueryTriggerInteraction.Ignore))continue;
                agent.enabled=false;
                transform.SetPositionAndRotation(perchA,Quaternion.LookRotation(dir,Vector3.down));
                overhead=Perch.Patrol;
                pounce=ceilingHeight<=4 && rng.Next(2)==0;
                // Leave some of the brood patrolling until the player walks below.
                ambushRange=lurker?1.86f:0;
                landing=home;
                return;
            }
        }

        bool Clear(Vector3 a,Vector3 b)=>!Physics.SphereCast(a,.24f,(b-a).normalized,out _,
            (b-a).magnitude,walls,QueryTriggerInteraction.Ignore);

        void Ambush(float dt)
        {
            var player=CoopSession.Closest(transform.position,tracker.player);
            if(!target)target=player.GetComponent<Health>();
            if(overhead==Perch.Patrol && (player.position-home).sqrMagnitude>324)return;
            Vector3 eye=player.TryGetComponent<FirstPersonController>(out var motor) && motor.cam?
                motor.cam.position:player.position+Vector3.up*.59f;
            var toward=Flat(eye-transform.position);
            elapsed+=dt;
            if(overhead==Perch.Patrol){
                if(suspended)TendSilk(dt);
                else{
                    var dest=returning?perchA:perchB;
                    var delta=Flat(dest-transform.position);
                    if(delta.sqrMagnitude<.0025f){
                        returning=!returning;
                        restUntil=Time.time+Range(.32f,1.25f);
                    }else if(Time.time>restUntil){
                        var rot=Quaternion.LookRotation(delta,Vector3.down);
                        transform.rotation=Quaternion.RotateTowards(transform.rotation,rot,dt*166);
                        if(Quaternion.Angle(transform.rotation,rot)<22){
                            transform.position=Vector3.MoveTowards(transform.position,dest,dt*.64f*ElementSpeed);
                            hunt.Scuttle(.64f,(eye-Body).magnitude,State.Run,true);
                        }
                    }
                    spider.Pose(State.Run,elapsed);
                }
                if(!target || target.IsDead || toward.magnitude>(ambushRange>0?ambushRange:pounce?4f:5.4f) || Abs(eye.y-home.y-1.2f)>.95f ||
                   !CreatureSight.Clear(Body,eye,walls))return;
                overhead=Perch.Coil;
                elapsed=0;
                hunt.Chitter(.39f,.91f);
                return;
            }
            if(overhead==Perch.Coil){
                if(toward.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(toward,Vector3.down),dt*385);
                spider.Pose(State.Threat,elapsed);
                if(suspended)hunt.Thread(silkRoot,spider.Spinneret);
                if(elapsed<.62f)return;
                anchor=Body;
                level=Quaternion.LookRotation(transform.forward);
                strike=transform.forward;
                contact=eye-strike*.81f;
                landing=home;
                bool dive=pounce && toward.magnitude>1.22f && toward.magnitude<4.1f &&
                    Clear(anchor,contact) && Clear(anchor,eye) && Vector3.Dot(toward.normalized,strike)>.9f && !target.IsDead;
                if(dive && NavMesh.SamplePosition(home+Flat(contact-strike*.49f-home),out var hit,.58f,filter)
                    && Clear(contact,hit.position+Vector3.up*.32f)){
                    landing=hit.position;
                    overhead=Perch.Dive;
                    flight=.44f+.043f*toward.magnitude;
                }else{
                    overhead=Perch.Silk;
                    if(NavMesh.SamplePosition(home+Flat(anchor-home),out var below,.52f,filter)
                        && Clear(anchor,below.position+Vector3.up*.31f))landing=below.position;
                    hunt.Unspool();
                    flight=Max(1.68f,(anchor.y-landing.y)*.28f);
                }
                elapsed=0;
                return;
            }
            float t=Clamp01(elapsed/flight);
            bool leap=overhead==Perch.Dive;
            float drop=leap?Clamp01((elapsed-flight)/.38f):t;
            Vector3 end=landing+Vector3.up*Belly;
            var point=leap?Vector3.Lerp(anchor,contact,t)+Vector3.up*(.13f*Sin(PI*t)):
                Vector3.Lerp(anchor,end,SmoothStep(0,1,t))+level*Vector3.right*(.11f*Sin(PI*t)*Sin(8*t));
            if(leap && t>=1)point=Vector3.Lerp(contact,end,drop*drop);
            var rotAir=level*Quaternion.Euler(leap?18*Sin(PI*t):33*Sin(PI*t),0,
                180*(1-SmoothStep(0,1,t/(leap?.8f:.46f))));
            transform.SetPositionAndRotation(point-rotAir*Vector3.up*Belly,rotAir);
            spider.Pose(elapsed<.15f?State.Bite:State.Recover,elapsed<.15f?elapsed:elapsed-.15f,SmoothStep(0,1,t*6)*(1-SmoothStep(0,1,(drop-.77f)/.23f)));
            if(!leap)hunt.Thread(suspended?silkRoot:anchor+Vector3.up*.31f,spider.Spinneret);
            if(leap && t>=1 && !attempted){
                attempted=true;
                hunt.Bite();
                if(!target.IsDead && (eye-contact).sqrMagnitude<1.24f && Vector3.Dot(eye-contact,strike)>0 && Clear(contact,eye)){
                    target.TakeDamage(new DamageInfo{amount=7,poiseDamage=9,point=eye-strike*.18f,
                        direction=strike,instigator=gameObject,type=DamageType.Melee,impulse=1.1f});
                    if(target.LastOutcome==DamageOutcome.None && target.LastDamage>0)hunt.Inject(target);
                }
            }
            if(drop<1)return;
            overhead=Perch.None;
            suspended=false;
            transform.SetPositionAndRotation(landing,level);
            agent.enabled=true;
            previous=landing;
            cooldown=Time.time+.67f;
            Stop(State.Idle,.23f);
            hunt.Land();
        }

        void DropDead()
        {
            anchor=Body;
            launch=transform.rotation;
            if(NavMesh.SamplePosition(home+Flat(anchor-home),out var ground,.64f,filter))
                landing=ground.position;
            level=Quaternion.LookRotation(Flat(transform.forward).normalized);
            flight=Max(.12f,Sqrt(Max(0,anchor.y-landing.y-Belly)/6));
            elapsed=0;
            overhead=Perch.Fall;
        }

        void Fall(float dt)
        {
            elapsed+=dt;
            float t=Clamp01(elapsed/flight);
            var rotation=Quaternion.Slerp(launch,level,t);
            transform.SetPositionAndRotation(Vector3.Lerp(anchor,landing+Vector3.up*Belly,t*t)-rotation*Vector3.up*Belly,rotation);
            spider.Pose(State.Idle,0,1-t);
            if(t<1)return;
            hunt.Collapse();
            overhead=Perch.None;
            since=Time.time;
        }
    }
}
