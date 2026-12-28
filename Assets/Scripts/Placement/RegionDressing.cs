using System.Collections.Generic;
using UnityEngine;
using H = DungeonGen.RegionDefinition.Habitat;

namespace DungeonGen
{
    // Composition after furniture, before story/loot sockets. The region never gets
    // a blocking collider or a draw from the room's random streams.
    internal static class RegionDressing
    {
        static readonly Vector3Int[] Sides={Vector3Int.right,Vector3Int.left,Vector3Int.forward,Vector3Int.back};

        internal static void Dress(DungeonGenerator gen, Room room, RoomZones zones, float size, RegionSite site,
            Transform root, InstancedDungeonRenderer batch, WallFaceRegistry walls, DecorPacking packing,
            List<RoomAccent> accents)
        {
            var d=site.Definition;
            var h=d.habitat;
            var grid=gen.Grid;
            float height=room.Bounds.size.y*size;
            Vector3 Floor(Vector3Int cell)=>root.position+((Vector3)cell+new Vector3(.5f,0,.5f))*size;
            var mid=Floor(site.Cell);
            var stream=new HashStream(site.Cell,gen.DecorSalt(27304+(int)h));
            float Roll()=>stream.Next01();
            var cells=new List<Vector3Int>();
            foreach(var c in zones.Floor)
            {
                if(grid[c]!=CellType.Room || zones.Reserved.Contains(c) || gen.IsManholeOpening(c) ||
                   PropSnap.NearStair(grid,c) || (site.Cell-c).sqrMagnitude>site.Radius*site.Radius)continue;
                cells.Add(c);
            }
            // Keep the visible evidence within a few strides of the heart even in
            // the largest halls. Break ties with a stable per-cell hash.
            int salt=stream.Next();
            cells.Sort((a,b)=>{
                int cmp=(a-site.Cell).sqrMagnitude.CompareTo((b-site.Cell).sqrMagnitude);
                return cmp!=0?cmp:DungeonKitPlacer.Hash(a,salt).CompareTo(DungeonKitPlacer.Hash(b,salt));
            });
            bool water=h==H.Water;
            bool dense=h is H.Infestation or H.Overgrowth or H.Dawn;
            bool ethereal=h is H.Haunted or H.Slime;
            bool stew=h==H.Occupation && Roll()<.64f;
            int goal=Mathf.Clamp(3+cells.Count/6,4,9)+(dense?3:0);
            if(h is H.Occupation or H.Garrison or H.Corruption)goal=Mathf.Min(goal,6);
            int count=0,fringes=0;
            var placed=new List<Vector3>();
            var lights=new List<Vector3>();
            var groups=d.floorGroups;
            if(!water && !ethereal && (groups==null || groups.Length==0))return;
            if(ethereal)goal=Mathf.Min(goal,5);

            void Draw(GameObject model, Vector3 p, Quaternion rotation, float scale)
            {
                if(batch)batch.AddInstance(model,Matrix4x4.TRS(p,rotation,Vector3.one*scale),false);
                else
                {
                    var piece=Object.Instantiate(model,p,rotation,root);
                    piece.transform.localScale*=scale;
                }
            }
            if(d.fringe)
            foreach(var c in cells)
            {
                if(fringes>=10)break;
                foreach(var v in Sides)
                {
                    if(!grid.InBounds(c+v) || grid[c+v]!=CellType.Empty)continue;
                    if(walls!=null && (!walls.WallPropsAllowed(grid.Index(c),v) || walls.IsClaimed(grid.Index(c),v)))continue;
                    float scale=.76f+.38f*Roll();
                    var tangent=new Vector3(-v.z,0,v.x);
                    var p=Floor(c)+(Vector3)v*(size*.5f-(h==H.Infestation?.36f:.19f))+
                        Vector3.up*(size+.04f)+tangent*((Roll()-.5f)*.46f);
                    if(!packing.Ceiling.Fits(c,new Vector2(p.x,p.z),scale))continue;
                    Draw(d.fringe,p,Quaternion.LookRotation(-(Vector3)v),scale);
                    packing.Ceiling.Add(c,p,scale);
                    fringes++;
                    break;
                }
            }

            // Place focal groups first, then smaller companions beside them. Score
            // many possible points inside the same occupied tile instead of
            // writing off the whole tile. Leave the middle free for the player.
            // Let small details cross an imaginary tile seam where there is
            // actual continuous floor, keeping the whole footprint on safe cells.
            var safe=new HashSet<Vector3Int>(cells);
            bool Supported(Vector3Int c,Vector3 local,float r)
            {
                var dx=Vector3Int.right*(local.x<0?-1:1);
                var dz=Vector3Int.forward*(local.z<0?-1:1);
                bool x=Mathf.Abs(local.x)+r>size*.5f;
                bool z=Mathf.Abs(local.z)+r>size*.5f;
                return (!x || safe.Contains(c+dx)) && (!z || safe.Contains(c+dz)) &&
                    (!x || !z || safe.Contains(c+dx+dz));
            }
            for(int pass=0;pass<2 && count<goal;pass++)
            foreach(var c in cells)
            {
                if(count>=goal || dense && pass==0 && count>=goal-3)break;
                bool companion=pass==1;
                if(companion && (!dense || placed.Count==0))break;
                int variant=water || ethereal?0:count%groups.Length;
                if(h==H.Occupation && groups.Length>=4)
                    variant=count==0 ? (stew?1:0) : 2+(Roll()<.5f?0:1);
                var group=water || ethereal?null:groups[variant];
                if(!water && !ethereal && !group)continue;
                float scale=h is H.Desecration or H.Corruption or H.Garrison || h==H.Occupation && count==0 ?
                    .976f+.048f*Roll() : companion?.48f+.21f*Roll():.78f+.34f*Roll();
                float radius=water?.95f:ethereal?.46f:DecorPacking.RadiusFor(null,group)*scale;
                float span=size*.41f;
                float best=float.NegativeInfinity;
                Vector3 spot=default;
                for(int attempt=0;attempt<7;attempt++)
                {
                    var local=new Vector3(2*Roll()-1,0,2*Roll()-1)*span;
                    if(!Supported(c,local,radius+.08f))continue;
                    var p=Floor(c)+local;
                    if(gen.ColumnPoints.Exists(col=>col.yFloor==c.y &&
                        (p-root.position-(Vector3)col.latticePoint*size).sqrMagnitude<(radius+.52f)*(radius+.52f)))continue;
                    if(!water && (p-mid).sqrMagnitude<3.24f)continue;
                    var xz=new Vector2(p.x,p.z);
                    if(!packing.Floor.Fits(c,xz,radius) || water && !packing.Ceiling.Fits(c,xz,.65f))continue;
                    float nearest=100f;
                    foreach(var q in placed)nearest=Mathf.Min(nearest,(p-q).sqrMagnitude);
                    if(companion && nearest>9 || !companion && nearest<(dense || h==H.Occupation?5:10))continue;
                    float score=Roll()+(companion?-nearest:Mathf.Min(13,nearest))*.16f;
                    if(h==H.Occupation && placed.Count>0)
                        score-=.57f*Mathf.Abs((p-placed[0]).magnitude-2.65f);
                    if(score>best){spot=p;best=score;}
                }
                if(float.IsNegativeInfinity(best))continue;
                if(water)
                {
                    float phase=Roll()*32;
                    if(Application.isPlaying)HallRunoff.Rain(root,spot,height,phase);
                }
                else if(!ethereal)
                {
                    float angle=Vector3.SignedAngle(Vector3.forward,mid-spot,Vector3.up);
                    Draw(group,spot,Quaternion.Euler(0,angle+Mathf.Lerp(-43,43,Roll()),0),scale);
                }
                if(!ethereal)packing.Floor.Add(c,spot,radius);
                placed.Add(spot);
                bool lit=lights.Count<5 && !lights.Exists(p=>(p-spot).sqrMagnitude<10);
                if(lit)lights.Add(spot);
                accents?.Add(RoomAccent.Regional(site,spot,height,lit,h==H.Occupation ? count==0 : variant==0));
                count++;
            }
            // Keep the colony's bubbles over wet stone, even in a crowded room.
            if(h==H.Slime && placed.Count==0 && cells.Count>0)
            {
                placed.Add(Floor(cells[0]));
                accents?.Add(RoomAccent.Regional(site,placed[0],height,true,false));
            }
            RegionalEffects.Build(root,site,cells,placed,size,height,stew);
            // Always give the player a walk-through effect, including in cramped
            // rooms where every physical floor candidate was already spoken for.
            if(h!=H.Slime && (!water || count==0))
                accents?.Add(RoomAccent.Regional(site,mid,height,lights.Count<3,false,true));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(DepthReviewProbe.Active)Debug.Log($"Regional dressing {h} @ {site.Cell}: {count} groups, {fringes} fringes, {lights.Count} lights");
#endif
        }

        internal static void Approach(DungeonGenerator gen,Transform root,float size,List<Vector3Int> cells,
            HashSet<Vector3Int> reserved, HashSet<Vector3Int> used, HashSet<Vector3Int> usedCeiling, List<RoomAccent> accents)
        {
            if(accents==null || !gen.Regions.Any)return;
            var chosen=new List<Vector3Int>();
            foreach(var c in cells)
            {
                if(reserved.Contains(c) || used.Contains(c) || gen.IsChamberCell(c) || gen.IsManholeOpening(c) ||
                    PropSnap.NearStair(gen.Grid,c))continue;
                int index=gen.Regions.Strongest(c,out float weight);
                if(index<0 || weight<.32f || chosen.Exists(p=>(p-c).sqrMagnitude<6))continue;
                var site=gen.Regions.Sites[index];
                var p=root.position+((Vector3)c+new Vector3(.5f,0,.5f))*size;
                if(site.Definition.habitat==H.Water)
                {
                    if(usedCeiling.Contains(c))continue;
                    if(Application.isPlaying)HallRunoff.Rain(root,p,size,new HashStream(c,gen.DecorSalt(27409)).Next01()*32);
                    used.Add(c);
                }
                accents.Add(RoomAccent.Regional(site,p,size,false,false,true));
                chosen.Add(c);
            }
        }
    }
}
