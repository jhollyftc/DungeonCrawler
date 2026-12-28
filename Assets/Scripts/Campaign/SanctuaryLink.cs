using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    // The port uses exactly one outside wall. Reserve it before either the
    // greybox collision mesh or the instanced wall and socket pass is built.
    internal sealed class SanctuaryLink
    {
        internal Vector3Int cell, outside;
        internal int length;
        internal bool prison,legacy;
        internal const int Flights=3;
        internal int FlightCount => legacy ? 0 : prison ? 1 : Flights;
        internal float Drop => FlightCount*3;
        // A return around a masonry pier keeps the prison out of sight
        // from the cathedral. The bend stays entirely outside the grid.
        internal const int Lane=57;
        internal float End => 19.5f+length*3;
        internal Quaternion Rotation => Quaternion.Euler(0,Mathf.Atan2(outside.z,-outside.x)*Mathf.Rad2Deg,0);
        internal Vector3 Origin => ((Vector3)cell+new Vector3(.5f,0,.5f)+.5f*(Vector3)outside)*3
            -Rotation*new Vector3(End,-Drop,Lane);
        // The generated floor is visible only from the last leg of the
        // passage. Reuse its entry cell for the flood fill outside the grid.
        internal bool InWing(Vector3 p,out bool behindBend)
        {
            var q=Quaternion.Inverse(Rotation)*(p-Origin);
            // The last steps can see into the dungeon before crossing the gameplay boundary.
            behindBend=q.x<19.3f || q.z>61.6f;
            if(q.x<19.5f)return q.x>=-11 && q.z>=-2 && q.z<=86 && q.y>=-.5f && q.y<12;
            return q.x<End && q.y>=-Drop-.25f && q.y<4 && q.z>55.5f && q.z<(q.x<22.5f?64.5f:58.5f);
        }

        // A short colonnade frames the view into a broad starting
        // hall. Keep both sides clear if either one would narrow a route.
        internal Vector3Int Pier(int row,int side) => cell-outside*(1+row*2)+new Vector3Int(outside.z,0,-outside.x)*side;
        internal int pierRows;

        bool FitsPiers(int row,DungeonGenerator plan,Room room,HashSet<Vector3Int> avoid)
        {
            if(room==null || plan.RoomAt(cell)!=room || cell.y!=room.Bounds.yMin)return false;
            for(int across=-2;across<=2;across++)
            for(int along=-1;along<=1;along++)
            {
                var c=Pier(row,across)+outside*along;
                if(!room.Contains(c) || plan.Grid[c]!=CellType.Room || room.Holes.Contains(c) ||
                   avoid.Contains(c) || plan.IsManholeOpening(c) || plan.PitAt(c)!=null)return false;
            }
            return Pier(row,1)!=room.InteriorFloorCell && Pier(row,-1)!=room.InteriorFloorCell;
        }

        internal bool Opens(Vector3Int c,Vector3Int d)=>cell==c && outside==d;

        internal static SanctuaryLink Plan(DungeonGenerator plan)
        {
            var g=plan.Grid;
            var start=plan.Rooms.Find(r=>r.Type==RoomType.Start);
            var avoid=new HashSet<Vector3Int>();
            foreach(var a in plan.Doors)avoid.Add(a.HallwayCell);
            foreach(var a in plan.Gates)avoid.Add(a.Cell);
            foreach(var a in plan.Alcoves)avoid.Add(a.HallCell);
            foreach(var a in plan.Ladders)avoid.Add(a.BaseCell);
            var dirs=new[]{Vector3Int.left,Vector3Int.forward,Vector3Int.back,Vector3Int.right};
            SanctuaryLink best=null;
            float lowest=float.MaxValue;
            for(int i=0;i<g.Length;i++)
            {
                if(g[i]!=CellType.Hallway && g[i]!=CellType.Room)continue;
                var c=g.Position(i);
                var room=plan.RoomAt(c);
                if(avoid.Contains(c) || plan.IsAlcoveCell(c) || plan.IsChamberCell(c) ||
                   plan.IsCrawlwayMouth(c) || plan.IsManholeOpening(c) || plan.PitAt(c)!=null ||
                   !plan.NeedsSlabBetween(c+Vector3Int.down,c) || room?.Type==RoomType.ChestVault ||
                   room?.Type==RoomType.Exit)continue;
                foreach(var d in dirs)
                {
                    if(plan.Cavern?.Direction==d || plan.Passage!=null && plan.Passage.Conflicts(c,d))continue;
                    int n=0;
                    var p=c+d;
                    for(;g.InBounds(p) && g[p]==CellType.Empty && !plan.IsCrawlwayCell(p) && !plan.IsManholeOpening(p);p+=d)n++;
                    if(g.InBounds(p))continue;
                    float score=(start!=null && c.y!=start.Bounds.yMin?500:0)+2.5f*n+Mathf.Max(0,n-4)*4+(room==start?0:room==null?10:36);
                    if(start!=null)score+=Vector3.Distance(start.Bounds.center,c)+7*Mathf.Abs(start.Bounds.yMin-c.y);
                    if(score>=lowest)continue;
                    var link=new SanctuaryLink{cell=c,outside=d,length=n+2,prison=Campaign.Run.Prison,legacy=Campaign.Run.LegacyWalk};
                    link.length+=link.FlightCount*3;
                    if(plan.Cavern!=null)
                    {
                        // A perpendicular cavern can wrap the corner of the grid.
                        var cave=plan.Cavern;
                        Vector3 Local(Vector3 v)=>Quaternion.Inverse(link.Rotation)*(v-link.Origin);
                        var q=Local(cave.Entrance+(Vector3)cave.Direction*(cave.Run+20));
                        if(q.x>-39 && q.x<44 && q.z>-28 && q.z<105)continue;
                        var b=Local(cave.Entrance);
                        if(b.x>=19 && b.x<=link.End+1.5f && b.y>=-link.Drop-3.1f && b.y<=4 &&
                           (b.z-Lane)*(q.z-Lane)<=0)continue;
                    }
                    lowest=score;
                    best=link;
                }
            }
            if(best!=null && !best.legacy)
                while(best.pierRows<2 && best.FitsPiers(best.pierRows,plan,start,avoid))best.pierRows++;
            return best;
        }
    }
}
