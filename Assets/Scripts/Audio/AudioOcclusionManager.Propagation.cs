using UnityEngine;

namespace DungeonGen
{
    public partial class AudioOcclusionManager
    {
        internal DungeonVisualizer dungeon;
        int wood, bars, ignore;
        void Awake()
        {
            wood=LayerMask.GetMask("Doors");
            bars=LayerMask.GetMask("DoorBarred");
            ignore=LayerMask.GetMask("NPC","Player","Viewmodel","DoorJam","DoorStandoff","Projectile");
        }

        int Solid => (blockerMask.value | wood | bars) & ~ignore;
        bool Blocked(Vector3 a, Vector3 b, int mask, float skin=0)
        {
            Vector3 v=b-a;
            float length=v.magnitude;
            return length>skin && Physics.Raycast(a,v,length-skin,mask,QueryTriggerInteraction.Ignore);
        }

        // Atmosphere placement and torch selection require a direct sightline
        // even when a sound could reach the listener through another passage.
        internal bool Direct(Vector3 pos)
        {
            var listener=AudioCull.Listener;
            return !occlude || !listener || !Blocked(listener.transform.position,pos,Solid,sourceSkin);
        }

        public float SampleAt(Vector3 pos) => Trace(pos,out _);

        // The first bend provides a bearing for detached, pooled voices.
        internal float Trace(Vector3 pos,out Vector3 bearing)
        {
            bearing=pos;
            if (!occlude || !AudioCull.Listener) return 0;
            return TraceFrom(AudioCull.Listener.transform.position,pos,out bearing,out _,sourceSkin);
        }

        // AI queries must originate at the creature, even when the player
        // is in another room. A closed door localizes a sound to its near side.
        internal float TraceFrom(Vector3 ear,Vector3 pos,out Vector3 bearing,out Vector3? threshold,float skin)
        {
            bearing=pos;
            threshold=null;
            float distance=Vector3.Distance(ear,pos);
            var mask=Solid;
            if (distance<=skin || !Blocked(ear,pos,mask,skin)) return 0;

            // Only soften the obstruction if there isn't also masonry behind it.
            if (!Blocked(ear,pos,mask & ~(wood|bars),skin))
            {
                // Cell gates share the Doors layer with the solid swinging leaves.
                if (!Physics.Raycast(ear,pos-ear,out var hit,distance-skin,wood|bars,
                    QueryTriggerInteraction.Ignore)) return .19f;
                threshold=hit.point+hit.normal*.6f;
                if ((bars & (1<<hit.collider.gameObject.layer))!=0) return .19f;
                var door=hit.collider.GetComponentInParent<PhysicsDoor>();
                return door && door.Barred ? .19f : .70f;
            }

            var gen=dungeon ? dungeon.Generator : null;
            if (gen==null || distance>19) return 1;
            var a=AudioSpace.CellOf(dungeon,ear);
            var b=AudioSpace.CellOf(dungeon,pos+Vector3.up*.045f);
            if (a.y!=b.y || a==b || !Open(gen,a) || !Open(gen,b)) return 1;

            float best=1;
            // Test the two L routes, then doglegs through intermediate or
            // neighbouring passages. Bound the work even in a huge dungeon.
            Bend(gen,ear,pos,a,b,a.x,true,distance,ref best,ref bearing);
            Bend(gen,ear,pos,a,b,b.x,true,distance,ref best,ref bearing);
            if (best<1) return best;
            for(int axis=0;axis<2;axis++)
            {
                int start=axis==0 ? a.x : a.z, end=axis==0 ? b.x : b.z;
                if (axis==0 ? a.z==b.z : a.x==b.x) continue;
                for(int i=Mathf.Min(start,end)-1;i<=Mathf.Max(start,end)+1;i++)
                {
                    if(i==start || i==end)continue;
                    Bend(gen,ear,pos,a,b,i,axis==0,distance,ref best,ref bearing);
                }
            }
            return best;
        }

        static bool Open(DungeonGenerator gen,Vector3Int cell) =>
            gen.Grid.InBounds(cell) && (gen.Grid[cell]!=CellType.Empty || gen.IsCrawlwayCell(cell));

        void Bend(DungeonGenerator gen,Vector3 ear,Vector3 pos,Vector3Int a,Vector3Int b,
            int lane,bool alongZ,float direct,ref float best,ref Vector3 bearing)
        {
            var c=a; var d=b;
            if(alongZ)c.x=d.x=lane;
            else c.z=d.z=lane;
            if(c==d || (c==a && d==b) || !Open(gen,c) || !Open(gen,d))return;
            Vector3 Center(Vector3Int cell) => dungeon.transform.position+
                new Vector3(cell.x+.5f,cell.y+.36f,cell.z+.5f)*dungeon.cellSize;
            var p=c==a ? ear : Center(c);
            var q=d==b ? pos : Center(d);
            float path=Vector3.Distance(ear,p)+Vector3.Distance(p,q)+Vector3.Distance(q,pos);
            float loss=(c==a || d==b ? .36f : .49f)+.032f*Mathf.Max(0,path-direct);
            if(loss>=best || path>23) return;
            int mask=Solid;
            if (Blocked(ear,p,mask) || Blocked(p,q,mask,d==b ? sourceSkin : 0)
                || Blocked(q,pos,mask,sourceSkin)) return;
            best=loss;
            var first=c==a ? q : p;
            // Preserve radial rolloff. Bias stereo placement toward the opening.
            bearing=ear+Vector3.Slerp((pos-ear).normalized,(first-ear).normalized,.8f)*direct;
        }
    }
}
