using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal static class ToadStroke
    {
        // Rotations are absolute in torso space. Counter-rotate the child
        // segments so the ankles unfold after the thighs and lead recovery.
        internal static void Paddles(Transform[] joints,float thigh,float calf,float ankle,float toes,float sweep)
        {
            for(int k=8;k<=14;k+=6){
                float side=k==8?-1:1;
                var hip=Quaternion.Euler(0,side*(128*thigh-15*sweep),0);
                var knee=Quaternion.Euler(13*calf,side*(16*calf-19*sweep),0);
                var heel=Quaternion.Euler(110*ankle,side*9*ankle,0);
                var web=Quaternion.Euler(187*toes,side*(7*toes-24*sweep),0);
                joints[k].localRotation=hip;
                joints[k+1].localRotation=Quaternion.Inverse(hip)*knee;
                joints[k+2].localRotation=Quaternion.Inverse(knee)*heel;
                joints[k==8?18:19].localRotation=Quaternion.Inverse(heel)*web;
            }
        }

        static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));

        internal static void SwimPose(Transform[] joints,float t)
        {
            // Load the legs, snap back together, coast, then fold feet first.
            float thigh=Ease(t,.09f,.34f)*(1-Ease(t,.66f,.99f));
            float calf=Ease(t,.13f,.36f)*(1-Ease(t,.62f,.97f));
            float ankle=Ease(t,.17f,.38f)*(1-Ease(t,.6f,.94f));
            float toes=Ease(t,.22f,.41f)*(1-Ease(t,.56f,.89f));
            float sweep=Sin(PI*Ease(t,.07f,.38f))+.48f*Sin(PI*Ease(t,.63f,.95f));
            Paddles(joints,thigh,calf,ankle,toes,sweep);
            float tuck=Ease(t,.08f,.35f)*(1-Ease(t,.72f,1));
            joints[0].localRotation=Quaternion.Euler(-4+5*tuck,0,0);
            joints[2].localScale=Vector3.one*(1+.04f*Sin(Time.time*5));
            for(int k=5;k<=11;k+=6){
                float side=k==5?-1:1;
                joints[k].localRotation=Quaternion.Euler(48*tuck,0,side*9*sweep);
                joints[k+1].localRotation=Quaternion.Euler(57*tuck,0,0);
                joints[k+2].localRotation=Quaternion.Euler(28*tuck,0,0);
            }
        }
    }
}
