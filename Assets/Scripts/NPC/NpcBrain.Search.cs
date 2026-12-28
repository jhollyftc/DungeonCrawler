using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public partial class NpcBrain
    {
        // A quiet sound interrupts a patrol briefly without committing to a search.
        uint noticedClue;
        float listenUntil, nextListen, peekUntil, nextPeek, inspectUntil;
        Vector3 listenPoint, peekPoint, inspectPoint, inspectFocus, scanFocus;
        bool checkingCover, checkedCover;
        NavMeshPath searchPath;
        Vector3[] searchCorners;
        static int searchMask;
        float trailUntil;
        Vector3 trailDirection;
        internal bool PursuingTrail => IsInvestigating && Time.time < trailUntil &&
            (!atInvestigatePoint || checkingCover);

        public bool IsListening => IsInvestigating
            ? Time.time<reactUntil || Time.time<peekUntil
            : (state==State.WanderIdle || state==State.WanderWalk) && Time.time<listenUntil;
        public bool IsCheckingCover => IsInvestigating && checkingCover;

        bool ListenOnPatrol()
        {
            if (!senses || !NpcPerception.HearingEnabled) return false;
            if (noticedClue!=senses.ClueVersion && senses.HasLastKnown && senses.SinceHeard<.25f)
            {
                noticedClue=senses.ClueVersion;
                if (Time.time>=nextListen && senses.Awareness01>=senses.investigateThreshold*.32f)
                {
                    listenPoint=senses.LastKnownPosition;
                    listenUntil=Time.time+(Cautious ? .94f : .68f);
                    nextListen=listenUntil+1.1f;
                    if (state==State.WanderWalk) Enter(State.WanderIdle);
                }
            }
            if (Time.time>=listenUntil) return false;
            body.FaceTowards(listenPoint,145);
            return true;
        }

        internal bool SearchLook(out Vector3 point)
        {
            if (discovery)
            {
                point = discovery.Point;
                return true;
            }
            point=default;
            if (IsListening)
                point=!IsInvestigating ? listenPoint : Time.time<peekUntil ? peekPoint : investigatePoint;
            else if (IsCheckingCover) point=inspectPoint;
            else if (IsSearching) point=scanFocus;
            else if (IsInvestigating && body.Agent && body.Agent.isOnNavMesh && body.Agent.hasPath)
                point=body.Agent.steeringTarget;
            else return false;
            // Look down at a landing site, up into the passages on either side.
            point.y=transform.position.y+senses.eyeHeight*(IsSearching && timer>lookAroundTime*.78f ? .48f : .91f);
            return true;
        }

        void BeginInvestigation(bool orient)
        {
            handledClue=noticedClue=senses.ClueVersion;
            searchClue=senses.LastKnownPosition;
            if (Time.time < trailUntil)
            {
                wingSearch=false;
                investigatePoint=searchClue;
            }
            else investigatePoint=ShareSearch(searchClue);
            atInvestigatePoint=checkingCover=checkedCover=false;
            listenUntil=peekUntil=0;
            if (orient) body.Stop();
            stoppedAgent=true;
            blockedTime=0;
            float pause=orient ? Random.Range(reactionTime.x,reactionTime.y)+(Cautious?.64f:.42f) : 0;
            reactUntil=Time.time+(senses.UrgentNoise ? Mathf.Min(pause,.38f) : pause);
            travelUntil=reactUntil+investigationTimeout*(Persistent?1.6f:1f);
        }

        void TickInvestigate()
        {
            if (handledClue!=senses.ClueVersion)
            {
                handledClue=senses.ClueVersion;
                if ((senses.LastKnownPosition-searchClue).sqrMagnitude>.64f)
                {
                    trailDirection=Vector3.zero;
                    BeginInvestigation(false);
                }
                else if (atInvestigatePoint) timer=Mathf.Max(timer,lookAroundTime*.4f);
            }
            if (Time.time<reactUntil || Time.time<peekUntil)
            {
                body.FaceTowards(Time.time<peekUntil ? peekPoint : investigatePoint,senses.UrgentNoise ? 410 : 165);
                return;
            }

            if (!atInvestigatePoint)
            {
                Vector3 delta=investigatePoint-transform.position;
                // A nearby sound across a bend still requires walking around it.
                float stop=PursuingTrail ? .48f : wingSearch ? Mathf.Min(.85f,investigateRadius) : investigateRadius;
                if (PursuingTrail && Mathf.Abs(delta.y)<1.45f) delta.y=0;
                bool close=delta.sqrMagnitude<=stop*stop;
                bool checkCorner=!stoppedAgent && Time.time>=nextPeek;
                bool hidden=(close || checkCorner) && Physics.Linecast(transform.position+Vector3.up*senses.eyeHeight,
                    investigatePoint+Vector3.up*.18f,searchMask,QueryTriggerInteraction.Ignore);
                if (Time.time<travelUntil && (hidden || !close))
                {
                    if (stoppedAgent)
                    {
                        if (NavMesh.SamplePosition(investigatePoint,out var hit,vis ? vis.cellSize : 3f,body.NavFilter)
                            && body.SetDestination(hit.position))
                        {
                            stoppedAgent=false;
                            return;
                        }
                    }
                    else
                    {
                        blockedTime=body.IsBlocked ? blockedTime+Time.deltaTime : 0;
                        if (blockedTime<(kobold ? 1.45f : .6f) && !body.HasArrived)
                        {
                            if (checkCorner)
                            {
                                nextPeek=Time.time+.18f;
                                if (hidden && !PursuingTrail) CheckBend();
                            }
                            return;
                        }
                    }
                }
                BeginScan(delta);
                if (Time.time < trailUntil && delta.sqrMagnitude < 2.25f && FollowTrail()) return;
            }

            if (checkingCover)
            {
                blockedTime=body.IsBlocked ? blockedTime+Time.deltaTime : 0;
                if (!body.HasArrived && Time.time<inspectUntil && blockedTime<.55f &&
                    (inspectPoint-transform.position).sqrMagnitude>.36f) return;
                checkingCover=false;
                BeginScan(inspectFocus-transform.position);
                timer*=.68f;
            }

            timer-=Time.deltaTime;
            if (timer<=0) { Enter(State.WanderIdle); return; }
            float phase=1f-timer/lookAroundTime;
            if (!checkedCover && phase>.49f)
            {
                checkedCover=true;
                if (CheckCover()) return;
            }
            float yaw=SmoothScan(phase);
            scanFocus=transform.position+Quaternion.AngleAxis(SmoothScan(phase+.07f),Vector3.up)*scanForward*2;
            body.FaceTowards(transform.position+Quaternion.AngleAxis(yaw,Vector3.up)*scanForward,112);
        }

        // Run through the last sighting and check the side of the pillar the
        // player was moving toward. No reads from a hidden player transform.
        bool FollowTrail()
        {
            if (!body.Agent || !body.Agent.isOnNavMesh) return false;
            if (trailDirection.sqrMagnitude < .16f)
            {
                checkedCover=true;
                return CheckCover();
            }
            var heading=trailDirection.normalized;
            var here=transform.position;
            searchPath ??= new NavMeshPath();
            for(int i=0;i<5;i++)
            {
                float yaw=i==0 ? 0 : (i%2==1 ? 1 : -1)*(i<=2 ? 36 : 70);
                var aim=searchClue+Quaternion.AngleAxis(yaw,Vector3.up)*heading*2.15f;
                aim.y=here.y;
                if (!NavMesh.SamplePosition(aim,out var hit,.72f,body.NavFilter) ||
                    Mathf.Abs(hit.position.y-here.y)>.85f || (hit.position-here).sqrMagnitude<1 ||
                    !body.Agent.CalculatePath(hit.position,searchPath) ||
                    searchPath.status!=NavMeshPathStatus.PathComplete) continue;
                int n=searchPath.GetCornersNonAlloc(searchCorners ??= new Vector3[12]);
                float length=0;
                for(int j=1;j<n;j++)length+=Vector3.Distance(searchCorners[j-1],searchCorners[j]);
                if(n<2 || n>=searchCorners.Length || length>4.25f || !body.SetDestination(hit.position))continue;
                inspectPoint=hit.position;
                inspectFocus=inspectPoint+heading;
                checkingCover=checkedCover=true;
                inspectUntil=Time.time+3;
                blockedTime=0;
                return true;
            }
            return false;
        }

        void BeginScan(Vector3 offset)
        {
            body.Stop();
            stoppedAgent=atInvestigatePoint=true;
            timer=lookAroundTime;
            offset.y=0;
            if(wingSearch && !checkedCover)offset=Vector3.ProjectOnPlane(investigatePoint-searchClue,Vector3.up);
            scanForward=offset.sqrMagnitude>.09f ? offset.normalized : transform.forward;
            if (!checkedCover) scanSide=Random.value<.5f ? -1 : 1;
            scanFocus=transform.position+scanForward;
        }

        float SmoothScan(float t)
        {
            float sweep=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.41f,t))
                -2*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,.86f,t));
            return sweep*scanSide*searchAngle;
        }

        void CheckBend()
        {
            var agent=body.Agent;
            if (agent.pathPending || !agent.hasPath) return;
            var corner=agent.steeringTarget;
            if ((corner-transform.position).sqrMagnitude>1.65f) return;
            searchPath??=new NavMeshPath();
            if (!agent.CalculatePath(agent.destination,searchPath)) return;
            int n=searchPath.GetCornersNonAlloc(searchCorners ??= new Vector3[12]);
            if (n<3) return;
            var after=searchCorners[2]-searchCorners[1];
            if (Vector3.Angle(searchCorners[1]-searchCorners[0],after)<34) return;
            peekPoint=corner+after.normalized*1.85f;
            peekUntil=Time.time+(Cautious?.62f:.38f);
            nextPeek=peekUntil+2.4f;
            body.Stop();
            stoppedAgent=true;
            blockedTime=0;
        }

        // One short detour per clue. Sample the sides of the clue, favoring
        // places where a step would reveal something currently obscured.
        bool CheckCover()
        {
            if (slime || !body.Agent || !body.Agent.isOnNavMesh) return false;
            var here=transform.position;
            var eye=here+Vector3.up*senses.eyeHeight;
            float best=0;
            for(int i=0;i<8;i++)
            {
                var dir=Quaternion.AngleAxis((i/2*39+24)*scanSide*(i%2==0?1:-1),Vector3.up)*scanForward;
                var sample=here+dir*2.35f;
                if (!NavMesh.SamplePosition(sample,out var hit,.78f,body.NavFilter)) continue;
                var p=hit.position;
                if (Mathf.Abs(p.y-here.y)>.62f || (p-here).sqrMagnitude<1.9f ||
                    (p-investigatePoint).sqrMagnitude>15 || NavMesh.Raycast(here,p,out _,body.NavFilter)) continue;
                var chest=Vector3.up*Mathf.Max(.36f,senses.eyeHeight*.66f);
                if (Physics.Linecast(here+chest,p+chest,searchMask,QueryTriggerInteraction.Ignore)) continue;
                // Probe beside the vantage point for a wall edge, pillar or furniture.
                var side=Vector3.Cross(Vector3.up,dir)*(i%2==0?1:-1);
                var probe=p+chest+side*1.45f;
                bool reveals=Physics.Linecast(eye,probe,searchMask,QueryTriggerInteraction.Ignore)
                    && !Physics.Linecast(p+chest,probe,searchMask,QueryTriggerInteraction.Ignore);
                bool edge=Physics.Raycast(p+chest,-side,1.55f,searchMask,QueryTriggerInteraction.Ignore);
                if (!reveals && !edge) continue;
                float score=(reveals?5:2)+Vector3.Dot(dir,scanForward)-i*.04f;
                if (score<=best) continue;
                best=score;
                inspectPoint=p;
                inspectFocus=reveals ? probe : p+dir;
            }
            if (best<=0 || !body.SetDestination(inspectPoint)) return false;
            checkingCover=true;
            blockedTime=0;
            inspectUntil=Time.time+3.4f;
            return true;
        }
    }
}
