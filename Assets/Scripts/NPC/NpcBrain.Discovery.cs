using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public partial class NpcBrain
    {
        GoblinRemains discovery;
        internal Transform ExaminedBody => discovery && checkUntil > 0 ? discovery.Chest : null;
        float nextBodyCheck, approachDeadline, checkUntil;

        void NoticeBody()
        {
            if (discovery || Time.time < nextBodyCheck || GoblinRemains.Unreported.Count == 0 ||
                !NpcPerception.SightEnabled || !Relaxed || !body.Agent || !body.Agent.isOnNavMesh) return;

            nextBodyCheck = Time.time + .8f;
            float best = 8.5f;
            Vector3 approachPoint = default;
            GoblinRemains found = null;
            foreach (var remains in GoblinRemains.Unreported)
            {
                if (!remains || remains.Examiner || Time.time < remains.ReadyAt) continue;
                Vector3 site = remains.Point;
                Vector3 offset = transform.position - site;
                if (Mathf.Abs(offset.y) > 1.25f || offset.sqrMagnitude > best*best ||
                    !senses.CanSee(site,remains.transform)) continue;

                offset.y = 0;
                Vector3 near = site + .7f * offset.normalized;
                if (!NavMesh.SamplePosition(near, out var spot, .68f, body.NavFilter) ||
                    Mathf.Abs(spot.position.y-site.y) > .85f) continue;
                searchPath ??= new NavMeshPath();
                if (!body.Agent.CalculatePath(spot.position,searchPath) ||
                    searchPath.status != NavMeshPathStatus.PathComplete) continue;
                found = remains;
                best = offset.magnitude;
                approachPoint = spot.position;
            }
            if (!found) return;
            BreakConversation();
            Enter(State.WanderIdle);
            discovery = found;
            found.Examiner = this;
            approachDeadline = Time.time + 3 + best / Mathf.Max(.4f,goblin.patrolSpeed);
            checkUntil = 0;
            if (!body.SetDestination(approachPoint)) LeaveBody();
        }

        void LeaveBody()
        {
            if (discovery)
            {
                discovery.Examiner = null;
                discovery.ReadyAt = Time.time + 1;
                if (checkUntil > 0 && talkAudio) talkAudio.Goblin.CancelDiscovery();
            }
            discovery = null;
            checkUntil = 0;
            nextBodyCheck = Time.time + 4;
        }

        bool InvestigateBody()
        {
            if (!discovery) return false;
            var site = discovery.Point;
            Vector3 delta = site-transform.position;
            delta.y = 0;
            if (!discovery.isActiveAndEnabled || Time.time >= approachDeadline ||
                Mathf.Abs(site.y-transform.position.y) > 1.25f)
            {
                LeaveBody();
                body.Stop();
                return false;
            }
            if (delta.sqrMagnitude > 1.05f * 1.05f)
            {
                // The agent can still report arrival at the previous waypoint
                // on the frame a new route was requested. Measure from the body.
                if (checkUntil == 0) return true;
                LeaveBody();
                body.Stop();
                return false;
            }
            body.FaceTowards(site,165);
            if (checkUntil == 0)
            {
                if (body.Agent.hasPath || body.Agent.pathPending) body.Stop();
                if (body.CurrentSpeed > .16f || Vector3.Angle(transform.forward,delta) > 20) return true;
                if (!senses.CanSee(site,discovery.transform)) { LeaveBody(); return false; }
                float duration = talkAudio.Goblin.Discover(false);
                checkUntil = Time.time + duration + .3f;
                approachDeadline = checkUntil + 1;
            }
            if (Time.time < checkUntil) return true;

            // One report per body. The shout carries the scene of the kill,
            // never the position or identity of an unseen player.
            GoblinRemains.Unreported.Remove(discovery);
            discovery.Examiner = null;
            discovery = null;
            checkUntil = 0;
            talkAudio.Goblin.Discover(true);
            site.y = transform.position.y;
            WarnAllies(site, true);
            senses.ForceAlert(site,.76f);
            Enter(State.Investigate);
            return true;
        }
    }
}
