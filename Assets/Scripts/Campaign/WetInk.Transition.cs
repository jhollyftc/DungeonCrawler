using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        float entryDuration=2.85f,approachAngle,approachFov,soak;
        Vector3 approachFrom;
        Quaternion gazeOffset;
        RenderTexture ruinedDesk;
        RegisterOffice liveOffice;
        Transform liveRoom;
        Camera dungeonView,heldView;
        Pose standing;
        float standingFov;
        int heldMask;
        Vector3 blotScale;
        bool followDesk;

        // Keep the actual dungeon, with its current torches, volumes and
        // camera stack, behind the ink. Only the camera borrows the seat.
        void LateUpdate()
        {
            if(!started || finished || !followDesk || !dungeonView || !liveRoom)return;
            dungeonView.transform.SetPositionAndRotation(liveRoom.TransformPoint(lens.transform.localPosition),
                liveRoom.rotation*lens.transform.localRotation);
            dungeonView.fieldOfView=lens.fieldOfView;
        }

        void RestoreView()
        {
            if(dungeonView)
            {
                dungeonView.transform.SetLocalPositionAndRotation(standing.position,standing.rotation);
                dungeonView.fieldOfView=standingFov;
            }
            if(naveRoot && liveRoom)Destroy(liveRoom.gameObject);
            if(heldView)heldView.cullingMask=heldMask;
            if(liveOffice && liveOffice.Blot)liveOffice.Blot.localScale=blotScale;
        }

        void BorrowView(Camera view,Transform room)
        {
            liveRoom=room;
            dungeonView=view;
            standing=new Pose(view.transform.localPosition,view.transform.localRotation);
            standingFov=view.fieldOfView;
            if(view.TryGetComponent<ViewmodelCamera>(out var vm) && (heldView=vm.OverlayCamera))
            {
                heldMask=heldView.cullingMask;
                heldView.cullingMask=0;
            }
            followDesk=true;
            lens.enabled=false;
            threshold.SetFloat("_Live",1);
        }

        void ArriveAtDesk(GameObject visitor,RegisterOffice original)
        {
            var view=visitor && original ? visitor.GetComponent<FirstPersonController>()?.cam.GetComponent<Camera>():null;
            if(view)
            {
                var room=original.transform;
                BorrowView(view,room);
                liveOffice=original;
                blotScale=original.Blot.localScale;
                PlanApproach(room.InverseTransformPoint(view.transform.position),
                    Quaternion.Inverse(room.rotation)*view.transform.rotation,view.fieldOfView);
                entryDuration+=.96f*Abs(approachAngle)/180;
            }
            else
            {
                // From the menu or journal there is no physical office.
                var from=startAt+new Vector3(-.31f,.19f,-.61f);
                PlanApproach(from,Quaternion.LookRotation(startFocus-from),66);
            }
        }

        void PlanApproach(Vector3 from,Quaternion rotation,float fov)
        {
            approachFrom=from;
            approachFov=fov;
            var forward=startFocus-from;
            approachAngle=Atan2(forward.x,forward.z)*Rad2Deg;
            gazeOffset=Quaternion.Inverse(Quaternion.LookRotation(forward))*rotation;
        }

        void ApproachRegister(float u)
        {
            // Follow the spine around from either side. A straight path from
            // behind the desk would pass over the binding and flip the view.
            float f=SmoothStep(0,1,u);
            var off=approachFrom-startFocus;
            float radius=Lerp(new Vector2(off.x,off.z).magnitude,startFocus.z-startAt.z,f);
            var from=startFocus+Quaternion.Euler(0,approachAngle*(1-f),0)*(Vector3.back*radius);
            float lift=.066f*Clamp01(Vector3.Distance(approachFrom,startAt)/.55f);
            from.y=Lerp(approachFrom.y,startAt.y,f)+lift*Sin(PI*f);
            lens.fieldOfView=Lerp(approachFov,61,f);
            Look(from,startFocus);
            Pose();
            lens.transform.localRotation*=Quaternion.Slerp(gazeOffset,Quaternion.identity,SmoothStep(0,1,u*1.6f));
        }

        void RevealOffice()
        {
            lens.enabled=true;
            if(!dungeonView)
            {
                // Journal and menu visits have no real office behind the UI.
                // Keep this exact projection for both trips across the page.
                var previous=RenderTexture.active;
                try
                {
                    lens.Render();
                    ruinedDesk=Own(new RenderTexture(surface.width,surface.height,0,surface.format));
                    Graphics.Blit(surface,ruinedDesk);
                }
                finally { RenderTexture.active=previous; }
                threshold.SetTexture("_Ruins",ruinedDesk);
            }
            var p=lens.WorldToViewportPoint(office.Blot.position);
            threshold.SetVector("_Centre",new Vector4(p.x,p.y,0,0));
            threshold.SetFloat("_Present",0);
            office.Past();
            wick=1;
        }

        void DeskDissolve(Transform ink)
        {
            const float spread=4f,hold=3.6f;
            float settle=0;
            Scene(spread,null,()=>{
                directing=true;
                Sound("Moss/VeilGather",.36f);
                PlanApproach(lens.transform.localPosition,lens.transform.localRotation,lens.fieldOfView);
                settle=.44f+Abs(approachAngle)*.01f;
                beats[index].length=settle+spread+hold;
            },t=>{
                if(soak==0)
                {
                    ApproachRegister(Clamp01(t/settle));
                    ink.localScale=new(1+.19f*Sin(t*8),1,1+.31f*Sin(t*6));
                    if(t<settle)return;
                    ink.localScale=liveOffice?blotScale:Vector3.one;
                    RevealOffice();
                }
                soak=Clamp((t-settle)/spread,.0001f,1);
                if(soak<1)
                {
                    threshold.SetFloat("_Bleed",soak);
                    return;
                }
                // Let "In custody" register before looking up at Cell XVII.
                followDesk=false;
                threshold.SetFloat("_Bleed",0);
                threshold.SetTexture("_Ruins",null);
                float lift=SmoothStep(0,1,InverseLerp(1.4f,3.4f,t-settle-spread));
                lens.transform.localRotation=Quaternion.Euler(pitch-13*lift,yaw,0);
            });
        }

        void ReturnFromDesk()
        {
            // The last painting ends on black. Find the clerk's fresh verdict
            // again, then let the years close in from the edges of the page.
            const float reveal=1.45f,drain=4f;
            float retreat=0;
            Scene(reveal+drain,null,()=>{
                painting.enabled=false;
                caption.rectTransform.anchoredPosition=Vector2.zero;
                Look(startAt,startFocus);
                Pose();
                lens.fieldOfView=61;
                wick=.54f;
                followDesk=true;
                if(ruinedDesk)threshold.SetTexture("_Ruins",ruinedDesk);
                if(dungeonView)
                {
                    var room=liveOffice.transform;
                    var parent=dungeonView.transform.parent;
                    var eye=parent?parent.TransformPoint(standing.position):standing.position;
                    var aim=parent?parent.rotation*standing.rotation:standing.rotation;
                    PlanApproach(room.InverseTransformPoint(eye),Quaternion.Inverse(room.rotation)*aim,standingFov);
                    retreat=2.35f+Abs(approachAngle)*.005f;
                    beats[index].length+=retreat;
                }
                Sound("Moss/VeilDepart",.23f);
            },t=>{
                threshold.SetFloat("_Black",1-SmoothStep(0,1,t/.86f));
                soak=Clamp01(1-(t-reveal)/drain);
                threshold.SetFloat("_Bleed",Max(.0001f,soak));
                if(soak==0 && dungeonView)
                    ApproachRegister(1-(t-reveal-drain)/retreat);
            });
        }
    }
}
