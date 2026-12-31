using UnityEngine;

namespace DungeonGen
{
    // The stair core is common to both worlds. Its two open ends face opposite
    // directions. Only the run of level tunnel between a flight and its grid varies.
    internal sealed class DescentPort
    {
        internal readonly Vector3Int cell,direction;
        internal readonly int depth,destination,extra;
        internal readonly Quaternion rotation;
        internal readonly Vector3 origin;
        internal bool Upper=>destination>depth;
        internal float End=>10.5f+3*extra;
        internal Vector3 Door=>new(Upper?0:12,Upper?3:-3,Upper?-End:End);

        DescentPort(SanctuaryRoad face,int level,int to)
        {
            depth=level;
            destination=to;
            cell=face.cell;
            direction=face.direction;
            extra=face.extra;
            rotation=Quaternion.LookRotation(Upper?direction:-direction);
            var mouth=((Vector3)cell+new Vector3(.5f,0,.5f)+.5f*(Vector3)direction)*3;
            origin=mouth-rotation*Door;
        }
        // Always reserve the entrance first. Adding the next chapter must
        // leave the previous chapter's arrival wall in the same place.
        internal static void Reserve(DungeonGenerator gen,int depth,ExpeditionMemory memory)
        {
            if(depth<2 || gen.HasStairs)return;
            DescentPort Plan(int to,ExpeditionMemory.Link link)
            {
                if(to<2 || !DepthAtlas.Current.Playable(to))return null;
                var face=SanctuaryRoad.Plan(gen,true,to<depth,link);
                return face!=null?new DescentPort(face,depth,to):null;
            }
            gen.Ascent=Plan(depth-1,memory?.up??default);
            gen.Descent=Plan(depth+1,memory?.down??default);
        }

        // Both flights and the cross corridor are axis-aligned in the grid.
        // Check their occupied tiles, including the high end of each flight.
        internal bool Overlaps(SanctuaryRoad face)
        {
            if(cell==face.cell)return true;
            var other=new DescentPort(face,depth,depth+1);
            Bounds Box(DescentPort p,bool core)
            {
                var a=p.origin+p.rotation*(core?Vector3.zero:p.Door);
                var b=p.origin+p.rotation*(core?Vector3.right*12:Vector3.right*p.Door.x);
                var bounds=new Bounds(a,Vector3.zero);
                bounds.Encapsulate(b);
                bounds.Expand(3.15f);
                return bounds;
            }
            var flight=Box(this,false);
            var turn=Box(this,true);
            var inbound=Box(other,false);
            var bend=Box(other,true);
            return flight.Intersects(inbound) || flight.Intersects(bend) ||
                turn.Intersects(inbound) || turn.Intersects(bend);
        }

        internal bool Opens(Vector3Int c,Vector3Int d)=>c==cell && d==direction;
        internal bool Conflicts(Vector3Int c,Vector3Int d)
        {
            if(c==cell)return true;
            // Leave a clear side for the turns, including the cavern's outlying rocks.
            if(d==direction)return true;
            if(d==-direction)return false;
            Vector3 bend=origin+rotation*new Vector3(6,0,0);
            return Vector3.Dot(bend-((Vector3)c+Vector3.one*.5f)*3,d)>-17;
        }

        internal bool Contains(Vector3 world)
        {
            var local=Quaternion.Inverse(rotation)*(world-origin);
            if(Mathf.Abs(local.y)>6)return false;
            return Mathf.Abs(local.z)<1.51f && local.x>=-1.5f && local.x<=13.5f ||
                Mathf.Abs(local.x-Door.x)<1.52f && (Upper?-local.z:local.z)>0 &&
                Mathf.Abs(local.z)<End;
        }
    }
}
