#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        static void CaptureMemory(MemorySession memory,Camera ui,string file)
        {
            // A minimized Windows player can tick without submitting a frame.
            // Request the source before the composite, just for capture.
            if(!Application.isEditor)
            {
                Canvas.ForceUpdateCanvases();
                memory.View.Render();
                ui.Render();
            }
            Capture(ui,file);
        }
        IEnumerable EnterCourt(CampaignPlayer actor,DungeonVisualizer vis)
        {
            var office=vis.Generator.Office.room;
            var gate=office.Gate;
            var room=office.transform;
            var cc=actor.GetComponent<CharacterController>();
            var eye=actor.GetComponent<FirstPersonController>().cam;
            var folder=Path.Combine(Root,"Logs/MemoryReview");
            Directory.CreateDirectory(folder);
            if(Campaign.OfficePractice)
            {
                for(int i=0;i<4+30*vis.Generator.Office.halls;i++)
                    cc.Move(room.forward*.1f-Vector3.up*.03f);
            }
            else
            {
                cc.enabled=false;
                actor.transform.SetPositionAndRotation(room.TransformPoint(0,.98f,OfficePort.Threshold-1.82f),room.rotation);
                cc.enabled=true;
                Physics.SyncTransforms();
            }
            var boss=actor.GetComponent<PrisonAscent>().Warden;
            if(Campaign.Run.Guarded)
            {
                float before=boss.Current;
                boss.TakeDamage(new DamageInfo{amount=10000,point=boss.transform.position+Vector3.up});
                Check(!boss.IsDead && boss.Current==before,"Rusk cannot be sniped before entry");
            }
            Check(!gate.Clear && !gate.IsOpen && gate.Control,"closed portcullis and outside lever");
            var cam=eye.GetComponent<Camera>();
            void View(string shot)
            {
                if(!Application.isEditor || !cam || !cam.targetTexture)return;
                cam.Render();
                Capture(cam,Path.Combine(folder,shot));
            }
            bool detail=Application.isEditor && Campaign.OfficePractice &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gateDetail")>=0;
            var bars=gate.GetComponentInChildren<Portcullis>();
            // Borrow only the lens for each exposure. The player stays outside
            // the trigger and the lever ray is restored before the next update.
            void GateView(string shot,Vector3 from,float aim,float fov)
            {
                var saved=new WorkshopCamera(cam);
                try
                {
                    eye.position=gate.transform.TransformPoint(from);
                    eye.LookAt(gate.transform.TransformPoint(0,aim,0));
                    cam.fieldOfView=fov;
                    View("Gate"+shot);
                }
                finally{saved.Restore();}
            }
            void Front(string shot)=>GateView(shot,new(0,1.55f,-2.48f),1.5f,74);
            eye.rotation=room.rotation;
            yield return new WaitForSeconds(.15f);
            View("WardenGate");
            if(detail)
            {
                var stone=Resources.Load<GameObject>("Memories/Furnishings").transform.Find("Stone").GetComponentInChildren<MeshRenderer>(true);
                var past=Resources.Load<GameObject>("Memories/OfficeDetails").transform.Find("CourtGrille").GetChild(0);
                var frame=bars.GetComponent<MeshRenderer>();
                var panels=frame.sharedMaterials;
                Check(frame.bounds.size.y>2.99f && frame.bounds.size.y<3.01f && panels.Length==3 &&
                    panels[0]==stone.sharedMaterial && panels[1].name=="GateChannel",
                    "portcullis matches the wall module and uses the recessed iron lining");
                Check(bars.GetComponent<MeshFilter>().sharedMesh &&
                    bars.GetComponent<MeshFilter>().sharedMesh==past.GetComponent<MeshFilter>().sharedMesh &&
                    System.Linq.Enumerable.SequenceEqual(panels,past.GetComponent<MeshRenderer>().sharedMaterials),
                    "flashback and gameplay share the frame mesh and finishes");
                GateView("Wall",new(0,1.6f,3.9f),1.68f,58);
                Front("Closed");
                GateView("Arch",new(-.46f,1.38f,-1.26f),2.29f,66);
            }
            eye.rotation=Quaternion.LookRotation(gate.GripPoint-eye.position);
            yield return new WaitForSeconds(.18f);
            View("WardenLever");
            if(!actor.GetComponent<FirstPersonController>().enabled)
            {
                var input=actor.GetComponentInChildren<PlayerInteractor>();
                var target=typeof(PlayerInteractor).GetField("current",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                Check(ReferenceEquals(target.GetValue(input),gate.Control),"lever reachable from the approach");
            }
            bool filmGate=detail && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gateClip")>=0;
            int frameNo=0;
            void FilmView(bool inside=false)
            {
                string file="Motion/Lift"+frameNo.ToString("D4");
                float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(25,127,frameNo++));
                if(inside)GateView(file,new(0,1.6f,3.9f),1.68f,58);
                else GateView(file,new(.20f*u,1.55f-.21f*u,-2.48f+2.23f*u),
                    1.5f+1.05f*u,74-7*u);
            }
            if(filmGate)
            {
                Directory.CreateDirectory(Path.Combine(folder,"GateMotion"));
                Time.captureDeltaTime=1f/30;
                while(frameNo<18){yield return null;FilmView();}
            }
            gate.Control.Interact(actor.transform);
            float start=Time.time;
            bool lifting=detail;
            for(float end=start+3;Time.time<end && !gate.Clear;)
            {
                yield return null;
                if(filmGate)FilmView();
                if(lifting && bars.gate.position.y-gate.transform.position.y>=1f)
                {
                    Front("Lifting");
                    lifting=false;
                }
            }
            Check(gate.Clear && gate.IsOpen,"lever raises portcullis");
            if(detail)
            {
                if(filmGate)while(frameNo<145){yield return null;FilmView();}
                // The stop releases a little before the grille settles.
                while(Time.time<start+bars.travelTime)yield return null;
                yield return null;
                Front("Raised");
                GateView("Slot",new(0,1.09f,-.2f),2.49f,58);
                GateView("Track",new(.49f,1.57f,-.48f),2.52f,67);
                var bounds=bars.gate.GetComponent<MeshRenderer>().bounds;
                float bottom=float.MaxValue,top=float.MinValue;
                var toRoom=gate.transform.worldToLocalMatrix*bars.gate.localToWorldMatrix;
                foreach(var v in bars.gate.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    float y=toRoom.MultiplyPoint3x4(v).y;
                    bottom=Mathf.Min(y,bottom);
                    top=Mathf.Max(y,top);
                }
                Check(bottom>2.1f && top<2.86f && bounds.max.y-gate.transform.position.y<2.86f,
                    $"raised grille clears passage and stays inside pocket, mesh {bottom:F3}–{top:F3}m, bounds {bounds.max.y-gate.transform.position.y:F3}m");
            }
            eye.rotation=room.rotation;
            for(int i=0;i<30;i++)cc.Move(room.forward*.1f-Vector3.up*.03f);
            yield return null;
            yield return null;
            Check(Campaign.Run.courtSealed && !gate.IsOpen && !gate.Clear &&
                !Campaign.Run.CanTravel(2) && !actor.GetComponent<SoulTravel>().BeginRecall(),
                "threshold seals the court and blocks retreat at "+room.InverseTransformPoint(actor.transform.position));
            if(filmGate)
            {
                while(frameNo<192){FilmView(true);yield return null;}
                Time.captureDeltaTime=0;
            }
            gate.Control.Interact(actor.transform);
            Check(!gate.IsOpen,"lever cannot reopen the sealed court");
        }

        static IEnumerable PushThroughOffice(CampaignPlayer actor,OfficePort port)
        {
            var room=port.room.transform;
            var cc=actor.GetComponent<CharacterController>();
            var panel=port.room.OakPanel;
            Check(!panel.IsLocked && panel.SettledClosed,"key releases bolt without swinging the door");
            for(int i=0;i<220 && room.InverseTransformPoint(actor.transform.position).z<-2.78f;i++)
            {
                cc.Move(room.forward*.056f-Vector3.up*.022f);
                yield return new WaitForFixedUpdate();
            }
            var at=room.InverseTransformPoint(actor.transform.position);
            Check(at.z>=-2.81f && !panel.SettledClosed,"push through oak leaf "+at);
        }

        IEnumerator MemoriesReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            Time.timeScale=1;
            yield return new WaitForSecondsRealtime(.86f);
            var folder=Path.Combine(Root,"Logs/MemoryReview");
            Directory.CreateDirectory(folder);
            Object.FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST MEMORIES").onClick.Invoke();
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-officeWalkReview")>=0)
            {
                bool fight=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-faceReview")>=0;
                Button(fight?"FACE WARDEN RUSK":"WALK TO THE OFFICE").onClick.Invoke();
                Check(Campaign.OfficePractice && Campaign.Active && !File.Exists(SaveFile),"isolated office visit");
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSeconds(3);
                var walker=Object.FindAnyObjectByType<CampaignPlayer>();
                var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
                var office=vis.Generator.Office;
                Check(office!=null && (fight?Campaign.Run.Guarded:Campaign.Run.NeedsRegister) && walker,"start outside the Keeper’s office");
                var p=Quaternion.Inverse(office.rotation)*(walker.transform.position-vis.transform.position-office.Mouth);
                var dir=office.rotation*Vector3.forward;
                Check(p.z<-.6f && p.z>-3 && Mathf.Abs(p.x)<.35f && Vector3.Dot(walker.transform.forward,dir)>.9f,
                    "office approach "+p+" facing "+walker.transform.forward+" expected "+dir);
                Check(office.room.OakPanel.IsLocked,"oak door starts locked");
                var body=walker.GetComponent<CharacterController>();
                var lens=Camera.main;
                if(Application.isEditor)
                {
                    walker.GetComponent<FirstPersonController>().enabled=false;
                    lens.targetTexture=new RenderTexture(1600,900,24);
                    yield return new WaitForSeconds(.35f);
                    Capture(lens,Path.Combine(folder,"OfficeApproach"));
                }
                foreach(var wait in EnterCourt(walker,vis))yield return wait;
                if(fight)
                {
                    var boss=walker.GetComponent<PrisonAscent>().Warden;
                    var court=office.room.transform;
                    var agent=boss.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    var start=court.InverseTransformPoint(boss.transform.position);
                    Check(Mathf.Abs(start.x)<7.5f && Mathf.Abs(start.z-OfficePort.CourtZ)<7.5f &&
                        agent.isOnNavMesh && boss.GetComponent<NpcBrain>().enabled,"Rusk active in chamber "+start);
                    var path=new UnityEngine.AI.NavMeshPath();
                    var point=court.TransformPoint(5,0,OfficePort.CourtZ-4);
                    Check(agent.CalculatePath(point,path) && path.status==UnityEngine.AI.NavMeshPathStatus.PathComplete,
                        "Rusk can reach the far side of the pillars");
                    using var study=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ruskReview")>=0?
                        new RuskStudy(boss,lens,folder):null;
                    if(study!=null)
                    {
                        foreach(var wait in study.Frame("Front",new(0,1.38f,3.04f),1.31f))yield return wait;
                        foreach(var wait in study.Frame("Face",new(.34f,1.88f,1.16f),1.86f))yield return wait;
                        foreach(var wait in study.Frame("Profile",new(2.55f,1.38f,.9f)))yield return wait;
                        foreach(var wait in study.Frame("Back",new(-.4f,1.35f,-2.76f)))yield return wait;
                    }
                    for(int i=0;i<14;i++)body.Move(dir*.1f-Vector3.up*.025f);
                    float distance=Vector3.Distance(walker.transform.position,boss.transform.position);
                    yield return new WaitForSeconds(1.1f);
                    if(Application.isEditor)Capture(lens,Path.Combine(folder,"Rusk"));
                    if(study!=null)foreach(var wait in study.Frame("Stride",new(-1.35f,1.24f,2.47f)))yield return wait;
                    yield return new WaitForSeconds(2.4f);
                    Check(Vector3.Distance(walker.transform.position,boss.transform.position)<distance-.4f,"Rusk closes on the player");
                    if(study!=null)
                    {
                        var combat=boss.GetComponent<SkeletonCombat>();
                        var player=walker.GetComponent<Health>();
                        float end=Time.unscaledTime+8;
                        bool windup=false,strike=false;
                        while(!strike && Time.unscaledTime<end)
                        {
                            player.Heal(player.max);
                            yield return null;
                            if(!combat.Active || Time.timeScale<.1f)continue;
                            if(!windup && combat.PoseTime>.2f && combat.PoseTime<combat.Impact-.1f)
                            {
                                foreach(var wait in study.Frame("Windup",new(2.2f,1.4f,1.75f)))yield return wait;
                                windup=true;
                            }
                            if(windup && combat.PoseTime>=combat.Impact)
                            {
                                foreach(var wait in study.Frame("Attack",new(2.8f,1.48f,.8f)))yield return wait;
                                strike=true;
                            }
                        }
                        Check(strike && !player.IsDead,"Rusk completes an armed attack");
                    }
                    boss.TakeDamage(new DamageInfo{amount=10000,point=boss.transform.position+Vector3.up,direction=dir});
                    yield return new WaitForSeconds(.55f);
                    var ascent=walker.GetComponent<PrisonAscent>();
                    Check(Campaign.Run.NeedsRegister && !File.Exists(SaveFile) && !Campaign.Run.gear.OfficeKey &&
                        ascent.KeysAction && ascent.SwordAction && !office.room.Gate.Clear,
                        "victory leaves keys and sword on Rusk and the gate locked");
                    if(study!=null)
                    {
                        Check(boss.IsDead && !boss.GetComponent<Animator>().enabled &&
                            System.Array.Exists(boss.GetComponentsInChildren<Rigidbody>(),r=>!r.isKinematic),"Rusk yields to physics");
                        foreach(var wait in study.Frame("Collapse",new(2.2f,1.85f,1.5f),.84f))yield return wait;
                        yield return new WaitForSeconds(.85f);
                        foreach(var wait in study.Frame("Fallen",new(-1.7f,2.55f,1.2f),.25f))yield return wait;
                    }
#if UNITY_EDITOR
                    if(study!=null)
                    {
                        yield return new WaitForSeconds(2.1f);
                        var fall=boss.GetComponent<RuskMantle>();
                        var view=fall.Sword.GetComponent<MeshRenderer>();
                        var tip=view.localBounds.center;
                        tip.z=view.localBounds.min.z;
                        Check(fall.Sword.TransformPoint(tip).y>=court.position.y+.015f,"blade tip clear of flagstones");
                        var aim=ascent.SwordAction.transform.position;
                        body.enabled=false;
                        walker.transform.position=aim-dir*1.05f;
                        walker.transform.position+=Vector3.up*(court.position.y+.98f-walker.transform.position.y);
                        body.enabled=true;
                        Physics.SyncTransforms();
                        lens.transform.LookAt(aim);
                        yield return new WaitForSeconds(.3f);
                        Capture(lens,Path.Combine(folder,"BladeDrop"));
                        ascent.SwordAction.Interact(walker.transform);
                        var bag=walker.GetComponent<CampaignInventory>();
                        Check(bag.Items.spare.key==RuskBlade.Key && bag.Equip(bag.Items.spare,false)=="" &&
                              bag.Items.main.key==RuskBlade.Key && ascent.KeysAction && !Campaign.Run.gear.OfficeKey,
                              "equip the blade first without taking the keys");
                        lens.transform.LookAt(office.room.Keyway.position);
                        yield return new WaitForSeconds(1.45f);
                        Capture(lens,Path.Combine(folder,"BladeEquipped"));
                    }
#endif
                    if(lens.targetTexture)
                    {
                        var target=lens.targetTexture;
                        lens.targetTexture=null;target.Release();Object.Destroy(target);
                    }
                    yield break;
                }
                if(Application.isEditor)
                {
                    var remains=walker.GetComponent<PrisonAscent>().Warden.GetComponent<RuskMantle>();
                    for(int i=0;i<61;i++)body.Move(dir*.1f-Vector3.up*.025f);
                    lens.transform.LookAt(remains.Hips.position);
                    yield return new WaitForSeconds(.24f);
                    Capture(lens,Path.Combine(folder,"RestoredRusk"));
                    for(int i=0;i<61;i++)body.Move(dir*.1f-Vector3.up*.025f);
                }
                else for(int i=0;i<122;i++)body.Move(dir*.1f-Vector3.up*.025f);
                var key=System.Array.Find(Object.FindObjectsByType<CampaignAction>(),a=>a.label==AnsweringKnock.UseKey);
                Check(key && Vector3.Distance(key.transform.position,walker.transform.position)<2,"approach closed office door");
                if(Application.isEditor)
                {
                    lens.transform.rotation=Quaternion.LookRotation(key.transform.position+Vector3.up*.14f-lens.transform.position);
                    yield return new WaitForSeconds(.42f);
                    Capture(lens,Path.Combine(folder,"OfficeOak"));
                }
                key.Interact(walker.transform);
                yield return new WaitForSeconds(.43f);
                body.Move(-dir*.35f);
                yield return new WaitForSeconds(.12f);
                Check(!Campaign.Run.Saw(StoryBeat.OfficeOpened) && office.room.OakPanel.IsLocked && key.gameObject.activeSelf,
                    "moving away before the turn leaves the key usable");
                body.Move(dir*.35f);
                yield return new WaitForSeconds(.18f);
                bool keyClip=Application.isEditor && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-keyClip")>=0;
                float timeStep=Time.captureDeltaTime;
                if(keyClip)
                {
                    Directory.CreateDirectory(Path.Combine(folder,"KeyMotion"));
                    Time.captureDeltaTime=1f/30;
                }
                key.Interact(walker.transform);
                if(keyClip)
                {
                    for(int i=0;i<90;i++)
                    {
                        yield return null;
                        Capture(lens,Path.Combine(folder,"KeyMotion","Key"+i.ToString("D4")));
                        if(i==17 || i==50)Capture(lens,Path.Combine(folder,i==17?"RuskKey":"RuskTurn"));
                    }
                    Time.captureDeltaTime=timeStep;
                }
                else
                {
                    yield return new WaitForSeconds(.57f);
                    if(Application.isEditor)Capture(lens,Path.Combine(folder,"RuskKey"));
                    yield return new WaitForSeconds(1.1f);
                    if(Application.isEditor)Capture(lens,Path.Combine(folder,"RuskTurn"));
                    yield return new WaitForSeconds(1.28f);
                }
                Check(Campaign.Run.Saw(StoryBeat.OfficeOpened) && !File.Exists(SaveFile),"open practice door without saving");
                foreach(var wait in PushThroughOffice(walker,office))yield return wait;
                var desk=System.Array.Find(Object.FindObjectsByType<CampaignAction>(),a=>a.label=="Search the register for Ada Moss");
                Check(desk && (walker.transform.position-desk.transform.position).sqrMagnitude<4,"walk through the entrance");
                if(Application.isEditor)
                {
                    lens.transform.rotation=Quaternion.LookRotation(-dir);
                    yield return new WaitForSeconds(.33f);
                    Capture(lens,Path.Combine(folder,"OfficeBack"));
                }
                foreach(var wait in CheckChair(office))yield return wait;
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-doorsOnly")>=0)
                {
                    if(Application.isEditor)
                    {
                        var frame=lens.targetTexture;
                        lens.targetTexture=null;frame.Release();Object.Destroy(frame);
                    }
                    yield break;
                }
                lens.transform.rotation=Quaternion.LookRotation(desk.transform.position-lens.transform.position);
                var vm=lens.GetComponent<ViewmodelCamera>()?.OverlayCamera;
                int mask=vm?vm.cullingMask:0;
                float standingFov=lens.fieldOfView;
                var initial=new Pose(lens.transform.localPosition,lens.transform.localRotation);
                bool Restored()=>Vector3.Distance(initial.position,lens.transform.localPosition)<.001f &&
                    Quaternion.Angle(initial.rotation,lens.transform.localRotation)<.1f &&
                    Mathf.Abs(standingFov-lens.fieldOfView)<.01f && (!vm || vm.cullingMask==mask);
                desk.Interact(walker.transform);
                yield return new WaitForSecondsRealtime(1.9f);
                var interrupted=Object.FindAnyObjectByType<MemorySession>();
                Check(interrupted && Vector3.Distance(initial.position,lens.transform.localPosition)>.05f,
                    "the approach moves the camera into the room");
                interrupted.Skip();
                Check(Restored() && !Hitstop.Paused && Campaign.Run.courtSealed && !Campaign.Run.Saw(StoryBeat.WetInk),
                    "leaving the desk early restores the view and keeps the court sealed");
                yield return null;
                yield return null;
                lens.transform.SetLocalPositionAndRotation(initial.position,initial.rotation);
                if(Application.isEditor)
                {
                    yield return null;
                    yield return null;
                    Capture(lens,Path.Combine(folder,"BeforeRegister"));
                }
                desk.Interact(walker.transform);
                Check(MemorySession.Playing,"begin Wet Ink at the rehearsal desk");
                var memory=Object.FindAnyObjectByType<MemorySession>();
                var position=office.room.transform.InverseTransformPoint(lens.transform.position);
                Check((memory.View.transform.localPosition-position).sqrMagnitude<.0001f &&
                    Quaternion.Angle(memory.View.transform.localRotation,Quaternion.Inverse(office.room.transform.rotation)*lens.transform.rotation)<.15f &&
                    Mathf.Abs(memory.View.fieldOfView-lens.fieldOfView)<.1f,"match the player's actual camera at entry");
                var material=memory.transform.Find("From the register").GetComponent<UnityEngine.UI.RawImage>().material;
                Check(!memory.View.enabled && material.GetFloat("_Live")==1 && (!vm || vm.cullingMask==0),
                    "the dungeon camera lights the opening and hides the held equipment");
                Camera shot=null;
                if(Application.isEditor)
                {
                    // Composite over the live view, keeping the dungeon's two post passes.
                    var ui=memory.GetComponent<Canvas>();
                    shot=new GameObject("Desk review").AddComponent<Camera>();
                    shot.transform.position=Vector3.down*450;
                    shot.cullingMask=1<<5;
                    shot.depth=50;
                    shot.clearFlags=CameraClearFlags.SolidColor;
                    shot.farClipPlane=3;
                    shot.targetTexture=new RenderTexture(1600,900,24);
                    // The batch camera cannot read the backbuffer. Feed the gameplay
                    // frame to the bottom of the same canvas as the memory effect.
                    var backdrop=new GameObject("Live dungeon",typeof(RectTransform)).AddComponent<UnityEngine.UI.RawImage>();
                    backdrop.transform.SetParent(ui.transform,false);
                    backdrop.transform.SetAsFirstSibling();
                    backdrop.rectTransform.anchorMin=Vector2.zero;
                    backdrop.rectTransform.anchorMax=Vector2.one;
                    backdrop.rectTransform.sizeDelta=Vector2.zero;
                    backdrop.texture=lens.targetTexture;
                    foreach(var part in ui.GetComponentsInChildren<RectTransform>(true))part.gameObject.layer=5;
                    ui.renderMode=RenderMode.ScreenSpaceCamera;
                    ui.worldCamera=shot;
                    ui.planeDistance=1;
                    yield return null;
                    yield return null;
                    Capture(shot,Path.Combine(folder,"AfterRegister"));
                }
                bool seated=false,returning=false;
                while(MemorySession.Playing)
                {
                    if(memory && memory.Step==3 && !seated && memory.TransitionProgress>.33f)
                    {
                        var seat=memory.View.transform.localPosition;
                        Check(Mathf.Abs(seat.x)<.001f && Mathf.Abs(seat.z-(RegisterOffice.Page.z-.77f))<.001f &&
                            Campaign.Run.courtSealed && !office.room.Gate.Clear,"player settles into Elias’s seat while the court stays sealed");
                        Check(Vector3.Distance(lens.transform.position,office.room.transform.TransformPoint(seat))<.002f &&
                            memory.View.enabled && material.GetFloat("_Bleed")>0,"live and historical cameras share the same seat");
                        if(Application.isEditor)Capture(shot,Path.Combine(folder,"LiveDissolve"));
                        seated=true;
                    }
                    if(memory && memory.Step==9 && !returning && memory.TransitionProgress<.5f)
                    {
                        Check(memory.TransitionProgress>.4f && Campaign.Run.courtSealed && !office.room.Gate.Clear &&
                            material.GetFloat("_Bleed")>.4f && !Campaign.Run.Saw(StoryBeat.WetInk),
                            "the past recedes before the court opens");
                        if(Application.isEditor)Capture(shot,Path.Combine(folder,"LiveReturn"));
                        returning=true;
                    }
                    if(memory && memory.Waiting)
                    {
                        if(Application.isEditor && memory.Step==2)Capture(shot,Path.Combine(folder,"LiveSeat"));
                        memory.RehearseAction();
                    }
                    yield return null;
                }
                Check(returning && Restored(),"restore the standing camera, equipment and field of view");
                if(Application.isEditor)
                {
                    var screen=shot.targetTexture;
                    shot.targetTexture=null;screen.Release();Object.Destroy(screen);
                    Object.Destroy(shot.gameObject);
                    var frame=lens.targetTexture;
                    lens.targetTexture=null;frame.Release();Object.Destroy(frame);
                }
                yield return new WaitForSeconds(2.6f);
                Check(seated && !Campaign.Run.courtSealed && office.room.Gate.IsOpen && office.room.Gate.Clear,
                    "portcullis opens after returning from the desk");
                Check(Campaign.Run.Saw(StoryBeat.WetInk) && !File.Exists(SaveFile) &&
                    System.Array.Exists(Object.FindObjectsByType<CampaignAction>(),a=>a.label=="Slide the cup within reach"),
                    "rehearsal unlocks the gesture without saving");
                yield break;
            }
            var testAll=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-allChapters")>=0;
            var chapelOnly=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-funeralReview")>=0;
            var promises=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-promiseReview")>=0;
            if(promises)for(int n=0;n<2;n++)Button("›").onClick.Invoke();
            if(chapelOnly)Button("›").onClick.Invoke();
            var breadOnly=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-breadReview")>=0;
            var film=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),breadOnly?"-breadCapture":"-inkCapture")>=0;
            if(film)
            {
                folder=Path.Combine(Root,breadOnly?"Logs/BreadFilm/Capture":"Logs/InkFilm/Capture");
                Directory.CreateDirectory(folder);
            }
            for(int i=promises?3:chapelOnly?2:breadOnly?1:0;i<(promises?5:chapelOnly?3:breadOnly?2:testAll?MemorySession.Chapters.Length:1);i++)
            {
                if(i>0)Button("›").onClick.Invoke();
                Button("ENTER MEMORY").onClick.Invoke();
                var m=Object.FindAnyObjectByType<MemorySession>();
                Check(m && Hitstop.Paused && !Campaign.Active,"entered "+MemorySession.Chapters[i].title);
                // Capture the final composition with the same type, prompts and threshold as the player.
                var canvas=m.GetComponent<Canvas>();
                var composite=new GameObject("Rehearsal capture").AddComponent<Camera>();
                var target=film && !breadOnly?new RenderTexture(1920,1080,24):new RenderTexture(1440,810,24);
                composite.targetTexture=target;
                composite.cullingMask=1<<5;
                composite.transform.position=Vector3.down*450;
                composite.clearFlags=CameraClearFlags.SolidColor;
                composite.backgroundColor=Color.black;
                composite.depth=50;
                composite.farClipPlane=3;
                foreach(var t in canvas.GetComponentsInChildren<RectTransform>(true))t.gameObject.layer=5;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=composite;
                canvas.planeDistance=1;
                Time.captureDeltaTime=film?1f/30:1f/14;
#if UNITY_EDITOR
                var thresholdClip=i==0 && !film && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-thresholdClip")>=0;
                if(thresholdClip)
                {
                    Directory.CreateDirectory(Path.Combine(folder,"Threshold"));
                    Directory.CreateDirectory(Path.Combine(folder,"Return"));
                    Time.captureDeltaTime=1f/30;
                }
#endif
                using var audio=film?new StoryAudio(folder):null;
                int seen=0,frame=0,action=0,prev=-1;
                bool repeated=false;
                bool nine=false,ten=false,again=false;
                int pauses=0,knocks=0;
                int approach=0,bleed=0,restored=0,returnFrames=0;
                var entry=m.View.transform.localPosition;
                var atDesk=Vector3.zero;
                var gaze=Quaternion.identity;
                float fov=0;
                float budget=Time.realtimeSinceStartup+175;
                int screened=0;
                for(;(i is 2 or 4 or 9?Time.realtimeSinceStartup<budget:frame<3000) && MemorySession.Playing;frame++)
                {
                    yield return null;
                    if(!m || !m.View || !m.View.targetTexture)break;
                    if(film)
                    {
                        audio.Frame();
                        CaptureMemory(m,composite,Path.Combine(folder,(breadOnly?"Bread":"Ink")+frame.ToString("D4")));
                    }
                    if(i is 2 or 4 or 9)
                    {
                        var player=m.GetComponent<UnityEngine.Video.VideoPlayer>();
                        Time.captureDeltaTime=player?0:1f/14;
                        if(player && player.frame>80 && screened== (player.url.Contains("ReversedRite")?1:0))
                        {
                            CaptureMemory(m,composite,Path.Combine(folder,"StoryFilm"+i+"_"+screened));
                            screened++;
                        }
                    }
                    if(m.Step!=prev){prev=m.Step;seen=0;}
                    seen++;
                    if(i==1)
                    {
                        if(film)m.ReviewHall(seen*Time.captureDeltaTime);
                        if(m.Step==9)
                        {
                            var line=m.transform.Find("Spoken").GetComponent<UnityEngine.UI.Text>().text;
                            if(line=="Knock")knocks=1;
                            if(knocks==1 && line=="Knock   ·   Knock")knocks=2;
                            if(line.Contains("Nine…")){nine=true;pauses++;}
                            if(nine && line.Contains("Ten."))ten=true;
                            if(ten && line.Contains("start again."))again=true;
                        }
                    }
#if UNITY_EDITOR
                    if(thresholdClip && (m.Step<4 || m.Step==4 && seen<=30))
                        CaptureMemory(m,composite,Path.Combine(folder,"Threshold","Ink"+frame.ToString("D4")));
                    if(thresholdClip && m.Step==9)
                        CaptureMemory(m,composite,Path.Combine(folder,"Return","Ink"+(seen-1).ToString("D4")));
#endif
                    if(!film && i==0)
                    {
                        var eye=m.View.transform;
                        var material=m.transform.Find("From the register").GetComponent<UnityEngine.UI.RawImage>().material;
                        if(m.Step==-1 && approach<3 && m.TransitionProgress>=.24f+.34f*approach)
                            CaptureMemory(m,composite,Path.Combine(folder,"Approach"+(++approach)));
                        if(m.Step==0 && seen==1)
                        {
                            atDesk=eye.localPosition;
                            gaze=eye.localRotation;
                            fov=m.View.fieldOfView;
                            var focus=m.View.WorldToViewportPoint(eye.parent.TransformPoint(RegisterOffice.Page));
                            Check(approach==3 && Vector3.Distance(entry,atDesk)>.5f && focus.z>0 &&
                                Vector2.Distance((Vector2)focus,new Vector2(.5f,.5f))<.08f,"approach settles on the open register");
                        }
                        if(m.Step==3 && bleed<5 && m.TransitionProgress>=.10f+.18f*bleed)
                        {
                            Check(material.shader.isSupported && material.GetTexture("_Ruins") is RenderTexture still &&
                                still.IsCreated() && still!=m.View.targetTexture && Vector3.Distance(eye.localPosition,atDesk)<.001f &&
                                Quaternion.Angle(eye.localRotation,gaze)<.1f && Mathf.Abs(fov-m.View.fieldOfView)<.01f,
                                "ink dissolve keeps both eras aligned "+(bleed+1));
                            CaptureMemory(m,composite,Path.Combine(folder,"Dissolve"+(++bleed)));
                        }
                        if(m.Step==3 && m.TransitionProgress>=1)
                        {
                            restored++;
                            if(restored==Mathf.RoundToInt(3.35f/Time.captureDeltaTime))
                                CaptureMemory(m,composite,Path.Combine(folder,"RestoredOffice"));
                        }
                        if(m.Step==4 && seen==1)
                            Check(bleed==5 && restored*Time.captureDeltaTime>=3.45f && material.GetTexture("_Ruins") is not RenderTexture,
                                "pause in the restored room before the painted inquiry");
                        if(m.Step==9 && m.TransitionProgress<1)
                        {
                            returnFrames++;
                            if(returnFrames==1 || returnFrames==Mathf.RoundToInt(2/Time.captureDeltaTime) ||
                                returnFrames==Mathf.RoundToInt(3.85f/Time.captureDeltaTime))
                            {
                                Check(material.GetTexture("_Ruins") is RenderTexture oldRoom && oldRoom.IsCreated() &&
                                    Vector3.Distance(eye.localPosition,atDesk)<.001f && Quaternion.Angle(eye.localRotation,gaze)<.1f &&
                                    Mathf.Abs(fov-m.View.fieldOfView)<.01f && material.GetFloat("_Black")==0,
                                    "return to the same page after the summons");
                                CaptureMemory(m,composite,Path.Combine(folder,"Return"+returnFrames));
                            }
                        }
                    }
                    if(m.Step>=0 && seen==5)CaptureMemory(m,composite,Path.Combine(folder,$"Room{i:00}-{m.Step:00}"));
                    if(!film && i==1)
                    {
                        if(m.Step is 0 or 4 && seen==6)
                        {
                            var eye=m.View.transform;
                            var counter=eye.parent.GetComponentInChildren<ProvisionCounter>();
                            var list=counter.transform.Find("Evening bread/Oak reading stand/Kitchen roll")
                                .GetComponent<MeshRenderer>().sharedMaterial;
                            int bowls=0;
                            foreach(var bowl in counter.GetComponentsInChildren<MeshRenderer>())
                            {
                                if(bowl.sharedMaterial.name=="cupsbowls_material" && bowl.sharedMaterial.shader==list.shader &&
                                   Mathf.Abs(bowl.bounds.min.y-counter.transform.position.y-1)<.002f)bowls++;
                            }
                            Check(bowls==2 && list.shader.name=="Dungeon/ToonLit" &&
                                list.GetTexture("_BaseMap") is RenderTexture page && page.IsCreated(),
                                "dungeon bowls seat on the counter and the lit list has ink on step "+m.Step);
                            var saved=new Pose(eye.localPosition,eye.localRotation);
                            float angle=m.View.fieldOfView;
                            m.View.fieldOfView=65;
                            foreach(var side in new[]{-1,1})
                            {
                                eye.SetLocalPositionAndRotation(new(0,1.57f,0),Quaternion.Euler(7,90*side,0));
                                m.View.Render();
                                Capture(m.View,Path.Combine(folder,(side<0?"BreadHearth":"BreadStores")+m.Step));
                            }
                            m.View.fieldOfView=angle;
                            eye.SetLocalPositionAndRotation(saved.position,saved.rotation);
                        }
                        if((m.Step==3 && seen==29) || (m.Step==6 && seen==29) ||
                           (m.Step==9 && seen is 34 or 87 or 195 or 286 or 351) ||
                           (m.Step==10 && seen==31) || (m.Step==13 && seen==30))
                            CaptureMemory(m,composite,Path.Combine(folder,$"Bread{m.Step}-{seen}"));
                    }
                    if(!film && i==0 && m.Waiting && seen==6)
                    {
                        var camera=m.View.transform;
                        var before=camera.localPosition;
                        var turn=camera.localRotation;
                        foreach(var (name,from,aim) in new (string, Vector3, Vector3)[]{
                            ("Hall",new(0,1.56f,-17.8f),new(0,1.93f,-6f)),
                            ("Pennant",new(-3.95f,1.29f,-10.35f),new(-7.35f,1.36f,-9f)),
                            ("Sentinels",new(0,1.52f,-11.34f),new(0,1.62f,-4.5f)),
                            ("LeftGuard",new(-3.31f,1.51f,-7.85f),new(-4.85f,1.29f,-5.22f)),
                            ("RightGuard",new(3.31f,1.51f,-7.85f),new(4.85f,1.29f,-5.22f)),
                            ("Bowls",new(-3.46f,.85f,-5.78f),new(-1.95f,.43f,-5.14f)),
                            ("UnderDesk",new(.12f,.61f,-3.11f),new(0,.54f,-.85f)),
                            ("End",new(2.2f,1.6f,-7f),new(0,1.95f,-17f)),
                            ("Seated",new(.08f,.97f,5.79f),new(.21f,.49f,6.95f)),
                            ("Wrist",new(1.08f,1.19f,6.49f),new(.7f,.91f,7.19f)),
                            ("Floor",new(-.63f,.29f,5.98f),new(.11f,.24f,6.65f)),
                            ("Cells",new(0,1.56f,2.25f),new(0,1.64f,5.59f)),
                            ("Shelf",new(-1.29f,1.58f,-.44f),new(-2.95f,1.27f,1.98f)),
                            ("Binding",new(.58f,1.47f,-1.93f),new(.31f,1.07f,-1.13f)),
                            ("Threshold",new(0,1.56f,-3.88f),new(0,1.28f,.04f)),
                            ("Behind",new(0,1.58f,-1.82f),new(0,1.36f,-4.5f)),
                            ("Return",new(.82f,1.5f,4.35f),new(-1.34f,1.25f,1.69f)),
                            ("Corner",new(-2.98f,1.47f,3.81f),new(-3.42f,1.38f,5.56f)),
                            ("Across",new(2.81f,1.52f,3.49f),new(-2,1.31f,4.64f)),
                            ("Wing",new(-2.5f,1.55f,-1.63f),new(.9f,1.21f,.83f)),
                            ("Portrait",new(-.44f,1.61f,-1.81f),new(2.43f,1.27f,-3.92f)),
                            ("Passage",new(-2.78f,1.56f,3.48f),new(.21f,1.3f,5.46f)),
                            ("Grille",new(.01f,1.54f,3.31f),new(.35f,1.29f,5.53f)),
                            ("Leaves",new(-1.89f,1.23f,-.3f),new(-1.78f,0,-1.69f)),
                            ("Records",new(1.62f,1.59f,.58f),new(-2.48f,1.24f,-1.68f))})
                        {
                            camera.localPosition=from;
                            camera.localRotation=Quaternion.LookRotation(aim-from);
                            m.View.Render();composite.Render();
                            Capture(m.View,Path.Combine(folder,"Office"+m.Step+name));
                        }
                        camera.localPosition=before;
                        camera.localRotation=turn;
                        m.View.Render();composite.Render();
                    }
                    if(i==8 && m.Prompt=="Approach the throne" && !repeated)
                    {
                        if(seen<775)continue;
                        if(m.GetComponentInChildren<Canvas>().transform.Find("Spoken").GetComponent<UnityEngine.UI.Text>().text.Contains("Father"))
                        {
                            repeated=true;
                            Check(seen>=775 && seen<=785,"the king hears her again at one minute");
                        }
                        if(!repeated && seen<=785)continue;
                        Check(repeated,"repeat while waiting");
                        seen=0;
                    }
                    int wait=film?(m.Prompt=="Examine the ink stain"?103:100):10;
                    if(film && i==1)wait=m.Step==0?149:79;
                    if(i==0 && m.Prompt=="Record the prisoner’s death" && seen==wait-1)
                        Check(m.Waiting && Hitstop.Paused && m.transform.Find("Action").GetComponent<UnityEngine.UI.Text>()
                            .text.StartsWith("[ ") && !m.transform.Find("The earlier prison").GetComponent<UnityEngine.UI.RawImage>().enabled,
                            "wait at the live register until the verdict is entered");
                    if(m.Waiting && seen>=wait)
                    {
                        Check(seen<wait+9,"reachable action "+m.Prompt);
                        Debug.Log($"Memory {i} action {m.Prompt}");
                        m.RehearseAction();action++;
                    }
                }
                composite.targetTexture=null;
                Object.Destroy(composite.gameObject);
                target.Release();
                Object.Destroy(target);
                Debug.Log($"Room {i} frames {frame} actions {action} beat {prev} still playing {MemorySession.Playing}");
                if(!film && i==0)Check(returnFrames*Time.captureDeltaTime>=3.85f,"watch the office age back to the present");
                if(i==2)Check(screened==2 && action>=7,"playroom, oratory and roll");
                if(i==3)Check(action==4,"knock, open the pipe, examine and sign");
                if(i==4)Check(action==2,"turn the page and reach the stair");
                if(i is 4 or 9)Check(screened==1,"approved film shown once "+i);
                if(i==0)Check(action==2,"only the search and verdict need input");
                if(i==1)Check(action==2 && knocks==2 && again && pauses*Time.captureDeltaTime>1.45f,
                    "two knocks, an unanswered nine, ten, then the offer to start again before setting the bowl");
                Check(!MemorySession.Playing && action>0 && !Hitstop.Paused && !AudioListener.pause &&
                    !Campaign.Active && !File.Exists(SaveFile),"returned without progress "+i);
                Time.captureDeltaTime=0;
                yield return null;
            }
            Button("ENTER MEMORY").onClick.Invoke();
            yield return null;
            Object.FindAnyObjectByType<MemorySession>().Skip();
            yield return null;
            Check(!MemorySession.Playing && !Hitstop.Paused && !Campaign.Active && !File.Exists(SaveFile),"leave at entry");
            // Esc during the painted dialogue and while the clerk is waiting
            // must stop both the voice and the loop, even after a prior replay.
            foreach(bool atBook in new[]{false,true})
            {
                if(testAll || breadOnly || chapelOnly || promises)break; // The selector is no longer on Wet Ink.
                Button("ENTER MEMORY").onClick.Invoke();
                yield return null;
                var scene=Object.FindAnyObjectByType<MemorySession>();
                Time.captureDeltaTime=1f/12;
                for(int i=0;i<900 && scene && scene.Step<5;i++)
                {
                    if(scene.Prompt=="Examine the ink stain")scene.RehearseAction();
                    if(!atBook && scene.Step==4 && scene.transform.Find("Spoken").GetComponent<UnityEngine.UI.Text>().text.Length>0)break;
                    yield return null;
                }
                Check(scene && (atBook?scene.Prompt=="Record the prisoner’s death":scene.Step==4),"exit point reached");
                scene.Skip();
                Time.captureDeltaTime=0;
                yield return null;
                Check(!scene && !MemorySession.Playing && !Hitstop.Paused && !AudioListener.pause &&
                    !Campaign.Active && !File.Exists(SaveFile),"clean exit from "+(atBook?"the wait":"the painting"));
            }
            Button("B A C K").onClick.Invoke();
            Check(Button("TEST MEMORIES").isActiveAndEnabled,"selector back");
        }

        // A hidden Windows player skips automatic camera rendering. Submit
        // exactly one frame after the final weapon, eye and cape transforms.
        [DefaultExecutionOrder(1000)]
        sealed class RuskReviewFrame : MonoBehaviour
        {
            void LateUpdate()
            {
                GetComponent<Camera>().Render();
                enabled=false;
            }
        }

        // A second camera leaves the player's position, line of sight and weapon rig alone.
        sealed class RuskStudy : System.IDisposable
        {
            readonly Transform boss;
            readonly Camera view;
            readonly RuskReviewFrame shot;
            readonly string folder;
            readonly SkinnedMeshRenderer[] skins;
            readonly Mesh[] standing;
            readonly float step=Time.captureDeltaTime;

            public RuskStudy(Health warden,Camera lens,string path)
            {
                boss=warden.transform;
                var armor=warden.GetComponent<SkeletonBreakup>().body;
                var cape=System.Array.Find(warden.GetComponentsInChildren<SkinnedMeshRenderer>(),
                    s=>s.sharedMesh && s.sharedMesh.name=="RuskCape");
                Check(armor && armor.sharedMesh && armor.sharedMesh.name=="Rusk" && cape,"Rusk wears his own armor and cape");
                skins=new[]{armor,cape};
                // In a minimized rehearsal the main camera never marks Rusk
                // visible. Keep his normal shield and sword poses for the shots.
                if(Application.isBatchMode)
                {
                    armor.updateWhenOffscreen=true;
                    warden.GetComponent<Animator>().cullingMode=AnimatorCullingMode.AlwaysAnimate;
                }
                standing=System.Array.ConvertAll(skins,s=>{var mesh=new Mesh();s.BakeMesh(mesh);return mesh;});
                folder=Application.isEditor?path:Path.Combine(path,"Player");
                Directory.CreateDirectory(folder);
                view=new GameObject("Rusk inspection").AddComponent<Camera>();
                view.CopyFrom(lens);
                view.enabled=false;
                view.fieldOfView=55;
                view.targetTexture=new RenderTexture(1600,900,24);
                shot=view.gameObject.AddComponent<RuskReviewFrame>();
                shot.enabled=false;
                Time.captureDeltaTime=1f/30;
            }

            public IEnumerable Frame(string label,Vector3 from,float aim=1.13f)
            {
                var eye=boss.position+boss.rotation*from;
                view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(boss.position+Vector3.up*aim-eye));
                // The guard restores his idle pose in Update and applies the
                // weapon pose in LateUpdate. Read the completed camera frame.
                shot.enabled=true;
                yield return null;
                Capture(view,Path.Combine(folder,"Rusk"+label));
                var pose=new Mesh();
                try
                {
                    for(int i=0;i<skins.Length;i++)
                    {
                        var s=skins[i];
                        Check(s && s.enabled && s.gameObject.activeInHierarchy && s.sharedMesh &&
                            s.sharedMesh.name==(i==0?"Rusk":"RuskCape"),"Rusk "+label+" retains "+(i==0?"armor":"cape"));
                        s.BakeMesh(pose);
                        var a=standing[i].vertices;
                        var b=pose.vertices;
                        var t=pose.triangles;
                        // Compare individual edges with the standing mesh so a single
                        // torn triangle fails even when overall bounds look normal.
                        float slack=standing[i].bounds.size.magnitude*.045f;
                        bool intact=a.Length==b.Length && t.Length>0;
                        for(int k=0;intact && k<t.Length;k++)
                        {
                            int p=t[k],q=t[k%3==2?k-2:k+1];
                            float before=Vector3.Distance(a[p],a[q]),after=Vector3.Distance(b[p],b[q]);
                            intact=after<=slack+3*before;
                            if(!intact)Debug.Log($"Edge {p} to {q} stretched from {before:G4} to {after:G4} in {label}");
                        }
                        Check(intact,s.sharedMesh.name+" holds together in "+label);
                    }
                }
                finally{Object.Destroy(pose);}
            }

            public void Dispose()
            {
                Time.captureDeltaTime=step;
                foreach(var m in standing)Object.Destroy(m);
                var target=view.targetTexture;
                view.targetTexture=null;target.Release();Object.Destroy(target);
                Object.Destroy(view.gameObject);
            }
        }
    }
}
#endif
