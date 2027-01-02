using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        internal static Vector3 Feet(Transform target)
        {
            return target.TryGetComponent<CharacterController>(out var c)
                ?target.TransformPoint(c.center-Vector3.up*(c.height*.5f)):target.position;
        }

        // Try the bank beside an unreachable target before giving up. Don't let
        // sampling snap to the terrace above or the foot of the cliff below.
        internal static bool Pursue(NavMeshAgent agent,NavMeshQueryFilter filter,NavMeshPath route,Vector3 feet,float flank)
        {
            if(!agent.isOnNavMesh)return false;
            var radial=Vector3.ProjectOnPlane(agent.nextPosition-feet,Vector3.up).normalized;
            var side=Vector3.Cross(Vector3.up,radial);
            bool Reach(Vector3 offset){
                if(!NavMesh.SamplePosition(feet+offset,out var hit,.86f,filter) ||
                   Abs(hit.position.y-feet.y)>.78f || !agent.CalculatePath(hit.position,route) ||
                   route.status!=NavMeshPathStatus.PathComplete)return false;
                agent.isStopped=false;
                return agent.SetPath(route);
            }
            if(flank!=0 && Reach(side*flank+radial*.62f))return true;
            return Reach(Vector3.zero) || Reach(radial) || Reach(side) || Reach(-side);
        }

        // A heavy guard or a rising shade needs an open approach, not just room
        // for its capsule. Prefer the incoming trail, then try either shoulder.
        bool OpenApproach(Vector3 p,Vector3 entry,NavMeshQueryFilter filter,int mask,out Vector3 facing)
        {
            var toEntry=Vector3.ProjectOnPlane(entry-p,Vector3.up).normalized;
            for(int i=0;i<9;i++){
                facing=Quaternion.Euler(0,(i%2==0?1:-1)*i*18,0)*toEntry;
                if(!NavMesh.SamplePosition(p+facing*4,out var hit,.7f,filter) ||
                   Abs(hit.position.y-p.y)>.7f || NavMesh.Raycast(p,hit.position,out _,filter))continue;
                var delta=hit.position+Vector3.up*1.4f-(p+Vector3.up);
                if(!Physics.SphereCast(p+Vector3.up,.38f,delta.normalized,out _,delta.magnitude,mask,QueryTriggerInteraction.Ignore))
                    return true;
            }
            facing=toEntry;
            return false;
        }

        Vector3? hauntedSeam;
        float checkSeam;
        void WatchSeam()
        {
            if(!hauntedSeam.HasValue || !explorer || !explorer.player || Time.time<checkSeam)return;
            checkSeam=Time.time+.18f;
            var spot=hauntedSeam.Value;
            var hero=explorer.player;
            if((hero.position-spot).sqrMagnitude>40 || !hero.TryGetComponent<FirstPersonController>(out var motor)
                || !motor.cam || !hero.TryGetComponent<Health>(out var hp) || hp.IsDead)return;
            var eye=motor.cam;
            var delta=spot+Vector3.up-eye.position;
            int solid=Solid | (1<<LayerMask.NameToLayer("DoorBarred"));
            if(delta.sqrMagnitude<5 || delta.sqrMagnitude>36 || Abs(delta.y)>1.65f ||
               Vector3.Dot(eye.forward,delta.normalized)<.6f ||
               Physics.SphereCast(eye.position,.21f,delta.normalized,out _,delta.magnitude,solid,QueryTriggerInteraction.Ignore) ||
               Physics.CheckSphere(spot+Vector3.up,1.8f,1<<LayerMask.NameToLayer("NPC"),QueryTriggerInteraction.Ignore))return;
            hauntedSeam=null;
            ShadowSpirit.Rise(transform,hp,eye,spot,Vector3.zero,solid,1,0);
        }

        readonly List<Vector3> camps=new();
        readonly List<MeshRenderer> seams=new();

        // The cavern is outside the room grid. Reserve only connected, dry
        // ground for finds and nests, and keep the first bend free of enemies.
        internal void Populate(DungeonGenerator gen,Transform actors,PlayerRoomTracker player,DungeonPopulation stock,DungeonNavBaker baker,int depth)
        {
            var art=Resources.Load<GrottoCollection>("GrottoCollection");
            if(!art || branch==null || gen.Cavern!=branch)return;
            var random=new System.Random(gen.DecorSalt(80439));
            var filter=new NavMeshQueryFilter{agentTypeID=0,areaMask=NavMesh.AllAreas};
            var route=new NavMeshPath();
            if(!NavMesh.SamplePosition(transform.TransformPoint(0,3,0),out var entry,1.5f,filter))return;
            var mask=LayerMask.GetMask("Default","Props","NPC","Destructible");
            var reserved=new List<Vector3>();
            Vector3 Local(Vector2 p)=>new Vector3(Hand*p.x,0,p.y);
            Vector3 Stream(float z)=>new Vector3(Hand*Course(z),0,z);

            bool Place(Vector3 center,float min,float max,float size,bool dry,out Vector3 world,bool cacheSite=false,float height=0,bool open=false,bool reading=false,bool pool=false)
            {
                for(int i=0;i<72;i++){
                    float a=i*2.39996f;
                    float r=Lerp(min,max,i/71f);
                    var q=center+new Vector3(r*Cos(a),0,r*Sin(a));
                    q.y=Ground(q.x,q.z);
                    if(q.z<10 || !NavMesh.SamplePosition(transform.TransformPoint(q),out var nav,.68f,filter))continue;
                    var p=nav.position;
                    var local=transform.InverseTransformPoint(p);
                    if(pool && !DeepWater(p))continue;
                    if(open && !OpenApproach(p,entry.position,filter,mask,out _))continue;
                    if(height>0){
                        if(local.z<11.5f || reserved.Exists(t=>(p-t).sqrMagnitude<7) ||
                           faults.Exists(f=>(local-f.impact).sqrMagnitude<4) ||
                           (fungus && (p-fungus.bounds.center).sqrMagnitude<7) ||
                           Physics.CheckCapsule(p+Vector3.up*(size+.18f),p+Vector3.up*Max(size+.18f,height-size),size,mask,QueryTriggerInteraction.Ignore))
                            continue;
                    }
                    if(dry && (Clearance(local)<size+.04f || Bank(local.x*Hand,local.z)>-.32f))continue;
                    if(!Physics.Raycast(p+Vector3.up*.42f,Vector3.down,out var floor,.82f,1,QueryTriggerInteraction.Ignore)
                        || floor.normal.y<(dry?.92f:.76f))continue;
                    p=floor.point;
                    if(reserved.Exists(t=>(t-p).sqrMagnitude<2.3f)||
                       Physics.CheckSphere(p+Vector3.up*(size+.13f),size,mask,QueryTriggerInteraction.Ignore))continue;
                    // Allow space for an open lid and a level, unobstructed approach.
                    if(cacheSite){
                        var front=Vector3.ProjectOnPlane(transform.TransformPoint(center)-p,Vector3.up).normalized;
                        if(!NavMesh.SamplePosition(p+front*1.65f,out var approach,.58f,filter) ||
                           NavMesh.Raycast(nav.position,approach.position,out _,filter) ||
                           Physics.CheckSphere(p+Vector3.up*.96f,.44f,mask,QueryTriggerInteraction.Ignore) ||
                           Physics.Linecast(approach.position+Vector3.up*1.5f,p+Vector3.up*.42f,mask,QueryTriggerInteraction.Ignore))continue;
                    }
                    if(reading){
                        var facing=Vector3.ProjectOnPlane(entry.position-p,Vector3.up).normalized;
                        bool accessible=false;
                        for(int j=0;j<8;j++){
                            var eye=p+Quaternion.Euler(0,j*45,0)*facing*1.45f;
                            if(!NavMesh.SamplePosition(eye,out var stand,.58f,filter) ||
                               NavMesh.Raycast(stand.position,nav.position,out _,filter))continue;
                            var look=p+Vector3.up*.24f-(stand.position+Vector3.up*1.55f);
                            if(Physics.SphereCast(stand.position+Vector3.up*1.55f,.18f,look.normalized,out _,look.magnitude,mask,QueryTriggerInteraction.Ignore))continue;
                            accessible=true;
                            break;
                        }
                        if(!accessible)continue;
                    }
                    if(!NavMesh.SamplePosition(entry.position,out var start,1.35f,filter) ||
                       !NavMesh.CalculatePath(start.position,nav.position,filter,route) ||
                       route.status!=NavMeshPathStatus.PathComplete)continue;
                    world=dry?p:nav.position;
                    reserved.Add(p);
                    return true;
                }
                world=default;
                return false;
            }

            // Keep discoveries on a separate roll so changing the loot table
            // doesn't change the size or behaviour of the local pack.
            var finds=new System.Random(gen.DecorSalt(80462));
            bool FallsSite(out Vector3 point)
            {
                point=default;
                var goal=transform.TransformPoint(Hand*Course(PoolZ),Level(PoolZ)+.12f,PoolZ+5.46f);
                var up=Vector3.up;
                if(!NavMesh.SamplePosition(goal,out var at,.46f,filter) ||
                   !NavMesh.SamplePosition(goal-transform.forward*1.65f,out var approach,.55f,filter) ||
                   !NavMesh.CalculatePath(entry.position,approach.position,filter,route) ||
                   route.status!=NavMeshPathStatus.PathComplete || NavMesh.Raycast(approach.position,at.position,out _,filter) ||
                   !Physics.Raycast(goal+up*.42f,-up,out var ground,.76f,1,QueryTriggerInteraction.Ignore) ||
                   ground.normal.y<.95f || Physics.CheckCapsule(ground.point+up*.63f,ground.point+up*1.26f,.58f,mask,QueryTriggerInteraction.Ignore))return false;
                point=ground.point;
                reserved.Add(point);
                return true;
            }

            var survey=art.expedition?art.expedition.transform:null;
            // Strip the prop scripts from the art. The book should never open
            // the old armoury, and the bones aren't a dormant enemy.
            GameObject Relic(string id,Vector3 point,float width,string name)
            {
                var src=id=="Lantern" && art.lantern?art.lantern.GetComponentInChildren<MeshFilter>()?.transform:
                    survey?survey.Find(id):null;
                if(!src || !src.TryGetComponent<MeshFilter>(out var filterMesh) ||
                   !src.TryGetComponent<MeshRenderer>(out var renderer))return null;
                var go=new GameObject(name);
                go.transform.SetParent(transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=filterMesh.sharedMesh;
                var copy=go.AddComponent<MeshRenderer>();
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                    if(materials[i] && relics.TryGetValue(materials[i],out var local))materials[i]=local;
                copy.sharedMaterials=materials;
                go.transform.rotation=transform.rotation*Quaternion.Euler(0,finds.Next(-35,36),0)*
                    (id=="LostTome"?Quaternion.identity:id=="Lantern"?src.rotation:src.localRotation);
                go.transform.localScale=src.localScale;
                var bounds=copy.bounds;
                go.transform.localScale*=width/Max(.001f,Max(bounds.size.x,bounds.size.z));
                bounds=copy.bounds;
                go.transform.position+=point-bounds.center+Vector3.up*(bounds.extents.y-.008f);
                return go;
            }

            Vector3 goalSite=Local(path[Layout==CavernType.Gallery || Layout==CavernType.Chambers?5:path.Length-5]);
            Vector3 prize=default;
            bool secret=BehindFalls && FallsSite(out prize);
            bool placed=secret;
            bool spur=false;
            if(!placed && !BehindFalls){
                placed=Place(goalSite,.78f,3.6f,.54f,true,out prize,true);
                spur=placed;
            }
            for(int i=camps.Count-1;!placed && i>=-1;i--){
                goalSite=i>=0?camps[i]:Local(path[path.Length-4]);
                placed=Place(goalSite,1.35f,4.3f,.54f,true,out prize,true);
            }
            if(placed && art.chest){
                var face=secret?-transform.forward:Vector3.ProjectOnPlane(transform.TransformPoint(goalSite)-prize,Vector3.up);
                var go=Instantiate(art.chest,prize-Vector3.up*.03f,
                    Quaternion.LookRotation(face)*art.chest.transform.rotation,transform);
                go.name=secret?"Beyond the falls":"Expedition cache";
                var hinge=go.GetComponent<ChestHinge>();
                hinge.BehindWaterfall=secret;
                TreasureChest.StockExpedition(hinge,finds,Layout,gen.Loot);
                if(secret){
                    var side=transform.right*(finds.Next(2)==0?-1:1);
                    Relic("Lantern",prize+side*.83f+transform.forward*.09f,.27f,"Mara's lamp");
                    Relic("Sacks",prize-side*.84f+transform.forward*.18f,.62f,"Dry stores");
                    Relic("cup_normal_p",prize-side*.71f-transform.forward*.38f,.18f,"Porter's cup");
                    Relic("debris_bones_02",prize+side*.84f-transform.forward*.65f,.74f,"The last porter");
                }
                string clue=secret?Layout switch {
                    CavernType.Cathedral=>"Something counts our footsteps. I waited for it to sleep and hid the chest behind the broad falls at the river’s end.",
                    CavernType.Flooded=>"Cross where the water runs deep and still. The chest is on dry stone behind the far waterfall. Keep the storm rod wrapped.",
                    _=>"I heard Mara singing behind the far waterfall. I took the chest through the curtain of water. There was only her lantern."
                }:spur?Layout switch {
                    CavernType.Chambers=>"The porters took the chest into the side chamber. They found eggs there. This morning the sacks began to move.",
                    CavernType.Gallery=>"We followed the crystal seam into a dead end and stowed the chest there. Six lamps came in. Seven shadows went out.",
                    _=>"We hauled the chest up onto the high bank. We heard feet on the ridge. They whistle with our voices."
                }:"I left the chest by our last camp. The lamp still burns. We ran out of oil three days ago.";
                bool alternate=(gen.DecorSalt(80463)&1)!=0;
                if(Layout==CavernType.Ravine && transform.InverseTransformPoint(prize).y>1)
                    clue=alternate?"I can see our chest on the high bank. The ledge has cracked clean through. Take the long way round.":
                        "We hauled the chest up onto the high bank. We heard feet on the ridge. They whistle with our voices.";
                else if(alternate && (secret || spur))clue=Layout switch {
                    CavernType.Cathedral=>"Three blows from below and the roof came down. My brother carried the chest behind the far falls. I still hear him knocking.",
                    CavernType.Flooded=>"The current took our ropes. I tied the lamp to my belt and carried the chest through the falls at the end of the river.",
                    CavernType.WeepingGrotto=>"The far waterfall hides a dry shelf. I left our chest there with Mara. She asked me to leave the light on.",
                    CavernType.Chambers=>"I dragged the chest down the side passage. The clicking stopped when I stopped. It started again while I was writing.",
                    CavernType.Gallery=>"The seam ends in a blind chamber. Our chest is there. If you see my shadow on the way out, leave it behind.",
                    _=>clue
                };
                // Leave a readable lead at a reachable surviving camp.
                for(int i=0;i<=camps.Count;i++){
                    var point=i<camps.Count?camps[i]:Local(path[2]);
                    if(!Place(point,1.08f,3.8f,.32f,true,out var spot,reading:true))continue;
                    var book=Relic("LostTome",spot,.5f,"Survey journal");
                    if(!book)break;
                    book.layer=LayerMask.NameToLayer("Props");
                    var shape=book.AddComponent<BoxCollider>();
                    shape.isTrigger=true;
                    var journal=book.AddComponent<SurveyJournal>();
                    journal.entry=clue;
                    surveySites.Add((transform.InverseTransformPoint(spot),Feature.Journal));
                    journal.enabled=false;
                    var lamp=transform.InverseTransformPoint(spot);
                    Lamp(Hand*lamp.x,lamp.y+.63f,lamp.z,1.85f,1.48f,new Color(1,.61f,.28f));
                    break;
                }
            }

            // Spend points only on viable positions. A quiet branch can still contain eggs and loot.
            int budget=Layout switch {
                CavernType.WeepingGrotto=>random.Next(3)==0?0:2,
                CavernType.Gallery=>4,
                CavernType.Cathedral=>8,
                CavernType.Flooded=>7,
                _=>6
            };
            budget=Min(budget,2+depth);
            bool inhabited=budget>0;
            var slime=stock.slime;
            bool sideRoom=Layout==CavernType.Gallery || Layout==CavernType.Chambers;
            var lair=Local(path[sideRoom?5:path.Length-4]);
            // Reserve the blind spur for the apparition before secondary
            // decorations and foragers can consume its only clear sightline.
            if(stock.hollowShades.Available && Layout==CavernType.Gallery && budget>=2){
                if(Place(lair,.5f,4.4f,.42f,true,out var haunt,height:1.8f,open:true) ||
                   Place(Local(path[4]),.4f,3.5f,.42f,true,out haunt,height:1.8f,open:true))
                    hauntedSeam=haunt;
                else if(placed){
                    // A narrow blind end can fit the cache but no four-metre
                    // patrol lane. A shade can rise on the clear approach.
                    var front=Vector3.ProjectOnPlane(transform.TransformPoint(goalSite)-prize,Vector3.up).normalized;
                    if(NavMesh.SamplePosition(prize+front*1.65f,out var approach,.58f,filter) &&
                       !Physics.CheckCapsule(approach.position+Vector3.up*.5f,approach.position+Vector3.up*1.58f,
                           .34f,mask,QueryTriggerInteraction.Ignore)){
                        hauntedSeam=approach.position;
                        reserved.Add(approach.position);
                    }
                }
                if(hauntedSeam.HasValue){budget-=2;stock.hollowShades.placed++;}
            }
            if(Layout!=CavernType.Gallery && art.egg && Place(lair,1.68f,3.25f,.44f,true,out var nest)){
                for(int i=0;i<4;i++){
                    float scale=i==0?.82f:.39f+.07f*i;
                    float angle=i*2.094f;
                    Vector3 eggPos=nest+(i==0?Vector3.zero:new Vector3(Cos(angle),0,Sin(angle))*.67f);
                    if(!Physics.Raycast(eggPos+Vector3.up*.46f,Vector3.down,out var hit,.92f,1,QueryTriggerInteraction.Ignore)
                        || hit.normal.y<.7f || Clearance(transform.InverseTransformPoint(hit.point))<.22f)continue;
                    var sac=Instantiate(art.egg,hit.point-hit.normal*.045f,
                        Quaternion.FromToRotation(Vector3.forward,hit.normal)*Quaternion.AngleAxis(i*107,Vector3.forward),transform);
                    sac.transform.localScale*=scale;
                    sac.name="Silk clutch";
                    SpiderEgg.Attach(sac,branch.Cell,i==0);
                }
                int guards=Layout==CavernType.Chambers && depth>=3?2:
                    Layout==CavernType.Ravine || Layout==CavernType.Flooded || (Layout==CavernType.Cathedral && depth>=5)?1:0;
                if(stock.stoneSpiders.overrideDefaults || !stock.stoneSpiders.Available)guards=Min(stock.stoneSpiders.Size,stock.stoneSpiders.Left);
                for(int i=0;i<guards && budget>=2;i++)
                    if(Place(transform.InverseTransformPoint(nest),1.62f,3.3f,.36f,false,out var landing,height:.76f) &&
                       DungeonRat.NestGuard(actors,player,random,landing,filter,i==0)){budget-=2;stock.stoneSpiders.placed++;}
            }

            bool Resident(GameObject prefab,string title,Vector3 site,int cost,bool wet=false,bool patrol=false)
            {
                if(!prefab || budget<cost)return false;
                var rule=prefab==stock.slime?stock.slimes:prefab==stock.skeleton?stock.unarmedSkeletons:
                    prefab==baker.npcPrefab?stock.goblins:stock.kobolds;
                if(!rule.Available)return false;
                var nav=prefab.GetComponent<NavMeshAgent>();
                filter.agentTypeID=nav.agentTypeID;
                var capsule=prefab.GetComponent<CharacterController>();
                float radius=Max(cost>=5?.68f:.33f,nav.radius,capsule?capsule.radius:0);
                if(!Place(site,wet?.1f:1,wet?3:4.8f,radius,!wet,out var pos,height:Max(nav.height,capsule?capsule.height:0),open:cost>=5))return false;
                Vector3 facing=Vector3.ProjectOnPlane(entry.position-pos,Vector3.up).normalized;
                if(cost>=5)OpenApproach(pos,entry.position,filter,mask,out facing);
                rule.placed++;
                var mob=Instantiate(prefab,pos,Quaternion.LookRotation(facing),actors);
                mob.name=title;
                DungeonPopulation.Veteran(mob.transform,depth);
                var end=pos;
                var duty=wet?DungeonPopulation.Duty.Forage:DungeonPopulation.Duty.Guard;
                if(patrol && NavMesh.SamplePosition(pos+facing*4,out var other,1.2f,filter)
                    && transform.InverseTransformPoint(other.position).z>10 && Abs(pos.y-other.position.y)<.9f
                    && !NavMesh.Raycast(pos,other.position,out _,filter)){
                    duty=DungeonPopulation.Duty.Patrol;
                    end=other.position;
                }
                if(prefab==stock.skeleton && SkeletonAmbush.Place(mob,player,SkeletonAmbush.Rest.Fallen,3.8f))
                    pos=mob.transform.position;
                var brain=mob.GetComponent<NpcBrain>();
                brain.post=new DungeonPopulation.Post(duty,pos,facing,end);
                brain.cavern=this;
                var senses=mob.GetComponent<NpcPerception>();
                senses.viewRadius=Min(senses.viewRadius,wet?6.5f:10);
                senses.maxHearRadius=Min(senses.maxHearRadius,wet?5:8);
                if(mob.TryGetComponent<KoboldEncounter>(out var kobold)){
                    kobold.Sentry=!patrol;
                    kobold.Scout=patrol;
                }
                budget-=cost;
                return true;
            }

            var camp=camps.Count>0?camps[0]:Local(path[path.Length-5]);
            var farBank=Local(path[path.Length-5]);
            if(trollDen && art.chest && StockDen(actors,entry.position,filter,mask,art.chest,finds,gen.Loot,out var hoard)){
                budget=Max(0,budget-5);
                stock.cavernTrolls.placed++;
                reserved.Add(hoard);
                Vector3 apron=hoard+transform.right*Hand;
                Relic("debris_bones_02",apron+transform.forward*.89f,.87f,"Stripped bones");
                Relic("Sacks",hoard-transform.forward*.94f,.66f,"Plunder");
            }
            if(Layout==CavernType.Gallery){
                if(depth>=stock.skeletonDepth)Resident(stock.skeleton,"Lost Prospector",camp,2);
            }
            if(Layout==CavernType.Ravine && depth>=baker.koboldMinDepth && baker.koboldPrefab){
                Resident(baker.koboldPrefab.gameObject,"Ridge Sentry",farBank,2);
                Resident(baker.koboldPrefab.gameObject,"Ridge Scout",Local(path[3]),2,patrol:true);
            }
            if(Layout==CavernType.Chambers || Layout==CavernType.Cathedral || Layout==CavernType.Flooded)
                Resident(baker.npcPrefab,"Cavern Scavenger",Layout==CavernType.Flooded?farBank:camp,2,patrol:true);
            // Only the lower basin is flat enough to hide both eyes at the waterline.
            // Spend a slime slot when possible and keep the bank encounter in richer caves.
            filter.agentTypeID=0;
            var poolSite=Stream(PoolZ-1.42f);
            bool ambush=stock.stoneToads.Available && inhabited && river && (stock.stoneToads.Need>0 || Layout==CavernType.Flooded || gen.DecorSalt(80445)%4!=0) &&
                Place(poolSite,.65f,3.6f,.5f,false,out var hidden,height:.98f,pool:true) &&
                StoneToad.Spawn(actors,player,hidden,entry.position,this);
            if(ambush){budget=Max(0,budget-1);stock.stoneToads.placed++;}
            int banks=stock.stoneToads.Groups(DungeonPopulation.CampaignEncounters && depth==2 && ambush?0:1);
            for(int i=0;i<banks && inhabited && ((!ambush && i==0) || budget>0);i++)
            {
                var reach=Stream(16+4*(i/stock.stoneToads.Size%3));
                if(!(Place(reach,1.25f,4.8f,.52f,true,out var bank,height:.95f) ||
                    Place(Stream(PoolZ),1.25f,4.8f,.52f,true,out bank,height:.95f)) ||
                    !StoneToad.Spawn(actors,player,bank,transform.TransformPoint(reach)))break;
                stock.stoneToads.placed++;
                budget=Max(0,budget-1);
            }
            int pools=Layout==CavernType.Flooded?3:Layout==CavernType.WeepingGrotto?1:2;
            for(int i=0;i<pools && budget>0;i++)
                Resident(slime,"Spring Slime",Stream(i==0?PoolZ:i==1?18:SpringZ),1,true);
            // A lost traveller's last supplies. Use actual pickups, so a full
            // belt leaves them in the world and slimes can still find them.
            filter.agentTypeID=0;
            var trail=Layout==CavernType.Chambers?lair:camps.Count>1?camps[1]:Local(path[path.Length-5]);
            if(Place(trail,1.1f,3.6f,.29f,true,out var remains)){
                Relic("debris_bones_02",remains,.82f,"Abandoned porter");
                var choice=finds.Next(3);
                var item=Resources.Load<GameObject>("CombatProps/"+(choice==0?"Lockpick":choice==1?"ManaFlask":"HealingFlask"));
                for(int i=0;item && i<8;i++){
                    var p=remains+Quaternion.Euler(0,i*45,0)*transform.right*.56f;
                    if(!Physics.Raycast(p+Vector3.up*.3f,Vector3.down,out var floor,.6f,1,QueryTriggerInteraction.Ignore) ||
                       floor.normal.y<.94f || Physics.CheckSphere(floor.point+Vector3.up*.2f,.17f,mask,QueryTriggerInteraction.Ignore) ||
                       !NavMesh.SamplePosition(floor.point,out _,.34f,filter))continue;
                    Instantiate(item,floor.point+Vector3.up*.012f,transform.rotation,transform).name="Porter's last supply";
                    break;
                }
            }
            Vector3 Shore(float z,float side){
                var q=Stream(z);
                q.x+=Hand*side*(Width(z)+.72f);
                q.y=Ground(q.x,z);
                return q;
            }
            CavernToadlet.Scatter(actors,player,this,new[]{Shore(12,1),Shore(17,-1),Shore(22,1),
                Shore(27,-1),Shore(29,1),Shore(15,1)},gen.DecorSalt(80448),stock.toadlets);
            lights=GetComponentsInChildren<Light>().Where(l=>l.enabled).ToArray();
            if(Layout==CavernType.Gallery || (gen.DecorSalt(80440)&int.MaxValue)%5==2){
                filter.agentTypeID=0;
                MeshRenderer best=null;
                float nearest=float.PositiveInfinity;
                foreach(var seam in seams){
                    var p=seam.transform.position;
                    var local=transform.InverseTransformPoint(p);
                    if(local.z<12 || !NavMesh.SamplePosition(p,out var hit,1.2f,filter) ||
                       !NavMesh.CalculatePath(entry.position,hit.position,filter,route) ||
                       route.status!=NavMeshPathStatus.PathComplete)continue;
                    float score=(local-lair).sqrMagnitude;
                    if(score>=nearest)continue;
                    nearest=score;best=seam;
                }
                if(best)best.gameObject.AddComponent<GrottoBloom>();
            }
            // Only expose silver on a seam the player can approach from the entrance.
            if(!CoopSession.Live)
            {
                filter.agentTypeID=0;
                int left=depth>=8?2:1;
                Vector3? previous=null;
                foreach(var seam in seams)
                {
                    if(!seam || seam.GetComponent<GrottoBloom>())continue;
                    var p=seam.transform.position;
                    if(previous.HasValue && (p-previous.Value).sqrMagnitude<25)continue;
                    if(!NavMesh.SamplePosition(p,out var approach,1.25f,filter) ||
                        !NavMesh.CalculatePath(entry.position,approach.position,filter,route) ||
                        route.status!=NavMeshPathStatus.PathComplete)continue;
                    seam.gameObject.AddComponent<GrottoBloom>().Silver();
                    previous=p;
                    if(--left==0)break;
                }
            }
        }
    }
}

