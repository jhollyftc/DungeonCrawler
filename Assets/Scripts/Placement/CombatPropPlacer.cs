using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    static class CombatPropPlacer
    {
        internal static void Build(Transform dungeon)
        {
            var containers = new List<DestructibleProp>();
            foreach (var prop in dungeon.GetComponentsInChildren<DestructibleProp>())
                if (prop.enabled && prop.TryGetComponent<Carryable>(out var item) &&
                    (item.displayName == "Crate" || item.displayName == "Barrel"))
                    containers.Add(prop);
            if (containers.Count == 0) return;

            // Use the generated positions to vary selection without consuming
            // any layout or encounter RNG. Include containers inside clusters.
            containers.Sort((a,b) => Rank(a.transform).CompareTo(Rank(b.transform)));
            var barricade = Resources.Load<GameObject>("CombatProps/Barricade");
            int barriers = containers.Count / 6;
            var barrels = containers.FindAll(p => p.GetComponent<Carryable>().displayName == "Barrel");
            var crates = new List<DestructibleProp>();
            var ordinaryBarrels = new List<DestructibleProp>();
            int powder = Mathf.CeilToInt(barrels.Count / 3f);
            Physics.SyncTransforms();
            foreach (var prop in containers)
            {
                var t = prop.transform;
                // FBX containers stand on local Z. Keep their yaw only.
                var facing = Vector3.Cross(t.right,Vector3.up);
                var rotation = facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : Quaternion.identity;
                if (powder > 0 && barrels.Contains(prop) && prop.GetComponent<CapsuleCollider>())
                {
                    prop.gameObject.AddComponent<PowderBarrel>();
                    powder--;
                }
                else if (barriers > 0 && barricade && FreeStanding(t,rotation))
                {
                    Object.Instantiate(barricade,t.position,rotation,t.parent);
                    prop.gameObject.SetActive(false);
                    Object.Destroy(prop.gameObject);
                    barriers--;
                }
                else if (barrels.Contains(prop)) ordinaryBarrels.Add(prop);
                else crates.Add(prop);
            }
            // Reserve a share of actual crates even on barrel-heavy floors.
            bool mana=!CampaignArsenal.LowerCells(dungeon.GetComponent<DungeonVisualizer>().config.depth);
            Stock(crates, Mathf.CeilToInt(crates.Count / 4f),mana);
            Stock(ordinaryBarrels, Mathf.RoundToInt(ordinaryBarrels.Count / 8f),mana);
        }

        static void Stock(List<DestructibleProp> eligible, int count,bool includeMana)
        {
            // Keep the health rolls intact. Stock a separate group with mana.
            int total=includeMana ? Mathf.Min(eligible.Count, count+Mathf.CeilToInt(count*.75f)) : count;
            for (int i=0;i<total;i++)
            {
                var prop = eligible[i];
                bool mana=i>=count;
                prop.OnDestroyed += _ => HealingFlask.Drop(prop.gameObject,mana);
            }
        }

        static GameObject Crate(RoomStyle style)
        {
            foreach(var group in style.roomProps)
            {
                if(group?.props==null)continue;
                foreach(var entry in group.props.entries)
                {
                    if(entry?.prefabs==null)continue;
                    foreach(var prefab in entry.prefabs)
                        if(prefab && prefab.TryGetComponent<Carryable>(out var item) && item.displayName=="Crate"
                           && prefab.GetComponent<DestructibleProp>())return prefab;
                }
            }
            return null;
        }

        // Run after ordinary stocking so these cannot turn into barricades or roll loot twice.
        internal static void PrisonCaches(DungeonVisualizer vis,DungeonGenerator gen,DecorPacking packing)
        {
            var prefab=Crate(vis.roomStyle);
            if(!prefab)return;
            // A reroll can leave the inactive previous root until end of frame.
            Transform root=null;
            foreach(Transform child in vis.transform)
                if(child.gameObject.activeSelf && child.name=="DungeonPrisonProps"){root=child;break;}
            if(!root)return;
            var rng=new System.Random(gen.DecorSalt(87113));
            var prisons=gen.Prisons.FindAll(p=>p.IsEnterable);
            int wanted=Mathf.CeilToInt(prisons.Count*.74f);
            int stocked=0, lockpicks=0;
            var rewards=new HashSet<PrisonSpec>();
            int offset=rng.Next(3);
            bool cells=CampaignArsenal.LowerCells(gen.Config.depth);
            float size=vis.cellSize;
            Physics.SyncTransforms();
            while(prisons.Count>0 && stocked<wanted)
            {
                int index=rng.Next(prisons.Count);
                var prison=prisons[index];
                prisons.RemoveAt(index);
                foreach(var tile in prison.Interior(gen))
                {
                    if(!Place(tile,prison.Direction))continue;
                    if((offset+stocked)%3==0)lockpicks++;
                    else rewards.Add(prison);
                    stocked++;
                    break;
                }
            }

            // Preserve the gate lock budget, but only spend it on optional reward cells.
            // Never lock the lockpicks themselves, a lever, or a route via a manhole.
            var doors=vis.GetComponentsInChildren<PrisonDoorMarker>();
            int budget=0;
            foreach(var door in doors)if(door.lockRoll)budget++;
            budget=Mathf.Min(budget,lockpicks);
            foreach(var gate in gen.Gates)
                foreach(var lever in gate.Levers)rewards.Remove(gen.PrisonAt(lever.Cell));
            for(int pass=0;pass<2 && budget>0;pass++)
            foreach(var door in doors)
            {
                if(budget==0)break;
                if(door.lockRoll!=(pass==0) || !rewards.Contains(door.prison) ||
                    System.Linq.Enumerable.Any(door.prison.Cells,gen.IsManholeOpening))continue;
                var panel=door.GetComponentInChildren<PhysicsDoor>();
                if(panel)
                {
                    if(panel.IsLocked)continue;
                    panel.gameObject.AddComponent<DoorLock>().lockedMessage="Locked   ·   Requires a lockpick";
                    panel.gameObject.AddComponent<PrisonLock>();
                    door.FitLock(panel.transform);
                }
                else
                {
                    var hinged=door.GetComponentInChildren<HingedDoor>();
                    if(!hinged)continue;
                    hinged.locked=true;
                    door.FitLock(hinged.hinge ? hinged.hinge : hinged.transform);
                }
                budget--;
            }

            bool Place(Vector3Int tile,Vector3 forward)
            {
                Vector3 center=vis.transform.position+(tile+new Vector3(.5f,0,.5f))*size;
                Vector3 right=Vector3.Cross(Vector3.up,forward)*(rng.Next(2)==0?1:-1);
                float side=size*.5f-.67f;
                for(int i=0;i<6;i++)
                {
                    var p=center+right*(i%2==0?side:-side)+forward*(1-i/2)*side;
                    if(side<.62f || !packing.Floor.Fits(tile,new Vector2(p.x,p.z),.61f))continue;
                    if(!Physics.Raycast(p+Vector3.up*.36f,Vector3.down,out var floor,.52f,1,QueryTriggerInteraction.Ignore)
                        || floor.normal.y<.93f)continue;
                    p=floor.point;
                    if(Physics.CheckBox(p+Vector3.up*.49f,new Vector3(.56f,.437f,.56f),
                         Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    var rot=Quaternion.Euler(0,rng.Next(-7,8),0)*prefab.transform.rotation;
                    var crate=Object.Instantiate(prefab,p+Vector3.up*.02f,rot,root);
                    crate.name="Prison Cache";
                    int loot=(offset+stocked)%3;
                    crate.GetComponent<DestructibleProp>().OnDestroyed+=_=>{
                        if(loot==0)LockpickPickup.Drop(crate);
                        else if(cells && loot==2)FieldMaterials.Drop(crate.transform.position,FieldMaterials.Fuel);
                        else HealingFlask.Drop(crate,loot==2);
                    };
                    packing.Floor.Add(tile,p,.61f);
                    return true;
                }
                return false;
            }
        }

        static uint Rank(Transform t)
        {
            var p = Vector3Int.RoundToInt(t.position * 100);
            uint h = unchecked((uint)(p.x*73856093 ^ p.y*19349663 ^ p.z*83492791));
            return h ^ (h >> 16);
        }

        static bool FreeStanding(Transform t, Quaternion rotation)
        {
            if (!Physics.Raycast(t.position+Vector3.up*.12f,Vector3.down,.21f,1,QueryTriggerInteraction.Ignore))
                return false;
            // Leave stacks, overhead sockets, adjacent walls and doors intact.
            foreach (var c in Physics.OverlapBox(t.position+Vector3.up*.65f,new Vector3(.5f,.6f,.34f),
                         rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(t)) return false;
            return true;
        }
    }
}
