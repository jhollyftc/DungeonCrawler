using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // Only the skull is interactive. The shelf seals the full opening until
    // the latch has turned, then retracts into the masonry beside the throat.
    public sealed class ArchiveSkull : MonoBehaviour, IInteractable
    {
        DungeonGenerator dungeon;
        Transform panel;
        BoxCollider wall;
        NavMeshObstacle gate;
        const float PanelY=1.46f;
        const float PanelWidth=3.16f;
        const float HorizontalScale=.875f;
        RoomStyle style;
        float age;
        bool moving;
        public string Prompt => "Turn skull";

        internal static void Build(DungeonGenerator gen,RoomStyle style,Transform parent,Vector3 floor,float size)
        {
            BuildShelf(gen,style,parent,floor,Quaternion.LookRotation(-(Vector3)gen.SecretDoor.Direction),size);
        }

        // A local passage has its own latch and never advances the generated archive clue.
        internal static ArchiveSkull BuildShelf(DungeonGenerator gen,RoomStyle style,Transform parent, Vector3 floor,Quaternion facing,float size=3)
        {
            var frame=new GameObject("Sealed archive").transform;
            frame.SetParent(parent,false);
            frame.SetPositionAndRotation(floor,facing);
            frame.localScale=Vector3.one*(size/3f);
            frame.gameObject.AddComponent<MeshFilter>().sharedMesh=style.archivePocket;
            frame.gameObject.AddComponent<MeshRenderer>().sharedMaterial=style.archiveWood;
            var panel=new GameObject("Sliding bookcase").transform;
            panel.SetParent(frame,false);
            panel.localPosition=new Vector3(0,PanelY,-.705f);
            panel.localScale=new Vector3(HorizontalScale,.966f,1);
            panel.gameObject.AddComponent<MeshFilter>().sharedMesh=style.archivePanel;
            panel.gameObject.AddComponent<MeshRenderer>().sharedMaterial=style.archiveWood;
            var wall=panel.gameObject.AddComponent<BoxCollider>();
            wall.size=new Vector3(PanelWidth,3,.49f);
            wall.center=Vector3.back*.105f;
            var pivot=new GameObject("Ivory latch").transform;
            pivot.SetParent(panel,false);
            // The original fixed skull's cubby, measured in the shelf's local frame.
            pivot.localPosition=new Vector3(1.062f,.202f,.044f);
            pivot.localScale=Vector3.one*.72f;
            Instantiate(style.archiveSkull,pivot,false).transform.localPosition=Vector3.zero;
            var hit=pivot.gameObject.AddComponent<BoxCollider>();
            hit.size=new Vector3(.33f,.35f,.45f);
            hit.center=Vector3.forward*.061f;
            var latch=pivot.gameObject.AddComponent<ArchiveSkull>();
            latch.panel=panel;
            latch.wall=wall;
            latch.dungeon=gen;
            latch.style=style;
            latch.enabled=false;
            // DungeonDoors is excluded from the static bake.
            if(Application.isPlaying){
                var gate=panel.gameObject.AddComponent<NavMeshObstacle>();
                latch.gate=gate;
                gate.shape=NavMeshObstacleShape.Box;
                gate.size=wall.size;
                gate.center=wall.center;
                gate.carving=true;
            }
            return latch;
        }

        internal void RestorePassage()
        {
            GetComponent<Collider>().enabled=false;
            moving=true;
            age=3;
            Update();
        }
        public void Interact(Transform interactor)
        {
            if(enabled || moving || (dungeon!=null && dungeon.SecretOpened))return;
            GetComponent<Collider>().enabled=false;
            enabled=true;
            OneShotAudioPool.Play(style.archiveLatch,transform.position,.34f,1,null,AudioSpatial.Default);
        }

        void Update()
        {
            age+=Time.deltaTime;
            transform.localRotation=Quaternion.Euler(0,Mathf.SmoothStep(0,87,age/.48f),0);
            if(age<.48f)return;
            if(age-Time.deltaTime<.48f)WorldCue.Latch.Play(transform.position,.54f,.85f);
            if(age>=.86f && !moving){
                moving=true;
                OneShotAudioPool.Play(style.archiveSlide,panel.position,.58f,1,null,AudioSpatial.Default);
            }
            float back=Mathf.SmoothStep(0,1,(age-.48f)/.42f);
            float slide=Mathf.SmoothStep(0,1,(age-.86f)/1.92f);
            float travel=1.93f*slide;
            panel.localPosition=new Vector3(travel,PanelY,-.705f-.1f*back);
            // Only the exposed portion blocks movement. The rest is inside
            // the timber pocket, beyond the corridor's collision plane.
            float hidden=travel/HorizontalScale;
            wall.center=new Vector3(-hidden*.5f,0,-.105f);
            wall.size=new Vector3(PanelWidth-hidden,3,.49f);
            if (gate) { gate.center=wall.center; gate.size=wall.size; }
            if(age<2.78f)return;
            if(age<3)WorldCue.Stop.Play(panel.position,.46f,.83f);
            if(dungeon!=null)dungeon.SecretOpened=true;
            enabled=false;
        }
    }
}
