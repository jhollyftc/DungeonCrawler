using UnityEngine;

namespace DungeonGen
{
    public partial class AmbientDirector
    {
        float draftAt, bedrockAt, waterAt, dragAt, lamentAt;
        static readonly Vector3Int[] sides =
            { Vector3Int.left, Vector3Int.forward, Vector3Int.right, Vector3Int.back };

        // Share the disturbance voice and silence windows. These events are scenery,
        // never player noise or a stimulus that can send creatures searching.
        bool TryLiving(Vector3 ear)
        {
            float now = Time.time;
            if (now >= waterAt && TryUndertow(ear))
            {
                waterAt = now + choices.Next(150,241);
                return true;
            }
            if (now >= lamentAt && choices.Next(3)==0 && TryPrisonEcho(ear,true))
            {
                lamentAt = now + choices.Next(720,1321);
                return true;
            }
            if (now >= dragAt && previousSound != Disturbance.Chains &&
                choices.Next(3)==0 && TryPrisonEcho(ear,false))
            {
                dragAt = now + choices.Next(110,201);
                return true;
            }
            if (choices.Next(100)>=40) return false;
            if (now >= draftAt && (now < bedrockAt || choices.Next(2)==0) && TryDraft(ear))
            {
                draftAt = now + choices.Next(85,151);
                return true;
            }
            if (now < bedrockAt || !TryBedrock(ear)) return false;
            bedrockAt = now + choices.Next(125,221);
            return true;
        }

        bool TryUndertow(Vector3 ear)
        {
            var branch = level.Cavern;
            if (branch == null || branch.Cell.y != tracker.CurrentCell.y ||
                branch.Contains(ear-vis.transform.position)) return false;
            var mouth = vis.transform.position + branch.Entrance;
            if ((mouth-ear).sqrMagnitude > 100) return false;
            var point = mouth + (Vector3)branch.Direction*1.5f + Vector3.up*.65f;
            return BeginSound(Disturbance.Undertow,point,point);
        }

        bool TryPrisonEcho(Vector3 ear, bool voice)
        {
            var grid = level.Grid;
            foreach (var cell in level.Prisons)
            {
                if (cell.HallCell.y != tracker.CurrentCell.y) continue;
                var point = CellCentre(cell.HallCell) + Vector3.up*(voice ? 1.4f : .15f);
                float d = (point-ear).sqrMagnitude;
                if (d < (voice ? 49 : 30) || d > 169 || AudioOcclusion.Sample(point) >= .95f) continue;
                if (voice)
                {
                    var bars = Vector3.Lerp(point,CellCentre(cell.MouthCell)+Vector3.up*1.4f,.55f);
                    return BeginSound(Disturbance.Lament,bars,bars);
                }
                foreach (var side in sides)
                {
                    var next = cell.HallCell+side;
                    if (!grid.InBounds(next) || grid[next]!=CellType.Hallway ||
                        level.PitAt(next)!=null || level.PitAt(cell.HallCell)!=null) continue;
                    var end = Vector3.Lerp(point,CellCentre(next)+Vector3.up*.15f,.8f);
                    if ((end-ear).sqrMagnitude < 24 || AudioOcclusion.Sample(end)>=.95f) continue;
                    return BeginSound(Disturbance.Drag,point,end);
                }
            }
            return false;
        }

        bool TryDraft(Vector3 ear)
        {
            int start = choices.Next(4);
            for (int i=0;i<4;i++)
            {
                var side = sides[(start+i)%4];
                var cell = tracker.CurrentCell+side;
                if (!level.Grid.InBounds(cell) || level.Grid[cell]!=CellType.Empty ||
                    level.IsCrawlwayCell(cell) || level.Cavern?.Opens(tracker.CurrentCell,side)==true) continue;
                var centre = CellCentre(tracker.CurrentCell)+Vector3.up*2.22f;
                if (!Physics.Raycast(centre,side,out var hit,vis.cellSize*.75f,1,QueryTriggerInteraction.Ignore)
                    || hit.distance < vis.cellSize*.32f) continue;
                var point = hit.point+hit.normal*.06f;
                return BeginSound(Disturbance.Draft,point,point);
            }
            return false;
        }

        bool TryBedrock(Vector3 ear)
        {
            var point = CellCentre(tracker.CurrentCell) + (Vector3)sides[choices.Next(4)]*2.7f - Vector3.up*1.6f;
            return BeginSound(Disturbance.Bedrock,point,point);
        }
    }
}
