using UnityEngine;

namespace DungeonGen
{
    // These IDs live longer than the current layout, its treasure, or its Warden.
    // Unlocking a memory and actually seeing it are two different events.
    [System.Flags]
    internal enum StoryBeat
    {
        None=0, Awakening=1, MetTom=2, Answer=4, Transfer=8, Promise=16,
        Counting=32, WetInk=64, Bowl=128, Tovin=256, Orra=512, Guard=1024,
        Merrit=2048, TransferSheet=4096, Impression=8192,
        AdaCounting=16384, Rations=32768, Matthias=65536, OfficeOpened=131072,
        PlaceSet=262144
    }

    internal static class MossStory
    {
        internal static bool Record(Campaign.Record run,StoryBeat fact)
        {
            if(!Campaign.Active || run!=Campaign.Run)return false;
            if(run.Saw(fact))return true;
            var previous=run.story;
            run.story|=fact;
            if(Campaign.Save())return true;
            run.story=previous;
            PlayerMessage.Show("Couldn’t save this memory. Try again.");
            return false;
        }

        internal static AudioClip Tap(int index)=>Resources.Load<AudioClip>("Moss/Tap"+index);

        // Never draw from the generation stream or insert objects in ExpeditionIndex.
        // Use the clear hallway side of the jamb, independent of the prison lock.
        internal static PrisonSpec Cell(DungeonGenerator plan,int depth,out PrisonSpec neighbour,DungeonVisualizer vis=null)
        {
            neighbour=null;
            PrisonSpec best=null;
            int high=int.MinValue;
            // Prefer a cell along the natural first descent. Read distances
            // only after generation, without changing a single room or path.
            var start=depth==1?plan.Refuge?.cell ?? plan.Rooms.Find(r=>r.Type==RoomType.Start)?.InteriorFloorCell:null;
            var end=depth==1?plan.Road?.cell ?? plan.Rooms.Find(r=>r.Type==RoomType.Exit)?.InteriorFloorCell:null;
            var from=start.HasValue?plan.OpenDistancesFrom(start.Value):null;
            var to=end.HasValue?plan.OpenDistancesFrom(end.Value):null;
            bool Clear(Vector3Int c)=>!plan.NearStair(c,0) &&
                !plan.Gates.Exists(g=>g.Cell==c) && !plan.IsCrawlwayMouth(c) &&
                plan.NeedsSlabBetween(c+Vector3Int.down,c);
            foreach(var p in plan.Prisons)
            {
                if(!Clear(p.HallCell))continue;
                PrisonSpec pair=null;
                // RecessFits always leaves solid rock between two cells. Use the
                // closest legal neighbours, with one clear bay between their doors.
                if(depth==2)
                    pair=plan.Prisons.Find(q=>q.Direction==p.Direction && q.HallCell.y==p.HallCell.y &&
                        (p.HallCell-q.HallCell).sqrMagnitude==4 &&
                        Vector3.Dot(p.Direction,q.HallCell-p.HallCell)==0 && Clear(q.HallCell) &&
                        plan.Grid[(p.HallCell+q.HallCell)/2]==CellType.Hallway && Clear((p.HallCell+q.HallCell)/2));
                if(pair!=null && vis)
                {
                    // A harvested vine or a door can change the usable stretch at runtime.
                    Vector3 at=Face(vis,p)-(Vector3)p.Direction*1.5f+Vector3.up*1.2f;
                    if(Physics.SphereCast(at,.32f,pair.HallCell-p.HallCell,out _,vis.cellSize*2,
                        LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible"),QueryTriggerInteraction.Ignore))
                        pair=null;
                }
                int score=(pair!=null?1000:0)+(p.IsEnterable?10:0)-
                    (plan.Doors.Exists(d=>d.HallwayCell==p.HallCell)?5:0);
                if(from!=null && to!=null)
                {
                    // Shorter combined walk wins. Size and doorway clearance
                    // break ties between sites on equally direct paths.
                    if(!from.TryGetValue(p.HallCell,out int a) || !to.TryGetValue(p.HallCell,out int b))continue;
                    score-=16*(a+b);
                }
                if(best!=null && (score<high || score==high &&
                    (depth==3?p.HallCell.y<=best.HallCell.y:p.HallCell.y>=best.HallCell.y)))continue;
                high=score;
                best=p;
                neighbour=pair;
            }
            return best;
        }

        internal static Vector3 Face(DungeonVisualizer vis,PrisonSpec p)=>
            vis.transform.position+((Vector3)p.HallCell+new Vector3(.5f,0,.5f)+(Vector3)p.Direction*.5f)*vis.cellSize;
    }
}
