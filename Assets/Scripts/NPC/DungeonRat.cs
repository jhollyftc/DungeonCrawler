using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public sealed partial class DungeonRat : MonoBehaviour
    {
        public bool Giant { get; private set; }
        StoneSpiderMotion spider;
        SpiderHunt hunt;
        internal enum State { Idle, Run, Threat, Bite, Recover, Hurt, Dead, Web }
        State state;
        PlayerRoomTracker tracker;
        Health target, hp;
        NavMeshAgent agent;
        float baseSpeed;
        internal float ElementSpeed { get; set; }=1f;
        NavMeshQueryFilter filter;
        System.Random rng;
        Vector3 home, previous, strike;
        Transform model, gazeTarget;
        readonly Vector3[] opticalAxis=new Vector3[2];
        readonly Quaternion[] gaze={Quaternion.identity,Quaternion.identity};
        SkinnedMeshRenderer skin;
        AudioClip snap, squeal;
        float since, next, cooldown, phase, gait, speed, sense, fleeUntil;
        int walls;
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        static Vector3 Flat(Vector3 v)=>new Vector3(v.x,0,v.z);

        internal static void Populate(DungeonVisualizer vis,DungeonGenerator gen,Transform root,PlayerRoomTracker player,
            int smallLimit,int largeLimit,int crawler,List<PrisonSpec> prisons,float prisonShare,float spiderShare)
        {
            if (!player || (smallLimit+largeLimit<=0 && prisonShare<=0 && spiderShare<=0)) return;
            var source=Resources.Load<GameObject>("Burrow/Vermin");
            var fur=Resources.Load<Material>("Burrow/BurrowFur");
            if (!source || !fur) return;
            var random=new System.Random(gen.DecorSalt(41377));
            var brute=Resources.Load<GameObject>("Burrow/Giant");
            var coat=Resources.Load<Material>("Burrow/TunnelCoat");
            var spiderModel=Resources.Load<GameObject>("StoneSpider/StoneSpider");
            var shell=Resources.Load<Material>("StoneSpider/StoneShell");
            int tunnelCount=0,spiders=0;
            var occupied=new List<Vector3>();
            var walls=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            var floor=new List<Vector3Int>();
            var grid=gen.Grid;
            for(int i=0;i<grid.Length;i++)
            {
                if(grid[i]!=CellType.Hallway)continue;
                var c=grid.Position(i);
                if(!gen.IsCrawlwayCell(c) && !gen.IsChamberCell(c) && !gen.IsAlcoveCell(c) &&
                   !gen.IsManholeOpening(c) && gen.RoomAt(c)==null) floor.Add(c);
            }
            void Shuffle(List<Vector3Int> cells)
            {
                for(int i=cells.Count-1;i>0;i--){
                    int j=random.Next(i+1);
                    (cells[i],cells[j])=(cells[j],cells[i]);
                }
            }
            bool TrySpawn(Vector3Int c,bool giant,bool prison=false,SpiderEgg nest=null,Vector3 offset=default,bool overhead=false)
            {
                var filter=new NavMeshQueryFilter{agentTypeID=giant && !prison?crawler:0,areaMask=NavMesh.AllAreas};
                Vector3 center=vis.transform.position+new Vector3(c.x+.5f,c.y,c.z+.5f)*vis.cellSize;
                if(!NavMesh.SamplePosition(center+offset,out var hit,.52f,filter))return false;
                var p=hit.position;
                if(nest && (Vector3.Distance(p,nest.transform.position)>3.55f || Mathf.Max(Mathf.Abs(p.x-center.x),Mathf.Abs(p.z-center.z))>vis.cellSize*.46f))return false;
                foreach(var q in occupied)if((q-p).sqrMagnitude<(nest?1.32f:giant?20:32))return false;
                if(Physics.CheckSphere(p+Vector3.up*.36f,nest?.36f:.265f,walls|(1<<LayerMask.NameToLayer("NPC")),QueryTriggerInteraction.Ignore))return false;
                occupied.Add(p);
                if(giant && !prison)tunnelCount++;
                bool stone=nest || (giant && !prison && spiderModel && shell && Mathf.RoundToInt(tunnelCount*spiderShare)>spiders);
                if(stone && !prison)spiders++;
                var rat=CreateCritter(root,player,random,p,filter,giant,stone,
                    stone?"Stone Spider":prison?"Prison Rat":giant?"Crawlway Rat":"Hall Rat",
                    stone?spiderModel:giant?brute:source,stone?shell:giant?coat:fur);
                if(overhead)rat.TryHang(center);
                rat.gameObject.SetActive(true);
                return true;
            }
            int large=0,small=0;
            var tunnels=new List<Vector3Int>();
            foreach(var network in gen.Crawlways)
            {
                var cells=new List<Vector3Int>(network.Cells);
                cells.RemoveAll(c=>network.ManholeAt(c)||network.MouthAt(c,out _));
                Shuffle(cells);
                tunnels.AddRange(cells);
                foreach(var c in cells) if(large<largeLimit && TrySpawn(c,true)){large++;break;}
            }
            Shuffle(tunnels);
            foreach(var c in tunnels)if(large<largeLimit && TrySpawn(c,true))large++;
            Shuffle(floor);
            foreach(var c in floor)if(small<smallLimit && TrySpawn(c,false))small++;
            int guards=0;
            var guarded=new HashSet<Vector3Int>();
            if(spiderModel && shell && spiderShare>0)
            {
                var eggs=vis.GetComponentsInChildren<SpiderEgg>();
                foreach(var prison in prisons)
                {
                    int count=0,desired=random.Next(4)==0?3:2;
                    foreach(var egg in eggs)
                    {
                        if(egg.Cell!=prison.MouthCell)continue;
                        foreach(var tile in prison.Interior(gen))
                        {
                            var centre=vis.transform.position+new Vector3(tile.x+.5f,tile.y,tile.z+.5f)*vis.cellSize;
                            if(Flat(centre-egg.transform.position).sqrMagnitude>18f)continue;
                            int phase=random.Next(8);
                            for(int n=0;n<17;n++)
                            {
                                var offset=n==16?Vector3.zero:Quaternion.Euler(0,(n+phase)*45,0)*Vector3.forward*(n<8?1.07f:.72f);
                                if(!TrySpawn(tile,true,true,egg,offset,count==0))continue;
                                guarded.Add(prison.MouthCell);
                                guards++;
                                if(++count>=desired)break;
                            }
                            if(count>=desired)break;
                        }
                        if(count>=desired)break;
                    }
                }
            }
            int jailed=0,goal=Mathf.RoundToInt(prisons.Count*prisonShare);
            foreach(var prison in prisons)
            {
                if(jailed>=goal)break;
                if(guarded.Contains(prison.MouthCell))continue;
                foreach(var tile in prison.Interior(gen))
                    if(TrySpawn(tile,true,true)){jailed++;break;}
            }
            Debug.Log($"[Rats] {small} hallway, {large-spiders} crawlway, {spiders} stone spiders, {jailed} prison rats, {guards} nest spiders in {guarded.Count} cells");
        }

        static DungeonRat CreateCritter(Transform root,PlayerRoomTracker player,System.Random random,
            Vector3 p,NavMeshQueryFilter filter,bool giant,bool stone,string label,GameObject source,Material coat)
        {
            var go=new GameObject(label);
            go.SetActive(false);
            go.transform.SetParent(root,false);
            go.transform.SetPositionAndRotation(p,Quaternion.Euler(0,random.Next(360),0));
            var rat=go.AddComponent<DungeonRat>();
            rat.Giant=giant;
            rat.home=rat.previous=p;
            rat.rng=new System.Random(random.Next());
            rat.tracker=player;
            rat.walls=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            rat.filter=filter;
            rat.Build(source,coat,stone);
            return rat;
        }

        internal static bool NestGuard(Transform root,PlayerRoomTracker player,System.Random random,
            Vector3 floor,NavMeshQueryFilter filter,bool hang)
        {
            var model=Resources.Load<GameObject>("StoneSpider/StoneSpider");
            var shell=Resources.Load<Material>("StoneSpider/StoneShell");
            if(!model || !shell)return false;
            var guard=CreateCritter(root,player,random,floor,filter,true,true,"Cavern Spider",model,shell);
            if(hang)guard.HangFromSilk();
            guard.cavernHunter=true;
            guard.gameObject.SetActive(true);
            return true;
        }

        void Build(GameObject source,Material fur,bool stone)
        {
            agent=gameObject.AddComponent<NavMeshAgent>();
            agent.agentTypeID=filter.agentTypeID;
            agent.radius=Giant?.23f:.09f;
            agent.height=Giant?.52f:.19f;
            agent.acceleration=14;
            agent.updateRotation=false;
            agent.stoppingDistance=.06f;
            agent.avoidancePriority=94;
            agent.autoTraverseOffMeshLink=false;
            model=Instantiate(source,transform,false).transform;
            float spiderScale=stone?Range(1.02f,1.17f):.87f;
            float relative=spiderScale/.87f;
            if(stone){agent.radius=.23f*relative;agent.height=.52f*relative;}
            model.localScale*=stone?spiderScale:Giant?Range(.46f,.51f):Range(.145f,.19f);
            skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
            if(stone){
                skin.sharedMaterial=fur;
                hunt=gameObject.AddComponent<SpiderHunt>();
                spider=new StoneSpiderMotion(transform,model,Range(0,6));
            }
            else {
                skin.sharedMaterials=new[]{fur,Resources.Load<Material>(Giant?"Burrow/TunnelEyes":"Burrow/BurrowEyes")};
                var props=new MaterialPropertyBlock();
                props.SetColor("_BaseColor",Giant?new Color(1.08f,.997f,.92f):new Color(1.25f,1.23f,1.21f));
                skin.SetPropertyBlock(props,0);
            }
            skin.localBounds=new Bounds(skin.localBounds.center,skin.localBounds.size*1.7f);
            foreach(var t in model.GetComponentsInChildren<Transform>())t.gameObject.layer=LayerMask.NameToLayer("NPC");
            if(!stone){
                foreach(var t in skin.bones)joints[t.name]=new Joint(t);
                if(transform.InverseTransformPoint(joints["Snout"].bone.position).z<0)model.localRotation=Quaternion.Euler(0,180,0)*model.localRotation;
                if(Giant){
                    for(int i=0;i<2;i++){
                        var eye=joints[i==0?"EyeL":"EyeR"].bone;
                        float side=Mathf.Sign(transform.InverseTransformPoint(eye.position).x);
                        opticalAxis[i]=eye.InverseTransformDirection(transform.TransformDirection(new Vector3(.66f*side,.115f,.74f).normalized));
                    }
                }
                previousYaw=transform.eulerAngles.y;
                phase=Range(0,6);
                squeal=Resources.Load<AudioClip>("Burrow/Squeal");
            } else squeal=Resources.Load<AudioClip>("StoneSpider/Chitter");
            if(!Giant)return;
            snap=Resources.Load<AudioClip>(stone?"StoneSpider/Bite":"Burrow/Snap");
            gameObject.layer=LayerMask.NameToLayer("NPC");
            gameObject.AddComponent<FactionMember>().faction=Faction.Dungeon;
            var box=gameObject.AddComponent<CapsuleCollider>();
            box.direction=2;box.radius=stone?.30f:.24f;box.height=.88f*relative;box.radius*=relative;box.center=new Vector3(0,.24f,.06f)*relative;
            hp=gameObject.AddComponent<Health>();
            hp.max=stone?27:18;hp.debugDamage=false;
            hp.OnDamaged+=Hit;
            hp.OnDied+=Die;
        }

        void Sound(AudioClip clip,float gain,float pitch)=>OneShotAudioPool.Play(clip,transform.position+Vector3.up*.2f,
            gain,pitch,null,AudioSpatial.Default);

        void Stop(State s,float duration)
        {
            if(agent.enabled && agent.isOnNavMesh)agent.ResetPath();
            state=s;since=Time.time;next=since+duration;
        }
        void Hit(DamageInfo hit)
        {
            if(hp.Current<=0)return;
            Push(hit.direction,.28f);
            Sound(squeal,.24f,Range(.74f,.9f));
        }
        internal bool Push(Vector3 dir,float distance=1.2f)
        {
            if(!Giant || hp.IsDead || !agent.enabled || !agent.isOnNavMesh)return false;
            Stop(State.Hurt,.53f);
            strike=Flat(dir).normalized*distance;
            return true;
        }
        void Die(DamageInfo hit)
        {
            Stop(State.Dead,1);
            GetComponent<Collider>().enabled=false;
            agent.enabled=false;
            if(hunt){
                spider.Flip=rng.Next(2)==0;
                if(overhead!=Perch.None)DropDead();
                else hunt.Collapse();
            }
            else Sound(squeal,.27f,.63f);
            if(spider==null)Ragdoll(hit);
            if(spider==null)StartCoroutine(SinkRemains());
            else Destroy(gameObject,18);
        }
        System.Collections.IEnumerator SinkRemains()
        {
            yield return new WaitForSeconds(8);
            foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;
            foreach(var rb in model.GetComponentsInChildren<Rigidbody>()){
                rb.isKinematic=true;
                rb.detectCollisions=false;
            }
            var start=model.position;
            for(float t=0;t<2.5f;t+=Time.deltaTime){
                model.position=start-Vector3.up*Mathf.SmoothStep(0,1.8f,t/2.5f);
                yield return null;
            }
            Destroy(gameObject);
        }

        void Move(Vector3 delta)
        {
            if(delta.sqrMagnitude<.0000001f)return;
            var start=transform.position+Vector3.up*.24f;
            if(!Physics.SphereCast(start,.17f,delta.normalized,out _,delta.magnitude,walls,QueryTriggerInteraction.Ignore))
                agent.Move(delta);
        }
        void Roam(Vector3 away,bool flee)
        {
            Vector3 here=transform.position;
            float best=-100;
            Vector3 goal=here;
            for(int i=0;i<9;i++)
            {
                var direction=Quaternion.Euler(0,i*40+Range(-15,15),0)*Vector3.forward;
                if(!NavMesh.SamplePosition(here+direction*Range(1.2f,flee?4.8f:2.9f),out var to,.92f,filter) ||
                   NavMesh.Raycast(here,to.position,out _,filter))continue;
                var delta=to.position-here;
                if(Giant && (to.position-home).sqrMagnitude>25)continue;
                if(delta.sqrMagnitude<.42f || Physics.Linecast(here+Vector3.up*.21f,to.position+Vector3.up*.21f,walls,QueryTriggerInteraction.Ignore))continue;
                float score=flee?Vector3.Dot(delta,away):Range(0,2)-.42f*Vector3.Distance(home,to.position);
                if(score>best){best=score;goal=to.position;}
            }
            if(goal==here){Stop(State.Idle,.45f);return;}
            baseSpeed=flee?2.55f:Giant?.68f:Range(.7f,1.37f);
            agent.speed=baseSpeed*ElementSpeed;
            agent.stoppingDistance=.06f;
            agent.SetDestination(goal);
            state=State.Run;
            next=Time.time+Range(.65f,1.8f);
        }
        bool cavernHunter;
        float Detection => cavernHunter?8.5f:hunt?12f:6f;
        NavMeshPath caveRoute;
        float routeAt;
        float pursueUntil;
        Vector3 lastSight;
        float nextListen;
        NavMeshPath hearingPath;
        bool HeardMovement(float distance)
        {
            if(distance>6.5f || Time.time<nextListen)return false;
            nextListen=Time.time+.42f;
            if(!target.TryGetComponent<FirstPersonController>(out var walker) || walker.HorizontalSpeed<1.1f ||
                !walker.IsGrounded || Mathf.Abs(target.transform.position.y-transform.position.y)>1.65f)return false;
            return NavMesh.SamplePosition(target.transform.position,out var ground,1.45f,filter) &&
                agent.CalculatePath(ground.position,hearingPath ??= new NavMeshPath()) && hearingPath.status==NavMeshPathStatus.PathComplete;
        }

        void Chase(Vector3 goal)
        {
            baseSpeed=3.85f;
            agent.speed=baseSpeed*ElementSpeed;
            agent.acceleration=23;
            agent.stoppingDistance=.72f;
            // A blocked straight line is exactly when we need pathfinding.
            if(cavernHunter && Time.time>=routeAt){
                routeAt=Time.time+.35f;
                caveRoute??=new NavMeshPath();
                LimestoneGrotto.Pursue(agent,filter,caveRoute,goal,0);
            }
            else if(!cavernHunter && !agent.pathPending && NavMesh.SamplePosition(goal,out var at,1.65f,filter))
                agent.SetDestination(at.position);
            state=State.Run;
            next=Time.time+.13f;
        }
        void Think(Vector3 toward,float dist,bool visible)
        {
            float now=Time.time;
            sense=now+(hunt?.11f:.16f);
            if(hunt && target && !target.IsDead && (visible || HeardMovement(dist)))
            {
                lastSight=cavernHunter?LimestoneGrotto.Feet(target.transform):target.transform.position;
                pursueUntil=now+4.2f;
            }
            if(Giant && target && !target.IsDead && dist<Detection && (hunt || (home-target.transform.position).sqrMagnitude<64) && visible)
            {
                if(hunt && hunt.Ready(dist))
                {
                    strike=toward.normalized;
                    hunt.Aim(target);
                    Stop(State.Web,StoneSpiderMotion.Cast);
                }
                else if(dist<(hunt?1.58f:1.38f) && now>=cooldown && (!cavernHunter || Mathf.Abs(transform.position.y-LimestoneGrotto.Feet(target.transform).y)<.85f))
                {
                    Stop(State.Threat,hunt?StoneSpiderMotion.Warning:.51f);
                    Sound(squeal,.19f,Range(.68f,.82f));
                }
                else if(hunt && dist>.86f) Chase(lastSight);
                else if(dist>.97f && NavMesh.SamplePosition(target.transform.position,out var aim,1.45f,filter) &&
                    !NavMesh.Raycast(transform.position,aim.position,out _,filter))
                {
                    baseSpeed=2.25f;
                    agent.speed=baseSpeed*ElementSpeed;agent.stoppingDistance=.9f;
                    agent.SetDestination(aim.position);state=State.Run;next=now+.21f;
                }
                else Stop(State.Idle,.18f);
            }
            else if(hunt && target && !target.IsDead && now<pursueUntil && Flat(lastSight-transform.position).sqrMagnitude>.64f)
                Chase(lastSight);
            else if(!Giant && dist<2.85f && visible)
            {
                if(now>=fleeUntil || (!agent.hasPath && !agent.pathPending && now>=next))
                {
                    if(now>fleeUntil+2 && rng.Next(4)==0)Sound(squeal,.075f,Range(1,1.23f));
                    Roam(-toward.normalized,true);fleeUntil=now+.73f;
                }
            }
            else if(hunt && hunt.Waiting)Stop(State.Idle,.35f);
            else if(now>=next)
            {
                if(state==State.Run)Stop(State.Idle,Range(.34f,2.1f));
                else Roam(Vector3.zero,false);
            }
        }
        void Update()
        {
            float dt=Time.deltaTime,now=Time.time,age=now-since;
            if(state==State.Dead){
                if(spider!=null){
                    if(overhead==Perch.Fall){Fall(dt);return;}
                    spider.Pose(state,age);
                    if(age>.86f)enabled=false;
                }
                return;
            }
            if(!tracker || !tracker.player)return;
            if(overhead!=Perch.None){Ambush(dt);return;}
            if(!agent.isOnNavMesh)return;
            if(cavernHunter && state==State.Hurt)Move(LimestoneGrotto.CurrentAt(transform.position)*dt);
            if(Giant && baseSpeed>0)agent.speed=baseSpeed*ElementSpeed;
            Vector3 here=transform.position;
            var player=CoopSession.Closest(transform.position,tracker.player);
            var delta=player.position-here;
            if(delta.sqrMagnitude>400)
            {
                if(agent.hasPath)Stop(State.Idle,.3f);
                previous=here;
                return;
            }
            var toward=Flat(delta);
            float dist=toward.magnitude;
            if(Giant && (!target || target.transform!=player))target=player.GetComponent<Health>();
            bool Visible()=>Mathf.Abs(delta.y)<1.65f && !Physics.Linecast(here+Vector3.up*.28f,player.position,walls,QueryTriggerInteraction.Ignore);
            Vector3 face=agent.desiredVelocity;
            if(state==State.Web)
            {
                face=strike;
                if(now>=next){
                    hunt.Shoot();
                    sense=next=now;
                    state=State.Idle;
                }
            }
            else if(state==State.Hurt)
            {
                if(age-dt<.23f)Move(strike*(Mathf.Min(dt,.23f-age+dt)/.23f));
                if(now>=next)Stop(State.Idle,.1f);
            }
            else if(state==State.Threat)
            {
                face=toward;
                if(now>=next)
                {
                    strike=toward.normalized;
                    Stop(State.Bite,.32f);
                }
            }
            else if(state==State.Bite)
            {
                face=strike;
                if(age<.15f && dist>.89f)Move(strike*Mathf.Min(dist-.89f,dt*3.5f*ElementSpeed));
                if(age>=.15f)
                {
                    Stop(State.Recover,hunt?.46f:.67f);
                    Sound(snap,.48f,Range(.91f,1.13f));
                    if(target && !target.IsDead && dist<(hunt?1.39f:1.23f) && Vector3.Dot(toward.normalized,strike)>.35f && Visible())
                    {
                        target.TakeDamage(new DamageInfo{amount=7,poiseDamage=9,point=player.position-Vector3.up*.22f,
                            type=DamageType.Melee,direction=strike,instigator=gameObject,impulse=1.1f});
                        if(target.LastOutcome==DamageOutcome.Parried)Push(-strike);
                        else if(hunt && target.LastOutcome==DamageOutcome.None && target.LastDamage>0)
                            hunt.Inject(target);
                    }
                    cooldown=now+(hunt?Range(.86f,1.22f):Range(1.35f,1.95f));
                }
            }
            else if(state==State.Recover)
            {
                if(!hunt && age>.18f && age<.43f)Move(-strike*(dt*1.7f));
                if(now>=next)Stop(State.Idle,.08f);
            }
            else if(now>=next || (now>=sense && dist<(Giant?Detection:3)))
                Think(toward,dist,dist<Detection && (Visible() ||
                    (hunt && dist>1.65f && Mathf.Abs(delta.y)<1.65f &&
                     !Physics.Linecast(here+Vector3.up*.41f,player.position+Vector3.up*.55f,walls,QueryTriggerInteraction.Ignore))));
            if(Flat(face).sqrMagnitude>.002f)transform.rotation=Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(Flat(face)),dt*(Giant?585:835));
            speed=Mathf.Lerp(speed,Mathf.Min(3,Flat(here-previous).magnitude/Mathf.Max(.001f,dt)),dt*16);
            previous=here;
            if(hunt)hunt.Scuttle(speed,dist,state);
            if(skin.isVisible || dist<8){
                if(spider!=null)spider.Pose(state,now-since);
                else Pose(now-since);
            }
        }

        void Ragdoll(DamageInfo hit)
        {
            // Leave the skin on its original bones. Only the articulated bodies
            // collide with scenery, so the corpse can't pin a crouching player.
            skin.updateWhenOffscreen=true;
            var shells=new List<Collider>();
            Rigidbody Link(string key,Rigidbody parent,float radius,float mass,Vector3 offset,int limit)
            {
                var t=joints[key].bone;
                t.gameObject.layer=LayerMask.NameToLayer("Ignore Raycast");
                var c=t.gameObject.AddComponent<SphereCollider>();
                c.radius=radius/t.lossyScale.x;
                c.center=t.InverseTransformVector(transform.rotation*offset);
                foreach(var other in shells)Physics.IgnoreCollision(c,other);
                if(tracker && tracker.player && tracker.player.TryGetComponent<Collider>(out var player))Physics.IgnoreCollision(c,player);
                shells.Add(c);
                var rb=t.gameObject.AddComponent<Rigidbody>();
                rb.mass=mass;
                rb.angularDamping=2;
                rb.maxDepenetrationVelocity=2;
                rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                if(parent)
                {
                    var joint=t.gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody=parent;
                    joint.enableProjection=true;
                    joint.projectionDistance=.025f;
                    joint.lowTwistLimit=new SoftJointLimit{limit=-limit};
                    joint.highTwistLimit=new SoftJointLimit{limit=limit};
                    joint.swing1Limit=new SoftJointLimit{limit=limit};
                    joint.swing2Limit=new SoftJointLimit{limit=limit};
                }
                return rb;
            }
            var rump=Link("Rump",null,.175f,2,Vector3.up*.025f,0);
            var chest=Link("Chest",rump,.15f,1.65f,Vector3.forward*.09f,27);
            Link("Snout",chest,.108f,.85f,Vector3.forward*.14f,39);
            foreach(var side in new[]{"L","R"})
            {
                Link("Fore"+side,chest,.052f,.28f,Vector3.down*.14f,53);
                Link("Rear"+side,rump,.068f,.44f,Vector3.down*.12f,48);
            }
            var tail=rump;
            foreach(string key in tails)tail=Link(key,tail,.032f,.12f,Vector3.back*.032f,31);
            var blow=Flat(hit.direction).normalized;
            // Share the initial momentum across the joints. A torque on the
            // hips alone gets absorbed by the four feet before the body rolls.
            Vector3 roll=transform.forward*(Vector3.Dot(blow,transform.right)<0?-8:8);
            Vector3 velocity=blow*Mathf.Clamp(hit.impulse*.17f,.55f,1.6f)+Vector3.up*1.25f;
            foreach(var shell in shells)
            {
                var rb=shell.attachedRigidbody;
                rb.angularVelocity=roll;
                rb.linearVelocity=velocity+Vector3.Cross(roll,rb.worldCenterOfMass-rump.worldCenterOfMass);
            }
            Bend("Jaw",5);
        }

        readonly Dictionary<string,Joint> joints=new();
        struct Joint
        {
            public Transform bone;
            public Quaternion rest;
            public Vector3 position;
            public Joint(Transform t){bone=t;rest=t.localRotation;position=t.localPosition;}
        }
        void Bend(string key,float pitch,float yaw=0,float roll=0,Vector3 shift=default)
        {
            var j=joints[key];
            var basis=Quaternion.Inverse(j.bone.parent.rotation)*transform.rotation;
            j.bone.localRotation=basis*Quaternion.Euler(pitch,yaw,roll)*Quaternion.Inverse(basis)*j.rest;
            j.bone.localPosition=j.position+j.bone.parent.InverseTransformVector(transform.rotation*shift);
        }
        static readonly string[] tails={"Tail0","Tail1","Tail2","Tail3","Tail4","Tail5"};
        float tailTurn,previousYaw;
        void Pose(float age)
        {
            float scale=model.localScale.x;
            float pace=speed/scale;
            float stride=Mathf.Lerp(.61f,.98f,Mathf.InverseLerp(1,6,pace));
            gait=Mathf.Repeat(gait+Mathf.Min(pace/stride,7.5f)*Time.deltaTime,1);
            float cycle=gait*Mathf.PI*2;
            float yawNow=transform.eulerAngles.y;
            float turn=Mathf.DeltaAngle(previousYaw,yawNow)/Mathf.Max(.001f,Time.deltaTime);
            previousYaw=yawNow;
            tailTurn=Mathf.Lerp(tailTurn,Mathf.Clamp(-turn*.028f,-13,13),1-Mathf.Exp(-9*Time.deltaTime));
            float run=Mathf.Clamp01(speed/.7f),time=Time.time+phase;
            float ready=state==State.Threat?Mathf.SmoothStep(0,1,age/.46f):0;
            if(state==State.Bite)ready=1-Mathf.SmoothStep(0,1,age/.105f);
            float leap=state==State.Bite?Mathf.Sin(Mathf.Min(1,age/.3f)*Mathf.PI):
                state==State.Recover?Mathf.Cos(Mathf.Min(1,age/.19f)*1.57f):0;
            float hurt=state==State.Hurt?Mathf.Sin(Mathf.Clamp01(age/.5f)*Mathf.PI):0;
            float curious=state==State.Idle?(1-run)*Mathf.SmoothStep(0,1,(Mathf.Sin(time*2.4f)+.43f*Mathf.Sin(time*4.9f)-.24f)*1.6f):0;
            float sniff=Mathf.Sin(time*26)*curious;
            float sway=run*Mathf.Sin(cycle);
            float lift=run*(.012f-.011f*Mathf.Cos(cycle*2))+leap*.26f;
            model.localPosition=scale*new Vector3(.018f*sway,lift-.035f*ready,.14f*leap-.13f*ready);
            Bend("Rump",ready*3-leap*8+run*2*Mathf.Cos(2*cycle),4*sway,hurt*14+2*sway);
            Bend("Chest",1.2f*Mathf.Sin(time*6)-leap*8-8*curious-run*2*Mathf.Cos(2*cycle),-8*sway,-4*sway);
            Bend("Snout",3*sniff-10*curious-(Giant?13:0)-24*ready+hurt*15+run*4,
                5*sway+Mathf.Sin(time*3.4f)*(4+11*curious)*(1-run),2*sway);
            // Close on contact, then relax into a slightly open pant.
            float gape=state==State.Bite?1-Mathf.SmoothStep(0,1,(age-.08f)/.07f):ready;
            float snapBack=state==State.Recover?1-Mathf.SmoothStep(0,1,age/.2f):0;
            Bend("Jaw",-21+gape*42-snapBack*8+2*Mathf.Sin(time*9));
            void Look(string key,float sign)
            {
                var eye=joints[key].bone;
                if(Giant){
                    if(!gazeTarget && tracker.player.TryGetComponent<FirstPersonController>(out var motor))gazeTarget=motor.cam;
                    var dir=(gazeTarget?gazeTarget:tracker.player).position-eye.position;
                    int i=sign<0?0:1;
                    var neutral=joints[key].rest;
                    var axis=neutral*opticalAxis[i];
                    bool looking=dir.sqrMagnitude<49 && Vector3.Dot(transform.forward,dir)>0;
                    var aim=looking?eye.parent.InverseTransformDirection(dir.normalized):axis;
                    var desired=Vector3.RotateTowards(axis,aim,57*Mathf.Deg2Rad,0);
                    gaze[i]=Quaternion.Slerp(gaze[i],Quaternion.FromToRotation(axis,desired),1-Mathf.Exp(-17*Time.deltaTime));
                    eye.localRotation=gaze[i]*neutral;
                    return;
                }
                Vector3 local=transform.InverseTransformDirection(tracker.player.position-eye.position);
                bool track=Giant && local.z>0 && local.sqrMagnitude<36;
                float yaw=track?Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-20,20):Mathf.Sin(time*3)*11;
                float pitch=track?Mathf.Clamp(-local.normalized.y*24,-16,12):Mathf.Cos(time*4)*5;
                float side=Mathf.Sign(transform.InverseTransformPoint(eye.position).x);
                Bend(key,pitch,yaw-side*(track?19:3)+Mathf.Sin(time*6+sign)*2);
            }
            Look("EyeL",-1);Look("EyeR",1);
            Bend("EarL",Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*4)),20)*19+ready*23);
            Bend("EarR",Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*3.3f)),18)*17+ready*23);
            for(int i=0;i<tails.Length;i++)
                Bend(tails[i],i==0?-12+ready*4-leap*9:i==2?6:i==3?5:0,
                    Mathf.Sin(time*3-i*.72f)*3+run*Mathf.Sin(cycle-i*.83f)*2+tailTurn*(1-i*.14f));
            void Step(string upper,string paw,float offset,bool rear)
            {
                // Contact moves back at ground speed, then a short low recovery.
                float t=Mathf.Repeat(gait+offset,1);
                float stance=Mathf.Lerp(.64f,.48f,Mathf.InverseLerp(1,6,pace));
                float u=Mathf.Clamp01((t-stance)/(1-stance));
                float reach=t<stance?.5f-t/stance:Mathf.SmoothStep(-.5f,.5f,u);
                float swing=Mathf.Asin(Mathf.Clamp(reach*stride*stance/.34f,-.8f,.8f))*Mathf.Rad2Deg*run;
                float up=Mathf.Sin(u*Mathf.PI)*run;
                float heel=rear?Mathf.SmoothStep(0,1,(t/stance-.73f)*3.7f)*(1-u)*run:0;
                float travel=.34f*(1-Mathf.Cos(swing*Mathf.Deg2Rad));
                float shift=up*(rear?.09f:.068f)+.032f*heel-travel-(lift-leap*.26f);
                Bend(upper,-swing+leap*(rear?25:-21),0,0,Vector3.up*(shift*scale));
                Bend(paw,swing+heel*22+up*(22-44*u));
            }
            Step("ForeL","ForePawL",0,false);Step("ForeR","ForePawR",.5f,false);
            Step("RearL","RearPawL",.59f,true);Step("RearR","RearPawR",.09f,true);
        }
    }
}
