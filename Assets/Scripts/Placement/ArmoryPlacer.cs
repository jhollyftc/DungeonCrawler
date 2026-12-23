using System;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DungeonGen
{
    static class ArmoryPlacer
    {
        internal static void Build(DungeonGenerator gen,Transform dungeon,float size,DecorPacking packing)
        {
            var catalog = Resources.LoadAll<WeaponDefinition>("Arsenal");
            if (catalog.Length==0) return;
            Array.Sort(catalog,(a,b)=>string.CompareOrdinal(a.Label,b.Label));
            var loot=(WeaponDefinition[])catalog.Clone();
            var rand=new HashStream(Vector3Int.zero,gen.DecorSalt(23071));
            for (int i=loot.Length-1;i>0;i--)
            {
                int j=rand.Next()%(i+1);
                (loot[i],loot[j])=(loot[j],loot[i]);
            }
            var root=new GameObject("DungeonArmory").transform;
            root.SetParent(dungeon,false);
            var type=dungeon.TryGetComponent<DungeonPlayerSpawner>(out var spawn) && spawn.spawnOnPlay
                ? spawn.spawnRoomType : RoomType.Start;
            var first=gen.Rooms.Find(r=>r.Type==type) ?? gen.Rooms.Find(r=>r.Type==RoomType.Start);
            bool baked=dungeon.GetComponent<DungeonNavBaker>();
            int found=0;
            Physics.SyncTransforms();
            Vector3 Center(Vector3Int c)=>dungeon.position+size*new Vector3(c.x+.5f,c.y,c.z+.5f);
            foreach (var room in gen.Rooms)
            {
                if(room==first){
                    Display(room,RoomPropPlacer.ComputeZones(gen,room),Center(room.InteriorFloorCell),root,size,packing,catalog);
                    continue;
                }
                if (room.Type==RoomType.Exit || found>=loot.Length) continue;
                if (room.Type!=RoomType.Barracks && room.Type!=RoomType.Reliquary &&
                    room.Type!=RoomType.Shrine && rand.Next01()>.37f) continue;
                var zones=RoomPropPlacer.ComputeZones(gen,room);
                int count=zones.Floor.Count;
                if (count==0) continue;
                int start=rand.Next()%count;
                for (int i=0;i<count;i++)
                {
                    var cell=zones.Floor[(i+start)%count];
                    if (zones.Reserved.Contains(cell)) continue;
                    if (TryPlace(cell,Center(cell))) break;
                }

                bool TryPlace(Vector3Int cell,Vector3 p)
                {
                    if (!packing.Floor.Fits(cell,new Vector2(p.x,p.z),.38f)) return false;
                    if (!Physics.Raycast(p+Vector3.up*.38f,Vector3.down,out var hit,.52f,1,
                        QueryTriggerInteraction.Ignore) || hit.normal.y<.93f) return false;
                    p=hit.point;
                    if (baked && !NavMesh.SamplePosition(p,out _,.38f,NavMesh.AllAreas)) return false;
                    if (Physics.CheckCapsule(p+Vector3.up*.57f,p+Vector3.up*1.17f,.53f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide)) return false;
                    var go=Object.Instantiate(loot[found++].worldPrefab,p+Vector3.up*.24f,
                        Quaternion.Euler(0,360*rand.Next01(),90),root);
                    var box=go.GetComponent<BoxCollider>();
                    go.transform.position+=p+Vector3.up*(box.bounds.extents.y+.015f)-box.bounds.center;
                    return true;
                }
            }
        }
        // Three static testing benches. Use real pickups and leave the centre
        // cell and a walking aisle free, even in irregular starting rooms.
        static void Display(Room room,RoomZones zones,Vector3 origin,Transform root,float size,DecorPacking packing,WeaponDefinition[] catalog)
        {
            var bench=Resources.Load<GameObject>("Arsenal/ArsenalBench");
            if(!bench)return;
            var stands=new System.Collections.Generic.List<Transform>();
            int needed=(catalog.Length+6)/7;
            var anchor=room.InteriorFloorCell;
            bool FitsFloor(Vector3 p)
            {
                var offset=Vector3Int.RoundToInt((p-origin)/size);
                offset.y=0;
                var c=anchor+offset;
                return room.Contains(c) && !room.Holes.Contains(c) && !zones.Reserved.Contains(c) &&
                    Physics.Raycast(p+Vector3.up*.31f,Vector3.down,out var hit,.47f,1,QueryTriggerInteraction.Ignore)
                    && hit.normal.y>.94f;
            }
            void TryBench(Vector3 p,Quaternion rot)
            {
                if(stands.Count>=needed || !FitsFloor(p))return;
                var cell=anchor+Vector3Int.RoundToInt((p-origin)/size);
                if(!packing.Floor.Fits(cell,new Vector2(p.x,p.z),.85f))return;
                foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})
                    if(!FitsFloor(p+rot*new Vector3(x*1.39f,0,z*.78f)))return;
                if(Physics.CheckBox(p+Vector3.up*.63f,new Vector3(1.49f,.53f,.9f),rot,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
                var desk=Object.Instantiate(bench,p,rot,root).transform;
                stands.Add(desk);
                var blocker=desk.gameObject.AddComponent<NavMeshObstacle>();
                blocker.shape=NavMeshObstacleShape.Box;
                blocker.size=new Vector3(2.82f,.82f,1.58f);
                blocker.center=Vector3.up*.41f;
                blocker.carving=true;
                packing.Floor.Add(cell,p,1.42f);
                Physics.SyncTransforms();
            }
            for(int ring=1;ring<=Mathf.Max(room.Bounds.size.x,room.Bounds.size.z) && stands.Count<needed;ring++)
            {
                foreach(int yaw in new[]{0,-90,90,180})
                {
                    var rot=Quaternion.Euler(0,yaw,0);
                    for(int j=0;j<=2*ring && stands.Count<needed;j++){
                        float side=((j+1)/2)*(j%2==1?-1:1);
                        var pos=origin+rot*new Vector3(side*size,0,ring*size);
                        TryBench(pos,rot);
                        if(stands.Count<needed)TryBench(pos-rot*Vector3.forward*.54f,rot);
                    }
                }
            }
            if(stands.Count==0){Debug.LogWarning("No clear starter bench site in "+room.Bounds);return;}
            for(int i=0;i<catalog.Length;i++){
                var desk=stands[i%stands.Count];
                int slot=i/stands.Count;
                int count=1+(catalog.Length-1-i%stands.Count)/stands.Count;
                var go=Object.Instantiate(catalog[i].worldPrefab,desk);
                var body=go.GetComponent<Rigidbody>();
                body.isKinematic=true;
                var box=go.GetComponent<BoxCollider>();
                box.isTrigger=true;
                // Rotate around the long axis so blades lie flat. Centre by
                // collider, since the handle origin differs between weapons.
                var tr=go.transform;
                tr.localRotation=Quaternion.Euler(0,180,box.size.x<box.size.y?90:0);
                float pitch=2.76f/count;
                float width=Mathf.Max(box.size.x,box.size.y);
                float scale=Mathf.Min(1,(pitch-.018f)/width);
                tr.localScale*=scale;
                var center=new Vector3((slot+.5f-count*.5f)*pitch,.835f+.5f*scale*Mathf.Min(box.size.x,box.size.y),0);
                tr.localPosition=center-tr.localRotation*Vector3.Scale(box.center,tr.localScale);
            }
        }
    }
}
