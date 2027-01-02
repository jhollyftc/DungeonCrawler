using UnityEngine;

namespace DungeonGen
{
    [DefaultExecutionOrder(420)]
    internal sealed class SoulTravel : MonoBehaviour
    {
        CampaignInventory bag;
        FirstPersonController motor;
        CharacterController capsule;
        CampaignWing wing;
        Health health;
        ExpeditionIndex index;
        internal SoulWell Well { get; private set; }
        internal SoulEffect Gate { get; private set; }
        SoulEffect paired;
        RecallJewel gem;
        void PrepareNave()
        {
            if(wing)return;
            var dungeon=FindAnyObjectByType<DungeonVisualizer>();
            var state=Random.state;
            try{
                wing=CampaignWing.Build(dungeon,true);
                GetComponent<CampaignPlayer>().EnterStreamedDepth(wing,landing);
            }finally{Random.state=state;}
        }
        void ReleasePassages()
        {
            if(paired)Destroy(paired.gameObject);
            if(Gate)Destroy(Gate.gameObject);
            paired=Gate=null;
        }
        AudioSource channel;
        SoulWell drawing;
        Vector3 landing, origin, portalPoint, forward, gateLocal;
        float age, initialHP, hintAt;
        bool active, crossing, ready, armed;
        internal bool Channeling=>active;
        internal bool JustCharged=>Time.time<chargedUntil;
        float chargedUntil;
        float ChannelProgress=>Mathf.Clamp01(age/(drawing?2.35f:3));
        internal bool Linked=>Campaign.Active && Campaign.Run.linked;
        Vector3 Feet=>transform.position+Vector3.up*(capsule.center.y-capsule.height*.5f);
        bool Expedition=>Campaign.Active && Campaign.Run.stage==Campaign.Stage.Expedition;

        internal void Setup(CampaignWing opening,Vector3 spawn)
        {
            wing=opening;
            landing=spawn;
            lastFloor=spawn-Vector3.up*.95f;
            motor=GetComponent<FirstPersonController>();
            capsule=GetComponent<CharacterController>();
            health=GetComponent<Health>();
            bag=GetComponent<CampaignInventory>();
            health.OnDamaged+=Hit;
            WallEmber.Snuffed+=GatherFuel;
            channel=gameObject.AddComponent<AudioSource>();
            channel.playOnAwake=false;
            channel.spatialBlend=0;
            channel.clip=Resources.Load<AudioClip>("DeathRites/Recall");
            channel.pitch=.8f;
            channel.volume=.32f;
            AudioBus.Route(channel,null);
        }
        void OnDestroy(){ReleasePassages();WallEmber.Snuffed-=GatherFuel;if(health)health.OnDamaged-=Hit;}
        void GatherFuel(Vector3 point)
        {
            if(Expedition && index!=null)index.GatherFuel(WallEmber.Find(point),bag);
        }
        void Hit(DamageInfo blow){if(active && health.LastDamage>0)Cancel("Interrupted by damage");}

        internal void LeaveGrid()
        {
            ReleasePassages();
            GetComponent<PrisonAscent>()?.ReleaseDepth();
            // Drops created outside the generated hierarchy also belong to this floor.
            void RemoveLoose<T>() where T:Component
            {
                foreach(var item in FindObjectsByType<T>(FindObjectsInactive.Include))
                    if(item && !item.transform.IsChildOf(transform) && !item.transform.IsChildOf(index.Root) &&
                       !item.GetComponentInParent<DepthCrossing>(true))Destroy(item.gameObject);
            }
            RemoveLoose<GaolerShield>();RemoveLoose<WeaponPickup>();RemoveLoose<HealingFlask>();RemoveLoose<LockpickPickup>();
            RemoveLoose<RelicPickup>();RemoveLoose<Carryable>();
            index=null; Well=null;
            ready=false;hintAt=0;
        }

        internal void EnterGrid(DungeonVisualizer visualizer,Vector3 arrival)
        {
            lastFloor=arrival;
            landing=arrival+Vector3.up*.98f;
            wing=visualizer.GetComponentInChildren<CampaignWing>();
            GetComponent<CampaignPlayer>().EnterStreamedDepth(wing,landing);
            ready=true;
            Initialize(true);
        }

        void Initialize(bool streamed=false)
        {
            if(!Linked && !Expedition && !Campaign.Run.onFoot)return;
            Physics.SyncTransforms();
            index??=new ExpeditionIndex(transform);
            var memory=Campaign.Run.memory;
            if(memory!=null)
            {
                index.Restore(memory);
                if(Expedition && !streamed)Reenter(memory);
            }
            Well=Campaign.Run.depth>=2 ? SoulWell.Install(transform,landing,FindAnyObjectByType<DungeonMapper>()) : null;
            TradeGoods.AtWell(Well,bag);
            if(Campaign.GateDemo && Well && Campaign.Run.depth<=3)
                DawnSeals.Offer(Campaign.Run.depth==3?DawnSeals.Tree:DawnSeals.Moon,Well.transform,
                    Well.Mouth+Well.Facing*.88f+Vector3.up*.84f+Vector3.Cross(Well.Facing,Vector3.up)*.51f,Well.Facing);
            gameObject.AddComponent<PrisonAscent>().Enter(this);
            hintAt=!Well?0:Time.time+14.5f;
            if(Linked){
                wing.RecallWard(true);
                Open(wing.RecallPoint,-wing.RecallInward);
            }
        }

        static bool Ground(Vector3 at,out Vector3 floor)
        {
            floor=at;
            if(!Physics.Raycast(at+Vector3.up*.33f,Vector3.down,out var hit,.74f,
                LayerMask.GetMask("Default","Ground"),QueryTriggerInteraction.Ignore) ||
                hit.normal.y<.88f || hit.rigidbody)return false;
            floor=hit.point;
            return true;
        }

        bool Clear(Vector3 at,float radius)
        {
            foreach(var c in Physics.OverlapCapsule(at+Vector3.up*(radius+.075f),
                at+Vector3.up*(1.96f-radius),radius,~0,QueryTriggerInteraction.Ignore))
                if(!c.transform.IsChildOf(transform))return false;
            return true;
        }

        void Reenter(ExpeditionMemory mem)
        {
            // Search outwards on the same ledge. Never place the player across
            // a wall, inside a prop, or on a creature's restored capsule.
            Vector3 safe=landing;
            for(int i=0;i<=32;i++)
            {
                var p=mem.feet+Quaternion.Euler(0,i*137.5f,0)*Vector3.forward*(.32f*Mathf.Sqrt(i));
                if(!Ground(p,out var floor) || !Clear(floor,capsule.radius+.045f) ||
                    Physics.Linecast(mem.feet+Vector3.up,floor+Vector3.up,1,QueryTriggerInteraction.Ignore))continue;
                safe=floor+Vector3.up*(capsule.height*.5f+.06f-capsule.center.y);
                break;
            }
            capsule.enabled=false;
            transform.SetPositionAndRotation(safe,Quaternion.Euler(0,mem.facing,0));
            motor.FaceOpening(0);
            capsule.enabled=true;
        }

        void Update()
        {
            if(DepthCrossing.Streaming || !Campaign.Active || health.IsDead || crossing)return;
            // Capture authored positions before the prison prologue gives
            // patrols, scattered loot and unsecured props time to move.
            if(index==null && !Linked)index=new ExpeditionIndex(transform);
            if(!ready && (Expedition || Linked || Campaign.Run.onFoot))
            {
                ready=true;
                Initialize();
            }
            if(!ready || FloorTransition.Active || Hitstop.Paused || Time.timeScale<=0)return;
            if(active){Advance(Input.GetKey(KeyCode.R));return;}
            if(Gate && Gate.gameObject.activeSelf)
            {
                var here=Gate.transform.InverseTransformPoint(transform.position);
                // The new mouth stays dormant until the player steps clear or looks back at it.
                float towardPlane=-Mathf.Sign(here.z)*Vector3.Dot(transform.forward,Gate.transform.forward);
                if(!armed && (Mathf.Abs(here.z)>.42f || Linked && towardPlane>.35f)){
                    armed=true;
                    Gate.Hold(false);
                    gateLocal=here;
                }
                if(armed && Mathf.Abs(here.x)<.7f && here.y>.15f && here.y<1.95f &&
                   (Mathf.Abs(here.z)<.15f || here.z*gateLocal.z<=0) && bag.ReadyForRecall){
                    Cross();
                    return; // ReleaseNear has already recorded the new mouth's coordinates.
                }
                gateLocal=here;
                if(!crossing && Expedition && Input.GetKeyDown(KeyCode.R))Dismiss();
                return;
            }
            if(!Expedition)return;
            if(hintAt>0 && Time.time>=hintAt)
            {
                hintAt=0;
                if(Campaign.Run.CanCharge)PlayerMessage.Show("Find the Well of Souls to charge your gem");
                else if(Campaign.Run.charge>=100)GetComponentInChildren<PlayerInteractor>()?.RecallLesson();
            }
            if(!Campaign.Run.trial && Input.GetKeyDown(KeyCode.R))BeginRecall();
        }

        internal void SealCourt()
        {
            if(active)Cancel(null);
            if(Gate && Gate.gameObject.activeSelf)Dismiss();
        }

        internal bool BeginRecall()
        {
            if(DepthCrossing.Streaming || DepthCrossing.InPassage(transform))
            {PlayerMessage.Show("Leave the stairwell before recalling");return false;}
            if(!Expedition || active || crossing || !ready || (Gate && Gate.gameObject.activeSelf))return false;
            if(Campaign.Run.courtSealed)
            {
                PlayerMessage.Show(Campaign.Run.Guarded?"The Warden has sealed this chamber.":"Search the register to release the gate.");
                return false;
            }
            if(!Campaign.Run.CanOpen)
            {
                PlayerMessage.Show(Campaign.Run.wellSpent?"Well spent   ·   Walk back to Sanctuary or find another well":"Find the Well of Souls to charge your gem");
                return false;
            }
            forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
            if(!CanStart())return false;
            if(!Ground(Feet+forward*1.74f,out portalPoint) || !Space())
            {PlayerMessage.Show("Face a clear stretch of level ground");return false;}
            GetComponentInChildren<PlayerInteractor>()?.LearnedNow(Lesson.Recall);
            StartCast(null);
            return true;
        }

        bool Space()
        {
            var right=Vector3.Cross(Vector3.up,forward);
            return Clear(portalPoint,.45f) && Clear(portalPoint-right*.49f,.26f) && Clear(portalPoint+right*.49f,.26f)
                && Ground(portalPoint+forward*.4f,out _) && Ground(portalPoint-forward*.42f,out _)
                && !Physics.SphereCast(Feet+Vector3.up,.28f,forward,out _,1.7f,LayerMask.GetMask("Default","Doors","Props","DoorBarred"),QueryTriggerInteraction.Ignore);
        }
        bool CanStart()
        {
            if(FloorTransition.Active || Hitstop.Paused || !bag.ReadyForRecall || motor.IsCrouching ||
               !motor.IsGrounded || !Ground(Feet,out _))
            {PlayerMessage.Show("Stand still on solid ground with your hands free");return false;}
            return true;
        }
        internal void DrawFrom(SoulWell well)
        {
            if(!Expedition || !well || well!=Well || active || crossing || !Campaign.Run.CanCharge ||
                Vector3.Distance(transform.position,well.Mouth)>3.45f || !CanStart())return;
            StartCast(well);
        }

        void StartCast(SoulWell source)
        {
            hintAt=0;
            origin=transform.position;
            initialHP=health.Current;
            active=true;
            age=0;
            drawing=source;
            if(!gem)gem=RecallJewel.Form(origin);
            gem.gameObject.SetActive(true);
            gem.transform.localScale=Vector3.zero;
            channel.pitch=source?.71f:.57f;
            channel.Play();
        }

        internal void Advance(bool held)
        {
            if(!active)return;
            if(health.Current<initialHP || (!held && !drawing) || !bag.ReadyForRecall || !motor.IsGrounded ||
                motor.IsCrouching || Vector3.Distance(origin,transform.position)>.29f)
            {Cancel("The channel breaks");return;}
            age+=Time.deltaTime;
            float f=ChannelProgress;
            if(!drawing && !wing && age>.35f)PrepareNave();
            var eye=motor.cam;
            var at=eye.position+eye.forward*.64f-eye.up*(.12f+.35f*(1-Mathf.SmoothStep(0,1,f*4)));
            gem.transform.SetPositionAndRotation(at,Quaternion.Euler(9,Time.time*93+f*f*390,9));
            gem.transform.localScale=Vector3.one*(.5f*Mathf.SmoothStep(0,1,f*5));
            gem.GetComponent<Light>().intensity=.33f+1.25f*f;
            if(drawing){drawing.Draw=f;drawing.Target=at;}
            if(f<1)return;
            if(drawing)
            {
                var source=drawing;
                Cancel(null);
                if(!Campaign.Run.Draw())return;
                source.Exhaust();
                GetComponent<CampaignPlayer>()?.ChargedWell();
                GetComponentInChildren<PlayerInteractor>()?.LearnedNow(Lesson.Well);
                Checkpoint();
                Sound(source.Mouth,1.24f);
                PlayerMessage.Show("Recall gem charged");
                // Let the charge confirmation and the player’s observation finish
                // before offering another control.
                chargedUntil=hintAt=Time.time+5.5f;
            }
            else
            {
                Cancel(null);
                if(!Space()){PlayerMessage.Show("The way is blocked   ·   Charge kept");return;}
                Open(portalPoint,forward);
                Sound(portalPoint,.91f);
                PlayerMessage.Show("Step through to secure your finds   ·   R to dismiss");
            }
        }

        static void Sound(Vector3 at,float pitch)=>OneShotAudioPool.Play(Resources.Load<AudioClip>("DungeonAtmosphere/Wisp"),
            at,.34f,pitch,null,AudioSpatial.Default);

        void Cancel(string message)
        {
            active=false;
            channel.Stop();
            if(gem)gem.gameObject.SetActive(false);
            if(drawing)drawing.Draw=0;
            drawing=null;
            if(message!=null)PlayerMessage.Show(message+"   ·   Charge kept");
        }

        void Open(Vector3 at,Vector3 facing)
        {
            PrepareNave();
            ReleasePassages();
            SoulEffect Mouth(Vector3 pos,Vector3 direction,ExpeditionMemory destination)
            {
                var effect=SoulEffect.Make(null,true);
                effect.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(direction));
                effect.gameObject.AddComponent<RecallWindow>().Open(effect.Window,wing,destination);
                return effect;
            }
            Gate=Mouth(at,facing,Linked?Campaign.Run.memory:null);
            if(!Linked){
                // Collect both views before crossing, including normally culled dungeon walls.
                paired=Mouth(wing.RecallPoint,-wing.RecallInward,new ExpeditionMemory{
                    feet=at,facing=Quaternion.LookRotation(-facing).eulerAngles.y});
                paired.Hold(true);
            }
            gateLocal=Gate.transform.InverseTransformPoint(transform.position);
            armed=Mathf.Abs(gateLocal.z)>.42f;
        }
        internal void Dismiss()
        {
            if(crossing || Linked || !Gate)return;
            ReleasePassages();
            PlayerMessage.Show("Passage closed   ·   Charge kept");
        }

        void Record(ExpeditionMemory snapshot)
        {
            var run=Campaign.Run;
            run.KeepLanding(bag.Items,Campaign.Kit.Read(gameObject),health.Current,GetComponent<PlayerMana>().Current,snapshot);
        }
        internal bool WalkHome()
        {
            if(!ready || !Expedition || crossing || health.IsDead || Campaign.Run.courtSealed)return false;
            if(active)Cancel("");
            if(Gate && Gate.gameObject.activeSelf)Dismiss();
            var run=Campaign.Run;
            var snap=index.Remember(Feet,true);
            if(!snap.Valid(run))return false;
            Record(snap);
            run.Bank(bag.Items);
            index.ReturnBoundGear(run.gear);
            run.secured=run.carried;
            run.onFoot=true;
            run.stage=Campaign.Stage.Sanctuary;
            if(!Campaign.Save())PlayerMessage.Show("Checkpoint unavailable");
            return true;
        }

        internal void StartTrial()
        {
            Campaign.EnterCells(gameObject);
            ready=true;
            Initialize();
            Checkpoint();
        }

        internal void WalkOut()
        {
            var run=Campaign.Run;
            if(!run.onFoot)
            {
                Campaign.Depart(gameObject,run.MapDepth,run.seed);
                if(!ready){ready=true;Initialize();}
                Checkpoint();
                return;
            }
            run.onFoot=false;
            run.stage=Campaign.Stage.Expedition;
            run.gear.home=bag.Items.Copy();
            run.secured=Campaign.Kit.Read(gameObject);
            hintAt=0;
            Checkpoint();
        }

        internal bool Checkpoint()
        {
            if(DepthCrossing.Streaming || !Expedition || crossing || !ready || health.IsDead || FloorTransition.Active)return true;
            var feet=Feet;
            if(DepthCrossing.InPassage(transform) || motor.IsCrouching || !Ground(feet,out var floor))floor=lastFloor;
            var snapshot=index.Remember(floor,false);
            if(!snapshot.Valid(Campaign.Run))return false;
            Record(snapshot);
            return Campaign.Save();
        }
        Vector3 lastFloor;
        void LateUpdate()
        {
            if(Expedition && !DepthCrossing.Streaming && !DepthCrossing.InPassage(transform) && !crossing && motor.IsGrounded && !motor.IsCrouching && Ground(Feet,out var floor))lastFloor=floor;
        }
        void OnApplicationQuit(){if(!Application.isBatchMode)Checkpoint();}

        internal void Cross()
        {
            if(crossing || !Gate || !Gate.gameObject.activeSelf || health.IsDead || FloorTransition.Active)return;
            var run=Campaign.Run;
            bool returning=Linked;
            var saved=run.memory;
            if(returning && (saved==null || !saved.Valid(run))){PlayerMessage.Show("Return route unavailable");return;}
            if(!returning && (!paired || !run.CanOpen || !Ground(Feet,out _)))return;
            var mouth=Gate.transform;
            var destination=returning?saved.feet:wing.RecallPoint;
            var exit=returning?Quaternion.Euler(0,saved.facing,0):Quaternion.LookRotation(wing.RecallInward);
            var turn=RecallWindow.PassageRotation(mouth,exit);
            var offset=Quaternion.Inverse(mouth.rotation)*(Feet-mouth.position);
            // Land just beyond the crossing plane on the side we were walking toward.
            float direction=gateLocal.z>0?-1:1;
            offset.z=direction*Mathf.Clamp(direction*offset.z,.18f,.36f);
            offset.y=0;
            offset.x=Mathf.Clamp(offset.x,-.67f,.67f);
            var target=destination+exit*offset;
            // A patrol can move into the old aperture while the player is at the forge.
            // Search only on the same ledge, with an unobstructed line back to the mouth.
            bool Safe(Vector3 at,out Vector3 result)=>Ground(at,out result) &&
                Clear(result,capsule.radius+.02f) && !Physics.Linecast(destination+Vector3.up,result+Vector3.up,
                    LayerMask.GetMask("Default","Doors","DoorBarred","Props"),QueryTriggerInteraction.Ignore);
            if(!Safe(target,out var floor)){
                int i=0;
                while(i<=32 && !Safe(destination+Quaternion.Euler(0,i*137.5f,0)*Vector3.forward*(.32f*Mathf.Sqrt(i)),out floor))i++;
                if(i>32){PlayerMessage.Show("The far side is obstructed");return;}
            }
            if(returning){
                if(!run.Rejoin(bag.Items,Campaign.Kit.Read(gameObject)))return;
                run.health=health.Current;
                run.mana=GetComponent<PlayerMana>().Current;
            }else{
                var snapshot=index.Remember(mouth.position,true);
                snapshot.facing=Quaternion.LookRotation(-mouth.forward).eulerAngles.y;
                if(!snapshot.Valid(run)){PlayerMessage.Show("Cannot secure this location   ·   Charge kept");return;}
                Record(snapshot);
                if(!run.Suspend())return;
                bag.AfterRecallBank();
                index.ReturnBoundGear(run.gear);
            }
            crossing=true;
            capsule.enabled=false;
            motor.RecallTurn(turn);
            transform.position=floor+Vector3.up*(capsule.height*.5f+.045f-capsule.center.y);
            capsule.enabled=true;
            wing.AllowPassage(capsule);
            wing.RecallWard(!returning);
            Physics.SyncTransforms();
            ReleaseNear();
            if(returning)lastFloor=floor;
            Sound(transform.position,.93f);
            crossing=false;
            if(!Campaign.Save())PlayerMessage.Show("Checkpoint unavailable");
        }

        void ReleaseNear()
        {
            Gate.gameObject.SetActive(false);
            Destroy(Gate.gameObject);
            Gate=paired;
            paired=null;
            armed=false;
            if(!Gate)return;
            gateLocal=Gate.transform.InverseTransformPoint(transform.position);
            Gate.Restart();
        }

        internal static void Abandon()
        {
            var run=Campaign.Run;
            if(!run.linked || run.stage!=Campaign.Stage.Sanctuary)return;
            int seed=System.Guid.NewGuid().GetHashCode();
            if(!FloorTransition.Begin(run.depth,1,seed,.45f,true))return;
            run.ClearDepth();
            run.carried=default;
            run.brokenOnDepth&=2;
            run.seed=seed;
            run.depth=1;
            Campaign.Save();
        }

        // The gem and the current interaction share one strip. A live cast owns
        // it, but a nearby portal never masks something the player can use.
        internal bool DrawTravel(bool free)
        {
            if(!Campaign.Active || !Campaign.Run.Bound || !ready || crossing || health.IsDead)return false;
            if(active)
            {
                FieldHUD.Channel(drawing?"Drawing souls":"Opening the passage",ChannelProgress);
                return true;
            }
            if(!free || !Gate || !Gate.gameObject.activeSelf ||
                (transform.position-Gate.transform.position).sqrMagnitude>=18)return false;
            if(Linked)FieldHUD.Caption("Step through   ·   Resume Depth "+Campaign.Run.depth,1,false,y:.7f);
            else FieldHUD.Action("R","Dismiss the passage","Portal to Sanctuary");
            return true;
        }
    }
}
