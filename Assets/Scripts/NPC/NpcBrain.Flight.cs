using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public partial class NpcBrain
    {
        [Range(0,1)] public float goblinFlightChance=.12f;
        public bool Disarmed { get; private set; }
        bool courageTested, hiding;
        float pushedUntil, nextRoute;
        Transform pursuer;
        NavMeshPath escapePath;
        readonly Vector3[] escapeCorners=new Vector3[16];
        Vector3 lastRouteOrigin, blockedDirection;
        float avoidUntil;
        static int coverMask;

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
                if (TryGetComponent<NpcCombatAudio>(out var voice)) voice.Goblin?.Retreat();
                goblin.Combat?.Interrupt();
                goblin.Personality?.Stop(true);
                if (melee.IsSwinging) melee.CancelSwing();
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
            bool Hidden(Vector3 p)=>Physics.Linecast(threat+Vector3.up*.6f,p+Vector3.up*1.05f,
                coverMask,QueryTriggerInteraction.Ignore);
            if (distance>4 && (Hidden(here) || distance>16))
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
