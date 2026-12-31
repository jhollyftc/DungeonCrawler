using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // A side room off an existing wall. The grid and the route through it stay
    // unchanged. All coordinates here are relative to the dungeon, in metres.
    internal sealed class ProvisionPort
    {
        internal readonly Vector3Int cell,direction;
        internal readonly Vector3 centre;
        internal readonly Quaternion rotation;
        internal ProvisionHall room;

        ProvisionPort(Vector3Int c, Vector3Int d)
        {
            cell=c;
            direction=d;
            rotation=Quaternion.LookRotation(d);
            // One tile of passage, then three rows of the hall.
            centre=((Vector3)(c+d*3)+new Vector3(.5f,0,.5f))*3;
        }

        internal bool Contains(Vector3 local)
        {
            var p=Quaternion.Inverse(rotation)*(local-centre);
            return p.y>=-.15f && p.y<3 && p.z>=-7.5f && p.z<4.5f &&
                Mathf.Abs(p.x)<(p.z< -4.5f?1.5f:4.5f);
        }

        internal static ProvisionPort Plan(DungeonGenerator gen)
        {
            var start=gen.Ascent?.cell ?? gen.Rooms.Find(r=>r.Type==RoomType.Start)?.InteriorFloorCell;
            var end=gen.Descent?.cell ?? gen.Rooms.Find(r=>r.Type==RoomType.Exit)?.InteriorFloorCell;
            if(!start.HasValue || !end.HasValue)return null;
            var from=gen.OpenDistancesFrom(start.Value);
            var to=gen.OpenDistancesFrom(end.Value);
            var grid=gen.Grid;
            var reserved=new HashSet<Vector3Int>();
            foreach(var door in gen.Doors)
            {
                reserved.Add(door.HallwayCell);
                reserved.Add(door.HallwayCell+door.Direction);
            }
            foreach(var gate in gen.Gates)
            {
                reserved.Add(gate.Cell);
                foreach(var lever in gate.Levers)reserved.Add(lever.Cell);
            }
            foreach(var ladder in gen.Ladders)reserved.Add(ladder.BaseCell);
            foreach(var prison in gen.Prisons)reserved.Add(prison.HallCell);
            foreach(var recess in gen.Alcoves)reserved.Add(recess.HallCell);
            if(gen.Cavern!=null)reserved.Add(gen.Cavern.Cell);
            bool Free(Vector3Int p)
            {
                if(grid.InBounds(p) && (grid[p]!=CellType.Empty || gen.IsCrawlwayCell(p) ||
                    gen.IsManholeOpening(p) || gen.PitAt(p)!=null))return false;
                var local=(Vector3)p*3+Vector3.one*1.5f;
                return gen.StairAt(local)==null && gen.Cavern?.Contains(local)!=true;
            }
            bool Fits(Vector3Int c, Vector3Int d)
            {
                var side=new Vector3Int(d.z,0,-d.x);
                // Keep the flank of the passage, the exterior of the party
                // walls and the protruding light well clear of other rooms.
                for(int z=1;z<=5;z++)
                {
                    int width=z==1 || z==5?1:2;
                    for(int x=-width;x<=width;x++)
                    {
                        var p=c+d*z+side*x;
                        if(!Free(p))return false;
                        if(Mathf.Abs(x)<width && z<5 && (!Free(p+Vector3Int.up) || !Free(p+Vector3Int.down)))
                            return false;
                    }
                }
                return true;
            }
            var dirs=new[]{Vector3Int.forward,Vector3Int.right,Vector3Int.back,Vector3Int.left};
            ProvisionPort best=null;
            int cost=int.MaxValue;
            foreach(var pair in from)
            {
                var c=pair.Key;
                if(!to.TryGetValue(c,out int remaining))continue;
                // Prefer a wall a short walk from the arrival, on the way out.
                int score=(pair.Value+remaining)*4+Mathf.Abs(pair.Value-7);
                if(score>=cost || reserved.Contains(c) || gen.NearStair(c,1) ||
                    grid[c]!=CellType.Room && grid[c]!=CellType.Hallway ||
                    gen.IsCrawlwayMouth(c) || gen.IsChamberCell(c) || gen.IsAlcoveCell(c) ||
                    gen.PitAt(c)!=null || gen.IsPitOpening(c) || !gen.NeedsSlabBetween(c+Vector3Int.down,c))continue;
                var room=gen.RoomAt(c);
                if(room!=null && (room.SecretVault || room.Type is RoomType.Exit or RoomType.ChestVault))continue;
                foreach(var d in dirs)
                {
                    if(!Fits(c,d))continue;
                    cost=score;
                    best=new ProvisionPort(c,d);
                    break;
                }
            }
            return best;
        }
    }
}
