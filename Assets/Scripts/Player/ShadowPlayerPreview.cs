#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.AI;

namespace DungeonGen
{
    // Editor-only audition. No serialized state or changes to normal play.
    public sealed class ShadowPlayerPreview:MonoBehaviour
    {
        const string Path="Tools/Forgotten/Toggle Shadow Companion";
        Veilwalker rig;
        Transform view;
        float since;
        Vector3 origin,travel;
        bool walk;
        [MenuItem(Path,true)]
        static bool Ready()=>EditorApplication.isPlaying;
        [MenuItem(Path)]
        static void Toggle(){
            var old=FindAnyObjectByType<ShadowPlayerPreview>();
            if(old){Destroy(old.gameObject);return;}
            var cam=Camera.main;
            if(!cam || !FindAnyObjectByType<FirstPersonController>())return;
            var dir=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;
            Vector3 floor=cam.transform.position-Vector3.up*1.5f;
            for(int i=0;i<12;i++){
                var probe=floor+Quaternion.Euler(0,i%2==0?i*5:-i*5,0)*dir*(i<6?3.1f:2);
                if(!NavMesh.SamplePosition(probe,out var hit,.89f,NavMesh.AllAreas)||
                    Physics.Linecast(cam.transform.position,hit.position+Vector3.up*1.2f,1,QueryTriggerInteraction.Ignore) ||
                    Physics.CheckCapsule(hit.position+Vector3.up*.49f,hit.position+Vector3.up*1.38f,.44f,
                        LayerMask.GetMask("Default","Props","Destructible","Doors"),QueryTriggerInteraction.Ignore))continue;
                var actor=Spawn(hit.position,cam.transform);
                var side=actor.transform.right;
                actor.travel=side*1.12f;
                actor.walk=!NavMesh.Raycast(hit.position,hit.position+actor.travel,out _,NavMesh.AllAreas)
                    && !Physics.CheckCapsule(hit.position+Vector3.up,hit.position+actor.travel+Vector3.up,.54f,
                        LayerMask.GetMask("Default","Props","Destructible","Doors"),QueryTriggerInteraction.Ignore);
                return;
            }
            Debug.LogWarning("Aim toward open dungeon floor for the companion preview.");
        }
        public static ShadowPlayerPreview Spawn(Vector3 p,Transform camera){
            var go=new GameObject("Shadow companion (preview)");
            var sample=go.AddComponent<ShadowPlayerPreview>();
            sample.view=camera;sample.since=Time.time;sample.origin=p;
            go.transform.position=p;
            go.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.position-p,Vector3.up));
            MeshFilter Model(string name)=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Prefabs/Props/"+name+".prefab").GetComponentInChildren<MeshFilter>(true);
            sample.rig=go.AddComponent<Veilwalker>();
            sample.rig.Build(Model("Sword_01_Pickup"),Model("Shield_P"));
            return sample;
        }
        static float Ramp(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void LateUpdate(){
            if(!view){Destroy(gameObject);return;}
            Show(Time.time-since);
        }
        public void Show(float elapsed)
        {
            float t=elapsed%10;
            float block=Ramp(t,2,2.42f)-Ramp(t,3.34f,3.81f);
            float wind=Ramp(t,4,4.57f)-Ramp(t,4.59f,4.88f);
            float cut=Ramp(t,4.62f,4.95f)-Ramp(t,5.23f,5.97f);
            float glide=walk?Ramp(t,6.1f,7.7f)-Ramp(t,8.1f,9.9f):0;
            transform.position=origin+travel*glide;
            rig.Pose(view,elapsed,glide,block,wind,cut);
        }
    }
}
#endif
