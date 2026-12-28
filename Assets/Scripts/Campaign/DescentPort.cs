using UnityEngine;

namespace DungeonGen
{
    // The stair core is common to both worlds. Its two open ends face opposite
    // directions. Only the run of level tunnel between a flight and its grid varies.
    internal sealed class DescentPort
    {
        internal readonly Vector3Int cell,direction;
        internal readonly int depth,extra;
        internal readonly Quaternion rotation;
        internal readonly Vector3 origin;
        internal bool Upper=>depth==2;
        internal float End=>10.5f+3*extra;
        internal Vector3 Door=>new(Upper?0:12,Upper?3:-3,Upper?-End:End);

        DescentPort(SanctuaryRoad face,int level)
        {
            depth=level;
            cell=face.cell;
            direction=face.direction;
            extra=face.extra;
            rotation=Quaternion.LookRotation(Upper?direction:-direction);
            var mouth=((Vector3)cell+new Vector3(.5f,0,.5f)+.5f*(Vector3)direction)*3;
            origin=mouth-rotation*Door;
        }
        internal static DescentPort Plan(DungeonGenerator gen,int depth)
        {
            var face=SanctuaryRoad.Plan(gen,depth);
            return face!=null?new DescentPort(face,depth):null;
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
