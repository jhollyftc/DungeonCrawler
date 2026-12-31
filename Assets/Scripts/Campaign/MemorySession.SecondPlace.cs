using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        AdaEncounter hatch;
        ProvisionHall provisioner;
        bool atCounter,offering;
        Camera outgoing;
        RenderTexture earlier;
        Transform lifting;
        Vector3 bowlRest;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Camera operator for the review recording only. Walk toward the
        // counter, glance at the hearth and find the list again.
        internal void ReviewHall(float elapsed)
        {
            if(index==0)
            {
                var p=lens.transform.localPosition;
                p.z=Clamp(startAt.z+1.48f*(elapsed-.55f),startAt.z,1.98f);
                if(p.z>startAt.z && p.z<1.98f && clock>=stepTime)
                {
                    Boot(.24f);
                    stepTime=clock+.53f;
                }
                Look(p,startFocus);
                Pose();
            }
            if(index is 3 or 4 or 5)
            {
                float turn=index==3?SmoothStep(0,1,InverseLerp(.96f,3.25f,elapsed)):
                    index==4?1:1-SmoothStep(0,1,elapsed/2.32f);
                var p=lens.transform.localPosition;
                Look(p,startFocus);
                yaw-=119*turn;
                pitch+=2.8f*turn;
                Pose();
            }
        }
#endif

        internal static void LeavePlaceSet(Transform bowl)
        {
            bowl.SetLocalPositionAndRotation(new(.208f,1.06f,3.12f),Quaternion.identity);
        }

        // A live visit uses the real light, fog and camera behind the paper.
        // Enter from that view only once and restore it in reverse on return.
        void ThroughList(Transform kitchen,Vector3 point,float amount)
        {
            if(!lens.enabled)
            {
                kitchen.gameObject.SetActive(true);
                lens.transform.SetParent(kitchen,false);
                lens.enabled=true;
                threshold.SetFloat("_Present",0);
            }
            CentreOn(point);
            threshold.SetFloat("_Bleed",Max(.0001f,amount));
            if(amount>=1)
            {
                threshold.SetFloat("_Live",0);
                threshold.SetFloat("_Bleed",0);
            }
        }

        void CentreOn(Vector3 point)
        {
            var v=lens.WorldToViewportPoint(lens.transform.parent.TransformPoint(point));
            if(v.z<.05f)v=new Vector3(.5f,.48f,0);
            threshold.SetVector("_Centre",new Vector4(Clamp01(v.x),Clamp01(v.y),0,0));
        }

        // The masonry occupies identical room coordinates. Each camera sees
        // only its own room, even while turning around during the change.
        void ChangeRoom(Transform next,Vector3 point,float progress,bool coldEdge)
        {
            var eye=lens.transform;
            if(eye.parent!=next)
            {
                if(!outgoing)
                {
                    outgoing=New("Receding room").gameObject.AddComponent<Camera>();
                    outgoing.CopyFrom(lens);
                    outgoing.depth=lens.depth-1;
                    earlier=Own(new RenderTexture(surface.descriptor));
                    threshold.SetTexture("_Ruins",earlier);
                    threshold.SetFloat("_RoomBlend",1);
                }
                next.gameObject.SetActive(true);
                outgoing.transform.SetParent(eye.parent,false);
                eye.SetParent(next,false);
                outgoing.enabled=true;
                threshold.SetFloat("_Cold",coldEdge?1:0);
            }
            if(progress>=1)
            {
                outgoing.enabled=false;
                outgoing.transform.parent.gameObject.SetActive(false);
                threshold.SetFloat("_Bleed",0);
                return;
            }
            if(earlier.width!=surface.width || earlier.height!=surface.height)
            {
                outgoing.targetTexture=null;
                earlier.Release();
                earlier.width=surface.width;
                earlier.height=surface.height;
            }
            if(!earlier.IsCreated())earlier.Create();
            outgoing.targetTexture=earlier;
            outgoing.aspect=lens.aspect;
            outgoing.fieldOfView=lens.fieldOfView;
            outgoing.transform.SetLocalPositionAndRotation(eye.localPosition,eye.localRotation);
            CentreOn(point);
            threshold.SetFloat("_Bleed",Max(.0002f,progress));
        }

        Transform Detail(Transform room,string name,float x,float y,float z,float turn=0,float size=1)
        {
            var source=Resources.Load<GameObject>("Memories/OfficeDetails").transform.Find(name);
            var t=Instantiate(source,room,false);
            t.localPosition=new(x,y,z);
            t.localRotation=Quaternion.Euler(0,turn,0);
            t.localScale*=size;
            SetLayer(t);
            return t;
        }

        AdaAtTheWall LowerCells(Transform room,Vector3 mark)
        {
            // Carry the very same course of stone through the dissolve. The
            // grille to Ada's left opens onto the passage in the lower prison.
            void Stone(float x,float z,float turn)=>At("Stone",x,0,z,turn).SetParent(room,false);
            for(int i=0;i<2;i++)
            {
                float z=3*i;
                foreach(int x in new[]{-3,0})
                {
                    Detail(room,"HallFloor",x,-.079f,z);
                    Detail(room,"HallCeiling",x,2.94f,z);
                }
                Stone(1.46f,z,-90);
                Stone(-4.46f,z,90);
            }
            Stone(0,4.5f,180);
            Stone(-3,4.5f,180);
            Stone(0,-1.46f,0);
            Stone(-3,-1.46f,0);
            Stone(-1.46f,0,90);
            Detail(room,"PrisonGate",-1.46f,-.342f,3,-90);
            Detail(room,"Rubble",1.07f,0,4.01f,137,.46f);
            Detail(room,"Rubble",-.92f,0,-1.04f,36,.68f);
            Detail(room,"TallCandle",-2.91f,0,3.86f);
            void Pool(Vector3 p,Color tint,float strength,float reach)=>
                Lamp(p,tint,strength,reach).transform.SetParent(room,false);
            Pool(new(-2.85f,.5f,3.76f),Honey,3.6f,4.1f);
            Pool(new(.83f,2.5f,3.1f),Ice,2.6f,4.1f);
            Pool(new(-.58f,1.92f,.38f),new(.45f,.6f,.83f),1.8f,4);
            var ada=New("Ada at the wall",room).gameObject.AddComponent<AdaAtTheWall>();
            ada.Prepare(room.TransformPoint(.08f,0,3.92f),room.TransformPoint(mark),Vector3.forward,true);
            SetLayer(ada.transform);
            foreach(var light in ada.GetComponentsInChildren<Light>(true))light.cullingMask=1<<StageLayer;
            return ada;
        }

        // Add the change in viewing angle to the player's own movement. The
        // stones stay aligned even if they follow a sound instead of the list.
        void DriftTo(Vector3 to,Vector3 aim,float fov,float seconds)
        {
            Vector3 from=default;
            float tilt=0,pan=0,angle=0,last=0;
            Scene(seconds,null,()=>{
                atCounter=true;
                from=lens.transform.localPosition;
                var a=Quaternion.LookRotation(aim-to).eulerAngles;
                tilt=DeltaAngle(pitch,a.x);
                pan=DeltaAngle(yaw,a.y);
                angle=lens.fieldOfView;
            },t=>{
                float u=SmoothStep(0,1,t/seconds);
                pitch=Clamp(pitch+tilt*(u-last),-83,85);
                yaw+=pan*(u-last);
                last=u;
                var p=Vector3.Lerp(from,to,u);
                height=p.y;
                lens.transform.localPosition=p;
                lens.fieldOfView=Lerp(angle,fov,u);
                Pose();
            });
        }

        void SecondPlace(GameObject visitor)
        {
            var present=New("Provisioner’s Hall · today");
            var kitchen=New("Provisioner’s Hall · evening service");
            var view=visitor && hatch && hatch.Hall?visitor.GetComponent<FirstPersonController>()?.cam.GetComponent<Camera>():null;
            var restored=ProvisionHall.Make(kitchen,lens,view!=null);
            restored.SetPast(true);
            var order=ProvisionCounter.Place(restored,true);
            var breadFocus=order.Focus;
            kitchen.localPosition=Vector3.right*60;
            kitchen.gameObject.SetActive(false);
            var cell=New("The Lower Cells");
            var mark=new Vector3(-.22f,1.01f,4.27f);
            cell.localPosition=Vector3.right*120;
            var ada=LowerCells(cell,mark);
            cell.gameObject.SetActive(false);
            lens.transform.SetParent(present,false);
            if(view)
            {
                provisioner=hatch.Hall;
                var room=provisioner.transform;
                BorrowView(view,room);
                startAt=room.InverseTransformPoint(view.transform.position);
                startFocus=startAt+room.InverseTransformDirection(view.transform.forward);
                lens.fieldOfView=standingFov;
                threshold.SetFloat("_Present",1);
                entryDuration=.1f;
            }
            else
            {
                provisioner=ProvisionHall.Make(present,lens);
                ProvisionCounter.Place(provisioner);
                walk=new Rect(-4,-4,8,6.56f);
                startAt=new(0,1.57f,-3.12f);
                startFocus=breadFocus;
                Act("Examine the evening bread list",breadFocus,null,2.18f);
            }
            var fire=gameObject.AddComponent<AudioSource>();
            fire.ignoreListenerPause=true;
            fire.loop=true;
            fire.clip=Clip("Playtest/Hearth");
            fire.volume=0;
            atmosphere+=_=>{
                if(fire.isPlaying)fire.panStereo=.54f*Vector3.Dot(lens.transform.right,
                    (new Vector3(-3.27f,.73f,.23f)-lens.transform.localPosition).normalized);
            };
            DriftTo(new(0,1.595f,2.22f),breadFocus,52,1.58f);
            Scene(1.6f,null,()=>hatch?.WitnessRations());
            Scene(4.2f,null,()=>{
                fire.Play();
                Sound("Moss/VeilGather",.24f);
            },t=>{
                fire.volume=.36f*SmoothStep(0,1,t/4.2f);
                if(view)ThroughList(kitchen,breadFocus,t/4.2f);
                else ChangeRoom(kitchen,breadFocus,t/4.2f,false);
            });
            Scene(1.3f,null,()=>Sound("WorldFoley/Cup1",.19f,.62f,.92f));
            // If the player turns to watch the hearth, let them turn back
            // before the order is written. There is no timed response.
            float lookingSince=0;
            Scene(float.PositiveInfinity,null,()=>Boot(.16f,-.59f),t=>{
                var p=lens.WorldToViewportPoint(kitchen.TransformPoint(breadFocus));
                if(p.z<=0 || Abs(p.x-.5f)>.14f || Abs(p.y-.5f)>.16f)lookingSince=t;
                if(t>=1.08f && t-lookingSince>=.58f)
                {
                    tip.text="";
                    beats[index].length=t;
                }
                else if(t>4)tip.text="Look at the bread list";
            });
            // Use the first stroke of the clerk's recording twice. The rest of
            // the file is the word he wrote at the desk, absent from this list.
            bool secondStroke=false;
            Scene(4.65f,null,()=>Sound("Pen",.91f,-.14f,.8f,true),t=>{
                if(!secondStroke && t>=2.32f)
                {
                    secondStroke=true;
                    Sound("Pen",.91f,-.13f,.96f,true);
                }
                float stroke=(secondStroke?t-2.32f:t)*voice.pitch;
                voice.volume=.91f*(1-SmoothStep(0,1,InverseLerp(.86f,1.23f,stroke)));
                order.BreadInk((secondStroke?.5f:0)+.5f*SmoothStep(0,1,InverseLerp(.05f,.71f,stroke)));
                lens.fieldOfView=Lerp(52,45,SmoothStep(0,1,t/4.65f));
                fire.volume=Lerp(.36f,.08f,t/4.65f);
            });
            Scene(2.16f,null,null,t=>{
                fire.volume=.08f*(1-t/2.16f);
                bed.volume=.036f*(1-t/2.16f);
            });
            DriftTo(new(0,1.5f,1.62f),new(0,1.06f,3.93f),57,1.68f);
            float elapsed=0;
            bool heard=false;
            Scene(float.PositiveInfinity,null,()=>{
                fire.Stop();
                muted=true;
            },t=>{
                // Two knocks are the only cue. The cell comes through the
                // wall on the first one, before Ada says Tom's name.
                if(t<=4.35f || outgoing.enabled)
                    ChangeRoom(cell,mark,InverseLerp(1.35f,4.35f,t),true);
                // Lean closer as the count drops to a whisper. Ease back
                // after her last words, before matching the counter again.
                float near=SmoothStep(0,1,InverseLerp(6,18,t))*(1-SmoothStep(0,1,InverseLerp(26.5f,30,t)));
                height=1.5f-.18f*near;
                lens.transform.localPosition=new(0,height,1.62f+.64f*near);
                ada.Perform(lens.transform.position,t,t-elapsed);
                elapsed=t;
                caption.text=ada.Caption(t);
                help.text=t<5?"The Lower Cells":"";
                if(ada.LastLineHeard && !heard)
                {
                    heard=true;
                    hatch?.WitnessAda();
                }
                if(ada.Finished)beats[index].length=t;
            });
            Scene(4.6f,null,()=>muted=false,t=>{
                help.text="";
                bed.volume=.032f*SmoothStep(0,1,t/4.6f);
                if(view)
                {
                    CentreOn(mark);
                    threshold.SetFloat("_Live",1);
                    threshold.SetFloat("_Bleed",Max(.0001f,1-t/4.6f));
                    if(t>=4.6f)lens.enabled=false;
                }
                else ChangeRoom(present,mark,t/4.6f,true);
            });
            Scene(1.25f,null,null,t=>lens.fieldOfView=Lerp(57,61,SmoothStep(0,1,t/1.25f)));
            var bowl=provisioner.Mate;
            if(Quaternion.Angle(bowl.localRotation,Quaternion.identity)>90)
                OfferBowl(bowl);
            if(view)DriftTo(startAt,startFocus,standingFov,1.56f);
        }

        void OfferBowl(Transform bowl)
        {
            bowlRest=bowl.localPosition;
            Act("Set the bowl upright",bowlRest,null,1.96f,false,()=>{
                atCounter=false;
                offering=true;
            });
            bool landed=false;
            Scene(2.6f,null,()=>{
                offering=false;
                atCounter=true;
                lifting=bowl;
            },t=>{
                float u=SmoothStep(0,1,t/1.34f);
                bed.volume=.032f*(1-u);
                bowl.localRotation=Quaternion.Euler(0,0,180*(1-u));
                bowl.localPosition=bowlRest+new Vector3(-.009f*u,.185f*Sin(PI*u),.03f*u-.063f*Sin(PI*u));
                if(t>=1.34f && !landed)
                {
                    landed=true;
                    LeavePlaceSet(bowl);
                    lifting=null;
                    if(hatch && run!=null)MossStory.Record(run,StoryBeat.PlaceSet);
                    Sound("WorldFoley/Bowl2",.52f,.09f,.89f);
                }
            });
        }
    }
}
