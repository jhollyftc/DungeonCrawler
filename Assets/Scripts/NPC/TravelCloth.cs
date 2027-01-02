using UnityEngine;

namespace DungeonGen
{
    // Shared Blender keys are appended after the face and profile controls.
    // Only the adjacent pair is active. No runtime cloth solver or mesh copies.
    internal sealed class TravelCloth
    {
        const int Count=12;
        Mesh mesh;
        int first=-1,previous=-1;
        public void Play(SkinnedMeshRenderer skin,float phase,float blend)
        {
            if(!skin || !skin.sharedMesh)return;
            if(mesh!=skin.sharedMesh){
                mesh=skin.sharedMesh;
                first=mesh.GetBlendShapeIndex("TravelCloth0");
                if(first+Count>mesh.blendShapeCount)first=-1;
                previous=-1;
            }
            if(first<0)return;
            float clock=Mathf.Repeat(phase,1f)*Count;
            int frame=blend<.001f ? -1 : Mathf.FloorToInt(clock)%Count;
            if(previous>=0 && previous!=frame){
                skin.SetBlendShapeWeight(first+previous,0);
                skin.SetBlendShapeWeight(first+(previous+1)%Count,0);
            }
            previous=frame;
            if(frame<0)return;
            float fraction=clock-Mathf.Floor(clock);
            float amount=100*Mathf.Clamp01(blend);
            skin.SetBlendShapeWeight(first+frame,amount*(1-fraction));
            skin.SetBlendShapeWeight(first+(frame+1)%Count,amount*fraction);
        }
    }
}
