using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    static class PotionPlacer
    {
        // Use a separate seeded stream, after story props and navigation.
        // Prefer rooms far from existing supplies, including optional detours.
        internal static void Build(DungeonGenerator gen, Transform dungeon, float size, DecorPacking packing)
        {
            if (gen.Rooms.Count == 0) return;
            var root = new GameObject("DungeonPotions").transform;
            root.SetParent(dungeon, false);
            Distribute(gen,dungeon,size,packing,root,false);
            if(!CampaignArsenal.LowerCells(gen.Config.depth))Distribute(gen,dungeon,size,packing,root,true);
            // Leave loose picks even on floors without locked treasure.
            bool supply=Distribute(gen,dungeon,size,packing,root,false,true);
            StockTables(gen,dungeon,root);
            var vis=dungeon.GetComponent<DungeonVisualizer>();
            if(vis.testTreasure)TestCaches(gen,dungeon,root,size,packing);
            TreasureChest.StockFloor(gen,dungeon,size,() => supply,vis.testTreasure?vis.testMimicChance:-1);
        }

        static void TestCaches(DungeonGenerator gen,Transform dungeon,Transform root,float size,DecorPacking packing)
        {
            var art=Resources.Load<GrottoCollection>("GrottoCollection");
            if(!art || !art.chest)return;
            var rng=new System.Random(gen.DecorSalt(13811));
            var rooms=new List<Room>(gen.Rooms);
            int left=14;
            while(rooms.Count>0 && left>0){
                int index=rng.Next(rooms.Count);
                var room=rooms[index];
                rooms.RemoveAt(index);
                if(room.Type==RoomType.Start || room.Type==RoomType.Exit || room.SecretVault ||
                   room.ApproachVault || TreasureChest.Allowed(room.Type))continue;
                var zones=RoomPropPlacer.ComputeZones(gen,room);
                if(zones.Floor.Count==0)continue;
                int first=rng.Next(zones.Floor.Count);
                for(int j=0;j<zones.Floor.Count;j++){
                    var cell=zones.Floor[(first+j)%zones.Floor.Count];
                    if(zones.Reserved.Contains(cell) || !zones.Zones.TryGetValue(cell,out var zone) ||
                       (zone!=RoomZone.Back && zone!=RoomZone.Perimeter))continue;
                    var p=dungeon.position+size*new Vector3(cell.x+.5f,cell.y,cell.z+.5f);
                    var delta=(Vector3)(room.InteriorFloorCell-cell);
                    delta.y=0;
                    if(delta.sqrMagnitude<.5f)continue;
                    var front=delta.normalized;
                    p-=front*(size*.24f);
                    if(!packing.Floor.Fits(cell,new Vector2(p.x,p.z),.62f) ||
                       !Physics.Raycast(p+Vector3.up*.32f,Vector3.down,out var floor,.57f,1) ||
                       floor.normal.y<.95f)continue;
                    p=floor.point;
                    if(Physics.CheckBox(p+Vector3.up*.68f,new Vector3(.56f,.61f,.52f),Quaternion.LookRotation(front),
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide) ||
                       !NavMesh.SamplePosition(p+front*1.4f,out var near,.42f,NavMesh.AllAreas) ||
                       Physics.Linecast(near.position+Vector3.up*1.4f,p+Vector3.up*.5f,Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))continue;
                    var go=Object.Instantiate(art.chest,p,Quaternion.LookRotation(front)*art.chest.transform.rotation,root);
                    go.name="Test treasure chest";
                    left--;
                    break;
                }
            }
        }

        static void StockTables(DungeonGenerator gen,Transform dungeon,Transform root)
        {
            var prefab=Resources.Load<GameObject>("CombatProps/Lockpick");
            if(!prefab)return;
            var random=new System.Random(gen.DecorSalt(13809));
            var tables=new List<TableContents>(dungeon.GetComponentsInChildren<TableContents>());
            int budget=dungeon.GetComponent<DungeonVisualizer>().testTreasure?tables.Count:Mathf.CeilToInt(tables.Count*(DepthBalance.Enabled?.32f:.64f));
            if(DepthBalance.Enabled && !dungeon.GetComponent<DungeonVisualizer>().testTreasure)budget=Mathf.Min(2,budget);
            while(tables.Count>0 && budget>0){
                int k=random.Next(tables.Count);
                var table=tables[k];
                tables.RemoveAt(k);
                var body=table.GetComponent<Rigidbody>();
                if(!body)continue;
                var t=table.transform;
                float phase=(float)random.NextDouble()*6.28f;
                for(int i=0;i<32;i++){
                    float angle=phase+i*2.4f;
                    var side=t.right*Mathf.Sin(angle)+t.forward*Mathf.Cos(angle);
                    var ray=t.position+side*(.19f+.017f*i)+Vector3.up*1.45f;
                    if(!Physics.Raycast(ray,Vector3.down,out var hit,1.16f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        || hit.rigidbody!=body || hit.normal.y<.95f)continue;
                    var point=hit.point;
                    var rotation=Quaternion.LookRotation(side);
                    var edge=rotation*Vector3.right*.16f;
                    bool Supported(Vector3 p)=>Physics.Raycast(p+Vector3.up*.05f,Vector3.down,out var h,.085f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && h.rigidbody==body;
                    if(!Supported(point+edge)||!Supported(point-edge))continue;
                    if(Physics.CheckBox(point+Vector3.up*.095f,new Vector3(.23f,.085f,.13f),rotation,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))continue;
                    var item=Object.Instantiate(prefab,point+Vector3.up*.012f,rotation,root);
                    item.name="Table lockpick";
                    // The pickup trigger is generous. Use a separate slim solid for falling.
                    var box=item.AddComponent<BoxCollider>();
                    box.center=new Vector3(0,.022f,0);
                    box.size=new Vector3(.31f,.045f,.085f);
                    TableContents.Attach(table.gameObject,item,null,null);
                    budget--;
                    break;
                }
            }
        }

        static bool Distribute(DungeonGenerator gen,Transform dungeon,float size,DecorPacking packing,Transform root,bool mana,bool pick=false)
        {
            var prefab=Resources.Load<GameObject>(pick ? "CombatProps/Lockpick" : mana ? "CombatProps/ManaFlask" : "CombatProps/HealingFlask");
            if (!prefab) return false;
            int salt=pick ? 13807 : mana ? 12807 : 11807;
            bool baked = dungeon.GetComponent<DungeonNavBaker>();
            var type = dungeon.TryGetComponent<DungeonPlayerSpawner>(out var spawn) && spawn.spawnOnPlay
                ? spawn.spawnRoomType : RoomType.Start;
            var first = gen.Rooms.Find(r => r.Type == type) ?? gen.Rooms.Find(r => r.Type == RoomType.Start);
            var rooms = new List<Room>(gen.Rooms);
            int target = pick ? Mathf.Clamp(Mathf.CeilToInt(rooms.Count/5f),2,6) : Mathf.CeilToInt(rooms.Count / (mana ? 4f : 3f));
            if(DepthBalance.Enabled && gen.Config.depth>=2)
                target=pick?Mathf.Clamp(target,2,4):Mathf.Clamp(Mathf.CeilToInt(target*.62f),2,8);
            if(pick && dungeon.GetComponent<DungeonVisualizer>().testTreasure)target=rooms.Count;
            var points = new List<Vector3>();
            Physics.SyncTransforms();
            Vector3 Center(Vector3Int c) => dungeon.position + size * new Vector3(c.x+.5f,c.y,c.z+.5f);
            while (rooms.Count > 0 && points.Count < target)
            {
                Room room = null;
                float best = float.NegativeInfinity;
                foreach (var candidate in rooms)
                {
                    if (pick && TreasureChest.Allowed(candidate.Type)) continue;
                    if (!pick && candidate == first) { room = candidate; break; }
                    if (candidate.Type == RoomType.Exit) continue;
                    var cell = candidate.InteriorFloorCell;
                    float distance = 12*size;
                    foreach (var p in points) distance = Mathf.Min(distance,Vector3.Distance(Center(cell),p));
                    var roll = new HashStream(cell,gen.DecorSalt(salt));
                    bool supply = candidate.Type == RoomType.Shrine || candidate.Type == RoomType.Pantry ||
                        candidate.Type == RoomType.Barracks || candidate.Type == RoomType.Reliquary;
                    float score = distance + (roll.Next01()*4 + (supply ? 2 : 0))*size;
                    if (score > best) { best = score; room = candidate; }
                }
                if (room == null) break;
                rooms.Remove(room);
                var zones = RoomPropPlacer.ComputeZones(gen,room);
                var random = new HashStream(room.Bounds.min,gen.DecorSalt(salt+1));
                if (!pick && room == first)
                {
                    var cell = room.InteriorFloorCell;
                    var front = Center(cell) + Vector3.forward * Mathf.Min(1.36f,size*.44f);
                    Vector3 side = Vector3.right*(mana ? -.5f : .5f);
                    if (Place(cell,front+side) || Place(cell,front-side)) continue;
                }
                int count = zones.Floor.Count;
                if (count == 0) continue;
                int start = random.Next()%count;
                bool placed = false;
                for (int pass=0;pass<2 && !placed;pass++)
                for (int j=0;j<count && !placed;j++)
                {
                    var cell = zones.Floor[(start+j)%count];
                    if (zones.Reserved.Contains(cell) || !zones.Zones.TryGetValue(cell,out var zone)) continue;
                    if (pass==0 && zone != RoomZone.Back && zone != RoomZone.Perimeter) continue;
                    var offset = new Vector3(random.Next01()-.5f,0,random.Next01()-.5f)*size*.55f;
                    placed = Place(cell,Center(cell)+offset);
                }
            }

            return pick ? points.Count>0 : points.Count == target;

            bool Place(Vector3Int cell, Vector3 point)
            {
                if (!packing.Floor.Fits(cell,new Vector2(point.x,point.z),.26f)) return false;
                if (!Physics.Raycast(point+Vector3.up*.38f,Vector3.down,out var ground,.52f,1,
                    QueryTriggerInteraction.Ignore) || ground.normal.y < .92f) return false;
                point = ground.point;
                if (mana || pick)
                    foreach (Transform existing in root)
                        if ((point-existing.position).sqrMagnitude<.64f) return false;
                if (baked && !NavMesh.SamplePosition(point,out _,.36f,NavMesh.AllAreas)) return false;
                if (Physics.CheckCapsule(point+Vector3.up*.31f,point+Vector3.up*1.3f,.27f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
                Object.Instantiate(prefab,point+Vector3.up*.012f,Quaternion.identity,root);
                points.Add(point);
                return true;
            }
        }
    }
}
