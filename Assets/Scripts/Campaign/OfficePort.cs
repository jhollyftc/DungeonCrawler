using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Reserve the court, office and cells outside the completed layout.
    // No grid cells, RNG draws, door IDs or expedition item indices change.
    internal sealed class OfficePort
    {
        internal readonly Vector3Int cell, direction;
        internal const int CourtTiles=5;
        internal const float CourtZ=-12f, Threshold=-19.5f;
        internal readonly int halls;
        internal readonly bool highVault;
        internal RegisterOffice room;
        internal int Length => halls+CourtTiles;
        internal readonly Quaternion rotation;
        internal readonly Vector3 centre;
        internal readonly bool atExit;
        internal readonly bool endCells;
        internal Vector3 Mouth => centre - rotation*Vector3.forward*(4.5f+3*Length);
        internal OfficePort(Vector3Int c,Vector3Int d,int run,bool inHall,bool extend,bool high)
        {
            cell=c;direction=d;halls=run;atExit=inHall;endCells=extend;highVault=high;
            rotation=Quaternion.LookRotation(d);
            centre=((Vector3)c+new Vector3(.5f,0,.5f)+(Vector3)d*(2+Length))*3;
        }
        internal bool Contains(Vector3 pos)
        {
            var p=Quaternion.Inverse(rotation)*(pos-centre);
            if(p.y<-.15f || p.y> (highVault?6:3) || p.z<Threshold-halls*3 || p.z>=7.5f)return false;
            if(p.z<Threshold)return Mathf.Abs(p.x)<1.5f;
            return Mathf.Abs(p.x)<(p.z< -4.5f ? 7.5f : 4.5f);
        }

        internal static OfficePort Plan(DungeonGenerator g)
        {
            var exit=g.Rooms.Find(r=>r.Type==RoomType.Exit);
            if(exit==null)return null;
            var target=exit.InteriorFloorCell;
            var grid=g.Grid;
            var avoid=new HashSet<Vector3Int>();
            foreach(var door in g.Doors)avoid.Add(door.HallwayCell);
            foreach(var gate in g.Gates)avoid.Add(gate.Cell);
            foreach(var l in g.Ladders)avoid.Add(l.BaseCell);
            if(g.Cavern!=null)avoid.Add(g.Cavern.Cell);
            var dirs=new[]{Vector3Int.forward,Vector3Int.right,Vector3Int.back,Vector3Int.left};
            var distance=g.OpenDistancesFrom(target);
            OfficePort best=null;
            int cost=int.MaxValue;
            bool Free(Vector3Int p)
            {
                if(grid.InBounds(p) && (grid[p]!=CellType.Empty || g.IsCrawlwayCell(p) ||
                    g.IsManholeOpening(p) || g.PitAt(p)!=null))return false;
                var local=(Vector3)p*3+Vector3.one*1.5f;
                return g.StairAt(local)==null && g.Cavern?.Contains(local)!=true;
            }
            foreach(var pair in distance)
            {
                var c=pair.Key;
                if(c.y!=target.y || avoid.Contains(c) || g.NearStair(c,0) ||
                    grid[c]!=CellType.Room && grid[c]!=CellType.Hallway ||
                    g.IsAlcoveCell(c) || g.IsChamberCell(c) || g.IsCrawlwayMouth(c) || g.IsManholeOpening(c) ||
                    g.PitAt(c)!=null || !g.NeedsSlabBetween(c+Vector3Int.down,c))continue;
                var room=g.RoomAt(c);
                if(room!=null && (room.SecretVault || room.Type is RoomType.Start or RoomType.ChestVault))continue;
                int score=pair.Value*3+(room==exit?0:80);
                if(score>=cost)continue;
                foreach(var d in dirs)
                {
                    var side=new Vector3Int(d.z,0,-d.x);
                    // Keep a full tile of approach. The back of an exit-room wall must
                    // never share the same plane as the office front.
                    for(int run=0;run<=8 && score+run*6<cost;run++)
                    {
                        var front=c+d*(run+1);
                        if(!Free(front))break;
                        if(run==0 || !Free(front-d+side) || !Free(front-d-side))continue;
                        bool clear=true;
                        bool high=true;
                        for(int z=0;z<CourtTiles && clear;z++)
                        for(int x=-2;x<=2 && clear;x++)
                        {
                            var tile=front+d*z+side*x;
                            clear=Free(tile);
                            high &= Free(tile+Vector3Int.up);
                        }
                        front+=d*CourtTiles;
                        for(int z=0;z<4 && clear;z++)
                        for(int x=-1;x<=1 && clear;x++)
                            clear=Free(front+d*z+side*x);
                        if(!clear)continue;
                        cost=score+run*6;
                        // Two more cells face each other at the ends of the gallery
                        // when both alcoves fit. Keep the main three on tight layouts.
                        bool extend=true;
                        for(int s=-2;s<=2;s+=4)
                            for(int z=2;z<=3;z++)
                                extend &= Free(front+d*z+side*s);
                        best=new OfficePort(c,d,run,room==exit,extend,high);
                        break;
                    }
                }
            }
            return best;
        }
    }
}
