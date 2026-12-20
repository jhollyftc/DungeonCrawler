using UnityEngine;

namespace DungeonGen
{
    public sealed partial class SkeletonBodyLanguage
    {
        enum Cue { None, Inspect, Nod, Listen, Notice, Search }

        struct Attention
        {
            public float focus;
            public Vector3 torso, head, arms;
        }

        NpcHeadTrack tracking;
        readonly Collider[] candidates = new Collider[12];
        int interestMask;
        Cue cue;
        Attention attention;
        Collider interest, previous;
        Vector3 subject;
        float cueStart, nextScan, nextInterest, nextSound, nextNotice, forget;
        bool sawTarget;

        void Begin(Cue kind, Vector3 point)
        {
            cue = kind;
            subject = point;
            cueStart = Time.time;
            nextInterest = cueStart + (kind == Cue.Search ? 3.25f : 4.5f)*rate;
        }

        void Listen(NoiseEvent noise)
        {
            if (senses.SeesTarget || Time.time < nextSound) return;
            nextSound = Time.time + 1.55f;
            Begin(Cue.Listen,noise.position);
        }

        void Notice(Transform target)
        {
            if (Time.time < nextNotice) { cue = Cue.None; return; }
            nextNotice = Time.time + 2.4f;
            Begin(Cue.Notice,target.position);
        }

        bool InSight(Collider c)
        {
            if (!c || !c.enabled || !c.gameObject.activeInHierarchy) return false;
            Vector3 point = c.bounds.center;
            Vector3 eye = transform.position + Vector3.up*senses.eyeHeight;
            return (point-eye).sqrMagnitude < 9 && senses.CanSee(point,null);
        }

        void LookAround()
        {
            nextScan = Time.time + 0.37f*rate;
            if (cue == Cue.Inspect || cue == Cue.Nod)
            {
                if (!InSight(interest)) cue = Cue.None;
                else subject = interest.bounds.center;
                return;
            }
            if (cue != Cue.None || Time.time < nextInterest) return;
            int count = Physics.OverlapSphereNonAlloc(transform.position,2.5f,candidates,
                interestMask,QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            interest = null;
            for (int i=0; i<count; ++i)
            {
                var c = candidates[i];
                if (c.transform.IsChildOf(transform) || (c == previous && Time.time < forget)) continue;
                float d = (c.bounds.center-transform.position).sqrMagnitude;
                if (d >= nearest || !InSight(c)) continue;
                interest = c;
                nearest = d;
            }
            // One entry per living companion. A single ragdoll can fill the
            // entire prop query with its bone colliders.
            bool nod = false;
            foreach (var other in NpcPerception.All)
            {
                if (other == senses || other.faction != senses.faction) continue;
                float d = (other.transform.position-transform.position).sqrMagnitude;
                if (d > 6.25f || d >= nearest || !other.TryGetComponent<CharacterController>(out var c)) continue;
                if ((c == previous && Time.time < forget) || !InSight(c)) continue;
                interest = c;
                nearest = d;
                nod = true;
            }
            if (!interest) return;
            previous = interest;
            forget = Time.time+13;
            Begin(nod ? Cue.Nod : Cue.Inspect,interest.bounds.center);
        }

        void UpdateAttention(bool free)
        {
            bool calm = !senses.SeesTarget && !brain.IsAlerted && !brain.IsInvestigating;
            if (sawTarget && !senses.SeesTarget && senses.HasLastKnown && cue != Cue.Listen)
                Begin(Cue.Search,senses.LastKnownPosition);
            sawTarget = senses.SeesTarget;
            bool visible = skin.isVisible || skin.updateWhenOffscreen;
            bool curious = free && visible && calm && NpcPerception.SightEnabled && body.CurrentSpeed < 0.35f;
            if (!free || !visible || (!curious && (cue == Cue.Inspect || cue == Cue.Nod)))
                cue = Cue.None;
            if (curious && Time.time >= nextScan) LookAround();

            Attention goal = default;
            if (cue != Cue.None)
            {
                if (cue == Cue.Notice && senses.SeesTarget) subject = senses.LastKnownPosition;
                Vector3 local = transform.InverseTransformDirection(subject-transform.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-78,78);
                float sign = Mathf.Abs(yaw) > 4 ? Mathf.Sign(yaw) : side;
                float t = (Time.time-cueStart)*rate;
                float end = 1.8f;
                switch (cue)
                {
                    case Cue.Inspect:
                        float pitch = Mathf.Atan2(1.75f-local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
                        float bend = Ramp(0.21f,0.72f,t)*Mathf.Clamp(pitch*0.56f,-8,31);
                        goal.torso = new Vector3(bend,yaw*0.42f,-8*sign);
                        goal.head = new Vector3(Mathf.Clamp(pitch-bend,-22,34),yaw*0.58f,23*sign*Ramp(0.48f,0.8f,t));
                        goal.arms = new Vector3(0,0,9);
                        break;
                    case Cue.Nod:
                        float nod = Pose(t,0.27f,0.51f,0.56f,0.87f);
                        goal.torso = new Vector3(12*nod,yaw*0.45f,0);
                        goal.head = new Vector3(24*nod-9,yaw*0.55f,-7*sign);
                        goal.arms = new Vector3(44*nod,38*nod,14*nod);
                        end = 1.35f;
                        break;
                    case Cue.Listen:
                        float lean = Ramp(0.12f,0.47f,t);
                        float follow = yaw*0.39f*lean;
                        goal.torso = new Vector3(13*lean,follow,-11*sign*lean);
                        goal.head = new Vector3(-11,yaw-follow,sign*(27-14*Ramp(0.68f,0.91f,t)));
                        goal.arms = new Vector3(20*lean,32*lean,16*lean);
                        end = 1.47f;
                        break;
                    case Cue.Notice:
                        float lurch = Ramp(0.13f,0.4f,t);
                        goal.torso = new Vector3(-15+34*lurch,yaw*0.38f,0);
                        goal.head = new Vector3(9-26*lurch,yaw*0.62f,-6*sign);
                        goal.arms = new Vector3(16+32*lurch,42,25-15*lurch);
                        end = 0.92f;
                        break;
                    case Cue.Search:
                        float sweep = sign*(32*Pose(t,0.12f,0.46f,0.66f,1.02f)-42*Pose(t,0.78f,1.15f,1.53f,1.94f));
                        float look = Mathf.Clamp(yaw+sweep,-78,78);
                        goal.torso = new Vector3(12,look*0.34f,-0.19f*sweep);
                        goal.head = new Vector3(-7,look*0.66f,0.41f*sweep);
                        goal.arms = new Vector3(14,21,12);
                        end = 2.18f;
                        break;
                }
                goal.focus = 1-Ramp(end-0.41f,end,t);
                if (t >= end) cue = Cue.None;
            }
            // Blend the pose itself so a sudden threat can interrupt a glance mid-turn.
            float k = 1-Mathf.Exp(-(free ? 15 : 28)*Time.deltaTime);
            attention.focus = Mathf.Lerp(attention.focus,goal.focus,k);
            attention.torso = Vector3.Lerp(attention.torso,goal.torso*goal.focus,k);
            attention.head = Vector3.Lerp(attention.head,goal.head*goal.focus,k);
            attention.arms = Vector3.Lerp(attention.arms,goal.arms*goal.focus,k);
            if (tracking) tracking.GestureBlend = attention.focus*intensity;
        }

        void Gesture(bool armed)
        {
            Vector3 b = attention.torso, h = attention.head, a = attention.arms;
            Turn(spine,b.x*0.48f,b.y*0.42f,b.z*0.5f);
            Turn(chest,b.x*0.52f,b.y*0.58f,b.z*0.5f);
            Turn(neck,h.x*0.28f,h.y*0.32f,0);
            Turn(skull,h.x*0.72f,h.y*0.68f,h.z);
            if (armed)
            {
                float guard = combat.Guard.Raised;
                Turn(left,-b.x-0.38f*a.x + guard*0.52f*a.x,0,-0.44f*a.z);
                Turn(right,-b.x-0.22f*a.x,0,0.65f*a.z);
            }
            else
            {
                Turn(left,-b.x-0.6f*a.x,0,-a.z);
                Turn(elbowL,-a.y,0,0);
                Turn(right,-b.x-a.x,0,a.z);
                Turn(elbowR,-0.72f*a.y,0,0);
                Turn(handR,0.46f*a.y,0,-a.z);
            }
        }
    }
}


