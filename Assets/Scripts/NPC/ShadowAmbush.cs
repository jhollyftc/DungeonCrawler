using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    // Hallway sightings and room rolls have independent budgets and random
    // streams. Only one shade can be active anywhere on the floor.
    internal sealed class ShadowAmbush : MonoBehaviour
    {
        DungeonVisualizer level;
        DungeonGenerator gen;
        DungeonHaunt haunting;
        PlayerRoomTracker tracker;
        System.Random rng, roomRandom;
        readonly HashSet<Room> pending=new();
        readonly HashSet<Room> secondWave=new();
        float nextWave;
        float hallwayAt;
        bool waitingForClear;
        int remaining, solid, occupied, voiceIndex;
        float checkAt;
        Vector3 last;
        ShadowSpirit active;
        readonly List<Vector3> spent=new();
        readonly Collider[] contacts=new Collider[32];

        [System.Serializable]
        internal sealed class Memory
        {
            public int remaining;
            public float cooldown;
            public List<int> pending=new(), repeat=new();
            public float waveDelay;
            public List<Vector3> spent;
        }
        internal Memory Remember()
        {
            var state=new Memory{remaining=remaining,cooldown=Mathf.Max(0,hallwayAt-Time.time),spent=new(spent)};
            foreach(var room in pending)state.pending.Add(gen.Rooms.IndexOf(room));
            foreach(var room in secondWave)state.repeat.Add(gen.Rooms.IndexOf(room));
            state.waveDelay=Mathf.Max(0,nextWave-Time.time);
            return state;
        }
        internal void Restore(Memory state)
        {
            if(state.spent==null || state.pending==null)return;
            remaining=state.remaining;
            hallwayAt=Time.time+state.cooldown;
            spent.Clear();spent.AddRange(state.spent);
            secondWave.Clear();
            nextWave=Time.time+state.waveDelay;
            if(state.repeat!=null)foreach(int i in state.repeat)
                if(i>=0 && i<gen.Rooms.Count)secondWave.Add(gen.Rooms[i]);
            pending.Clear();
            foreach(var i in state.pending)
                if(i>=0 && i<gen.Rooms.Count)pending.Add(gen.Rooms[i]);
        }

        internal void Build(DungeonVisualizer dungeon,PlayerRoomTracker player,int budget,float shrineChance)
        {
            level=dungeon;
            gen=level.Generator;
            tracker=player;
            remaining=budget;
            voiceIndex=(gen.DecorSalt(91344)&int.MaxValue)%3;
            rng=new System.Random(gen.DecorSalt(91342));
            solid=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            occupied=solid|LayerMask.GetMask("NPC");
            roomRandom=new System.Random(gen.DecorSalt(91343));
            bool limited=level.TryGetComponent<DungeonPopulation>(out var stock) && stock.hollowShades.overrideDefaults;
            foreach(var site in gen.Regions.Sites)
            {
                if(site.Definition.habitat!=RegionDefinition.Habitat.Haunted)continue;
                var room=gen.RoomAt(site.Cell);
                if(room==null || (limited && pending.Count>=budget))continue;
                pending.Add(room);
                if(!limited)secondWave.Add(room);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(DepthReviewProbe.Active)Debug.Log($"Regional residents Haunted {room.Type}: {(!limited?2:1)} shade encounters");
#endif
            }
            foreach(var room in gen.Rooms)
                if(!gen.Regions.HasResidents(room) && (pending.Count<budget || !limited) && (room.Type is RoomType.Shrine or RoomType.Reliquary) && roomRandom.NextDouble()<shrineChance)
                    pending.Add(room);
            if(limited)
            {
                remaining=Mathf.Max(0,budget-pending.Count);
                stock.hollowShades.placed+=budget;
            }
            hallwayAt=Time.time+22;
            checkAt=Time.time+2;
            last=Vector3.positiveInfinity;
        }

        void OnDisable()=>ShadeLight.Clear(this);

        bool checkCompanion;
        void Update()
        {
            ShadeLight.Tick(this,active);
            if(CoopSession.Guest || active || Time.time<checkAt || !tracker.player)return;
            if(waitingForClear){
                waitingForClear=false;
                checkAt=Time.time+3;
                return;
            }
            checkAt=Time.time+.42f;
            bool other=CoopSession.OtherEye && (CoopSession.Down || (checkCompanion=!checkCompanion));
            var cell=other?CoopSession.PartnerCell:tracker.CurrentCell;
            if(!gen.Grid.InBounds(cell))return;
            var room=other?gen.RoomAt(cell):tracker.CurrentRoom;
            bool shrine=room!=null;
            if(shrine){
                if(pending.Count==0 || (!pending.Contains(room) && room.Type!=RoomType.Shrine))return;
                if(Time.time<nextWave && gen.Regions.Heart(room)==RegionDefinition.Habitat.Haunted)return;
            }else if(remaining<=0 || Time.time<hallwayAt || gen.IsCrawlwayCell(cell) ||
                gen.IsChamberCell(cell))return;
            var hero=other?CoopSession.Ally:tracker.player;
            var cam=other?CoopSession.OtherEye:hero.GetComponent<FirstPersonController>()?.cam;
            if(!cam || !hero.TryGetComponent<Health>(out var target) || target.IsDead)return;
            var eye=cam.position;
            if(!shrine){
                if((eye-last).sqrMagnitude<1.44f)return;
                last=eye;
            }
            if(!haunting)haunting=level.GetComponentInChildren<DungeonHaunt>();
            if(haunting && haunting.Playing)return;
            int n=Physics.OverlapSphereNonAlloc(eye,7,contacts,1<<LayerMask.NameToLayer("NPC"),QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var brain=contacts[i].GetComponentInParent<NpcBrain>();
                if(brain && brain.IsAlerted)return;
                if(contacts[i].TryGetComponent<DungeonRat>(out var rat) && rat.Giant)return;
            }
            var forward=Vector3.ProjectOnPlane(cam.forward,Vector3.up).normalized;
            if(shrine){
                ProbeRoom(room,cam,target,forward);
                return;
            }
            for(int i=0;i<4;i++){
                var ahead=eye+forward*(3.2f+i*.9f);
                var tile=Vector3Int.FloorToInt((ahead-level.transform.position)/level.cellSize);
                if(!gen.Grid.InBounds(tile) || gen.Grid[tile]!=CellType.Hallway ||
                    gen.IsChamberCell(tile) || gen.IsCrawlwayCell(tile) || gen.IsManholeOpening(tile) || gen.IsAlcoveCell(tile))continue;
                var centre=level.transform.position+level.cellSize*(tile+new Vector3(.5f,0,.5f));
                if(!TryRise(centre,cam,target,forward,rng,false))continue;
                spent.Add(centre);
                hallwayAt=Time.time+54+rng.Next(28);
                remaining--;
                break;
            }
        }

        void ProbeRoom(Room here,Transform cam,Health target,Vector3 forward)
        {
            // Fan out around altars and furniture. A small reliquary can also
            // be seen through its open door before the player steps inside.
            bool own=pending.Contains(here);
            if(!own && here.Type!=RoomType.Shrine)return;
            var side=Vector3.Cross(Vector3.up,forward);
            for(int i=0;i<12;i++){
                float distance=(i/3) switch {0=>3.95f,1=>2.75f,2=>1.8f,_=>5.1f};
                var point=cam.position+forward*distance+side*(i%3==0?0:i%3==1?.94f:-.94f);
                var tile=Vector3Int.FloorToInt((point-level.transform.position)/level.cellSize);
                tile.y=here.Bounds.yMin;
                if(!gen.Grid.InBounds(tile) || gen.Grid[tile]!=CellType.Room)continue;
                var site=own?here:gen.RoomAt(tile);
                if(site==null || !site.Contains(tile) || site.Holes.Contains(tile) ||
                    (!own && (site.Type!=RoomType.Reliquary || !pending.Contains(site))))continue;
                point.y=level.transform.position.y+tile.y*level.cellSize;
                if(!TryRise(point,cam,target,forward,roomRandom,true))continue;
                if(secondWave.Remove(site))nextWave=Time.time+14;
                else pending.Remove(site);
                return;
            }
        }

        bool TryRise(Vector3 centre,Transform cam,Health target,Vector3 forward,System.Random random,bool room)
        {
            var eye=cam.position;
            if(!Physics.Raycast(centre+Vector3.up*.55f,Vector3.down,out var ground,.72f,1,QueryTriggerInteraction.Ignore)
                || ground.normal.y<.94f)return false;
            var floor=ground.point;
            var chest=floor+Vector3.up*1.07f;
            var delta=chest-eye;
            if((room ? delta.x*delta.x+delta.z*delta.z<2.25f : delta.sqrMagnitude<10) || delta.sqrMagnitude>38 || Mathf.Abs(delta.y)>1.25f ||
                Vector3.Dot(delta.normalized,cam.forward)<(room?.66f:.78f))return false;
            bool visited=false;
            if(!room)foreach(var p in spent)if((floor-p).sqrMagnitude<100){visited=true;break;}
            if(visited || Physics.CheckCapsule(floor+Vector3.up*.4f,floor+Vector3.up*1.48f,.36f,occupied,QueryTriggerInteraction.Ignore)
                || Physics.Linecast(eye,chest,solid,QueryTriggerInteraction.Ignore)
                || Physics.SphereCast(chest,.26f,-delta.normalized,out _,delta.magnitude,solid,QueryTriggerInteraction.Ignore))return false;
            Vector3 wall=Vector3.zero;
            if(random.Next(3)!=0){
                var side=Vector3.Cross(Vector3.up,forward);
                var d=Mathf.Abs(side.x)>Mathf.Abs(side.z)?Vector3.right:Vector3.forward;
                if(random.Next(2)==0)d=-d;
                for(int j=0;j<2;j++,d=-d){
                    if(!Physics.Raycast(chest,d,out var hit,level.cellSize*.59f,occupied,QueryTriggerInteraction.Ignore)
                        || hit.collider.gameObject.layer!=0 || hit.distance<.94f || Vector3.Dot(hit.normal,-d)<.93f)continue;
                    var start=chest+d*(hit.distance-.39f);
                    if(Physics.Linecast(eye,start,solid,QueryTriggerInteraction.Ignore) ||
                        Physics.CheckSphere(start,.32f,occupied,QueryTriggerInteraction.Ignore))continue;
                    if(room && (start-eye).sqrMagnitude<2.25f)continue;
                    wall=d*(hit.distance-.39f);
                    break;
                }
            }
            int sideSign=random.Next(2)==0?-1:1,voice=voiceIndex++%3;
            active=ShadowSpirit.Rise(transform,target,cam,floor,wall,solid,sideSign,voice);
            CoopSession.Manifest(floor,wall,solid,sideSign,voice,target.transform==CoopSession.Ally);
            waitingForClear=true;
            return true;
        }
    }
}
