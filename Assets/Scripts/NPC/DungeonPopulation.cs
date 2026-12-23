using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    /// <summary>Assigns the remaining slots after the ogre and crawler reservations.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(DungeonNavBaker))]
    public sealed class DungeonPopulation : MonoBehaviour
    {
        public GameObject slime, skeleton, armedSkeleton;
        [Min(1)] public int skeletonDepth = 2, armedDepth = 3;
        [Min(1)] public int startingPopulation = 8, growthPerDepth = 2;
        [Range(0,1)] public float companionChance = .55f;
        [Tooltip("Share of residents assigned to corridor patrols, including the opening goblin scout.")]
        [Range(0,.65f)] public float corridorShare = .45f;
        [Range(2,6)] public int maxRoomGroup = 4;
        public bool logAssignments;
        [Tooltip("Start on the authored seed, then let F1 reroll. Enable the N encounter tour.")]
        public bool playtest;

        void Awake()
        {
            if (playtest && !DungeonVisualizer.PendingDepth.HasValue && !DungeonVisualizer.PendingSeed.HasValue)
                DungeonVisualizer.PendingSeed = GetComponent<DungeonVisualizer>().seed;
        }

        internal enum Duty { Guard, Patrol, Forage }

        // Only called from the idle state. Sight, hearing and combat always preempt a post.
        internal sealed class Post
        {
            public readonly Duty Role;
            public readonly Vector3 Home, Facing, End;
            bool returning;
            public Post(Duty role, Vector3 home, Vector3 facing, Vector3 end)
            {
                Role = role;
                Home = home;
                Facing = facing;
                End = end;
            }

            public bool Move(NpcLocomotion body)
            {
                Vector3 here = body.transform.position;
                float distance = Vector3.ProjectOnPlane(Home-here,Vector3.up).sqrMagnitude;
                if (Mathf.Abs(here.y-Home.y) > 1 || distance > 100)
                    return body.SetDestination(Home);
                if (Role == Duty.Guard) return distance > 1 && body.SetDestination(Home);
                if (Role == Duty.Patrol)
                {
                    if (distance < 1) returning = false;
                    else if ((End-here).sqrMagnitude < 1 || distance > (End-Home).sqrMagnitude+4) returning = true;
                    return body.SetDestination(returning ? Home : End);
                }
                if (distance > 8) return body.SetDestination(Home);
                var agent = body.Agent;
                if (!agent.isOnNavMesh) return false;
                for (int i=0; i<4; i++)
                {
                    Vector2 offset = Random.insideUnitCircle * 2.5f;
                    Vector3 point = Home + new Vector3(offset.x,0,offset.y);
                    if ((point-here).sqrMagnitude < 1 ||
                        !NavMesh.SamplePosition(point,out var hit,.45f,body.NavFilter) ||
                        agent.Raycast(hit.position,out _)) continue;
                    return body.SetDestination(hit.position);
                }
                return false;
            }
        }

        enum Kind { Goblin, Slime, Skeleton, Sentinel }
        sealed class Site
        {
            public Room room;
            public readonly List<Vector3> floor = new();
            public readonly List<Vector3> doors = new();
            public int hops;
            public bool taken;
            public Kind family;
            public int occupants;
            public Vector3 leader;
            public Vector3 approach;
        }

        [Min(0)] public int hallwayRats=20, crawlwayRats=8;
        [Tooltip("Maximum hallway shade encounters per floor. Shrine encounters have separate rolls.")]
        [Range(0,10)] public int shadowAmbushes=4;
        [Tooltip("Chance of one ambush in each shrine and each reliquary, rolled separately.")]
        [Range(0,1)] public float shrineShadeChance=.9f;
        [Min(0)] public int vineBarriers=5;
        [Range(0,.5f)] public float prisonSleeperShare=.32f;
        [Tooltip("Fraction of crawlway rat slots occupied by stone spiders.")] [Range(0,1)] public float stoneSpiderShare=.25f;
        [Range(0,.5f)] public float prisonRatShare=.24f;

        internal void Populate(DungeonVisualizer vis, DungeonGenerator gen, DungeonNavBaker baker, Transform root)
        {
            int depth = vis.config.depth;
            int limit = Mathf.Min(baker.npcCount, startingPopulation + growthPerDepth * (depth-1));
            var rng = new System.Random(unchecked(vis.seed * 397 ^ depth ^ 0x3821));
            var crypt = new System.Random(gen.DecorSalt(49217));
            var tracker=vis.GetComponent<PlayerRoomTracker>();
            int sleeping=0;
            var start = gen.Rooms.Find(r => r.Type == RoomType.Start);
            var playerRoom = TryGetComponent<DungeonPlayerSpawner>(out var player) && player.spawnOnPlay
                ? gen.Rooms.Find(r => r.Type == player.spawnRoomType) : start;
            Vector3 Center(Vector3Int c) => transform.position + new Vector3(c.x+.5f,c.y,c.z+.5f)*vis.cellSize;
            Room RoomOf(Vector3 p) => gen.RoomAt(Vector3Int.FloorToInt((p-transform.position+Vector3.up*.25f)/vis.cellSize));
            var sites = new List<Site>();
            var path = new NavMeshPath();
            var hops = Distances(gen,gen.Rooms.IndexOf(playerRoom ?? start));

            for (int i=0; i<gen.Rooms.Count; i++)
            {
                var room=gen.Rooms[i];
                if (room.SecretVault || room==playerRoom || room==start || room.Type==RoomType.Merchant || room.Type==RoomType.Exit) continue;
                var site=new Site {room=room,hops=hops[i]};
                for (int x=room.Bounds.xMin; x<room.Bounds.xMax; x++)
                for (int z=room.Bounds.zMin; z<room.Bounds.zMax; z++)
                {
                    var cell=new Vector3Int(x,room.Bounds.yMin,z);
                    if (room.Contains(cell) && !room.Holes.Contains(cell)) site.floor.Add(Center(cell));
                }
                foreach (var door in gen.Doors)
                    if (door.RoomIndex==i) site.doors.Add(Center(door.HallwayCell));
                if (site.floor.Count>0) sites.Add(site);
            }

            // A reserved encounter owns its room. A lone ogre watches the nearest
            // entrance; a kobold lookout waits while its partner ranges nearby.
            foreach (Transform mob in root)
            {
                var room=RoomOf(mob.position);
                var site=sites.Find(s => s.room==room);
                if (site!=null) site.taken=true;
                bool scout=mob.TryGetComponent<KoboldEncounter>(out var k) && !k.Sentry;
                var facing=k ? mob.forward : FaceDoor(site,mob.position,mob.forward);
                Assign(mob,scout ? Duty.Forage : Duty.Guard,facing,mob.position,room);
            }

            var prefabs = new[] {baker.npcPrefab,slime,skeleton,armedSkeleton};
            var votary = depth>=skeletonDepth ? Resources.Load<GameObject>("ShrineSkeleton") : null;
            var warden = depth>=armedDepth ? Resources.Load<GameObject>("ArmoredSkeleton") : null;
            int wardens=0;
            bool Place(Kind kind, bool early=false)
            {
                var prefab=prefabs[(int)kind];
                if (!prefab || root.childCount>=limit || (kind==Kind.Sentinel && depth<armedDepth) ||
                    (kind==Kind.Skeleton && depth<skeletonDepth)) return false;
                var choices=new List<(Site site,int score)>();
                foreach (var s in sites)
                {
                    if(s.taken || (kind==Kind.Sentinel && s.hops==1)) continue;
                    int score=Affinity(kind,s.room.Type)+rng.Next(35);
                    if(early) score-=s.hops>0 ? s.hops*150 : 100000;
                    if(s.hops==1 && kind==Kind.Slime) score+=35;
                    choices.Add((s,score));
                }
                choices.Sort((a,b)=>b.score.CompareTo(a.score));
                foreach (var choice in choices)
                {
                    Site site=choice.site;
                    Duty duty=kind switch
                    {
                        Kind.Slime => Duty.Forage,
                        Kind.Sentinel => Duty.Guard,
                        Kind.Skeleton => rng.Next(3)==0 ? Duty.Guard : Duty.Patrol,
                        _ => site.room.Type==RoomType.Kitchen || site.room.Type==RoomType.Pantry
                            ? Duty.Forage : Duty.Patrol
                    };
                    if (!TryPlace(prefab,site,duty,out var first)) continue;
                    site.taken=true;
                    site.family=kind;
                    site.leader=first;
                    site.occupants=1;
                    if (root.childCount>=limit || site.floor.Count<5 ||
                        rng.NextDouble()>=companionChance || root.childCount+3>limit) return true;
                    GameObject companion=kind==Kind.Sentinel && depth>=skeletonDepth ? skeleton : prefab;
                    if (companion && TryPlace(companion,site,kind==Kind.Slime ? Duty.Forage :
                        duty==Duty.Guard ? Duty.Patrol : Duty.Guard,out _,first)) site.occupants++;
                    return true;
                }
                return false;
            }

            bool TryPlace(GameObject prefab,Site site,Duty duty,out Vector3 placed,Vector3? partner=null)
            {
                placed=default;
                var agent=prefab.GetComponent<NavMeshAgent>();
                var capsule=prefab.GetComponent<CharacterController>();
                if (!agent || !capsule || !prefab.GetComponent<NpcBrain>())return false;
                var filter=new NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=NavMesh.AllAreas};
                bool hall=site.room==null;
                int first=hall ? 0 : rng.Next(site.floor.Count);
                for(int i=0;i<(hall ? 1 : site.floor.Count);i++)
                {
                    var nominal=site.floor[(first+i)%site.floor.Count];
                    if(!NavMesh.SamplePosition(nominal,out var hit,1.05f,filter)) continue;
                    Vector3 p=hit.position;
                    if(RoomOf(p)!=site.room || !Clear(p,capsule,root)) continue;
                    if(partner.HasValue && ((p-partner.Value).sqrMagnitude>49 ||
                        NavMesh.Raycast(p,partner.Value,out _,filter)))continue;
                    // Reject isolated islands and find a second point on this room's
                    // floor. Short, clear segments keep patrols out of adjacent rooms.
                    Vector3 end=p;
                    float span=0;
                    foreach(var cell in site.floor)
                    {
                        float d=(cell-p).sqrMagnitude;
                        if(d<4 || d>81 || d<=span || !NavMesh.SamplePosition(cell,out var b,.7f,filter) ||
                            RoomOf(b.position)!=site.room || NavMesh.Raycast(p,b.position,out _,filter))continue;
                        end=b.position;
                        span=d;
                    }
                    bool connected=site.doors.Count==0;
                    foreach(var door in site.doors)
                    {
                        if(!NavMesh.SamplePosition(door,out var exit,1.35f,filter) ||
                            !NavMesh.CalculatePath(p,exit.position,filter,path) ||
                            path.status!=NavMeshPathStatus.PathComplete)continue;
                        connected=true;
                        break;
                    }
                    if(!connected || span==0)continue;
                    Vector3 facing=FaceDoor(site,p,(end-p).normalized);
                    if(hall && !partner.HasValue && site.approach!=Vector3.zero)
                        facing=site.approach;
                    // Replace room leaders in place. Preserve the encounter budget,
                    // regular escorts, corridor patrols and prison sleepers.
                    var resident=prefab;
                    if(!hall && !partner.HasValue)
                    {
                        if(votary && prefab==skeleton && site.room.Type is RoomType.Shrine or RoomType.Reliquary)
                        {
                            resident=votary;
                            duty=Duty.Guard;
                        }
                        else if(warden && prefab==armedSkeleton && wardens<2 &&
                                (site.room.Type is RoomType.Armory or RoomType.Treasury or RoomType.Barracks ||
                                 (wardens==0 && depth>=armedDepth+2)))
                        {
                            resident=warden;
                            wardens++;
                        }
                    }
                    var mob=Instantiate(resident,p,Quaternion.LookRotation(facing),root);
                    mob.name=$"{resident.name}_{root.childCount-1}";
                    if (resident==skeleton && (sleeping==0 || crypt.NextDouble()<.39))
                    {
                        var pose=(SkeletonAmbush.Rest)(sleeping%3);
                        float range=3.2f+1.4f*(float)crypt.NextDouble();
                        if (SkeletonAmbush.Place(mob,tracker,pose,range) ||
                            (pose==SkeletonAmbush.Rest.Seated && SkeletonAmbush.Place(mob,tracker,SkeletonAmbush.Rest.Fallen,range)))
                        {
                            sleeping++;
                            p=mob.transform.position;
                            facing=mob.transform.forward;
                        }
                    }
                    Assign(mob.transform,duty,facing,end,site.room);
                    placed=p;
                    return true;
                }
                return false;
            }

            // A long approach can separate the player from even the nearest
            // room. Stock those routes before drawing the room encounters.
            if(corridorShare>0 && root.childCount<limit && (playerRoom ?? start)!=null)
            {
                int quota=Mathf.Min(limit-root.childCount,Mathf.Max(1,Mathf.RoundToInt(limit*corridorShare)));
                int before=root.childCount;
                foreach(var route in Routes(gen,playerRoom ?? start,vis.cellSize,baker.npcPrefab,()=>root.childCount>before))
                {
                    int used=root.childCount-before;
                    if(used>=quota)break;
                    bool crowded=false;
                    foreach(Transform mob in root)
                    {
                        Vector3 gap=mob.position-route.floor[0];
                        if(Mathf.Abs(gap.y)<2 && gap.sqrMagnitude<100){crowded=true;break;}
                    }
                    if(crowded)continue;
                    Kind kind=used==0 || rng.Next(100)<55 ? Kind.Goblin :
                        depth>=skeletonDepth && rng.Next(3)!=0 ? Kind.Skeleton : Kind.Slime;
                    var prefab=prefabs[(int)kind];
                    if(!prefab || !TryPlace(prefab,route,Duty.Patrol,out var lead))continue;
                    // Stagger partners down the passage. Leave the first scout alone.
                    if(used==0 || used+1>=quota || rng.NextDouble()>=companionChance)continue;
                    for(int i=route.floor.Count-1;i>0;i--)
                    {
                        (route.floor[0],route.floor[i])=(route.floor[i],route.floor[0]);
                        if(TryPlace(prefab,route,Duty.Guard,out _,lead))break;
                    }
                }
            }

            // Give goblins a nearby room too, even on maps with short corridors.
            Place(Kind.Goblin,true);
            var pool=new List<Kind>{Kind.Goblin,Kind.Slime};
            if(depth>=skeletonDepth)pool.Add(Kind.Skeleton);
            if(depth>=armedDepth)pool.Add(Kind.Sentinel);
            for(int i=pool.Count-1;i>=0;i--)Place(pool[i]);
            pool.Add(Kind.Goblin);
            if(depth>=skeletonDepth+2)pool.Add(Kind.Skeleton);
            while(root.childCount<limit && pool.Count>0)
            {
                int pick=rng.Next(pool.Count);
                if(!Place(pool[pick]))pool.RemoveAt(pick);
            }
            // Spread reinforcements across rooms one round at a time. The
            // special encounters have no room leader here and remain exclusive.
            for(int round=2; round<=maxRoomGroup && root.childCount<limit; round++)
            foreach(var s in sites)
            {
                if(root.childCount>=limit)break;
                if(s.occupants!=round-1 || s.floor.Count<round*2 || (s.hops==1 && round>3))continue;
                var kind=s.family==Kind.Sentinel && depth>=skeletonDepth ? Kind.Skeleton : s.family;
                Duty duty=kind==Kind.Slime ? Duty.Forage : round%2==0 ? Duty.Guard : Duty.Patrol;
                if(prefabs[(int)kind] && TryPlace(prefabs[(int)kind],s,duty,out _,s.leader))s.occupants++;
            }
            Debug.Log($"[Population] {root.childCount}/{limit} residents, seed {vis.seed}, depth {depth}.");
            var crawler=baker.koboldPrefab ? baker.koboldPrefab.GetComponent<NavMeshAgent>() : null;
            DungeonRat.Populate(vis,gen,root,tracker,hallwayRats,crawler?crawlwayRats:0,crawler?crawler.agentTypeID:0,
                PrisonEncounters(),prisonRatShare,stoneSpiderShare);
            if(tracker && (shadowAmbushes>0 || shrineShadeChance>0))
                root.gameObject.AddComponent<ShadowAmbush>().Build(vis,tracker,shadowAmbushes,shrineShadeChance);

            List<PrisonSpec> PrisonEncounters()
            {
                var cells=gen.Prisons.FindAll(cell=>cell.IsEnterable);
                var roll=new System.Random(gen.DecorSalt(93731));
                for(int i=cells.Count-1;i>0;i--)
                {
                    int j=roll.Next(i+1);
                    (cells[i],cells[j])=(cells[j],cells[i]);
                }
                // Keep egg clutches available for their own ambush instead of a sleeper.
                var nests=new HashSet<Vector3Int>();
                if(stoneSpiderShare>0)
                    foreach(var egg in vis.GetComponentsInChildren<SpiderEgg>())nests.Add(egg.Cell);
                if(!tracker || !skeleton || depth<skeletonDepth || prisonSleeperShare<=0)return cells;
                int goal=Mathf.Min(cells.Count/2,Mathf.RoundToInt(cells.Count*prisonSleeperShare));
                int firstPose=roll.Next(2),count=0;
                var capsule=skeleton.GetComponent<CharacterController>();
                var filter=new NavMeshQueryFilter{agentTypeID=skeleton.GetComponent<NavMeshAgent>().agentTypeID,areaMask=NavMesh.AllAreas};
                for(int i=cells.Count-1;i>=0 && count<goal;i--)
                {
                    var prison=cells[i];
                    if(nests.Contains(prison.MouthCell))continue;
                    foreach(var tile in prison.Interior(gen))
                    {
                        var point=Center(tile);
                        if(!NavMesh.SamplePosition(point,out var hit,.64f,filter) || !Clear(hit.position,capsule,root))continue;
                        Vector3 facing=-(Vector3)prison.Direction;
                        var mob=Instantiate(skeleton,hit.position,Quaternion.LookRotation(facing),root);
                        bool sit=(firstPose+count)%2==0;
                        var preferred=sit?SkeletonAmbush.Rest.Seated:SkeletonAmbush.Rest.Fallen;
                        var alternate=sit?SkeletonAmbush.Rest.Fallen:SkeletonAmbush.Rest.Seated;
                        if(!SkeletonAmbush.Place(mob,tracker,preferred,2.85f) &&
                           !SkeletonAmbush.Place(mob,tracker,alternate,2.85f))
                        {
                            mob.SetActive(false);
                            mob.transform.SetParent(null);
                            Destroy(mob);
                            continue;
                        }
                        mob.name="Prison Sleeper";
                        Assign(mob.transform,Duty.Guard,mob.transform.forward,mob.transform.position,null);
                        cells.RemoveAt(i);
                        count++;
                        break;
                    }
                }
                return cells;
            }
            VineBarrier.Populate(vis,gen,root,tracker,vineBarriers);
            // The previous floor is inactive until deferred destruction ends.
            if(gen.Cavern!=null && tracker && vis.GetComponentInChildren<LimestoneGrotto>() is LimestoneGrotto cavern)
                cavern.Populate(gen,root,tracker,this,baker,depth);
        }

        IEnumerable<Site> Routes(DungeonGenerator gen,Room entry,float size,GameObject goblin,System.Func<bool> scoutPlaced)
        {
            var grid=gen.Grid;
            var blocked=new HashSet<Vector3Int>();
            var steps=new[]{Vector3Int.left,Vector3Int.right,Vector3Int.forward,Vector3Int.back};
            foreach(var d in gen.Doors)
            {
                blocked.Add(d.HallwayCell);
                var room=gen.Rooms[d.RoomIndex];
                if(room==entry || room.Type==RoomType.Merchant || room.Type==RoomType.Exit)
                    foreach(var step in steps)blocked.Add(d.HallwayCell+step);
            }
            bool Open(Vector3Int c) => grid.InBounds(c) && grid[c]==CellType.Hallway &&
                !blocked.Contains(c) && !gen.IsCrawlwayCell(c) && !gen.IsChamberCell(c) &&
                !gen.IsAlcoveCell(c) && !gen.IsManholeOpening(c) && gen.RoomAt(c)==null;
            Vector3 Center(Vector3Int c) => transform.position+new Vector3(c.x+.5f,c.y,c.z+.5f)*size;
            var routes=new List<Site>();
            for(int i=0;i<grid.Length;i++)
            {
                if(grid[i]!=CellType.Hallway)continue;
                var cell=grid.Position(i);
                if(!Open(cell))continue;
                var site=new Site();
                site.floor.Add(Center(cell));
                foreach(var step in steps)
                {
                    if(!Open(cell+step))continue;
                    site.floor.Add(Center(cell+step));
                    if(Open(cell+step*2))site.floor.Add(Center(cell+step*2));
                }
                if(site.floor.Count>1)routes.Add(site);
            }

            // Rank the opening patrol by actual travel distance. A point
            // directly overhead may be many flights of stairs away.
            var origin=Center(entry.InteriorFloorCell);
            routes.Sort((a,b)=>(origin-a.floor[0]).sqrMagnitude.CompareTo((origin-b.floor[0]).sqrMagnitude));
            var filter=new NavMeshQueryFilter{agentTypeID=goblin.GetComponent<NavMeshAgent>().agentTypeID,areaMask=NavMesh.AllAreas};
            var path=new NavMeshPath();
            var corners=new Vector3[64];
            // Keep alternatives in path order in case the best spot is occupied
            // by a prop or a reserved encounter. Only search the opening area.
            var opening=new List<(Site site,float distance,Vector3 approach)>();
            if(NavMesh.SamplePosition(origin,out var source,1.5f,filter))
            for(int i=0;i<routes.Count;i++)
            {
                var p=routes[i].floor[0];
                if(i>=48 || (opening.Count>0 && (origin-p).sqrMagnitude>60*60))break;
                if(!NavMesh.SamplePosition(p,out var target,1.05f,filter) ||
                    !NavMesh.CalculatePath(source.position,target.position,filter,path) ||
                    path.status!=NavMeshPathStatus.PathComplete)continue;
                int count=path.GetCornersNonAlloc(corners);
                if(count==corners.Length)continue;
                float length=0;
                for(int j=1;j<count;j++)length+=Vector3.Distance(corners[j-1],corners[j]);
                var approach=count<2 ? Vector3.zero :
                    Vector3.ProjectOnPlane(corners[count-2]-target.position,Vector3.up).normalized;
                opening.Add((routes[i],length,approach));
            }
            opening.Sort((a,b)=>a.distance.CompareTo(b.distance));
            foreach(var entryRoute in opening)
            {
                if(scoutPlaced())break;
                routes.Remove(entryRoute.site);
                // Watch the final bend or stair landing before starting the patrol.
                entryRoute.site.approach=entryRoute.approach;
                yield return entryRoute.site;
            }
            var shuffle=new System.Random(gen.DecorSalt(11028));
            for(int i=routes.Count-1;i>=0;i--)
            {
                int pick=shuffle.Next(i+1);
                var route=routes[pick];
                routes[pick]=routes[i];
                yield return route;
            }
        }

        void Assign(Transform mob,Duty duty,Vector3 facing,Vector3 end,Room room)
        {
            mob.rotation=Quaternion.LookRotation(facing);
            mob.GetComponent<NpcBrain>().post=new Post(duty,mob.position,facing,end);
            if(logAssignments)Debug.Log($"[Post] {mob.name} {duty} in {room?.Type.ToString() ?? "passage"} at {mob.position}");
        }

        static bool Clear(Vector3 p, CharacterController capsule, Transform root)
        {
            foreach(Transform other in root)
                if((other.position-p).sqrMagnitude<5f)return false;
            float radius=capsule.radius+.035f;
            return !Physics.CheckCapsule(p+Vector3.up*(radius+.08f),
                p+Vector3.up*(capsule.height-radius),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        static Vector3 FaceDoor(Site site,Vector3 p,Vector3 fallback)
        {
            float best=float.PositiveInfinity;
            if(site!=null)foreach(var door in site.doors)
            {
                Vector3 delta=Vector3.ProjectOnPlane(door-p,Vector3.up);
                if(delta.sqrMagnitude<.01f || delta.sqrMagnitude>=best)continue;
                best=delta.sqrMagnitude;
                fallback=delta.normalized;
            }
            return Vector3.ProjectOnPlane(fallback,Vector3.up).normalized;
        }

        static int Affinity(Kind kind, RoomType room) => kind switch
        {
            Kind.Skeleton when room==RoomType.Shrine => 155,
            Kind.Sentinel when room is RoomType.Armory or RoomType.Treasury => 140,
            Kind.Sentinel when room is RoomType.Armory or RoomType.Treasury or RoomType.Reliquary or RoomType.Barracks => 90,
            Kind.Skeleton when room is RoomType.Shrine or RoomType.Library or RoomType.Study => 90,
            Kind.Goblin when room is RoomType.Barracks or RoomType.Kitchen or RoomType.ChestVault => 90,
            Kind.Slime when room is RoomType.Pantry or RoomType.Kitchen => 75,
            _ when room==RoomType.Generic => 40,
            _ => 0
        };

        static int[] Distances(DungeonGenerator gen,int start)
        {
            int[] result=new int[gen.Rooms.Count];
            System.Array.Fill(result,-1);
            if(start<0)return result;
            var queue=new Queue<int>();
            result[start]=0;
            queue.Enqueue(start);
            var edges=new List<DEdge>(gen.MstEdges);
            edges.AddRange(gen.LoopEdges);
            while(queue.Count>0)
            {
                int node=queue.Dequeue();
                foreach(var edge in edges)
                {
                    int next=edge.A==node ? edge.B : edge.B==node ? edge.A : -1;
                    if(next<0 || result[next]>=0)continue;
                    result[next]=result[node]+1;
                    queue.Enqueue(next);
                }
            }
            return result;
        }
    }
}
