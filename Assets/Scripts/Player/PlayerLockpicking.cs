using UnityEngine;

namespace DungeonGen
{
    // The pick is in world space so its tip stays in the keyway through camera bob and zoom.
    [DefaultExecutionOrder(80)]
    public sealed class PlayerLockpicking : MonoBehaviour
    {
        const float Release=1.81f, End=2.36f;
        PotionBelt belt;
        PlayerCarry carry;
        PlayerLoadout gear;
        ViewmodelCamera view;
        PlayerFov fov;
        Transform eye, tool;
        Health hp;
        PhysicsDoor physicsDoor;
        HingedDoor hinge;
        ChestHinge chest;
        Vector3 socket, origin;
        Quaternion frame;
        AudioSource sound;
        AudioClip draw, slide, pin, turn;
        float started, previous, focus, initialHealth;
        bool released, restoring, usingBone;
        LockpickPickup model;
        System.Func<bool> turnKey;

        internal static void Begin(PotionBelt belt, Component door, Vector3 point, Vector3 outside, System.Func<bool> turnKey=null)
        {
            var carry=belt.GetComponent<PlayerCarry>();
            var gear=belt.GetComponent<PlayerLoadout>();
            var guard=belt.GetComponent<PlayerGuard>();
            var player=belt.GetComponent<FirstPersonController>();
            if(!player || !player.cam || !carry || !gear || FloorTransition.Active || Time.timeScale<=0)return;
            if(carry.HandsBusy || !gear.CanStow || (guard && guard.IsGuarding))
            {
                PlayerMessage.Show("Free your hands to unlock");
                return;
            }
            var offset=player.cam.position-point;
            if(offset.magnitude>2.35f || Vector3.Dot(offset,outside)<.14f)
            {
                PlayerMessage.Show("Move closer to the front of the lock");
                return;
            }
            if(!belt.TryGetComponent<PlayerLockpicking>(out var action))
                action=belt.gameObject.AddComponent<PlayerLockpicking>();
            action.turnKey=turnKey;
            action.belt=belt;
            action.gear=gear;
            action.carry=carry;
            action.eye=player.cam;
            action.physicsDoor=door as PhysicsDoor;
            action.hinge=door as HingedDoor;
            action.chest=door as ChestHinge;
            action.socket=point;
            action.frame=Quaternion.LookRotation(-outside);
            action.StartPicking();
        }

        void Awake()
        {
            hp=GetComponent<Health>();
            view=GetComponentInChildren<ViewmodelCamera>(true);
            fov=PlayerFov.Ensure(this);
            sound=gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;
            sound.spatialBlend=0;
            if(TryGetComponent<PlayerMeleeAudio>(out var audio)) AudioBus.Route(sound,audio.CombatGroup);
            draw=Resources.Load<AudioClip>("CombatProps/PickDraw");
            slide=Resources.Load<AudioClip>("CombatProps/PickSlide");
            pin=Resources.Load<AudioClip>("CombatProps/PickPin");
            turn=Resources.Load<AudioClip>("CombatProps/PickTurn");
            model=Resources.Load<LockpickPickup>("CombatProps/Lockpick");
            tool=new GameObject("Lockpick in use").transform;
            tool.SetParent(transform,false);
            tool.gameObject.layer=LayerMask.NameToLayer("Ignore Raycast");
            tool.gameObject.AddComponent<MeshFilter>().sharedMesh=model.GetComponent<MeshFilter>().sharedMesh;
            tool.gameObject.AddComponent<MeshRenderer>().sharedMaterials=model.GetComponent<MeshRenderer>().sharedMaterials;
            tool.gameObject.SetActive(false);
            enabled=false;
        }

        void StartPicking()
        {
            if(!hp || hp.IsDead || !view)return;
            var wing = physicsDoor ? physicsDoor.GetComponentInParent<CampaignWing>() : null;
            usingBone = wing && physicsDoor == wing.Gate;
            var source=turnKey!=null ? Resources.Load<GameObject>("RuskKey") : model.gameObject;
            tool.GetComponent<MeshFilter>().sharedMesh = usingBone ? wing.Finger : source.GetComponent<MeshFilter>().sharedMesh;
            var metal=tool.GetComponent<MeshRenderer>();
            metal.sharedMaterials = usingBone ? new[] { wing.Ivory } : source.GetComponent<MeshRenderer>().sharedMaterials;
            // The armour's full outline closes the narrow cuts in the key.
            if(turnKey!=null)
            {
                var detail=new MaterialPropertyBlock();
                detail.SetFloat("_OutlineWidth",.0012f);
                metal.SetPropertyBlock(detail);
            }
            else metal.SetPropertyBlock(null);
            origin=transform.position;
            initialHealth=hp.Current;
            started=Time.time;
            previous=-1;
            released=restoring=false;
            carry.PickingLock=true;
            enabled=true;
            view.SetViewmodelStowed(true);
            if(gear.torch)gear.torch.SetHeld(false);
        }

        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        void Update()
        {
            if (Hitstop.Paused) return;
            float t=Time.time-started;
            // Give the bit a moment in profile. The turn, sounds and release
            // still share one clock, at normal speed once the tip meets the lock.
            if(turnKey!=null)t-=.36f*Ease(t,.19f,.91f);
            if(!eye || !hp || hp.IsDead || FloorTransition.Active || !carry || !belt ||
               (!released && ((!physicsDoor && !hinge && !chest) || (chest && !chest.Locked) || (physicsDoor && !physicsDoor.IsLocked) ||
               (hinge && !hinge.locked) || hp.Current<initialHealth || (transform.position-origin).sqrMagnitude>.075f ||
               Input.GetKeyDown(KeyCode.Escape))))
            {
                enabled=false;
                return;
            }
            if(Time.timeScale<=0)return;
            if(t>=End){enabled=false;return;}

            focus=Ease(t,0,.44f)*(1-Ease(t,1.92f,End));
            float closeFov=Mathf.Clamp((turnKey!=null?40f:52f)/Vector3.Distance(socket,eye.position),24,61);
            fov.AddOffset((Mathf.Min(fov.BaseFov,closeFov)-fov.BaseFov)*focus,210);
            if(t>.11f && t<2.15f)Pose(t);
            else tool.gameObject.SetActive(false);

            void Cue(float when,AudioClip clip,float gain)
            {
                if(clip && previous<when && t>=when)CoopSession.PlayLocal(sound,clip,gain);
            }
            Cue(.105f,draw,.33f);
            if(turnKey!=null)
            {
                Cue(.63f,slide,.82f);
                Cue(.94f,pin,.43f);
                Cue(1.27f,turn,.7f);
                Cue(1.59f,slide,.64f);
            }
            else
            {
                Cue(.345f,slide,1f);
                Cue(.68f,pin,.44f);
                Cue(.84f,slide,.70f);
                Cue(1.105f,pin,.51f);
                Cue(1.36f,pin,.61f);
                Cue(1.54f,turn,.41f);
                Cue(1.84f,slide,.78f);
            }
            if(t>=Release && !released)
            {
                if(turnKey!=null)
                {
                    if(!turnKey()){enabled=false;return;}
                }
                else if(usingBone)
                {
                    if(!Campaign.Active || Campaign.Run.stage != Campaign.Stage.Pick){enabled=false;return;}
                    GetComponentInChildren<PlayerInteractor>()?.LearnedNow(Lesson.Lock);
                    Campaign.Run.stage=Campaign.Stage.Escape;
                    Campaign.Save();
                }
                else if(!belt.SpendLockpick()){enabled=false;return;}
                released=true;
                if(chest) chest.Unlock();
                else if(physicsDoor)
                {
                    physicsDoor.Unlock(); // GateAudio plays the bolt release.
                    if(usingBone)PlayerMessage.Show("Unlocked   ·   Push against the bars to open");

                }
                else
                {
                    hinge.locked=false;
                    hinge.Interact(transform);
                }
            }
            if(t>=2.12f)RestoreGear();
            previous=t;
        }

        void Pose(float t)
        {
            tool.gameObject.SetActive(true);
            if(turnKey!=null)
            {
                // Lead with the teeth, then square the shaft to the hole.
                // Keep the key axial until the last tooth is clear on withdrawal.
                float lift=1-Ease(t,.11f,.34f)+Ease(t,1.88f,2.15f);
                float profile=1-Ease(t,.39f,.59f)+Ease(t,Release,2.05f);
                float insert=Ease(t,.6f,.94f)-Ease(t,1.55f,Release);
                float rotationZ=-92*(Ease(t,.98f,1.32f)-Ease(t,1.4f,1.59f));
                var tip=new Vector3(.11f*lift+.014f*profile,-.43f*lift-.018f*profile,
                    -.035f-.084f*profile-.09f*lift+.099f*insert);
                var angle=Quaternion.Euler(-12*profile,-68*profile,rotationZ);
                tool.SetPositionAndRotation(socket+frame*tip,frame*angle);
                return;
            }
            float drawIn=1-Ease(t,.11f,.485f), lower=Ease(t,1.92f,2.15f);
            float Lift(float a,float b,float c)=>Ease(t,a,b)*(1-Ease(t,b,c));
            float first=Lift(.49f,.71f,.84f), second=Lift(.88f,1.13f,1.24f), last=Lift(1.24f,1.39f,1.52f);
            float twist=Ease(t,1.5f,1.74f)-.15f*Lift(1.74f,1.8f,1.9f)-Ease(t,1.92f,2.14f);
            float rake=first+.72f*second+last;
            float tilt=-18+first*10+second*16+last*8-22*drawIn-19*lower;
            var rotation=frame*Quaternion.Euler(0,62+7*second-9*last,tilt)*
                Quaternion.AngleAxis(-38+67*twist-12*rake,Vector3.right)*
                Quaternion.AngleAxis(180,Vector3.up);
            // Slide along the shaft. Rotation is about the insertion point, not the handle.
            // At the cell plate the straight shaft is 31 mm behind the hooked tip.
            // Keep the shaft centered as the pick turns inside the small escutcheon.
            float shaft=usingBone || chest ? .025f : -.006f;
            var pivot=new Vector3(.142f+.022f*rake+.09f*(1-Ease(t,.39f,.51f)+Ease(t,1.84f,2)),.025f,shaft);
            float reach=drawIn+lower;
            var offset=new Vector3(.28f*reach,-.7f*reach*reach,-.16f*reach);
            tool.SetPositionAndRotation(socket+frame*offset-rotation*pivot,rotation);
        }

        void LateUpdate()
        {
            // The controller restores the player's pitch every Update.
            if(!eye || Time.timeScale<=0)return;
            var aim=socket+frame*new Vector3(.065f,-.015f,-.07f);
            eye.rotation=Quaternion.Slerp(eye.rotation,Quaternion.LookRotation(aim-eye.position),focus);
        }

        void RestoreGear()
        {
            if(restoring)return;
            restoring=true;
            if(view)view.SetViewmodelStowed(false);
            if(gear && gear.torch)gear.torch.SetHeld(gear.Current==PlayerLoadout.Slot.Torch);
        }

        void OnDisable()
        {
            turnKey=null;
            if(!carry)return;
            if(tool)tool.gameObject.SetActive(false);
            RestoreGear();
            carry.PickingLock=false;
            if(!released && sound)sound.Stop();
        }
    }
}
