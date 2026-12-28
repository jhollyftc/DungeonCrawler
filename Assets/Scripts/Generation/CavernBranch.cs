using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // A side passage to the exterior. The narrow bore occupies only a checked
    // strip of solid cells; the much wider, multi-storey vault starts outside.
    public sealed class CavernBranch
    {
        public Vector3Int Cell {get;}
        public Vector3Int Direction {get;}
        public int Length {get;}
        public int Variant {get;}
        public float Run => Length*3f;
        public Vector3 Entrance => ((Vector3)Cell+new Vector3(.5f,0,.5f)+(Vector3)Direction*.5f)*3;
        public bool Opens(Vector3Int c, Vector3Int d)=>Cell==c && Direction==d;
        public bool Contains(Vector3 local)
        {
            var p=local-Entrance;
            float z=Vector3.Dot(p,Direction);
            if(z<0 || z>Run+41)return false;
            float x=Mathf.Abs(p.x*Direction.z-p.z*Direction.x);
            return z<Run ? x<1.5f && p.y>=-.2f && p.y<3 : x<18 && p.y>=-6 && p.y<17;
        }

        CavernBranch(Vector3Int cell,Vector3Int dir,int length,int variant)
        {
            Cell=cell;Direction=dir;Length=length;Variant=variant;
        }

        public static CavernBranch Plan(DungeonGenerator gen)
        {
            var grid=gen.Grid;
            var avoid=new HashSet<Vector3Int>();
            foreach(var door in gen.Doors)avoid.Add(door.HallwayCell);
            foreach(var gate in gen.Gates)avoid.Add(gate.Cell);
            foreach(var alcove in gen.Alcoves)avoid.Add(alcove.HallCell);
            foreach(var ladder in gen.Ladders)avoid.Add(ladder.BaseCell);
            var start=gen.Rooms.Find(r=>r.Type==RoomType.Start);
            var rng=new System.Random(gen.DecorSalt(80431));
            var dirs=new[]{Vector3Int.right,Vector3Int.left,Vector3Int.forward,Vector3Int.back};
            CavernBranch best=null;
            float cost=float.PositiveInfinity;
            bool Free(Vector3Int p)=> !grid.InBounds(p) ||
                (grid[p]==CellType.Empty && !gen.IsCrawlwayCell(p) && !gen.IsManholeOpening(p));
            for(int i=0;i<grid.Length;i++){
                if(grid[i]!=CellType.Hallway)continue;
                var c=grid.Position(i);
                if(avoid.Contains(c)||gen.IsAlcoveCell(c)||gen.IsChamberCell(c)||gen.IsCrawlwayMouth(c)
                    ||gen.IsManholeOpening(c)||gen.RoomAt(c)!=null)continue;
                foreach(var d in dirs){
                    if(gen.Passage!=null && gen.Passage.Conflicts(c,d))continue;
                    int count=0;
                    for(var p=c+d;grid.InBounds(p)&&Free(p);p+=d)count++;
                    if(grid.InBounds(c+d*(count+1)))continue;
                    float score=count*3.2f+(start==null?0:Vector3.Distance(start.Bounds.center,c))
                        + (start==null?0:Mathf.Abs(start.Bounds.yMin-c.y)*1.6f)+(float)rng.NextDouble()*3;
                    if(score>=cost)continue;
                    cost=score;
                    best=new CavernBranch(c,d,count,(gen.DecorSalt(80432)&int.MaxValue)%4);
                }
            }
            return best;
        }
    }
}
