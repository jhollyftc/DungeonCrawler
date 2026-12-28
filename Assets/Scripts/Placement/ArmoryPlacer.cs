using System;
using System.Collections.Generic;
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
            bool Show(Room r)=>Display(r,RoomPropPlacer.ComputeZones(gen,r),Center(r.InteriorFloorCell),root,size,packing,catalog);
            if(first!=null && !Show(first))
            {
                // Some test spawns are tiny side rooms. The host is directly
                // through their door and leaves the player's way out clear.
                bool placed=false;
                foreach(var door in gen.Doors)
                {
                    if(gen.Rooms[door.RoomIndex]!=first)continue;
                    var host=gen.RoomAt(door.HallwayCell);
                    if(host!=null && host!=first && Show(host)){placed=true;break;}
                }
                if(!placed)Debug.LogWarning("No clear starter bench site in "+first.Bounds);
            }
            foreach (var room in gen.Rooms)
            {
                if(room==first)continue;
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
        // Only the practice display gets the full armoury. Keep the shuffled
        // loose weapons elsewhere in the dungeon on their original seed stream.
        static bool Display(Room room,RoomZones zones,Vector3 origin,Transform root,float size,DecorPacking packing,WeaponDefinition[] catalog)
        {
            var bench=Resources.Load<GameObject>("Arsenal/ArsenalBench");
            if(!bench)return false;
            var additions=Resources.LoadAll<WeaponDefinition>("Armoury");
            Array.Sort(additions,(a,b)=>a.form!=b.form ? b.form.CompareTo(a.form) : string.CompareOrdinal(a.Label,b.Label));
            var stands=new List<Transform>();
            const int featureSlots=6;
            int newBenches=(additions.Length+featureSlots-1)/featureSlots;
            int needed=newBenches+(catalog.Length+6)/7;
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
                // A small pool of light keeps the silhouettes readable even
                // when the selected room has no torch above this wall.
                var light=new GameObject("Bench light").AddComponent<Light>();
                light.transform.SetParent(desk,false);
                light.transform.localPosition=new Vector3(0,2.32f,-.08f);
                light.type=LightType.Point;
                light.color=new Color(1,.85f,.68f);
                light.intensity=4.5f;
                light.range=3.2f;
                light.shadows=LightShadows.None;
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
            if(stands.Count==0)return false;
            // Keep the new weapons together and facing spawn even when only
            // one or two tables fit in the selected test room.
            var tables=stands.ConvertAll(_=>new List<WeaponDefinition>());
            int featured=Mathf.Min(newBenches,stands.Count/2);
            int lastFeatureTable=Mathf.Max(0,featured-1);
            for(int i=0;i<additions.Length;i++)
                tables[Mathf.Min(i/featureSlots,lastFeatureTable)].Add(additions[i]);
            for(int i=0;i<catalog.Length;i++)
                tables[featured+i%(stands.Count-featured)].Add(catalog[i]);
            for(int i=0;i<stands.Count;i++)
            {
                var list=tables[i];
                int rows=(list.Count+10)/11;
                int first=0;
                for(int j=0;j<rows;j++)
                {
                    int count=(list.Count-first)/(rows-j);
                    // The compact feature table has four short weapons up
                    // front and eight long weapons behind them.
                    if(i<featured && list.Count==12 && j==0)count=4;
                    float depth=1.6f/rows;
                    LayOut(stands[i],list.GetRange(first,count),depth-.035f,(j+.5f)*depth-.8f);
                    first+=count;
                }
            }
            return true;
        }

        static void LayOut(Transform desk,List<WeaponDefinition> row,float depth,float z)
        {
            // The first collider can be just a haft. Measure the complete mesh,
            // including the axe beard, flail head, basket and crossbow limbs.
            const float span=2.76f,top=.835f;
            var pieces=new List<(Transform tr,Bounds bounds,Vector3 size,int across)>();
            float total=0;
            foreach(var item in row)
            {
                var go=Object.Instantiate(item.worldPrefab,desk);
                go.GetComponent<Rigidbody>().isKinematic=true;
                var tr=go.transform;
                var bounds=go.GetComponent<MeshFilter>().sharedMesh.bounds;
                var size=Vector3.Scale(bounds.size,tr.localScale);
                bool flat=size.x<size.y;
                tr.localRotation=Quaternion.Euler(0,item.form==WeaponDefinition.Form.Crossbow?0:180,flat?90:0);
                if(flat)(size.x,size.y)=(size.y,size.x);
                float fit=Mathf.Min(1,depth/size.z);
                tr.localScale*=fit;
                size*=fit;
                total+=size.x;
                pieces.Add((tr,bounds,size,flat?1:0));
            }
            float scale=Mathf.Min(1,(span-.04f*pieces.Count)/total);
            float pitch=(span-scale*total)/pieces.Count;
            float edge=-span*.5f;
            foreach(var (tr,bounds,size,across) in pieces)
            {
                float width=size.x*scale+pitch;
                tr.localScale*=scale;
                var center=new Vector3(edge+width*.5f,top+size.y*scale*.5f,z);
                tr.localPosition=center-tr.localRotation*Vector3.Scale(bounds.center,tr.localScale);
                edge+=width;

                // One non-blocking aim target per display copy. Replacements
                // dropped from the player's hand still use full-size physics.
                var box=tr.GetComponent<BoxCollider>();
                foreach(var collider in tr.GetComponents<Collider>())
                    if(collider!=box)collider.enabled=false;
                box.isTrigger=true;
                box.center=bounds.center;
                var target=bounds.size;
                target[across]=Mathf.Min(width-.015f,size.x*scale+.085f)/tr.localScale[across];
                box.size=target;
            }
        }
    }
}
