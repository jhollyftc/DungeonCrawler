using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DungeonGen
{
    // Borrow the player's camera while work is paused, including the exact
    // position of the viewmodel in the URP stack. Restore on skip or dismissal.
    internal sealed class WorkshopCamera
    {
        readonly Camera view,overlay;
        readonly int index=-1;
        readonly float fov;
        readonly bool cursor;
        readonly Pose saved;

        internal WorkshopCamera(Camera camera)
        {
            view=camera;
            saved=new Pose(view.transform.localPosition,view.transform.localRotation);
            fov=view.fieldOfView;
            cursor=Cursor.visible;
            if(view.TryGetComponent<ViewmodelCamera>(out var vm) && (overlay=vm.OverlayCamera))
            {
                var stack=view.GetUniversalAdditionalCameraData().cameraStack;
                index=stack.IndexOf(overlay);
                if(index>=0)stack.RemoveAt(index);
            }
            Cursor.visible=false;
        }

        internal void Restore()
        {
            Cursor.visible=cursor;
            if(!view)return;
            view.transform.SetLocalPositionAndRotation(saved.position,saved.rotation);
            view.fieldOfView=fov;
            if(index<0 || !overlay)return;
            var stack=view.GetUniversalAdditionalCameraData().cameraStack;
            if(!stack.Contains(overlay))stack.Insert(Mathf.Min(index,stack.Count),overlay);
        }
    }
}
