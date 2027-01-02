using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    // An expedition has one current depth. Rebuild the static shell from its seed,
    // then replay the changes before control returns to the player.
    [Serializable]
    internal sealed class ExpeditionMemory
    {
        public int seed, depth, generationVersion;
        // Links are wall positions in grid coordinates, independent of the
        // direction of travel. Old saves derive both from the original seed.
        [Serializable]
        internal struct Link
        {
            public Vector3Int cell,direction;
            public Link(DescentPort port)
            {
                cell=port?.cell??default;
                direction=port?.direction??default;
            }
            internal bool Matches(Vector3Int c,Vector3Int d)=>cell==c && direction==d;
        }
        public Link up,down;
        public Vector3 feet;
        public float facing;
        public List<Change> changes=new();
        public List<Loose> loose=new();
        public Survey chart;
        public bool mapped;
        public float wardenLife;
        public Vector3 wardenPosition;
        public bool courtSealed, wardenFallen;
        public float wardenYaw;
        public ShadowAmbush.Memory ambush;
        public bool pipeClosed;
        public Vector3 wellPoint,wellFacing;
        public bool wellSpent,legacyAscent,recipeRooms;
        public bool Valid(Campaign.Record run)=>Valid(run.depth,run.seed);
        internal bool Valid(int d,int s)=>depth==d && seed==s && generationVersion is >=0 and <=Campaign.SaveVersion &&
            float.IsFinite(wellPoint.sqrMagnitude) && float.IsFinite(wellFacing.sqrMagnitude) &&
            wardenLife>=0 && float.IsFinite(wardenLife) && float.IsFinite(wardenYaw) && float.IsFinite(wardenPosition.sqrMagnitude) &&
            float.IsFinite(feet.sqrMagnitude) && float.IsFinite(facing) && changes!=null && loose!=null &&
            changes.TrueForAll(c=>c!=null && float.IsFinite(c.value) && float.IsFinite(c.at.sqrMagnitude)) &&
            loose.TrueForAll(item=>item!=null && !string.IsNullOrEmpty(item.kind) && float.IsFinite(item.at.sqrMagnitude)
                && item.roll.Fits(GearBook.Lookup(item.kind),item.make) && Enum.IsDefined(typeof(Workmanship),item.make));

        [Serializable] internal sealed class Change
        {
            public int key;
            public bool gone, locked, open, gathered;
            public bool courageTested, disarmed, calledForHelp;
            public float value;
            public Vector3 at;
            public Quaternion rotation;
        }

        [Serializable] internal sealed class Loose
        {
            public Vector3 at;
            public Quaternion rotation;
            public string kind, identity;
            public Workmanship make;
            public WeaponRoll roll;
            public int swallowedBy;
        }

        [Serializable] internal class Survey
        {
            public List<int> floors, rooms, cavern=new();
            public List<Vector3Int> cells,refuge;
            public List<Mark> notes=new();
        }
        [Serializable] internal struct Mark
        {
            public Vector3Int cell;
            public int type;
            public string note;
            public Vector2 point;
            public bool precise;
        }
    }

    internal sealed class ExpeditionIndex
    {
        readonly Dictionary<int,MonoBehaviour> objects=new();
        readonly Dictionary<Component,int> keys=new();
        readonly Dictionary<int,Pose> initial=new();
        readonly HashSet<int> harvested=new();
        internal bool GatherFuel(WallEmber wick,CampaignInventory bag)
        {
            if(!wick || !keys.TryGetValue(wick,out int key) || harvested.Contains(key) ||
                !bag.Gather(new[]{new Portion(Ingredient.Coal),new Portion(Ingredient.Ash)}))return false;
            harvested.Add(key);
            return true;
        }
        readonly Transform user;
        readonly DungeonMapper map;
        readonly DungeonVisualizer vis;

        // Taken once at generation, before the first simulation step. Never derive
        // a key from an item's *current* parent or a creature's patrol position.
        internal static int Key(MonoBehaviour item)
        {
            unchecked
            {
                int hash=23;
                void Add(string text){foreach(char c in text)hash=hash*31+c;}
                Add(item.GetType().Name);
                Add(item.name);
                var t=item.transform;
                if(t.parent)Add(t.parent.name);
                if(item is Health && (item.GetComponent<NavMeshAgent>() || item.GetComponent<NpcBrain>()))
                    return hash*31+t.GetSiblingIndex();
                var p=item.TryGetComponent<VinePrize>(out var prize)?prize.Anchor:t.position;
                hash=hash*31+Mathf.RoundToInt(p.x*20);
                hash=hash*31+Mathf.RoundToInt(p.y*20);
                return hash*31+Mathf.RoundToInt(p.z*20);
            }
        }
        internal Transform Root=>vis.transform;
        static bool Loot(Component c)=>c is WeaponPickup or GaolerShield or RelicPickup or HealingFlask or LockpickPickup;
        internal ExpeditionIndex(Transform owner,bool preview=false)
        {
            user=owner;
            if(!preview)FieldMaterials.Hearths();
            map=Object.FindAnyObjectByType<DungeonMapper>();
            vis=Object.FindAnyObjectByType<DungeonVisualizer>();
            if(vis)GlowcapPatch.Install(vis);
            foreach(var obj in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if(!obj || !(Loot(obj) || obj is Health or ChestHinge or PhysicsDoor or HingedDoor or
                    Portcullis or CrawlwayGrate or ArchiveSkull or Carryable or VineBarrier or PushableProp or WallEmber or GrottoBloom or GlowcapPatch))continue;
                if(obj.GetComponentInParent<DepthCrossing>(true) || obj.GetComponentInParent<RegisterOffice>(true) && (obj is PhysicsDoor or Portcullis) ||
                    obj.transform.IsChildOf(user) || obj.GetComponentInParent<CampaignWing>(true) ||
                    (obj.GetComponentInParent<SlimeStomach>(true) || obj.GetComponent<VinePrize>()) && Loot(obj))continue;
                int key=Key(obj);
                while(key==0 || objects.ContainsKey(key))key++;
                objects.Add(key,obj);
                keys.Add(obj,key);
                if(preview)continue;
                initial.Add(key,new Pose(obj.transform.position,obj.transform.rotation));
                if(obj is Health source && FieldMaterials.Yield(source,key,vis) is string reward)
                    source.OnDied+=_=>{
                        if(source && harvested.Add(key))FieldMaterials.Drop(source.transform.position,reward);
                    };
            }
        }

        // A portal unloads the field. A walk home leaves its objects alive,
        // so remove returned equipment from both the snapshot and the scene.
        // Only project persistent scenery. Never resume AI, award drops, or load the
        // expedition map over the Sanctuary map while looking into a suspended room.
        internal void PrepareWindow(ExpeditionMemory data)
        {
            if(data.pipeClosed)vis.GetComponentInChildren<StolenVoice>()?.Seal();
            foreach(var row in data.changes){
                if(!objects.TryGetValue(row.key,out var obj) || !obj)continue;
                if(row.gone){
                    if(Loot(obj) || obj is Carryable or CrawlwayGrate)obj.gameObject.SetActive(false);
                    continue;
                }
                if(obj is GlowcapPatch patch)patch.Restore((int)row.value);
                else if(obj is Carryable or PhysicsDoor or PushableProp || Loot(obj))
                    obj.transform.SetPositionAndRotation(row.at,row.rotation);
                else if(obj is HingedDoor door)door.RestoreDoor(row.locked,row.value);
                else if(obj is Portcullis gate)gate.RestoreGate(row.open);
            }
            Physics.SyncTransforms();
        }

        internal void ReturnBoundGear(GearLedger gear)
        {
            void Reclaim(MonoBehaviour obj,string id)
            {
                if(string.IsNullOrEmpty(id) || obj.transform.IsChildOf(user) ||
                   !gear.stored.Exists(item=>item.id==id))return;
                obj.gameObject.SetActive(false);
                Object.Destroy(obj.gameObject);
            }
            foreach(var w in Object.FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include))Reclaim(w,w.identity);
            foreach(var r in Object.FindObjectsByType<RelicPickup>(FindObjectsInactive.Include))Reclaim(r,r.identity);
        }

        internal ExpeditionMemory Remember(Vector3 feet,bool bank)
        {
            var run=Campaign.Run;
            var data=new ExpeditionMemory {seed=run.seed,depth=run.depth,
                generationVersion=run.memory?.generationVersion??Campaign.SaveVersion,
                up=new(vis.Generator.Ascent),down=new(vis.Generator.Descent),feet=feet,
                wellPoint=run.wellPoint,wellFacing=run.wellFacing,wellSpent=run.wellSpent,legacyAscent=run.legacyAscent,recipeRooms=vis.Generator.Config.recipeRooms,
                facing=user.eulerAngles.y,chart=map?map.CopySurvey():null};
            data.mapped=vis.Generator.SecretMapped;
            data.pipeClosed=vis.GetComponentInChildren<StolenVoice>()?.Closed==true;
            user.GetComponent<PrisonAscent>()?.Remember(data);
            var shadow=Object.FindAnyObjectByType<ShadowAmbush>();
            if(shadow)data.ambush=shadow.Remember();
            foreach(var pair in objects)
            {
                var obj=pair.Value;
                var row=new ExpeditionMemory.Change{key=pair.Key,gone=!obj,gathered=harvested.Contains(pair.Key)};
                if(obj)
                {
                    var t=obj.transform;
                    row.at=t.position;
                    row.rotation=t.rotation;
                    var origin=initial[pair.Key];
                    var moved=(origin.position-row.at).sqrMagnitude>.001f || Quaternion.Angle(origin.rotation,row.rotation)>2;
                    if(Loot(obj))
                    {
                        if(t.GetComponentInParent<SlimeStomach>(true) || !t.gameObject.activeSelf)row.gone=true;
                        else if(!moved || t.GetComponentInParent<TreasureChest>(true) || t.GetComponent<VinePrize>())continue;
                    }
                    else switch(obj)
                    {
                        case Health h:
                            row.gone=h.IsDead;
                            row.value=h.Current;
                            if(h.TryGetComponent<NpcBrain>(out var brain))
                            {
                                row.courageTested=brain.CourageTested;
                                row.disarmed=brain.Disarmed;
                                row.calledForHelp=brain.CalledForHelp;
                            }
                            row.open=!h.TryGetComponent<SkeletonAmbush>(out var ambush) || ambush.Rising;
                            if(!row.gathered && !row.gone && !moved && row.value==h.max && !h.GetComponent<NpcBrain>())continue;
                            break;
                        case ChestHinge c:
                            row.locked=c.Locked; row.open=c.Opened; row.value=c.Breached?1:0;
                            if(c.GetComponentInParent<ChestMimic>() is ChestMimic beast)
                            {
                                var hp=beast.GetComponent<Health>();
                                row.gone=hp.IsDead;
                                row.value=2+hp.Current;
                                row.at=beast.transform.position;
                            }
                            break;
                        case HingedDoor door: row.locked=door.locked;row.value=door.SavedAngle;break;
                        case PhysicsDoor door: row.locked=door.IsLocked;break;
                        case Portcullis gate: row.open=gate.IsOpen;break;
                        case CrawlwayGrate grate: if(!grate.IsOpen)continue;row.open=true;break;
                        case ArchiveSkull: if(!vis.Generator.SecretOpened && !obj.enabled)continue;break;
                        case VineBarrier vine: row.value=vine.CutMask;break;
                        case GlowcapPatch patch: if(patch.Remaining==15)continue;row.value=patch.Remaining;break;
                        case Carryable gem when gem.Jewel && !gem.gameObject.activeSelf: row.gone=true;break;
                        case GrottoBloom bloom: if(!bloom.Spent)continue;break;
                        case WallEmber light: row.open=light.Out;break;
                        default: if(!moved)continue;break;
                    }
                }
                data.changes.Add(row);
            }

            // A newly dropped weapon or a potion released from a crate has no
            // generated counterpart. A swallowed item moves out of its old slot.
            void Loose<T>() where T:MonoBehaviour
            {
                foreach(var item in Object.FindObjectsByType<T>(FindObjectsInactive.Include))
                {
                    var stomach=item.GetComponentInParent<SlimeStomach>(true);
                    if(item is RelicPickup && item.GetComponentInParent<SoulWell>())continue;
                    if(item.GetComponentInParent<VineBarrier>(true) || !item.gameObject.activeSelf || (!stomach && (keys.ContainsKey(item) || !item.isActiveAndEnabled)) ||
                        item.transform.IsChildOf(user) || item.GetComponentInParent<CampaignWing>(true))continue;
                    string id=item is WeaponPickup w?w.identity:item is RelicPickup r?r.identity:null;
                    if(bank && !string.IsNullOrEmpty(id) && run.gear.home.Holds(id))continue;
                    int host=0;
                    if(stomach && stomach.TryGetComponent<Health>(out var hp) && !hp.IsDead)keys.TryGetValue(hp,out host);
                    string kind=item switch {
                        WeaponPickup weapon when weapon.weapon=>weapon.weapon.name,
                        RelicPickup relic=>relic.key,
                        HealingFlask flask=>flask.isMana?"ManaFlask":"HealingFlask",
                        GaolerShield=>"GaolerShield", LockpickPickup=>"Lockpick", _=>null };
                    if(kind!=null)data.loose.Add(new ExpeditionMemory.Loose{kind=kind,identity=id,
                        roll=item is WeaponPickup found?found.roll:default,
                        make=item is WeaponPickup arm?arm.make:Workmanship.Standard,
                        swallowedBy=host,at=item.transform.position,rotation=item.transform.rotation});
                }
            }
            Loose<HealingFlask>();Loose<LockpickPickup>();Loose<GaolerShield>();Loose<WeaponPickup>();Loose<RelicPickup>();
            return data;
        }

        static void Place(Component c,Vector3 p,Quaternion q)
        {
            var t=c.transform;
            if(c.TryGetComponent<NavMeshAgent>(out var agent) && agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                // NPCs drive a CharacterController with updatePosition off.
                // Move both the transform and the agent's path origin.
                var controller=c.GetComponent<CharacterController>();
                bool enabled=controller && controller.enabled;
                if(enabled)controller.enabled=false;
                if(agent.Warp(p))t.SetPositionAndRotation(p,q);
                if(enabled)controller.enabled=true;
            }
            else if(c.TryGetComponent<Rigidbody>(out var body))
            {
                body.position=p;body.rotation=q;
                if(!body.isKinematic){body.linearVelocity=body.angularVelocity=Vector3.zero;}
            }
            else t.SetPositionAndRotation(p,q);
        }

        internal void Restore(ExpeditionMemory data)
        {
            if(data.pipeClosed)vis.GetComponentInChildren<StolenVoice>()?.Seal();
            if(data.ambush!=null)Object.FindAnyObjectByType<ShadowAmbush>()?.Restore(data.ambush);
            foreach(var row in data.changes)
            {
                if(!objects.TryGetValue(row.key,out var obj) || !obj)continue;
                if(row.gathered)harvested.Add(row.key);
                if(row.gone)
                {
                    if(obj is CrawlwayGrate frame){frame.RemoveGrate();continue;}
                    obj.gameObject.SetActive(false);
                    Object.Destroy(obj.gameObject);
                    continue;
                }
                switch(obj)
                {
                    case Health h:
                        if(row.open && h.TryGetComponent<SkeletonAmbush>(out var ambush))ambush.RestoreAwake();
                        h.SyncLife(row.value);
                        Place(h,row.at,row.rotation);
                        if((row.courageTested || row.disarmed) && h.TryGetComponent<NpcBrain>(out var brain))
                            brain.RestoreFlight(row.courageTested,row.disarmed,row.calledForHelp,user);
                        break;
                    case ChestHinge chest:
                        if(row.value>=2)
                        {
                            chest.transform.position=row.at;
                            chest.SyncOpen(2,user);
                            if(chest.GetComponentInParent<ChestMimic>() is ChestMimic m)m.GetComponent<Health>().SyncLife(row.value-2);
                        }
                        else chest.RestoreLid(row.locked,row.open,row.value>0);
                        break;
                    case HingedDoor door: door.RestoreDoor(row.locked,row.value);break;
                    case PhysicsDoor door:
                        if(door.IsLocked!=row.locked){if(row.locked)door.Lock();else door.Unlock();}
                        Place(door,row.at,row.rotation);
                        break;
                    case Portcullis gate: gate.RestoreGate(row.open);break;
                    case CrawlwayGrate grate: if(!grate.IsOpen)grate.DetachRemote();break;
                    case ArchiveSkull skull: skull.RestorePassage();break;
                    case VineBarrier vine: vine.RestoreCuts((int)row.value);break;
                    case GlowcapPatch patch: patch.Restore((int)row.value);break;
                    case GrottoBloom bloom: bloom.Deplete(true);break;
                    case WallEmber light: light.SetOut(row.open,true);break;
                    default: Place(obj,row.at,row.rotation);break;
                }
            }
            foreach(var drop in data.loose)
            {
                GameObject item;
                if(drop.kind=="GaolerShield")item=GaolerShield.Restore(drop.at,drop.rotation);
                else if(GearBook.Relic(drop.kind) || TradeGoods.Model(drop.kind)!=null || FieldMaterials.Contents(drop.kind)!=null)
                {
                    var relic=RelicPickup.Make(drop.at,drop.kind);
                    relic.identity=drop.identity;
                    item=relic.gameObject;
                }
                else
                {
                    var weapon=GearBook.Lookup(drop.kind);
                    var prefab=weapon?weapon.worldPrefab:Resources.Load<GameObject>("CombatProps/"+drop.kind);
                    if(!prefab)continue;
                    item=Object.Instantiate(prefab,drop.at,drop.rotation);
                    if(item.TryGetComponent<WeaponPickup>(out var pickup))
                    {
                        pickup.weapon=weapon;
                        pickup.identity=drop.identity;
                        pickup.roll=drop.roll;
                        pickup.Dress(drop.make);
                    }
                }
                if(drop.swallowedBy!=0 && objects.TryGetValue(drop.swallowedBy,out var host) && host &&
                    host.TryGetComponent<SlimeStomach>(out var slime))slime.RestoreMeal(item);
            }
            vis.Generator.SecretMapped=data.mapped && vis.Generator.SecretDoor!=null;
            if(map && data.chart!=null)map.RestoreSurvey(data.chart);
            Physics.SyncTransforms();
        }
    }
}
