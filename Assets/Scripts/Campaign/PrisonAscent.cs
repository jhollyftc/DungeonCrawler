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
        int goalFloor;
        bool hasClue;
        SoulTravel travel;
        Campaign.Record run;
        Health player;
        Transform memorial;
        Vector3 center, facing;
        bool opened;
        internal Health Warden {get;private set;}
        internal static string Name(int depth)=>DepthAtlas.Current.At(depth)?.title??"The prison depths";
        string MainGoal=>run.depth>=Campaign.Summit && !run.Guarded?"Return to Sanctuary":
            DepthAtlas.Current.At(run.depth)?.objective??"Explore the dungeon";
        string Objective=>MainGoal+(map?"   ·   Floor "+map.FloorNumber(goalFloor):"");
        internal string Journal=>Objective+"\n"+Trail;
        string Trail
        {
            get
            {
                if(run.trial && plan.Road==null || run.depth==2 && (plan.Passage==null || DepthCrossing.Unavailable))
                    return "Use the brass mark in the last hall.";
                if(run.trial && !opened)return "Fight or sneak past the patrols. Look for the blue arch in the last hall.";
                if(run.depth>Campaign.Summit)return "Return home to choose a landing.";
                if(run.depth==DepthAtlas.WardenDepth)
                {
                    if(!run.Guarded)return Campaign.GateDemo && (run.gear.recoveredSeals&DawnSeals.Key)==0?"Take the seal from the Warden’s mark.":"Walk back or recall. Read the register at the Sanctuary route stone.";
                    return run.brokenSeals switch { 2=>"Both seals broken.", 1=>"One seal broken.", _=>"Two seals guard the Warden." };
                }
                if(opened)return "Treasury open. Search the chest.";
                if(run.depth==2 && plan.Passage!=null)return "Seek the carved arch. Pull the iron lever between the two flights.";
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
            goalFloor=run.depth==2 && plan.Passage!=null?plan.Passage.cell.y:room.Bounds.yMin;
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
            if(run.trial || run.depth==2 && plan.Passage==null)OpenFallback();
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
            if(run.Guarded)Summon();
            if(Campaign.GateDemo && (run.depth==2 || run.depth==DepthAtlas.WardenDepth && !run.Guarded))OfferSeal();
            ShowGoal();
        }

        // Emergency doorway for an enclosed legacy layout with no exterior
        // wall. It can only advance the prologue or descend. It cannot bank loot.
        internal void OpenFallback()
        {
            if(!memorial || memorial.TryGetComponent<CampaignAction>(out _))return;
            var node=memorial.gameObject;
            node.layer=LayerMask.NameToLayer("Props");
            var use=node.AddComponent<CampaignAction>();
            use.kind=CampaignAction.Kind.Passage;
            use.label=run.trial?"Enter Sanctuary":"Descend to Depth 3";
            var hit=node.AddComponent<BoxCollider>();
            hit.center=new Vector3(0,.06f,0);
            hit.size=new Vector3(1.6f,.1f,1.6f);
            hit.isTrigger=true;
        }

        internal void UseFallback()
        {
            if(!Campaign.Active || Campaign.Run!=run || run.stage!=Campaign.Stage.Expedition ||
               FloorTransition.Active || player.IsDead || !GetComponent<CampaignInventory>().ReadyForRecall)return;
            if(run.trial && plan.Road==null)
            {
                if(FloorTransition.Begin(1,1,run.seed,.43f,true))Campaign.ReachSanctuary(gameObject);
            }
            else if(run.depth==2 && (plan.Passage==null || DepthCrossing.Unavailable))
            {
                int seed=DungeonExitPortal.DeriveSeed(run.seed,3);
                if(FloorTransition.Begin(2,3,seed,.62f))Campaign.Depart(gameObject,3,seed);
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
                if(plan.Passage?.cell==c || plan.Road?.cell==c)score+=400;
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
            if(Warden)Destroy(Warden.gameObject);
            if(memorial)Destroy(memorial.gameObject);
            if(layer)Destroy(layer.gameObject);
            Destroy(this);
        }

        internal void Remember(ExpeditionMemory memory)
        {
            if(Warden && !Warden.IsDead)
            {
                memory.wardenLife=Warden.Current;
                memory.wardenPosition=Warden.transform.position;
            }
        }

        void Summon()
        {
            var template=Resources.Load<GameObject>("ArmoredSkeleton");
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
            Vector3 place=center;
            if(wounded && (mem.wardenPosition-center).sqrMagnitude<225 && Open(mem.wardenPosition,out var saved))place=saved.position;
            else for(int i=0;i<24;i++)
            {
                var trial=center+Quaternion.Euler(0,(i%12)*150,0)*facing*(i<12?2.34f:1.55f);
                if(!Open(trial,out var spot) || Physics.Linecast(center+Vector3.up,spot.position+Vector3.up,1,QueryTriggerInteraction.Ignore))continue;
                place=spot.position;
                break;
            }
            if(place==center && NavMesh.SamplePosition(center,out var near,1.8f,filter))place=near.position;
            var mob=Instantiate(template,place,Quaternion.LookRotation(facing));
            mob.name="The Prison Warden";
            var brain=mob.GetComponent<NpcBrain>();
            brain.temperament=NpcBrain.Temperament.Persistent;
            brain.post=new DungeonPopulation.Post(DungeonPopulation.Duty.Guard,place,facing,center);
            mob.GetComponent<SkeletonBreakup>().Conjured=true;
            Warden=mob.GetComponent<Health>();
            Warden.max=118-18*run.brokenSeals;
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
            run.Report("Warden defeated");
            run.gear.stored.Add(Possession.New("Gatewarden"));
            WorldCue.Gate.Play(Warden.transform.position,.72f,.73f);
            Notice("The chains fall","Gatewarden sent to your stash",Campaign.GateDemo?
                "Claim the seal at the brass mark. Take the stairs home or recall.":
                "Warden seal earned. Walk back or recall to Sanctuary.",9);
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

        void LateUpdate()
        {
            if(layer)layer.enabled=Campaign.Active && Campaign.Run==run && run.stage==Campaign.Stage.Expedition &&
                !player.IsDead && !FloorTransition.Active && !Hitstop.Paused;
            if(!Warden || Warden.IsDead || !crown || !eyes)return;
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
            if(Warden && !Warden.IsDead)Sentence(Time.deltaTime);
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
