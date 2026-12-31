using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public partial class NpcBrain
    {
        // Messages carry a fixed location. Never retain the player's transform.
        Vector3 warningPoint, searchClue, lastMeeting;
        float respondAt, warningGain, nextReply, nextWatch, lastMeetingTime, nextRollCall;
        uint warningVersion;
        bool wingSearch;
        Vector3[] reserved;
        NpcBrain companion;
        int meetings;

        bool OnDuty => isActiveAndEnabled && senses && senses.isActiveAndEnabled &&
            !Disarmed && !defeated && (!health || !health.IsDead);

        bool SamePatrol(NpcPerception other,out NpcBrain mate,float range=10f)
        {
            mate=null;
            if(!other || other==senses || other.faction!=senses.faction ||
               (other.transform.position-transform.position).sqrMagnitude>range*range)return false;
            return other.TryGetComponent(out mate) && mate.OnDuty &&
                ((goblin && mate.goblin) || (kobold && mate.kobold));
        }

        void OnDisable()
        {
            if (discovery) LeaveBody();
            conversation?.End();
            companion=null;
            meetings=0;
            respondAt=0;
        }

        bool HearWarning(Vector3 point,float strength,float distance)
        {
            if(!OnDuty || IsAlerted || senses.SeesTarget || senses.Awareness01>=.85f ||
               respondAt>0 || Time.time<nextReply)return false;
            warningPoint=point;
            warningGain=strength;
            warningVersion=senses.ClueVersion;
            respondAt=Time.time+.25f+distance*.055f;
            nextReply=Time.time+5;
            return true;
        }

        void HearDistress(Vector3 clue,float distance)
        {
            // Supersede queued patrol chatter and clues, but never turn away
            // from a visible player to pursue an older report.
            respondAt=0;
            nextReply=Time.time+5;
            goblin.Provoke(GoblinBodyLanguage.Aggression.Furious);
            BreakConversation();
            if (discovery) LeaveBody();
            if (senses.SeesTarget || IsAlerted) return;

            body.Stop();
            senses.ForceAlert(clue,.92f);
            Enter(State.Investigate,rushingToHelp:true);
            reactUntil=Time.time+.14f+distance*.025f;
        }

        void TickPatrolSignals()
        {
            if(!OnDuty || CoopSession.Guest)return;
            if(respondAt>0 && Time.time>=respondAt)
            {
                respondAt=0;
                if(NpcPerception.HearingEnabled && !IsAlerted && !senses.SeesTarget &&
                   senses.ClueVersion==warningVersion)
                {
                    senses.ForceAlert(warningPoint,warningGain);
                    if(TryGetComponent<CreatureAudio>(out var audio)) audio.PatrolReply();
                }
            }

            if(Time.time<nextWatch)return;
            nextWatch=Time.time+Random.Range(.72f,1.12f);
            if(IsAlerted || IsInvestigating || senses.SeesTarget || Disarmed)
            {
                meetings=0;
                companion=null;
                return;
            }
            if(!NpcPerception.SightEnabled || respondAt>0)return;
            // A visible body is stronger evidence than a missing companion.
            // Don't suppress it during the post-search roll call cooldown.
            if (goblin) NoticeBody();
            if (discovery || Time.time<nextRollCall) return;
            if (goblin) TryConversation();
            WatchCompanion();
        }

        // Remember one familiar patrol partner. Require repeated sightings and
        // a clear look back at the empty spot before treating absence as evidence.
        void WatchCompanion()
        {
            if(companion && companion.OnDuty && InView(companion))
            {
                meetings=Mathf.Min(4,meetings+1);
                lastMeeting=companion.transform.position;
                lastMeetingTime=Time.time;
                return;
            }
            if(meetings>=2)
            {
                float age=Time.time-lastMeetingTime;
                if(age<6)return;
                float gap=(lastMeeting-transform.position).sqrMagnitude;
                if(age<18 && gap<81)
                {
                    if(gap>1 && !senses.CanSee(lastMeeting+Vector3.up*.9f,null))return;
                    if(!senses.HasLastKnown && senses.SinceHeard>3)
                    {
                        senses.ForceAlert(lastMeeting,Mathf.Max(.38f,senses.investigateThreshold));
                        if(TryGetComponent<CreatureAudio>(out var audio))audio.PatrolReply();
                        nextRollCall=Time.time+38;
                    }
                }
                meetings=0;
                companion=null;
                return;
            }
            companion=null;
            meetings=0;
            float nearest=36;
            foreach(var ally in NpcPerception.All)
            {
                if(!ally || ally==senses)continue;
                float d=(ally.transform.position-transform.position).sqrMagnitude;
                if(d>=nearest || !SamePatrol(ally,out var mate) || mate.IsAlerted ||
                    mate.IsInvestigating || !InView(mate))continue;
                companion=mate;
                nearest=d;
            }
            if(!companion)return;
            lastMeeting=companion.transform.position;
            lastMeetingTime=Time.time;
            meetings=1;
        }

        bool InView(NpcBrain mate) => Mathf.Abs(mate.transform.position.y-transform.position.y)<1.6f &&
            senses.CanSee(mate.transform.position+Vector3.up*mate.senses.eyeHeight,mate.transform);

        // First investigator goes straight to the evidence. Followers choose
        // different reachable exits, using only clues they independently received.
        Vector3 ShareSearch(Vector3 clue)
        {
            wingSearch=false;
            if(!(goblin || kobold) || !body.Agent || !body.Agent.isOnNavMesh || CoopSession.Guest)return clue;
            NpcBrain lead=null;
            int count=0;
            foreach(var ally in NpcPerception.All)
            {
                if(!SamePatrol(ally,out var mate) || !mate.IsInvestigating ||
                   (mate.searchClue-clue).sqrMagnitude>2.25f)continue;
                if(mate.wingSearch)
                {
                    reserved??=new Vector3[6];
                    if(count==reserved.Length)return clue;
                    reserved[count++]=mate.investigatePoint;
                }
                else lead=mate;
            }
            if(!lead || !NavMesh.SamplePosition(clue,out var center,1.75f,body.NavFilter))return clue;
            Vector3 approach=Vector3.ProjectOnPlane(center.position-lead.transform.position,Vector3.up).normalized;
            if(approach.sqrMagnitude<.5f)approach=lead.transform.forward;
            Vector3 best=clue;
            float high=float.NegativeInfinity;
            searchPath??=new NavMeshPath();
            for(int i=0;i<8;i++)
            {
                var dir=Quaternion.AngleAxis(i*45,Vector3.up)*approach;
                var sample=center.position+dir*3.15f;
                if(!NavMesh.SamplePosition(sample,out var hit,.85f,body.NavFilter))continue;
                var p=hit.position;
                float clearance=36;
                for(int j=0;j<count;j++)clearance=Mathf.Min(clearance,(p-reserved[j]).sqrMagnitude);
                if(Mathf.Abs(p.y-center.position.y)>.75f || clearance<7 ||
                   NavMesh.Raycast(center.position,p,out _,body.NavFilter))continue;
                float score=1-Mathf.Abs(Vector3.Dot(approach,dir))-.11f*Vector3.Distance(transform.position,p);
                if(count>0)score+=.35f*Mathf.Sqrt(clearance);
                if(score<=high || !body.Agent.CalculatePath(p,searchPath) || searchPath.status!=NavMeshPathStatus.PathComplete)continue;
                int n=searchPath.GetCornersNonAlloc(searchCorners??=new Vector3[12]);
                float length=0;
                for(int j=1;j<n;j++)length+=Vector3.Distance(searchCorners[j-1],searchCorners[j]);
                if(n==0 || n>=searchCorners.Length || length>Vector3.Distance(transform.position,clue)+4.5f)continue;
                best=p;
                high=score;
            }
            wingSearch=high>float.NegativeInfinity;
            return best;
        }
    }
}
