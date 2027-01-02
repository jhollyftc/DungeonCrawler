using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // The first prison has TWO mouths. The gaol and the unbound cathedral
    // exist on the same map, so the player can walk all the way to the nave.
    internal sealed class SanctuaryRoad
    {
        internal Vector3Int cell,direction;
        internal int extra;
        internal float Start => 34.5f-3*extra;
        internal Quaternion Rotation=>Quaternion.LookRotation(direction);
        internal Vector3 Origin=>((Vector3)cell+new Vector3(.5f,0,.5f)+(Vector3)direction*.5f)*3
            -Rotation*new Vector3(3,0,Start);

        internal bool Contains(Vector3 p,out Vector3 local)
        {
            local=Quaternion.Inverse(Rotation)*(p-Origin);
            return local.y>=-.25f && local.y<12 && local.z>=Start && local.z<=86 &&
                (local.z<46.5f ? Mathf.Abs(local.x-3)<=1.5f : (local.x>=-5 || CampaignWing.InWorkshop(local)) && local.x<=21);
        }

        internal static SanctuaryRoad Plan(DungeonGenerator plan,bool stair=false,bool entrance=false,ExpeditionMemory.Link saved=default)
        {
            var end=entrance?RoomType.Start:RoomType.Exit;
            var exit=plan.Rooms.Find(r=>r.Type==end);
            if(exit==null)return null;
            var grid=plan.Grid;
            var reserved=new HashSet<Vector3Int>();
            foreach(var door in plan.Doors)
            {
                reserved.Add(door.HallwayCell);
                reserved.Add(door.HallwayCell+door.Direction);
            }
            foreach(var l in plan.Ladders)reserved.Add(l.BaseCell);
            foreach(var gate in plan.Gates)reserved.Add(gate.Cell);
            var directions=new[]{Vector3Int.forward,Vector3Int.left,Vector3Int.right,Vector3Int.back};
            SanctuaryRoad best=null;
            float cost=float.PositiveInfinity;
            var target=exit.InteriorFloorCell;
            // Pick the shortest clear run beyond the exit. On enclosed plans
            // the nearest suitable outer face of the last floor is the fallback.
            for(int pass=0;pass<2 && best==null;pass++)
            for(int i=0;i<grid.Length;i++)
            {
                if(grid[i]!=CellType.Room && grid[i]!=CellType.Hallway)continue;
                var c=grid.Position(i);
                if(c.y!=target.y || reserved.Contains(c) || plan.IsManholeOpening(c) || plan.IsCrawlwayMouth(c) ||
                   plan.IsAlcoveCell(c) || plan.IsChamberCell(c) || plan.PitAt(c)!=null ||
                   !plan.NeedsSlabBetween(c+Vector3Int.down,c))continue;
                var r=plan.RoomAt(c);
                if(pass==0 && r!=exit || r!=null && (r.SecretVault || r.Type==RoomType.ChestVault || r.Type==(entrance?RoomType.Exit:RoomType.Start)))continue;
                foreach(var dir in directions)
                {
                    var p=c+dir;
                    int n=0;
                    while(grid.InBounds(p) && grid[p]==CellType.Empty && !plan.IsCrawlwayCell(p) && !plan.IsManholeOpening(p))
                    {
                        p+=dir;
                        n++;
                    }
                    if(grid.InBounds(p))continue;
                    int extra=!stair?Mathf.Max(0,n-3):n;
                    float score=saved.Matches(c,dir)?-1:extra*2+Vector3.Distance(c,target)+n*.15f;
                    if(score>=cost)continue;
                    var test=new SanctuaryRoad {cell=c,direction=dir,extra=extra};
                    if(stair && plan.Ascent?.Overlaps(test)==true)continue;
                    if(plan.Refuge is SanctuaryLink home && Mathf.Abs(c.y-home.cell.y)<=4)
                    {
                        // A matching direction can put the new nave in the
                        // starting cellblock. Reject overlapping wings.
                        bool conflict=false;
                        for(int z=0;z<=17+extra && !conflict;z++)
                        for(int u=z<4+extra?0:-5;u<=(z<4+extra?0:6);u++)
                        {
                            var point=test.Origin+test.Rotation*new Vector3(3+u*3,0,test.Start+1.5f+z*3);
                            var q=Quaternion.Inverse(home.Rotation)*(point-home.Origin);
                            if(q.x>=-12 && q.x<=21 && q.z>=-3 && q.z<=60 ||
                               q.x>=19 && q.x<home.End && Mathf.Abs(q.z-SanctuaryLink.Lane)<3)
                            {conflict=true;break;}
                        }
                        if(conflict)continue;
                    }
                    cost=score;
                    best=test;
                }
            }
            return best;
        }
    }

    internal sealed partial class CampaignWing
    {
        internal CampaignWing destination;
        internal bool arrivalWing;
        internal float approachStart;
        static CampaignWing BuildDestination(DungeonVisualizer dungeon,SanctuaryRoad road)
        {
            var root=new GameObject("Sanctuary beyond the cells");
            var tr=root.transform;
            tr.SetParent(dungeon.transform,false);
            tr.localPosition=road.Origin;
            var hall=root.AddComponent<CampaignWing>();
            hall.arrivalWing=true;
            hall.approachStart=road.Start;
            hall.kit=dungeon.kit;
            hall.art=Resources.Load<CampaignKit>("CampaignKit");
            int first=dungeon.windowSites.Count;
            hall.Landing(road.extra);
            hall.Cathedral(dungeon);
            hall.Crossing(null);
            hall.Air(dungeon);
            hall.innerWard=hall.ward.GetComponent<Collider>();
            tr.rotation=road.Rotation;
            for(int i=first;i<dungeon.windowSites.Count;i++)
            {
                var site=dungeon.windowSites[i];
                dungeon.windowSites[i]=(tr.TransformPoint(site.pos-tr.position),tr.rotation*site.inward,site.kind);
            }
            return hall;
        }

        void WardEntrance(float z)
        {
            // Match the grid wall plane, including the kit's visual nudge.
            Place(art["Archway_magical_P"],new Vector3(3,0,z)+kit.wallOffset+kit.globalVisualOffset,180);
            for(int side=-1;side<=1;side+=2)
            {
                Block("Ward jamb",new Vector3(3+side*1.26f,1.5f,z),new Vector3(.48f,3,.57f));
                Lamp(new Vector3(3+side*1.16f,1.65f,z-.58f),Patina,3.9f,5.4f);
            }
            for(float u=z+1.5f;u<37;u+=6)
            {
                Sconce(1.68f,u,90);
                Sconce(4.32f,u,-90);
                Lamp(new Vector3(3,1.62f,u+1.62f),Patina,2.25f,5.61f);
            }
        }
    }
}
