using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public partial class NpcBrain
    {
        [Range(0,1)] public float goblinFlightChance=.16f;
        public bool Disarmed { get; private set; }
        bool courageTested, hiding;
        internal bool CourageTested=>courageTested;
        internal bool CalledForHelp=>calledForHelp;

        // Loot already exists in the expedition. Do not reroll courage or
        // create another copy of a surrendered weapon when returning.
        internal void RestoreFlight(bool tested,bool disarmed,bool alreadyCalled,Transform player)
        {
            courageTested=tested || disarmed;
            if(!disarmed)return;
            Disarmed=true;
            calledForHelp=alreadyCalled;
            pursuer=player;
            lastPursuer=player.position;
            escapePath=new NavMeshPath();
            if(TryGetComponent<NpcHitReactions>(out var gear))gear.RestoreDisarmed();
        }

        float pushedUntil, nextRoute;
        Transform pursuer;
        NavMeshPath escapePath;
        readonly Vector3[] escapeCorners=new Vector3[16];
        Vector3 lastRouteOrigin, blockedDirection;
        float avoidUntil;
        static int coverMask;
        NpcBrain refuge, blockedRefuge;
        Vector3 lastPursuer, lastSeenThreat;
        float retryRefugeAt, nextSearch, seekUntil;
        bool calledForHelp;

        internal bool ShieldPush(Transform source, Vector3 away)
        {
            if (!isActiveAndEnabled || health.IsDead || body.IsPlowed) return false;
            if (melee && melee.IsSwinging) melee.CancelSwing();
            if (slime) slime.Interrupt();
            body.Stop();
            stoppedAgent=true;
            pushedUntil=Time.time+(ogre ? .23f : .46f);
            float impulse=ogre ? 2.2f : kobold ? 6 : 5;
            body.ShieldDisplacement(away*(ogre ? .36f : kobold ? 1.16f : .98f));
            senses.ForceAlert(source.position,1);
            var hit=new DamageInfo{instigator=source.gameObject,direction=away,impulse=impulse,
                point=transform.position+Vector3.up*(ogre ? 1.4f : .92f),type=DamageType.Melee};
            if (goblin && goblin.CanReact) goblin.React(hit,false,false);
            else if (TryGetComponent<SkeletonBodyLanguage>(out var bones) && bones.CanReact) bones.React(hit,false);
            else if (TryGetComponent<NpcFlinch>(out var spring)) spring.ApplyHit(hit.point,away*impulse);
            return true;
        }

        // A guard behind a wall is a possible destination, not yet a listener.
        // Keep the runner committed to a safe route until the guard moves or
        // the way is blocked. A closed gate can still have navmesh under it.
        bool SeekHelp(Vector3 here, Vector3 away)
        {
            if (Time.time<nextSearch) return false;
            var agent=body.Agent;
            if (refuge && (body.IsBlocked || (here-lastRouteOrigin).sqrMagnitude<.04f))
            {
                blockedRefuge=refuge;
                retryRefugeAt=Time.time+4;
            }
            NpcBrain best=null;
            float cost=26;
            var danger=LimestoneGrotto.Feet(pursuer);
            foreach (var other in NpcPerception.All)
            {
                if (!SamePatrol(other,out var mate,20) || !mate.goblin) continue;
                Vector3 goal=mate.transform.position, delta=goal-here;
                if (Mathf.Abs(delta.y)>1.8f) continue;
                if (delta.sqrMagnitude<=3.5f*3.5f && CreatureSight.Clear(
                    here+Vector3.up*senses.eyeHeight,goal+Vector3.up*other.eyeHeight,
                    coverMask))
                {
                    calledForHelp=true;
                    if (talkAudio && talkAudio.isActiveAndEnabled && talkAudio.Goblin != null)
                        talkAudio.Goblin.CallForHelp(Rally);
                    else Rally(1.7f);
                    break;
                }
                if (mate==blockedRefuge && Time.time<retryRefugeAt) continue;
                float bias=mate==refuge ? -2 : 0;
                if (delta.magnitude+bias>=cost ||
                    !agent.CalculatePath(goal,escapePath) || escapePath.status!=NavMeshPathStatus.PathComplete) continue;
                int count=escapePath.GetCornersNonAlloc(escapeCorners);
                if (count<2 || count==escapeCorners.Length) continue;
                if (Vector3.Dot((escapeCorners[1]-here).normalized,away.normalized)<-.48f) continue;
                float length=bias;
                for (int i=1;i<count;i++)
                {
                    Vector3 from=escapeCorners[i-1], leg=escapeCorners[i]-from;
                    float t=Mathf.Clamp01(Vector3.Dot(danger-from,leg)/Mathf.Max(.001f,leg.sqrMagnitude));
                    // Don't double back through the player's melee range around a bend.
                    if ((from+leg*t-danger).sqrMagnitude<Mathf.Min(4,away.sqrMagnitude*.8f))
                    {
                        length=float.PositiveInfinity;
                        break;
                    }
                    length+=leg.magnitude;
                }
                if (length<cost) { best=mate; cost=length; }
            }
            if (best && !calledForHelp)
            {
                var target=best.transform.position;
                if ((refuge==best && agent.hasPath && !body.HasArrived &&
                     (agent.destination-target).sqrMagnitude<1) || body.SetDestination(target))
                {
                    hiding=false;
                    lastRouteOrigin=here;
                    refuge=best;
                    return true;
                }
            }
            if (refuge) body.Stop();
            refuge=null;
            nextSearch=Time.time+1.5f;
            return false;
        }

        void Rally(float callSeconds)
        {
            if (isActiveAndEnabled && !health.IsDead)
                WarnAllies(lastSeenThreat, distress:callSeconds);
        }

        bool CheckFlight()
        {
            if (!Disarmed)
            {
                if (courageTested || !health || health.Health01>.2f || health.IsDead || health.Current<=0) return false;
                courageTested=true;
                if (Random.value>=goblinFlightChance || !TryGetComponent<NpcHitReactions>(out var gear)) return false;
                pursuer=senses.CurrentTarget;
                if (!pursuer && vis && vis.TryGetComponent<PlayerRoomTracker>(out var tracker)) pursuer=tracker.player;
                if (!pursuer) return false;
                Disarmed=true;
                lastPursuer=pursuer.position;
                lastSeenThreat=senses.HasLastKnown ? senses.LastKnownPosition : transform.position;
                seekUntil=Time.time+12;
                if (talkAudio) talkAudio.Goblin?.Retreat();
                goblin.Combat?.Interrupt();
                goblin.Personality?.Stop(true);
                if (melee && melee.IsSwinging) melee.CancelSwing();
                strikeTarget=null;
                body.Stop();
                gear.DropEquipment(new DamageInfo{direction=-transform.forward,impulse=2});
                escapePath=new NavMeshPath();
            }
            if (!pursuer || Time.time<nextRoute || !body.Agent.isOnNavMesh || body.IsPlowed) return true;
            Vector3 here=transform.position, threat=pursuer.position;
            Vector3 away=Vector3.ProjectOnPlane(here-threat,Vector3.up);
            float distance=away.magnitude;
            nextRoute=Time.time+.55f;
            if (coverMask==0) coverMask=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            bool Hidden(Vector3 p)=>!CreatureSight.Clear(threat+Vector3.up*.6f,p+Vector3.up*1.05f,coverMask);
            bool visible=distance<=16 && !Hidden(here);
            Vector3 pursuit=Vector3.ProjectOnPlane(threat-lastPursuer,Vector3.up);
            lastPursuer=threat;
            if (visible)
            {
                lastSeenThreat=threat;
                seekUntil=Time.time+12;
            }

            // Finish a run around a corner, but don't wake a hidden goblin
            // for every passing patrol once the chase has gone cold.
            bool runningToHelp=!calledForHelp && Time.time<seekUntil && SeekHelp(here,away);
            // Being near a retreating goblin isn't a chase. The pursuer must
            // actually advance behind it, on the same level with clear sight.
            if (visible && distance<4.5f && distance>.05f && talkAudio &&
                Mathf.Abs(LimestoneGrotto.Feet(pursuer).y-here.y)<1.6f &&
                Vector3.Dot(pursuit,away)>.16f*distance && Vector3.Dot(transform.forward,away)>.12f*distance)
                talkAudio.Goblin?.Plead();
            if (runningToHelp) return true;
            if (distance>4 && !visible)
            {
                if (!hiding) body.Stop();
                hiding=true;
                return true;
            }
            hiding=false;
            away=distance>.01f ? away/distance : -transform.forward;
            var agent=body.Agent;
            // Stick to a chosen route through bends. If the player cuts it off
            // or a prop pins us, try another direction instead of running in place.
            if (agent.hasPath && !body.HasArrived)
            {
                Vector3 heading=(agent.steeringTarget-here).normalized;
                bool trapped=body.IsBlocked || (here-lastRouteOrigin).sqrMagnitude<.06f;
                lastRouteOrigin=here;
                if (!trapped && Vector3.Dot(heading,away)>-.42f) return true;
                blockedDirection=heading;
                avoidUntil=Time.time+2;
            }
            lastRouteOrigin=here;
            float best=float.NegativeInfinity;
            Vector3 goal=here;
            // Prefer a reachable corner that breaks sight, rejecting paths back through the attacker.
            for (int i=0;i<16;i++)
            {
                var dir=Quaternion.AngleAxis(i*45+(i>=8 ? 22 : 0),Vector3.up)*away;
                if (!NavMesh.SamplePosition(here+dir*(i<8 ? 7 : 3.5f),out var candidate,2,body.NavFilter)) continue;
                Vector3 p=candidate.position;
                if (!body.Agent.CalculatePath(p,escapePath) || escapePath.status!=NavMeshPathStatus.PathComplete) continue;
                int count=escapePath.GetCornersNonAlloc(escapeCorners);
                if (count<2) continue;
                var first=(escapeCorners[1]-here).normalized;
                if (Vector3.Dot(first,away)<-.58f) continue;
                float gain=Vector3.ProjectOnPlane(p-threat,Vector3.up).magnitude-distance;
                float score=gain+(Hidden(p) ? 10 : 0);
                if (Time.time<avoidUntil && Vector3.Dot(first,blockedDirection)>.6f) score-=20;
                if (score>best) { best=score; goal=p; }
            }
            // In an exposed dead end, hold the far corner until the player
            // closes in or there's a worthwhile route out.
            if (distance>5 && best<.65f)
            {
                body.Stop();
                nextRoute=Time.time+.8f;
            }
            else if (goal!=here) body.SetDestination(goal);
            else TryLocalMove(away*1.4f);
            return true;
        }
    }
}
