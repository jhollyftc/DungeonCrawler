using UnityEngine;

namespace DungeonGen
{
    public partial class NpcBrain
    {
        Transform opponent, strikeTarget;
        PlayerMelee sword;
        PlayerGuard shield;
        MeleeStamina endurance;
        float seenMiss, guardSince, tiredSince, baitUntil;
        float openingAt, openingEnds, nextFlank, retryStrike;
        float contactAt = float.NegativeInfinity;
        int pressureCount, previousPressure;
        float releaseAt;
        bool CommittedStrike => slime ? slime.Active : melee && melee.IsSwinging;

        internal bool FacingGuard { get; private set; }
        internal bool SeizeOpening { get; private set; }

        // Called only on the alerted path, after perception has found a target.
        // A shield seen from behind doesn't protect the player's back.
        void ReadOpponent(Transform target)
        {
            float now = Time.time;
            if (opponent != target)
            {
                opponent = target;
                sword = target.GetComponentInChildren<PlayerMelee>(true);
                shield = target.GetComponentInChildren<PlayerGuard>(true);
                endurance = target.GetComponentInChildren<MeleeStamina>(true);
                seenMiss = sword ? sword.MissedAt : float.NegativeInfinity;
                guardSince = tiredSince = float.PositiveInfinity;
                openingEnds = baitUntil = retryStrike = 0;
            }

            Vector3 separation = transform.position-target.position;
            separation.y = 0;
            bool near = separation.sqrMagnitude < 13;
            bool guarding = near && shield && shield.isActiveAndEnabled && shield.IsGuarding &&
                Vector3.Angle(target.forward,separation) <= shield.guardHalfAngle;
            if (guarding) guardSince = Mathf.Min(guardSince,now);
            else
            {
                if (near && now < baitUntil && !float.IsPositiveInfinity(guardSince))
                {
                    openingAt = now+.13f;
                    openingEnds = now+.82f;
                    baitUntil = 0;
                }
                guardSince = float.PositiveInfinity;
            }
            FacingGuard = now-guardSince >= .26f;
            if (sword && sword.MissedAt > seenMiss)
            {
                seenMiss = sword.MissedAt;
                if (near && !guarding)
                {
                    openingAt = seenMiss+.14f;
                    openingEnds = seenMiss+.81f;
                }
            }
            tiredSince = near && endurance && endurance.Exhausted ? Mathf.Min(tiredSince,now) : float.PositiveInfinity;
            SeizeOpening = near && !guarding && ((now>=openingAt && now<openingEnds) || now-tiredSince>.23f);
        }

        void EndFootwork()
        {
            stepUntil=0;
            body.Stop();
            stoppedAgent=true;
            holdingGround=retreating=escaping=false;
            lastRepathTarget=Vector3.positiveInfinity;
        }

        // Publish only committed attacks. Feints and failed starts leave room
        // for an ally. Recovery poses can overlap the next attack's windup.
        void AnnounceContact(Transform target,float delay)
        {
            strikeTarget=target;
            contactAt=Time.time+delay;
            // Three quick commitments from alternating attackers create
            // a longer opening. A pause or a solo exchange resets the count.
            pressureCount = previousPressure >= 3 ? 1 : previousPressure+1;
            releaseAt = contactAt + (pressureCount == 3 ? .78f : .14f);
            openingEnds=baitUntil=0;
        }

        bool WaitForAlly(Transform target,float distance)
        {
            float now=Time.time;
            if(now<retryStrike) return true;
            previousPressure=0;
            float latest=Mathf.Max(now-.95f,contactAt);
            foreach(var other in NpcPerception.All)
            {
                if (!other || other==senses || other.faction!=senses.faction ||
                    (other.transform.position-transform.position).sqrMagnitude>25 ||
                    !other.TryGetComponent<NpcBrain>(out var partner) || !partner.isActiveAndEnabled ||
                    partner.strikeTarget!=target || partner.contactAt<=now-.95f) continue;

                if (partner.contactAt>now && !partner.CommittedStrike) continue;
                if (partner.releaseAt<=now)
                {
                    if (partner.contactAt>latest)
                    {
                        latest=partner.contactAt;
                        previousPressure=partner.pressureCount;
                    }
                    continue;
                }
                retryStrike=Mathf.Min(now+.13f,partner.releaseAt);

                // Support the first attacker by moving away from their line.
                // Keep a short, walkable path; in a doorway simply wait.
                if (Cautious && (kobold || goblin) && !escaping && now>=nextFlank &&
                    now>=stepUntil && distance>tooCloseDistance && partner.contactAt-now>.28f)
                {
                    nextFlank=now+2.7f;
                    Vector3 radial=Vector3.ProjectOnPlane(transform.position-target.position,Vector3.up).normalized;
                    Vector3 ally=other.transform.position-target.position;
                    if (Vector3.Dot(radial,ally.normalized)<-.15f) return true;
                    Vector3 side=Vector3.Cross(Vector3.up,radial);
                    if (Vector3.Dot(side,ally)>0) side=-side;
                    if (TryLocalMove(side*.98f-radial*.16f))
                    {
                        stoppedAgent=false;
                        stepUntil=now+.52f;
                        nextStep=stepUntil+.42f;
                    }
                }
                return true;
            }
            // Avoid scanning every frame while a creature turns or brakes.
            retryStrike=now+.075f;
            return false;
        }
    }
}
