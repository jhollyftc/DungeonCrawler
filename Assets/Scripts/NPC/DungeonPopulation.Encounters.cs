using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public sealed partial class DungeonPopulation
    {
        // During streaming Run.depth still describes the other side of the stair.
        // The floor being built supplies the depth for every decision here.
        internal static bool CampaignEncounters => Campaign.Active && !Campaign.Run.legacyPopulation;

        internal bool Revealed(CreatureSpawnRule rule,int depth)
        {
            if(!CampaignEncounters)return true;
            if(rule==unarmedSkeletons || rule==kobolds || rule==stoneSpiders || rule==vineWalls ||
               rule==stoneToads || rule==toadlets || rule==mimics)return depth>=2;
            if(rule==armedSkeletons || rule==armoredSkeletons || rule==necromancers ||
               rule==ogres || rule==cavernTrolls || rule==hollowShades)return depth>=3;
            return true;
        }

        // Apply once at placement, before restored life and before gear selection in Start.
        // Keep the telegraphs and recovery window intact. Elites already have tuned profiles.
        internal static void Veteran(Transform mob,int depth)
        {
            if(DepthBalance.Enabled){DepthCombat.Install(mob,depth);return;}
            if(!CampaignEncounters || depth<2 || !mob.TryGetComponent<Health>(out var hp) || hp.fragile)return;
            bool veteran=depth>=3;
            bool isGoblin=mob.TryGetComponent<GoblinBodyLanguage>(out var goblin);
            if(isGoblin)
            {
                goblin.shieldChance=Mathf.Min(1,goblin.shieldChance+(veteran?.18f:.08f));
                goblin.parryChance=Mathf.Min(1,goblin.parryChance+(veteran?.08f:.04f));
            }
            if(hp.max>50 || hp.max<=1)return;
            // Rats, slimes and goblins first appear in the gaol. Skeletons, spiders
            // and kobolds debut unmodified on the second floor.
            bool early=isGoblin || (mob.TryGetComponent<DungeonRat>(out var rat) && !rat.IsSpider) ||
                       mob.TryGetComponent<SlimeBodyLanguage>(out _);
            int rank=(veteran?2:1)-(early?0:1);
            if(rank==0)return;
            hp.max=Mathf.Round(hp.max*(rank==2?1.3f:1.14f));
            hp.SyncLife(hp.max);
            if(isGoblin && mob.TryGetComponent<MeleeAttack>(out var attack))attack.damage*=1+.05f*rank;
            if(mob.TryGetComponent<SlimeCombat>(out var slime))slime.damage*=1+.05f*rank;
        }

        sealed class WatchPlan
        {
            readonly Vector3 origin;
            readonly Dictionary<Vector3Int,int> from, to;
            readonly int length;
            readonly float size;
            readonly HashSet<Vector3Int> excluded=new();
            readonly Dictionary<Vector3Int,Vector3Int> landings=new();
            readonly List<(Vector3 point,Room room,bool locked)> prizes=new();

            readonly Vector3Int entry, goal, startCell;
            readonly Vector3Int[] sides={Vector3Int.left,Vector3Int.right,Vector3Int.back,Vector3Int.forward};

            Vector3Int Cell(Vector3 p)=>Vector3Int.FloorToInt((p-origin+Vector3.up*.25f)/size);
            Vector3 Center(Vector3Int c)=>origin+new Vector3(c.x+.5f,c.y,c.z+.5f)*size;

            public WatchPlan(DungeonGenerator gen,DungeonVisualizer vis,Room start)
            {
                origin=vis.transform.position;
                size=vis.cellSize;
                startCell=start.InteriorFloorCell;
                entry=gen.Ascent?.cell ?? gen.Refuge?.cell ?? start.InteriorFloorCell;
                goal=gen.Road?.cell ?? (gen.Descent?.cell ??
                    gen.Rooms.Find(r=>r.Type==RoomType.Exit)?.InteriorFloorCell ?? start.InteriorFloorCell);
                // Follow the dungeon graph even beyond closed gates. The NPC NavMesh
                // only knows the currently open portion of the player's route.
                from=gen.OpenDistancesFrom(entry);
                to=gen.OpenDistancesFrom(goal);
                length=Mathf.Max(1,from.TryGetValue(goal,out int n)?n:1);
                var visited=new HashSet<Stair>();
                foreach(var stair in gen.Stairs.Values)
                {
                    if(!visited.Add(stair))continue;
                    Landing(stair.Entry);
                    Landing(stair.Entry+stair.Dir*3+Vector3Int.up);
                }
                void Landing(Vector3Int c)
                {
                    excluded.Add(c);
                    foreach(var dir in sides)landings.TryAdd(c+dir,c);
                }
                foreach(var gate in gen.Gates)
                {
                    excluded.Add(gate.Cell);
                    foreach(var dir in sides)excluded.Add(gate.Cell+dir);
                    foreach(var lever in gate.Levers)excluded.Add(lever.Cell);
                }
                foreach(var chest in vis.GetComponentsInChildren<ChestHinge>())
                {
                    if(!chest.treasure || chest.Disguised || !chest.Unopened)continue;
                    var room=gen.RoomAt(Cell(chest.transform.position));
                    if(room!=null && !room.SecretVault && !room.ApproachVault && (chest.Locked || TreasureChest.Allowed(room.Type)))
                        prizes.Add((chest.transform.position,room,chest.Locked));
                }
            }

            public bool Safe(Vector3 p)
            {
                var cell=Cell(p);
                return !excluded.Contains(cell) && from.TryGetValue(cell,out int steps) && steps>=4 &&
                       (cell-entry).sqrMagnitude>=9 && (cell-startCell).sqrMagnitude>=9 && (cell-goal).sqrMagnitude>=4;
            }

            // Extend short runs around one bend. Both legs must be open, with
            // the same floor, headroom and door exclusions as the starting lane.
            readonly HashSet<Vector3Int> lanesByCell=new();
            public Vector3? Bend(Vector3 home,ref Vector3 end,NavMeshQueryFilter filter)
            {
                var corner=Cell(end);
                var incoming=corner-Cell(home);
                if(incoming.sqrMagnitude>4)return null;
                var turn=Vector3Int.RoundToInt(Vector3.Cross(Vector3.up,(Vector3)incoming).normalized);
                var best=end;
                int extent=0;
                for(int side=-1;side<=1;side+=2)
                for(int n=1;n<=2;n++)
                {
                    var cell=corner+turn*(n*side);
                    if(!lanesByCell.Contains(cell))break;
                    if(!NavMesh.SamplePosition(Center(cell),out var point,.6f,filter) ||
                        NavMesh.Raycast(end,point.position,out _,filter))break;
                    if(n<=extent || (point.position-home).sqrMagnitude>90)continue;
                    best=point.position;
                    extent=n;
                }
                if(extent==0)return null;
                Vector3 middle=end;
                end=best;
                return middle;
            }

            // Rank only flat, legal posts. A closed gate can split the live NavMesh,
            // so score the whole route but validate each short walk on the live mesh.
            public IEnumerable<Site> Posts(List<Site> lanes,List<Site> rooms,Transform actors,int depth,int quota,bool extra)
            {
                foreach(var lane in lanes)lanesByCell.Add(Cell(lane.floor[0]));
                var candidates=new List<(Site site,float score)>();
                // Test hundreds of candidate tiles against cached posts. Append each new
                // resident after the caller places it, without rescanning the entire hierarchy.
                var occupied=new List<(Vector3 home,Post post)>(actors.childCount+quota);
                int scanned=0;
                float homeGapSq=extra?32:81, patrolGapSq=extra?9:25;
                bool Spaced(Vector3 p)
                {
                    while(scanned<actors.childCount)
                    {
                        var mob=actors.GetChild(scanned++);
                        bool resident=mob.TryGetComponent<NpcBrain>(out var brain);
                        if(extra && !resident && !(mob.TryGetComponent<DungeonRat>(out var rat) && rat.Giant))continue;
                        occupied.Add((mob.position,resident?brain.post:null));
                    }
                    foreach(var (home,post) in occupied)
                    {
                        if(Mathf.Abs(home.y-p.y)>=2)continue;
                        if((p-home).sqrMagnitude<homeGapSq)return false;
                        if(post?.Station==Watch.Roam &&
                           ((p-post.End).sqrMagnitude<patrolGapSq || (p-(post.Bend??post.Home)).sqrMagnitude<patrolGapSq))
                            return false;
                    }
                    return true;
                }
                float Cost(Vector3 p,float fraction)
                {
                    var c=Cell(p);
                    if(!from.TryGetValue(c,out int a) || !to.TryGetValue(c,out int b))return 1000;
                    return Mathf.Max(0,a+b-length)*3 + Mathf.Abs(a-length*fraction);
                }

                // Hold the first contact back, then alternate a moving silhouette
                // and a fixed watch. Use spare slots for side passages.
                for(int i=0;i<quota;i++)
                {
                    bool sentry=i==1 || i==3 && depth>=3;
                    float target=i==0?.24f:i==1?.53f:i==2?.78f:i==3?.9f:.38f;
                    if(extra)target=Mathf.Lerp(.16f,.91f,(i+.5f)/quota);
                    candidates.Clear();
                    foreach(var lane in lanes)
                    {
                        Vector3 p=lane.floor[0];
                        if(!Spaced(p))continue;
                        float score=Cost(p,target);
                        if(sentry && landings.TryGetValue(Cell(p),out var stair))
                        {
                            var post=new Site{watch=Watch.Landing,focus=Center(stair)};
                            post.floor.Add(p);
                            candidates.Add((post,score));
                        }
                        else if((extra || !sentry) && lane.floor.Count>1)
                        {
                            lane.watch=Watch.Roam;
                            float lengthBonus=0;
                            foreach(var end in lane.floor)
                                lengthBonus=Mathf.Max(lengthBonus,Vector3.Distance(end,p));
                            candidates.Add((lane,score-lengthBonus*1.4f+(sentry?100:0)));
                        }
                    }
                    candidates.Sort((a,b)=>a.score.CompareTo(b.score));
                    foreach(var choice in candidates)
                    {
                        int before=actors.childCount;
                        yield return choice.site;
                        if(actors.childCount>before)break;
                    }
                }

                // Defend a real prize, facing its approach. Never reveal a secret
                // chamber or double up a mimic with a guard on the same chest.
                int guarded=0;
                candidates.Clear();
                foreach(var prize in prizes)
                {
                    var room=rooms.Find(s=>s.room==prize.room);
                    if(room==null || room.taken)continue;
                    foreach(var p in room.floor)
                    {
                        float distance=Vector3.Distance(p,prize.point);
                        if(distance<2 || distance>6.5f || !Safe(p) || !Spaced(p))continue;
                        var guard=new Site{room=room.room,watch=Watch.Prize,focus=prize.point,owner=room};
                        guard.floor.Add(p);
                        guard.doors.AddRange(room.doors);
                        candidates.Add((guard,(prize.locked?0:5)+Mathf.Abs(distance-3.5f)));
                    }
                }
                candidates.Sort((a,b)=>a.score.CompareTo(b.score));
                foreach(var choice in candidates)
                {
                    var site=choice.site;
                    if(site.owner.taken || !Spaced(site.floor[0]))continue;
                    int before=actors.childCount;
                    yield return site;
                    if(actors.childCount>before)
                    {
                        site.owner.taken=true;
                        if(++guarded>=(depth>=3?2:1))yield break;
                    }
                }
            }
        }
    }
}
