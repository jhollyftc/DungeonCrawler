using UnityEngine;

namespace DungeonGen
{
    // Four chains and an opposing thumb on each wrist. Each phalanx is
    // weighted to just one joint so knuckles can rotate without stretching.
    [DefaultExecutionOrder(55), DisallowMultipleComponent]
    public sealed class SkeletonFingers : MonoBehaviour
    {
        public Transform[] joints;
        public SkinnedMeshRenderer hands;
        SkeletonCombat combat;
        Health health;
        SkeletonBodyLanguage body;
        float phase, grip;

        void Awake()
        {
            combat = GetComponent<SkeletonCombat>();
            body = GetComponent<SkeletonBodyLanguage>();
            health = GetComponent<Health>();
            phase = (GetEntityId().GetHashCode() & 255)*.07f;
            if (!hands || joints.Length != 30 || TryGetComponent<SkeletonGuard>(out _)) enabled=false;
        }

        void LateUpdate()
        {
            if (!hands.isVisible || (health && health.IsDead)) return;
            float close = 0;
            if (combat && combat.Active)
            {
                float t = combat.PoseTime - combat.Impact;
                close = combat.Strength * Mathf.InverseLerp(-.32f,-.06f,t) * Mathf.InverseLerp(.53f,.11f,t);
                if (combat.Current != SkeletonCombat.Move.Smash) close *= -.34f;
            }
            grip = Mathf.MoveTowards(grip,close,Time.deltaTime*8);
            for(int h=0;h<2;h++)
            {
                float sign = h==0 ? 1 : -1;
                for(int i=0;i<5;i++)
                {
                    int k = h*15+i*3;
                    float curl = .23f+.035f*i+.055f*Mathf.Sin(Time.time*2.1f+phase+h+i*.56f);
                    if (h==1 && body) curl += body.InspectCurl*.51f;
                    curl = Mathf.Clamp01(curl+grip*.67f);
                    if (i==4)
                    {
                        joints[k].localRotation = Quaternion.Euler(-38+21*curl,0,-sign*(24+9*curl));
                        joints[k+1].localRotation = Quaternion.Euler(32+22*curl,0,-sign*19);
                        joints[k+2].localRotation = Quaternion.Euler(31+27*curl,0,-sign*5);
                        continue;
                    }
                    joints[k].localRotation = Quaternion.Euler((i-1.5f)*(6-5*curl),0,-sign*(3+64*curl));
                    joints[k+1].localRotation = Quaternion.Euler(0,0,-sign*(7+83*curl));
                    joints[k+2].localRotation = Quaternion.Euler(0,0,-sign*(6+53*curl));
                }
            }
        }
    }
}
