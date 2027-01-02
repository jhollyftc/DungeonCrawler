using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // Installed after ExpeditionIndex restores the ordinary population. The
    // Warden is unique, so his state never relies on a generated sibling index.
    internal sealed partial class PrisonAscent : MonoBehaviour
    {
        DungeonGenerator plan;
        DungeonMapper map;
        int goalFloor,registerFloor;
        bool hasClue;
        SoulTravel travel;
        Campaign.Record run;
        Health player;
        Transform memorial;
        Vector3 center, facing;
        bool opened;
        internal Health Warden {get;private set;}
        internal AnsweringKnock story;
        AdaEncounter ada;
        internal static string Name(int depth)=>DepthAtlas.Current.At(depth)?.title??"The prison depths";
        bool HasNext=>DepthAtlas.Current.Playable(run.depth+1);
        bool NeedsMark=>plan.Descent==null || DepthCrossing.Unavailable;
        bool SearchPending=>run.depth==DepthAtlas.WardenDepth && story &&
            (run.NeedsRegister || (run.courtSealed && !run.Guarded && !run.Saw(StoryBeat.WetInk)));
        string MainGoal=>NeedsKeys?KeysPrompt:SearchPending?"Search the register for Ada Moss":!HasNext && !run.Guarded?"Return to Sanctuary":
            run.depth==DepthAtlas.WardenDepth && !run.Guarded?"Descend to Depth "+(run.depth+1):
            DepthAtlas.Current.CampaignObjective(run.depth);
        string Objective=>MainGoal+(map?"   ·   Floor "+map.FloorNumber(SearchPending?registerFloor:goalFloor):"");
        internal string Journal=>Objective+"\n"+Trail;
        string Trail
        {
            get
            {
                if(NeedsKeys)return "Take the keys from Rusk’s belt. They unlock the Keeper’s office.";
                if(SearchPending)return plan.Office==null?"Rusk’s register is in the last hall.":
                    !run.Saw(StoryBeat.OfficeOpened)?"Follow the book on your map. Use Rusk’s key at the oak door.":
                    "The book on your map marks the Keeper’s office.";
                if(run.trial && plan.Road==null || !run.trial && HasNext && !run.Guarded && NeedsMark)
                    return "Use the brass mark in the last hall.";
                if(run.trial && !opened)return "Fight or sneak past the patrols. Look for the blue arch in the last hall.";
                if(!run.Guarded && run.depth==DepthAtlas.WardenDepth && Campaign.GateDemo &&
                   (run.gear.recoveredSeals&DawnSeals.Key)==0)return "Take the seal from the Warden’s mark.";
                if(!HasNext && !run.Guarded)return returnMark?
                    "Use the brass mark in the first hall or recall to Sanctuary.":"Walk back or recall to Sanctuary.";
                if(run.depth==DepthAtlas.WardenDepth)
                {
                    if(!run.Guarded)return "The Warden’s lock is open. Follow the stairs down.";
                    return (plan.Office!=null?"Pull the lever beyond the last hall. Once inside, you must face Rusk. ":"Rusk guards the prison records in the last hall. ") +
                        (run.brokenSeals switch { 2=>"Both seals broken.", 1=>"One seal broken.", _=>"Two seals protect him." });
                }
                if(opened)return "Treasury open. Search the chest.";
                if(plan.Descent!=null)return "Seek the carved arch. Pull the iron lever between the two flights.";
                if(plan.SecretDoor==null)return "Follow the carved arch down.";
                if(plan.SecretMapped)return "Floor "+(map?map.FloorNumber(plan.SecretDoor.HallwayCell.y):1)+"   ·   Turn the skull at the map cross.";
                if(!hasClue)return "Search the bookshelves for a loose skull.";
                return run.gear.wardenSlain?"Optional   ·   Find a map in the cells.":"A map in the cells can help weaken the Warden.";
            }
        }

        internal void Enter(SoulTravel soul)
        {
            run=Campaign.Run;
            obstacles=LayerMask.GetMask("Default","Doors","DoorBarred","Ground");
            travel=soul;
            player=GetComponent<Health>();
            var vis=FindAnyObjectByType<DungeonVisualizer>();
            plan=vis.Generator;
            map=vis.GetComponent<DungeonMapper>();
            hasClue=plan.SecretDoor!=null && FindAnyObjectByType<PrisonMapClue>(FindObjectsInactive.Include);
            if(run.trial && plan.Road!=null)
            {
                goalFloor=plan.Road.cell.y;
                story=AnsweringKnock.Place(this,vis,vis.transform.position+plan.Road.Origin+
                    plan.Road.Rotation*new Vector3(3,0,plan.Road.Start),plan.Road.direction);
                ShowGoal();
                return;
            }
            var room=plan.Rooms.Find(r=>r.Type==RoomType.Exit);
            if(room==null)
            {
                Debug.LogError("No prison exit room generated.");
                ShowGoal();
                return;
            }
            center=FindMark(vis,room);
            registerFloor=plan.Office?.cell.y??room.Bounds.yMin;
            goalFloor=!HasNext && !run.Guarded && plan.Ascent!=null ? plan.Ascent.cell.y :
                plan.Descent?.cell.y??room.Bounds.yMin;
            memorial=PrisonBronze.Mark(vis.transform,center);
            facing=Vector3.back;
            foreach(var door in plan.Doors)
                if(plan.Rooms[door.RoomIndex].Type==RoomType.Exit)
                {
                    var at=vis.transform.position+((Vector3)door.HallwayCell+new Vector3(.5f,0,.5f))*vis.cellSize;
                    var to=Vector3.ProjectOnPlane(at-center,Vector3.up);
                    if(to.sqrMagnitude>.01f)facing=to.normalized;
                    break;
                }
            opened=plan.SecretOpened && (run.depth>=DepthAtlas.WardenDepth || (run.brokenOnDepth & (1<<run.depth))!=0);
            if(run.trial || HasNext && NeedsMark)OpenFallback();
            if(run.depth<=3)story=AnsweringKnock.Place(this,vis,center,-facing);
            if(run.depth==4)ada=AdaEncounter.Place(vis,this);
            if(run.depth>2 && plan.Ascent==null)OpenFallback(true);
            if(run.Bound)
            {
                PlaceRecipes(vis);
                if(run.depth==2)PlacePart(RepairPart.Hammer,memorial.position+facing*.55f);
                if(run.depth==2 && plan.Rooms.Find(r=>r.Type==RoomType.Start) is Room first)
                {
                    var mortar=FindMark(vis,first);
                    PlacePart(RepairPart.Mortar,mortar);
                    var shrine=plan.Rooms.Find(r=>r.Type==RoomType.Shrine)??first;
                    var fragments=FindMark(vis,shrine,mortar);
                    PlacePart(RepairPart.Fragments,fragments);
                    PlacePart(RepairPart.Focus,soul.Well?ValveSite(soul.Well):FindMark(vis,first,mortar,fragments));
                }
                if(run.depth==3 && soul.Well)PlacePart(RepairPart.Wheel,ValveSite(soul.Well));
            }
            if(Campaign.OfficePractice && plan.Office is {} office)
            {
                // Both rehearsals start on the same approach and leave campaign saves alone.
                var cc=GetComponent<CharacterController>();
                cc.enabled=false;
                transform.SetPositionAndRotation(vis.transform.position+office.Mouth-
                    office.rotation*Vector3.forward*2.26f+Vector3.up*.98f,office.rotation);
                GetComponent<FirstPersonController>().FaceOpening(4);
                cc.enabled=true;
                Physics.SyncTransforms();
                // Keep the isolated story visit quiet even if a patrol is nearby.
                foreach(var ai in FindObjectsByType<NpcBrain>())ai.enabled=false;
                foreach(var rat in FindObjectsByType<DungeonRat>())rat.enabled=false;
            }
            PrepareCourt();
            if(Campaign.GateDemo && (run.depth==2 || run.depth==DepthAtlas.WardenDepth && !run.Guarded))OfferSeal();
            ShowGoal();
        }

        // A legacy or unusually enclosed grid may lack an exterior wall.
        // Provide a local bypass only for the missing flight, in either direction.
        Transform returnMark;
        internal void OpenFallback(bool returning=false)
        {
            if(!memorial)return;
            if(returning)
            {
                if(returnMark || run.depth<=2)return;
                var vis=FindAnyObjectByType<DungeonVisualizer>();
                var first=plan.Rooms.Find(r=>r.Type==RoomType.Start);
                if(first==null)return;
                returnMark=PrisonBronze.Mark(vis.transform,FindMark(vis,first));
            }
            else if(!run.trial && (!HasNext || !run.gear.RouteClear(run.depth+1)))return;
            var node=(returning?returnMark:memorial).gameObject;
            if(node.TryGetComponent<CampaignAction>(out _))return;
            node.layer=LayerMask.NameToLayer("Props");
            var use=node.AddComponent<CampaignAction>();
            use.kind=CampaignAction.Kind.Passage;
            use.returning=returning;
            use.label=run.trial?"Enter Sanctuary":returning?"Climb to Depth "+(run.depth-1):"Descend to Depth "+(run.depth+1);
            var hit=node.AddComponent<BoxCollider>();
            hit.center=new Vector3(0,.06f,0);
            hit.size=new Vector3(1.6f,.1f,1.6f);
            hit.isTrigger=true;
        }

        internal void UseFallback(bool returning)
        {
            if(!Campaign.Active || Campaign.Run!=run || run.stage!=Campaign.Stage.Expedition ||
               FloorTransition.Active || player.IsDead || !GetComponent<CampaignInventory>().ReadyForRecall)return;
            if(run.trial && plan.Road==null)
            {
                if(FloorTransition.Begin(1,1,run.seed,.43f,true))Campaign.ReachSanctuary(gameObject);
            }
            else if(!run.trial && !DepthCrossing.Streaming && (returning?returnMark!=null:NeedsMark))
            {
                int next=run.depth+(returning?-1:1);
                if(!run.CanTravel(next) || travel.Channeling)return;
                if(run.OwesAnswer(next)){story?.AnswerAt(null);return;}
                if(!travel.Checkpoint())return;
                int seed=run.Landing(next)?.seed??DungeonExitPortal.DeriveSeed(run.seed,next);
                if(!FloorTransition.Begin(run.depth,next,seed,.62f))return;
                run.Exchange(next,seed);
                Campaign.Save();
            }
        }

        // Separate the objective from the hatch prefab and keep its rewards
        // clear of the stair mouth, wall props, pits and door swings.
        Vector3 FindMark(DungeonVisualizer vis,Room room,Vector3? avoid=null,Vector3? second=null)
        {
            Vector3 World(Vector3Int c)=>vis.transform.position+((Vector3)c+new Vector3(.5f,0,.5f))*vis.cellSize;
            var zones=RoomPropPlacer.ComputeZones(plan,room);
            var best=float.PositiveInfinity;
            var point=World(room.InteriorFloorCell);
            int mask=LayerMask.GetMask("Default","Props","Doors","DoorBarred");
            var middle=room.InteriorFloorCell;
            foreach(var c in zones.Floor)
            {
                if(plan.Grid[c]!=CellType.Room || !plan.NeedsSlabBetween(c+Vector3Int.down,c))continue;
                var p=World(c);
                if(avoid==p || second==p)continue;
                float score=(c-middle).sqrMagnitude;
                // Leave the arrival tile clear. The tool should be visible ahead of the spawn.
                if(room.Type==RoomType.Start && c==middle)score+=36;
                if(zones.Reserved.Contains(c) || PropSnap.NearStair(plan.Grid,c))score+=100;
                if(plan.NearStair(c,0) || plan.Road?.cell==c)score+=400;
                if(room.Type==RoomType.Start && (plan.IsCrawlwayMouth(c) ||
                    Physics.CheckSphere(p+Vector3.up*.41f,.4f,LayerMask.GetMask("Props"),QueryTriggerInteraction.Collide)))score+=500;
                if(Physics.CheckBox(p+Vector3.up*1.08f,new Vector3(1.12f,.95f,1.12f),Quaternion.identity,mask,QueryTriggerInteraction.Ignore))score+=1000;
                if(!NavMesh.SamplePosition(p,out var hit,.62f,NavMesh.AllAreas))score+=2000;
                if(score>=best)continue;
                best=score;
                point=p;
            }
            return point;
        }

        void ShowGoal()
        {
            BuildDisplay();
            if(DepthCrossing.Streaming)heading.alpha=0;
            else AnnounceArrival();
            run.Report(run.memory==null?"Reached landing":"Resumed");
        }

        internal void AnnounceArrival()
        {
            Notice("Depth "+run.depth+"   ·   "+Name(run.depth),Objective,Trail,14f);
        }

        internal void ReleaseDepth()
        {
            enabled=false;
            if(story){story.gameObject.SetActive(false);Destroy(story.gameObject);}
            if(ada){ada.gameObject.SetActive(false);Destroy(ada.gameObject);}
            if(Warden)Destroy(Warden.gameObject);
            if(memorial)Destroy(memorial.gameObject);
            if(returnMark)Destroy(returnMark.gameObject);
            if(layer)Destroy(layer.gameObject);
            Destroy(this);
        }

        internal void Remember(ExpeditionMemory memory)
        {
            memory.courtSealed=run.courtSealed;
            if(Warden)
            {
                memory.wardenFallen=Warden.IsDead;
                memory.wardenYaw=Warden.transform.eulerAngles.y;
                memory.wardenLife=Warden.IsDead?0:Warden.Current;
                memory.wardenPosition=Warden.transform.position;
            }
        }

        void Summon()
        {
            var template=Resources.Load<GameObject>("WardenRusk");
            var cc=template.GetComponent<CharacterController>();
            var filter=new NavMeshQueryFilter {agentTypeID=template.GetComponent<NavMeshAgent>().agentTypeID,areaMask=NavMesh.AllAreas};
            bool Open(Vector3 p,out NavMeshHit hit)
            {
                if(!NavMesh.SamplePosition(p,out hit,1.15f,filter) || Mathf.Abs(hit.position.y-p.y)>.52f)return false;
                return !Physics.CheckCapsule(hit.position+Vector3.up*(cc.radius+.095f),hit.position+Vector3.up*(cc.height-cc.radius),
                    cc.radius+.03f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            }
            var mem=run.memory;
            bool wounded=mem!=null && mem.wardenLife>0 && float.IsFinite(mem.wardenLife);
            var port=plan.Office;
            Vector3 home=port==null?center:port.room.transform.TransformPoint(0,0,OfficePort.CourtZ+1.65f);
            Vector3 watch=port==null?facing:-(port.rotation*Vector3.forward);
            Vector3 place=home;
            if(wounded && (mem.wardenPosition-home).sqrMagnitude<225 &&
                (!grille || grille.Inside(mem.wardenPosition)) && Open(mem.wardenPosition,out var saved))place=saved.position;
            else if(port!=null && Open(home,out var guard))place=guard.position;
            else for(int i=0;i<24;i++)
            {
                var trial=home+Quaternion.Euler(0,(i%12)*150,0)*watch*(i<12?2.34f:1.55f);
                if(!Open(trial,out var spot) || Physics.Linecast(home+Vector3.up,spot.position+Vector3.up,1,QueryTriggerInteraction.Ignore))continue;
                place=spot.position;
                break;
            }
            if(place==home && NavMesh.SamplePosition(home,out var near,1.8f,filter))place=near.position;
            var mob=Instantiate(template,place,Quaternion.LookRotation(watch));
            mob.name="Warden Rusk";
            var brain=mob.GetComponent<NpcBrain>();
            brain.temperament=NpcBrain.Temperament.Persistent;
            brain.post=new DungeonPopulation.Post(DungeonPopulation.Duty.Guard,port==null?place:home,watch,home);
            mob.GetComponent<SkeletonBreakup>().Conjured=true;
            Warden=mob.GetComponent<Health>();
            Warden.max=118-18*run.brokenSeals;
            if(DepthBalance.Enabled)DepthCombat.Install(Warden.transform,3,true);
            Warden.SyncLife(wounded?Mathf.Min(mem.wardenLife,Warden.max):Warden.max);
            Warden.OnDied+=Defeated;
            senses=mob.GetComponent<NpcPerception>();
            eyes=mob.GetComponent<SkeletonEyes>().embers;
            crown=PrisonBronze.Crown(memorial,2-run.brokenSeals);
            ember=new GameObject("Warden's brand").AddComponent<Light>();
            ember.transform.SetParent(crown,false);
            ember.transform.localPosition=new Vector3(.48f,-1.42f,.26f);
            ember.type=LightType.Point;
            ember.color=new Color(1,.45f,.17f);
            ember.intensity=5.6f;
            ember.range=3.85f;
            circle=PrisonBronze.Shackle(memorial);
            circle.gameObject.SetActive(false);
            cooldown=wounded?3.5f:4.3f;
        }

        // Start on the same approach used by the well. Prefer clear floor to
        // either side so the player can use the water and take the seal first.
        Vector3 ValveSite(SoulWell well)
        {
            var basePoint=well.Mouth-Vector3.up*.76f;
            var forward=well.Facing;
            var side=well.transform.right*((run.seed&1)==0?1:-1);
            int mask=LayerMask.GetMask("Default","Props","Doors","DoorBarred");
            for(int i=0;i<9;i++)
            {
                float offset=i%3==0?1.04f:i%3==1?-1.04f:0;
                var at=basePoint+side*offset+forward*(.92f+i/3*.44f);
                if(!NavMesh.SamplePosition(at,out var sample,.47f,NavMesh.AllAreas) ||
                   Physics.CheckSphere(at+Vector3.up*.37f,.32f,mask,QueryTriggerInteraction.Collide))continue;
                if(Physics.Raycast(at+Vector3.up*.35f,Vector3.down,out var ground,.6f,obstacles,QueryTriggerInteraction.Ignore)
                    && ground.normal.y>.9f && Mathf.Abs(sample.position.y-ground.point.y)<.33f)return ground.point;
            }
            return basePoint+forward*1.1f;
        }

        Material toolSurface;
        void PlacePart(RepairPart part,Vector3 spot)
        {
            if(part.Installed() || part.Secured() || part.Carried(GetComponent<CampaignInventory>().Items))return;
            var t=new GameObject(part.Tool()){layer=LayerMask.NameToLayer("Props")};
            t.transform.SetParent(memorial,true);
            t.transform.SetPositionAndRotation(spot,Quaternion.LookRotation(facing));
            bool stone=(part&RepairPart.Altar)!=0;
            var prefab=part switch {
                RepairPart.Fragments=>Resources.Load<CampaignKit>("CampaignKit")["Rubble_02"],
                RepairPart.Focus=>Resources.Load<GameObject>("Trade/Opal"),
                _=>Resources.Load<GameObject>("Undercroft/"+part.Model())
            };
            var model=Instantiate(prefab,t.transform,false);
            bool hammer=part==RepairPart.Hammer;
            if(stone)
            {
                foreach(var collider in model.GetComponentsInChildren<Collider>())collider.enabled=false;
                foreach(var body in model.GetComponentsInChildren<Rigidbody>())body.isKinematic=true;
                model.transform.localRotation=Quaternion.Euler(0,run.seed%360,0)*model.transform.localRotation;
                var extent=model.GetComponentInChildren<MeshRenderer>().bounds.size;
                model.transform.localScale*=(part==RepairPart.Focus?.28f:.61f)/Mathf.Max(extent.x,extent.y,extent.z);
                var finish=t.AddComponent<AltarStone>();
                finish.Tint(model,part==RepairPart.Focus?EnchantingAltar.Violet:new Color(.12f,.66f,.74f));
            }
            else
            {
                model.transform.localRotation=hammer?Quaternion.Euler(0,-24,-8):Quaternion.Euler(0,run.seed%360,0);
                model.transform.localScale*=hammer?1.34f:1.21f;
            }
            if(!toolSurface)toolSurface=Restoration.ToolMaterial();
            part.Dress(model.transform,toolSurface);
            var meshes=model.GetComponentsInChildren<MeshRenderer>();
            var bounds=meshes[0].bounds;
            foreach(var r in meshes){if(!stone)r.sharedMaterial=toolSurface;bounds.Encapsulate(r.bounds);}
            if(Physics.Raycast(spot+Vector3.up*.55f,Vector3.down,out var floor,1,1,QueryTriggerInteraction.Ignore))
                spot.y=floor.point.y;
            t.transform.position+=spot-bounds.center+Vector3.up*(bounds.extents.y+.019f);
            var pick=t.AddComponent<BoxCollider>();
            pick.center=t.transform.InverseTransformPoint(spot+Vector3.up*.19f);
            pick.size=hammer?new Vector3(1.32f,.48f,.55f):new Vector3(.74f,.52f,.74f);
            pick.isTrigger=true;
            var action=t.AddComponent<CampaignAction>();
            action.kind=CampaignAction.Kind.Part;
            action.part=part;
            var lamp=new GameObject("Workshop ember").AddComponent<Light>();
            lamp.transform.SetParent(t.transform,true);
            lamp.transform.position=spot+Vector3.up*.55f;
            lamp.color=stone?EnchantingAltar.Violet:Amber;lamp.intensity=5;lamp.range=2.82f;
        }

        void OfferSeal()
        {
            var at=memorial.position+Vector3.up*1.34f;
            DawnSeals.Offer(run.depth==2?DawnSeals.Flame:DawnSeals.Key,memorial,at,facing);
        }

        void Defeated(DamageInfo blow)
        {
            if(!Campaign.Active || Campaign.Run!=run || player.IsDead || !run.Guarded || FloorTransition.Active)return;
            if(ruskVoice)ruskVoice.Stop();
            crown.gameObject.SetActive(false);
            circle.gameObject.SetActive(false);
            cast=0;
            if(!run.gear.Defeat(run.depth))return;
            if(Campaign.GateDemo)OfferSeal();
            else
            {
                var point=Warden.transform.position+Vector3.up*1.15f;
                BindingShrine.Scatter(transform.parent,point,new Color(.22f,.96f,.85f));
                DawnSeals.Sound(point,"Undercroft/Seat",.64f,1.08f);
            }
            if(HasNext && NeedsMark)OpenFallback();
            if(!HasNext && plan.Ascent!=null)goalFloor=plan.Ascent.cell.y;
            run.Report("Warden defeated");
            run.gear.ruskFallen=true;
            OfferLoot();
            WorldCue.Gate.Play(Warden.transform.position,.72f,.73f);
            Notice("Warden Rusk has fallen",Objective,
                NeedsKeys?"Take his keys to unlock the office. His greatsword lies beside him.":Trail,7);
            if(!travel.Checkpoint())PlayerMessage.Show("Could not save the Warden victory");
        }

        Transform crown,circle;
        MeshRenderer eyes;
        NpcPerception senses;
        Light ember;
        float cooldown,cast,engaged,snap;
        int obstacles;
        const float Warning=1.58f;
        Vector3 site;

        AudioSource ruskVoice;
        float greeting;

        void IntroduceRusk(float dt,bool seen)
        {
            if(!ruskVoice)
            {
                if(!seen)return;
                ruskVoice=Warden.gameObject.AddComponent<AudioSource>();
                ruskVoice.playOnAwake=false;
                ruskVoice.spatialBlend=.32f;
                ruskVoice.minDistance=6;
                ruskVoice.dopplerLevel=0;
                ruskVoice.priority=AudioPriority.PlayerAction;
                AudioBus.Route(ruskVoice,null);
                ruskVoice.clip=Resources.Load<AudioClip>("Memories/RuskPrison");
                if(ruskVoice.clip)ruskVoice.Play();
                greeting=5.98f;
            }
            greeting=Mathf.Max(0,greeting-dt);
            if(greeting>0)engaged=Mathf.Max(engaged,greeting);
        }

        internal bool RuskSpeaking=>greeting>0 && Warden && !Warden.IsDead;

        void LateUpdate()
        {
            if(layer)layer.enabled=Campaign.Active && Campaign.Run==run && run.stage==Campaign.Stage.Expedition &&
                !player.IsDead && !FloorTransition.Active && !Hitstop.Paused;
            if(!Warden || Warden.IsDead || !crown || !eyes)return;
            if(greeting>0 && layer && layer.enabled && !FieldHUD.Hidden)
                FieldHUD.Caption("Warden Rusk   ·   "+(greeting>2.21f?"There are no prisoners here.":"Not anymore."),1,true);
            var forward=Warden.transform.forward;
            crown.SetPositionAndRotation(eyes.bounds.center-forward*.268f+Vector3.up*.073f,
                Quaternion.LookRotation(forward)*Quaternion.Euler(-90,0,0));
        }

        void Update()
        {
            if(!Campaign.Active || Campaign.Run!=run || run.stage!=Campaign.Stage.Expedition ||
                player.IsDead || FloorTransition.Active || Time.timeScale<=0 || Hitstop.Paused)return;
            run.explorationSeconds+=Time.deltaTime;
            if(!opened && plan.SecretOpened)
            {
                opened=true;
                if(run.depth<DepthAtlas.WardenDepth && !run.gear.wardenSlain)
                {
                    run.brokenOnDepth|=1<<run.depth;
                    Notice("The hidden treasury","A seal breaks on the Warden’s armour",run.trial?"The ward gives way for good.":"His strength wanes until this expedition ends.",6);
                    travel.Checkpoint();
                }
            }
            UpdateCourt();
            if(Warden && !Warden.IsDead && !Warden.damageLocked)Sentence(Time.deltaTime);
            Display(Time.deltaTime);
        }

        // A fixed footprint gives a clear sidestep window. The chain strike
        // cannot cross a closed door, chase a dodge or hit on another storey.
        void Sentence(float dt)
        {
            Vector3 delta=transform.position-Warden.transform.position;
            bool seen=senses.VisibleTargetEye && delta.sqrMagnitude<196;
            if(seen)engaged=3;
            else engaged=Mathf.Max(0,engaged-dt);
            IntroduceRusk(dt,seen);
            if(snap>0)
            {
                snap=Mathf.Max(0,snap-dt);
                float f=Mathf.SmoothStep(0,1,snap/.28f);
                circle.localScale=new Vector3(1.32f*f,1.56f*f,1.32f*f);
                if(snap<=0)circle.gameObject.SetActive(false);
                return;
            }
            if(cast>0)
            {
                cast=Mathf.Max(0,cast-dt);
                float rise=1-cast/Warning;
                circle.localScale=new Vector3(1.32f,.14f+rise*rise*1.42f,1.32f);
                if(cast>0)return;
                snap=.28f;
                WorldCue.Stop.Play(site,.63f,.72f);
                Vector3 offset=transform.position-site;
                if(Mathf.Abs(offset.y-1)<.98f && offset.x*offset.x+offset.z*offset.z<1.32f*1.32f &&
                    !Physics.Linecast(Warden.transform.position+Vector3.up,transform.position,obstacles,QueryTriggerInteraction.Ignore))
                    player.TakeDamage(new DamageInfo{amount=12,type=DamageType.Projectile,instigator=Warden.gameObject,
                        point=transform.position,direction=delta.normalized});
                cooldown=7+run.brokenSeals*1.5f;
            }
            else if(seen && (cooldown-=dt)<=0 && Mathf.Abs(delta.y-1)<2 &&
                Physics.Raycast(transform.position,Vector3.down,out var hit,1.55f,LayerMask.GetMask("Default","Ground"),QueryTriggerInteraction.Ignore) &&
                !hit.rigidbody && hit.normal.y>.84f)
            {
                site=hit.point+Vector3.up*.084f;
                circle.position=site;
                circle.localScale=new Vector3(1.32f,.1f,1.32f);
                circle.gameObject.SetActive(true);
                WorldCue.Latch.Play(site,.62f,.67f);
                cast=Warning;
            }
        }
    }
}
