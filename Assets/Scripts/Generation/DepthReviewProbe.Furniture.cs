#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        static IEnumerable CheckChair(OfficePort port)
        {
            var room=port.room.transform;
            var foot=room.TransformPoint(2.14f,0,-.32f);
            var chair=System.Array.Find(room.GetComponentsInChildren<Carryable>(),
                c=>c.displayName=="Chair" && (c.transform.position-foot).sqrMagnitude<1);
            Check(chair && chair.Body && chair.GetComponent<PushableProp>(),"fallen office chair can be carried and pushed");

            // The old solid box must not remain in the aisle when the chair moves.
            var aisle=Physics.OverlapCapsule(foot+Vector3.up*.35f,foot+Vector3.up*1.45f,
                .28f,~0,QueryTriggerInteraction.Ignore);
            var body=chair.Body;
            Check(System.Array.Exists(aisle,c=>c.attachedRigidbody==body) &&
                !System.Array.Exists(aisle,c=>!c.attachedRigidbody),"office chair has no fixed movement blocker");

            // A sleeping dungeon prop starts kinematic. Use the player's push
            // path to wake it and measure only movement along the aisle.
            var start=body.worldCenterOfMass;
            chair.GetComponent<PushableProp>().Push(start,room.forward,body.mass*.9f);
            for(int i=0;i<8;i++)yield return new WaitForFixedUpdate();
            Check(!body.isKinematic && Vector3.Dot(body.worldCenterOfMass-start,room.forward)>.02f,
                "fallen office chair yields to a nudge");
        }
    }
}
#endif
