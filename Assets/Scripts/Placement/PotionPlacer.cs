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
            var prefab = Resources.Load<GameObject>("CombatProps/HealingFlask");
            if (!prefab || gen.Rooms.Count == 0) return;
            var root = new GameObject("DungeonPotions").transform;
            root.SetParent(dungeon, false);
            bool baked = dungeon.GetComponent<DungeonNavBaker>();
            var type = dungeon.TryGetComponent<DungeonPlayerSpawner>(out var spawn) && spawn.spawnOnPlay
                ? spawn.spawnRoomType : RoomType.Start;
            var first = gen.Rooms.Find(r => r.Type == type) ?? gen.Rooms.Find(r => r.Type == RoomType.Start);
            var rooms = new List<Room>(gen.Rooms);
            int target = Mathf.CeilToInt(rooms.Count / 3f);
            var points = new List<Vector3>();
            Physics.SyncTransforms();
            Vector3 Center(Vector3Int c) => dungeon.position + size * new Vector3(c.x+.5f,c.y,c.z+.5f);
            while (rooms.Count > 0 && points.Count < target)
            {
                Room room = null;
                float best = float.NegativeInfinity;
                foreach (var candidate in rooms)
                {
                    if (candidate == first) { room = candidate; break; }
                    if (candidate.Type == RoomType.Exit) continue;
                    var cell = candidate.InteriorFloorCell;
                    float distance = 12*size;
                    foreach (var p in points) distance = Mathf.Min(distance,Vector3.Distance(Center(cell),p));
                    var roll = new HashStream(cell,gen.DecorSalt(11807));
                    bool supply = candidate.Type == RoomType.Shrine || candidate.Type == RoomType.Pantry ||
                        candidate.Type == RoomType.Barracks || candidate.Type == RoomType.Reliquary;
                    float score = distance + (roll.Next01()*4 + (supply ? 2 : 0))*size;
                    if (score > best) { best = score; room = candidate; }
                }
                if (room == null) break;
                rooms.Remove(room);
                var zones = RoomPropPlacer.ComputeZones(gen,room);
                var random = new HashStream(room.Bounds.min,gen.DecorSalt(11808));
                if (room == first)
                {
                    var cell = room.InteriorFloorCell;
                    var front = Center(cell) + Vector3.forward * Mathf.Min(1.36f,size*.44f);
                    if (Place(cell,front+Vector3.right*.5f) || Place(cell,front-Vector3.right*.5f)) continue;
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

            bool Place(Vector3Int cell, Vector3 point)
            {
                if (!packing.Floor.Fits(cell,new Vector2(point.x,point.z),.26f)) return false;
                if (!Physics.Raycast(point+Vector3.up*.38f,Vector3.down,out var ground,.52f,1,
                    QueryTriggerInteraction.Ignore) || ground.normal.y < .92f) return false;
                point = ground.point;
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