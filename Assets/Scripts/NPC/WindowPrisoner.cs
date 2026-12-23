using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    // The original wall is a single mesh. Replace just its skeleton draw for
    // the duration of the scare. No colliders or combat components.
    [DefaultExecutionOrder(-20)]
    public sealed class WindowPrisoner : MonoBehaviour
    {
        internal const string WallName="Wall_WindowBarred_Skel";
        internal const int Slot=5;
        static readonly int Obstructions=LayerMask.GetMask("Default","Props","Doors","Destructible","DoorBarred");
        PlayerRoomTracker tracker;
        Transform eye;
        DungeonMapper map;
        Material bones;
        Action<bool> hideStatic;
        Transform[] joints;
        float gaze, elapsed;
        Vector3 lastLook;
        float leaving, nextRattle=2.6f;
        MeshRenderer embers;
        Mesh socketMesh;
        MaterialPropertyBlock glow;
        AudioClip rattle, clang;
        // Independent of the dungeon RNG. Play all three voices before
        // reshuffling, without repeating the previous window's cry.
        static readonly System.Random voices=new();
        static readonly int[] takes={1,2,3};
        static int nextTake=takes.Length;
        static int lastTake;

        static AudioClip NextShriek()
        {
            if(nextTake==takes.Length)
            {
                int first=voices.Next(lastTake==0?3:2);
                (takes[0],takes[first])=(takes[first],takes[0]);
                if(voices.Next(2)==0) (takes[1],takes[2])=(takes[2],takes[1]);
                nextTake=0;
            }
            lastTake=takes[nextTake++];
            return Resources.Load<AudioClip>("WindowPrisoner/Shriek"+lastTake);
        }
        static readonly int Pulse=Shader.PropertyToID("_Pulse");
        static readonly Vector3 Skull=new(.084f,.046f,.082f);
        static readonly Vector3 Shoulder=new(-.106f,.076f,.327f);
        static readonly Vector3 Elbow=new(-.305f,.002f,.127f);
        static readonly Vector3 Wrist=new(-.283f,-.083f,-.146f);
        static readonly Vector3 Fingers=new(-.193f,-.102f,-.166f);

        internal static void Register(Transform parent,Matrix4x4 wall,Material material,Action<bool> hide)
        {
            var actor=new GameObject("Barred window prisoner").AddComponent<WindowPrisoner>();
            actor.transform.SetParent(parent,false);
            // FBX local X points into the recess, and local Z points up.
            actor.transform.SetPositionAndRotation(wall.GetColumn(3),
                Quaternion.LookRotation(wall.MultiplyVector(Vector3.right),wall.MultiplyVector(Vector3.forward)));
            actor.bones=material;
            actor.map=parent.GetComponentInParent<DungeonMapper>();
            actor.hideStatic=hide;
            actor.tracker=parent.GetComponentInParent<PlayerRoomTracker>();
        }

        internal static void RegisterPrefab(GameObject wall)
        {
            var renderer=wall.GetComponent<MeshRenderer>();
            var materials=renderer.sharedMaterials;
            var bone=materials[Slot];
            Material hidden=null;
            Register(wall.transform.parent,wall.transform.localToWorldMatrix,bone,hide=>{
                if(hide)
                {
                    hidden=new Material(bone);
                    foreach(string pass in new[]{"UniversalForward","SRPDefaultUnlit","DepthNormals","DepthOnly","ShadowCaster"})
                        hidden.SetShaderPassEnabled(pass,false);
                }
                materials[Slot]=hide?hidden:bone;
                if(renderer)renderer.sharedMaterials=materials;
                if(!hide && hidden)Destroy(hidden);
            });
        }

        bool Watching()
        {
            if(!tracker || !tracker.player || (map && map.isActiveAndEnabled && map.visible))return false;
            var offset=tracker.player.position-transform.position;
            if(offset.sqrMagnitude>7 || Vector3.Dot(offset,transform.forward)>-.28f)return false;
            if(!eye || !eye.IsChildOf(tracker.player))
            {
                if(!tracker.player.TryGetComponent<FirstPersonController>(out var player))return false;
                eye=player.cam;
            }
            if(!eye)return false;
            var toHead=transform.TransformPoint(Skull)-eye.position;
            float distance=toHead.magnitude;
            if(distance>2.35f || distance<.43f || Vector3.Dot(eye.forward,toHead)<.97f*distance)return false;
            var local=transform.InverseTransformDirection(toHead/distance);
            if(local.z<.72f)return false;
            // Test only the space in front of the visual bars. The solid wall
            // collider itself spans the opening and sits ahead of the skull.
            var aperture=Skull-local*((Skull.z+.16f)/local.z);
            if(Mathf.Abs(aperture.x)>.34f || aperture.y<-.16f || aperture.y>.46f)return false;
            var clear=Skull-local*((Skull.z+.29f)/local.z);
            return !Physics.Linecast(eye.position,transform.TransformPoint(clear),Obstructions,QueryTriggerInteraction.Ignore);
        }

        void Begin()
        {
            var mesh=Resources.Load<Mesh>("BarredPrisoner");
            if(!mesh){enabled=false;return;}
            string[] names={"Body","Skull","Jaw","Upper arm","Forearm","Palm","Fingers","Shoulder"};
            joints=new Transform[names.Length];
            for(int i=0;i<joints.Length;i++){
                joints[i]=new GameObject(names[i]).transform;
                joints[i].SetParent(transform,false);
            }
            var skin=gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;
            skin.bones=joints;
            skin.rootBone=transform;
            skin.sharedMaterial=bones;
            skin.localBounds=new Bounds(new Vector3(0,-.55f,0),new Vector3(1.2f,2.2f,1.65f));
            skin.shadowCastingMode=ShadowCastingMode.Off;
            hideStatic(true);
            lastLook=transform.InverseTransformPoint(eye.position);
            BuildEyes();
            rattle=Resources.Load<AudioClip>("WindowPrisoner/Knuckles");
            clang=Resources.Load<AudioClip>("WindowPrisoner/Iron");
            // The intake starts with the bones and the cry crests as the jaw opens.
            Sound(Resources.Load<AudioClip>("WindowPrisoner/Stir"),Skull,.42f,1);
            Sound(NextShriek(),Skull,.51f,1);
        }

        void Sound(AudioClip clip,Vector3 local,float volume,float pitch)
        {
            var spatial=AudioSpatial.Default;
            spatial.minDistance=1.1f;
            spatial.maxDistance=7;
            spatial.rolloff=AudioRolloffMode.Linear;
            // Emit on the player side of the collision wall.
            local.z=-.32f;
            OneShotAudioPool.Play(clip,transform.TransformPoint(local),volume,pitch,null,spatial);
        }

        void BuildEyes()
        {
            // The skull was baked looking down. Undo its rest tilt to mount
            // both lights in socket space, where the eye shader expects +Z out.
            var sockets=new GameObject("Soul lights").transform;
            sockets.SetParent(joints[1],false);
            var inverse=Quaternion.Inverse(Quaternion.Euler(76,0,-12));
            sockets.SetLocalPositionAndRotation(Skull+inverse*new Vector3(.009f,.032f,-.096f),
                inverse*Quaternion.AngleAxis(180,Vector3.up));
            socketMesh=new Mesh{name="Prisoner eye sockets"};
            Vector3[] vertices=new Vector3[8];
            Vector2[] uv=new Vector2[8];
            for(int i=0;i<8;i++)
            {
                uv[i]=new Vector2((i&1)==0?-1:1,(i&2)==0?-1:1);
                vertices[i]=new Vector3((i<4?-.045f:.045f)+uv[i].x*.048f,uv[i].y*.048f,0);
            }
            socketMesh.vertices=vertices;
            socketMesh.uv=uv;
            socketMesh.triangles=new[]{0,1,2,2,1,3,4,5,6,6,5,7};
            sockets.gameObject.AddComponent<MeshFilter>().sharedMesh=socketMesh;
            embers=sockets.gameObject.AddComponent<MeshRenderer>();
            embers.sharedMaterial=Resources.Load<Material>("WindowPrisoner/SoulLight");
            embers.shadowCastingMode=ShadowCastingMode.Off;
            embers.enabled=false;
            glow=new MaterialPropertyBlock();
        }

        void OnDestroy()
        {
            if(socketMesh)Destroy(socketMesh);
        }

        void Update()
        {
            if(Time.timeScale<=0 || FloorTransition.Active)return;
            if(joints==null)
            {
                gaze=Watching()?gaze+Time.deltaTime:0;
                if(gaze<1.05f)return;
                Begin();
                return;
            }
            float dt=Time.deltaTime;
            elapsed+=dt;
            var local=eye?transform.InverseTransformPoint(eye.position):Vector3.zero;
            // Only the initial trigger needs eye contact. Keep reaching if
            // the player turns away, until they leave the window's vicinity.
            bool nearby=eye && local.z<-.15f && local.sqrMagnitude<3.25f*3.25f && Mathf.Abs(local.y)<1.6f;
            if(nearby && leaving<.24f)
            {
                leaving=0;
                lastLook=Vector3.Lerp(lastLook,local,1-Mathf.Exp(-12*dt));
            }
            else leaving+=dt;
            float retreat=Mathf.Max(0,leaving-.24f);
            float t=Mathf.Min(elapsed,1.71f)+Mathf.Min(retreat,Mathf.Max(0,elapsed-1.71f));
            Animate(t,lastLook);
            if(elapsed>=.77f && elapsed-dt<.77f)Sound(clang,new Vector3(-.21f,.07f,0),.51f,1);
            if(elapsed>=nextRattle && leaving==0)
            {
                Sound(rattle,Wrist,.19f,.95f+.1f*Mathf.Sin(elapsed*5));
                nextRattle+=3.6f+.75f*Mathf.Cos(elapsed);
            }
            if(t>=3.3f)
            {
                hideStatic(false);
                Destroy(gameObject);
            }
        }

        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Set(int i,Vector3 pivot,Vector3 target,Quaternion rotation)
        {
            joints[i].SetLocalPositionAndRotation(target-rotation*pivot,rotation);
        }

        void Animate(float t,Vector3 look)
        {
            float lift=(.13f*Ease(t,0,.24f)+.87f*Ease(t,.25f,.47f))*(1-Ease(t,2.35f,3.26f));
            float reach=Ease(t,.64f,.87f)*(1-Ease(t,1.71f,2.37f));
            float hold=Ease(elapsed,1.15f,1.8f)*(1-Ease(t,1.71f,2.12f));
            float effort=.5f+.5f*Mathf.Sin(4.6f*elapsed+.75f*Mathf.Sin(2.2f*elapsed));
            reach-=.16f*hold*(1-effort);
            float brace=Ease(t,.46f,.69f)*(1-Ease(t,2.19f,2.57f));
            float flex=Ease(t,.81f,1.01f)-Ease(t,1.06f,1.26f)+.72f*(Ease(t,1.32f,1.46f)-Ease(t,1.51f,1.83f));
            flex+=hold*(.14f+.68f*effort);
            // The open jaw sweeps 19.7 cm forward at the steepest pitch.
            // Keep that entire arc behind the rear face of the ironwork.
            var head=Skull+new Vector3(.033f,.091f,.034f)*lift-Vector3.forward*(.008f*reach);
            var view=look-head;
            float yaw=Mathf.Clamp(Mathf.Atan2(-view.x,Mathf.Max(.2f,-view.z))*Mathf.Rad2Deg,-27,27);
            float pitch=Mathf.Clamp(Mathf.Atan2(view.y,Mathf.Max(.3f,-view.z))*Mathf.Rad2Deg,-17,16);
            var turn=Quaternion.Euler((76+pitch)*lift,yaw*lift,-12*lift);
            Set(1,Skull,head,turn);
            float intensity=Ease(t,.18f,.36f)*(1-Ease(t,2.45f,3.08f));
            embers.enabled=intensity>.001f;
            var target=embers.transform.InverseTransformPoint(transform.TransformPoint(look));
            var shift=Vector2.ClampMagnitude(new Vector2(target.x,target.y)/Mathf.Max(.2f,target.z),1);
            float flicker=1+.06f*Mathf.Sin(9*elapsed)+.035f*Mathf.Sin(19*elapsed)+.5f*(1-Ease(t,.4f,.74f));
            glow.SetVector(Pulse,new Vector4(shift.x*.009f,shift.y*.007f,intensity*flicker,intensity));
            embers.SetPropertyBlock(glow);
            var jaw=new Vector3(.093f,-.013f,.145f);
            float open=Ease(t,.36f,.58f)*(1-Ease(t,1.98f,2.41f));
            Set(2,jaw,head+turn*(jaw-Skull),turn*Quaternion.AngleAxis((-21+hold*(4+4*Mathf.Sin(3.1f*elapsed)))*open,Vector3.right));

            // The right wrist already rests outside the bars. Unhook it first,
            // then drive the forearm through the leftmost opening.
            var collar=new Vector3(.045f,.076f,.327f);
            var roll=Quaternion.AngleAxis(-34*reach,Vector3.up);
            Set(7,collar,collar,roll);
            var socket=collar+roll*(Shoulder-collar);
            var elbow=Vector3.Lerp(Elbow,new Vector3(-.258f,.073f,.012f),reach);
            var upper=Quaternion.FromToRotation(Elbow-Shoulder,elbow-socket);
            Set(3,Shoulder,socket,upper);
            // Lift the curled fingers clear of the crosspiece before rotating.
            float release=Ease(t,.16f,.44f)*(1-Ease(t,2.6f,3.06f));
            var free=Wrist+new Vector3(0,.023f,-.03f)*release;
            var wrist=Vector3.Lerp(free,new Vector3(-.283f,.043f,-.188f),brace);
            float follow=Mathf.Clamp(look.x,-.8f,.8f);
            var goal=new Vector3(-.269f+.019f*follow,.096f+.0025f*pitch+.012f*effort*hold,-.276f);
            wrist=Vector3.Lerp(wrist,goal,reach);
            var lower=Quaternion.FromToRotation(Wrist-Elbow,wrist-elbow);
            Set(4,Elbow,elbow,lower);
            float aim=Mathf.Clamp(Mathf.Atan2(look.x-wrist.x,Mathf.Max(.22f,wrist.z-look.z))*Mathf.Rad2Deg,-12,48);
            var hand=Quaternion.Euler((9+pitch*.5f)*brace,(89-aim)*brace,29*brace);
            Set(5,Wrist,wrist,hand);
            Set(6,Fingers,wrist+hand*(Fingers-Wrist),hand*Quaternion.AngleAxis(-33*flex,Vector3.up));
        }
    }
}
