#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DungeonGen
{
    // -batchmode -executeMethod DungeonGen.StairChecks.Run -quit
    public static class StairChecks
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new System.InvalidOperationException("Stair check failed " + detail);
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new System.InvalidOperationException();
            EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
            var v = Object.FindAnyObjectByType<DungeonVisualizer>();
            var up = Vector3Int.up;
            var sides = new[] { Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back };
            int flights = 0, gallery = 0, partitions = 0, covered = 0, lit = 0;

            for (int i = 0; i <= 60; ++i)
            {
                int seed = i == 0 ? -69755 : 13037 + i * 421;
                var cfg = v.config.Next(i == 0 ? 1 : 1 + (i - 1) % 20);
                cfg.recipeRooms = true;
                var gen = new DungeonGenerator(cfg, seed);
                gen.Generate();
                var grid = gen.Grid;
                foreach (var s in gen.Stairs.Values.Distinct())
                {
                    flights++;
                    var top = s.Entry + s.Dir * 3 + up;
                    var first = s.Entry + s.Dir;
                    var room = gen.RoomAt(first);
                    if (room != null) gallery++;
                    var mount = first + up;
                    if (gen.RoomAt(mount) == null && gen.NeedsSlabBetween(mount, mount + up))
                    {
                        covered++;
                        if (DungeonVisualizer.HasStairLantern(gen, mount)) lit++;
                    }
                    Check(!gen.HasPartition(s.Entry, first) && !gen.HasPartition(top, top - s.Dir),
                        $"blocked landing {s.Entry} seed {seed}");
                    foreach (var c in new[] { first, first + s.Dir })
                    {
                        Check(!gen.NeedsSlabBetween(c, c + up), $"blocked ramp {c} seed {seed}");
                        foreach (var t in new[] { c, c + up })
                        foreach (var d in sides)
                        {
                            var n = t + d;
                            if (!grid.InBounds(n) || grid[n] == CellType.Empty) continue;
                            bool open = n == s.Entry || n == top || n == first || n == first + s.Dir ||
                                n == first + up || n == first + s.Dir + up || room?.Contains(n) == true;
                            Check(gen.HasPartition(t, n) == !open && gen.HasPartition(n, t) == !open,
                                $"boundary {t} to {n} seed {seed}");
                            if (!open) partitions++;
                        }
                    }
                }
                if (i == 0) CheckReportedLanding(gen, v);
            }
            Check(partitions > 0 && gallery > 0, "missing coverage");
            Check(lit > 0 && lit < covered, "expected both lit and unlit stairs");
            Debug.Log($"Stair checks passed. 61 layouts, {flights} flights including {gallery} interior stairs, {partitions} sealed faces. Lanterns on {lit}/{covered} covered corridor flights.");
        }

        static void CheckReportedLanding(DungeonGenerator gen, DungeonVisualizer v)
        {
            var upper = new Vector3Int(19, 7, 22);
            var lower = upper + Vector3Int.down;
            var side = Vector3Int.left;
            var sites = new List<DungeonKitPlacer.SurfaceSite>();
            float floor = float.NegativeInfinity, ceiling = float.NegativeInfinity;
            DungeonKitPlacer.Enumerate(gen, v.kit, new HashSet<string>(), (p, pos, rot, offset, c) =>
            {
                if (pos != (Vector3)upper + new Vector3(.5f, 0, .5f)) return;
                float top = offset.y + p.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y) - p.transform.position.y;
                if (c == lower) ceiling = top;
                if (c == upper) floor = top;
            }, v.roomStyle, surfaceSites: sites);
            Check(ceiling < 0 && float.IsFinite(ceiling) && floor > 0, $"ceiling {ceiling}, floor {floor}");
            var shell = DungeonMesher.Build(gen, v.cellSize, null, v.wallMargin, false);
            var collider = shell.GetComponent<MeshCollider>();
            Physics.SyncTransforms();
            bool Blocked(Vector3Int c, Vector3Int dir) => collider.Raycast(
                new Ray(((Vector3)c + Vector3.one * .5f) * v.cellSize, dir), out _, v.cellSize * .51f);
            foreach (var (cell, dir) in new[] { (upper, side), (upper + side, -side) })
            {
                Check(sites.Count(s => s.Cell == cell && s.FaceDir == dir && s.Prefab) == 1, $"visible wall {cell}");
                Check(Blocked(cell, dir), $"collision {cell}");
            }
            Check(!Blocked(lower, side) && !Blocked(upper, Vector3Int.back), "blocked route");
            Check(Blocked(upper, Vector3Int.down) && Blocked(lower, Vector3Int.up), "slab collision");
            foreach (var m in shell.GetComponent<MeshRenderer>().sharedMaterials) Object.DestroyImmediate(m);
            Object.DestroyImmediate(collider.sharedMesh);
            Object.DestroyImmediate(shell);
        }
    }
    // -depthReview -storyReview -stairReview with DepthReviewBuild.Run
    internal sealed partial class DepthReviewProbe
    {
        IEnumerator LandingReview(CampaignPlayer actor, DungeonVisualizer map, Camera cam, string path,
            System.Action<Vector3,Vector3> Stand)
        {
            // Simulate the end of a passage with a fading voice left over.
            // Both a new threat and a return to that same threat must work.
            var score=new DungeonScore();
            score.Bind(transform,null);
            var hallSpace=new AudioSpace{Kind=SpaceKind.Hallway};
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var scoreType=typeof(DungeonScore);
            var id=scoreType.GetField("current",flags);
            var fade=scoreType.GetField("tailCue",flags);
            foreach(var music in new[]{"Deep","Fight"})
            {
                score.Tick(map.Generator,actor.transform,hallSpace,.2f,false);
                var outgoing=(AudioSource)scoreType.GetField("tail",flags).GetValue(score);
                object cue=System.Enum.Parse(id.FieldType,music);
                fade.SetValue(score,cue);
                outgoing.clip=((AudioClip[])scoreType.GetField("clips",flags).GetValue(score))[(int)cue];
                outgoing.mute=true;
                ((AudioSource)scoreType.GetField("source",flags).GetValue(score)).mute=true;
                outgoing.volume=.15f;
                outgoing.Play();
                yield return new WaitForSecondsRealtime(.28f);
                Check(outgoing.isPlaying && id.GetValue(score).ToString()=="Rest","fading "+music+" from rest");
                scoreType.GetField("hitUntil",flags).SetValue(score,Time.time+1f);
                score.Tick(map.Generator,actor.transform,hallSpace,.2f,false);
                Check(id.GetValue(score).ToString()=="Fight","combat interruption "+music);
                for(int i=0;i<35;i++){
                    yield return null;
                    score.Tick(map.Generator,actor.transform,hallSpace,.2f,false);
                }
                score.Stop();
            }

            var upper=map.transform.position+new Vector3(19.5f,7,22.5f)*map.cellSize;
            var shots=new[]{
                (upper+Vector3.back*2.35f,upper+Vector3.up*.85f,"Hall"),
                (upper+Vector3.right*.65f,upper+Vector3.left*2+Vector3.up*.95f,"Wall"),
                (upper+Vector3.left*8.9f,upper+Vector3.left*1.3f+Vector3.down*.87f,"Down"),
                (upper+Vector3.down*3+Vector3.right*.45f,upper+Vector3.left*5+Vector3.up*.45f,"Up"),
                (upper+Vector3.down*3+Vector3.forward*2.5f,upper+Vector3.down*.6f,"Below")
            };
            foreach(var shot in shots)
            {
                Stand(shot.Item1,shot.Item2);
                yield return new WaitForSecondsRealtime(.48f);
                Capture(cam,Path.Combine(path,"Stair-"+shot.Item3));
            }

            // Check the real lighting sites, including the shared-slab recess.
            var gen=map.Generator;
            int lit=0,covered=0;
            foreach(var flight in gen.Stairs.Values.Distinct())
            {
                var c=flight.Entry+flight.Dir+Vector3Int.up;
                var above=c+Vector3Int.up;
                if(gen.RoomAt(c)!=null || !gen.NeedsSlabBetween(c,above))continue;
                covered++;
                var ceiling=map.transform.position+((Vector3)above+new Vector3(.5f,0,.5f))*map.cellSize;
                if(gen.Grid.InBounds(above) && gen.Grid[above]!=CellType.Empty)ceiling.y-=.15f;
                var wick=ceiling-Vector3.up*.9f;
                int lamps=map.roomAccents.Count(a=>(a.light-wick).sqrMagnitude<.25f);
                if(lamps==0)continue;
                Check(lamps==1,"single lantern above "+c);
                if(++lit>1)continue;
                var entry=map.transform.position+((Vector3)flight.Entry+new Vector3(.5f,0,.5f))*map.cellSize;
                var exit=entry+(Vector3)(3*flight.Dir+Vector3Int.up)*map.cellSize;
                var forward=(Vector3)flight.Dir;
                foreach(var shot in new[]{
                    (exit,wick-Vector3.up*1.25f,"Down"),
                    (entry+forward*1.8f+Vector3.up*.17f,wick-Vector3.up*.58f,"Up"),
                    (exit-forward*3.23f-Vector3.up*.81f,wick,"Close")})
                {
                    Stand(shot.Item1,shot.Item2);
                    yield return new WaitForSecondsRealtime(.72f);
                    Capture(cam,Path.Combine(path,"Lantern"+shot.Item3));
                }
            }
            Check(lit>0 && lit<covered,$"lanterns above {lit} of {covered} covered corridor flights");

            var goblin=Object.FindObjectsByType<GoblinBodyLanguage>()
                .First(g=>g.GetComponent<NpcBrain>() && !g.GetComponent<Health>().IsDead);
            var guard=goblin.GetComponent<NpcBrain>();
            var life=goblin.GetComponent<Health>();
            var origin=goblin.transform.position;
            Stand(LimestoneGrotto.Feet(goblin.transform)+goblin.transform.forward*1.6f,origin+Vector3.up);
            guard.enabled=true;
            guard.goblinFlightChance=1;
            actor.GetComponent<Health>().TakeDamage(new DamageInfo{type=DamageType.Melee,instigator=goblin.gameObject,
                amount=3,point=actor.transform.position,direction=-goblin.transform.forward});
            yield return new WaitForSecondsRealtime(.25f);
            life.SyncLife(life.max*.16f);
            yield return new WaitForSecondsRealtime(.8f);
            Check(guard.Disarmed && !life.IsDead,"fleeing goblin, distance "+Vector3.Distance(origin,goblin.transform.position));
            life.TakeDamage(new DamageInfo{type=DamageType.Melee,instigator=actor.gameObject,amount=10000,
                point=goblin.transform.position+Vector3.up,direction=goblin.transform.forward});
            Check(life.IsDead,"killed fleeing goblin");
            yield return new WaitForSecondsRealtime(7f);
        }
    }
}
#endif
