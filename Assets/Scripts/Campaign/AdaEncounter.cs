using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // The hall and the fallback wall hatch share one list interaction.
    // In Test Dungeon the two discoveries live only as long as this instance.
    internal sealed class AdaEncounter : MonoBehaviour, IInteractable
    {
        internal const string RootName="Ada · A second place";
        internal ProvisionHall Hall {get;private set;}
        DungeonVisualizer dungeon;
        PrisonAscent owner;
        Campaign.Record run;
        AmbientDirector ambience;
        Camera view;
        Health player;
        SoulTravel travel;
        CampaignInventory bag;
        Material finish;
        Dictionary<Vector3Int,int> steps;
        float nextCall, quietUntil;
        string direction;
        AudioSource call;
        internal bool Ready=>call && call.clip;
        internal bool Speaking=>call && call.isPlaying;
        internal bool Playing=>MemorySession.Playing;
        internal bool Heard {get;private set;}
        internal bool Read {get;private set;}
        public string Prompt=>Heard && Read?"Replay A Second Place":"Examine the ration list";

        internal void Rehearse()
        {
            if(run!=null || Playing)return;
            Heard=Read=false;
            call.Stop();
            nextCall=0;
        }

        // Opening the memory is not a discovery. Save each moment as it happens,
        // so leaving during the count keeps the list but never invents the ending.
        internal void WitnessRations()
        {
            if(!Read)Read=run==null || MossStory.Record(run,StoryBeat.Rations);
        }

        internal void WitnessAda()
        {
            if(!Heard)Heard=run==null || MossStory.Record(run,StoryBeat.AdaCounting);
        }

        // Prefer the first stretch of the route. If all its walls are occupied,
        // penalise the extra walk more heavily than the distance from arrival.
        static bool FindWall(DungeonVisualizer vis,out Vector3Int tile,out Vector3 at,out Vector3 face)
        {
            var gen=vis.Generator;
            tile=default;at=face=default;
            var start=gen.Ascent?.cell ?? gen.Rooms.Find(r=>r.Type==RoomType.Start)?.InteriorFloorCell;
            var end=gen.Descent?.cell ?? gen.Rooms.Find(r=>r.Type==RoomType.Exit)?.InteriorFloorCell;
            if(!start.HasValue || !end.HasValue)return false;
            var from=gen.OpenDistancesFrom(start.Value);
            var to=gen.OpenDistancesFrom(end.Value);
            int mask=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            int best=int.MaxValue;
            var directions=new[]{Vector3Int.forward,Vector3Int.back,Vector3Int.left,Vector3Int.right};
            foreach(var pair in from)
            {
                var c=pair.Key;
                if(gen.Grid[c]!=CellType.Hallway && gen.Grid[c]!=CellType.Room)continue;
                if(!to.TryGetValue(c,out int remaining))continue;
                int cost=(pair.Value+remaining)*4+Mathf.Abs(pair.Value-8)+(gen.Grid[c]==CellType.Room?0:3);
                if(cost>=best || gen.NearStair(c,1) || gen.IsCrawlwayMouth(c) ||
                    !gen.NeedsSlabBetween(c+Vector3Int.down,c) || gen.Gates.Exists(g=>g.Cell==c) ||
                    gen.Doors.Exists(d=>d.HallwayCell==c))continue;
                var center=vis.transform.position+((Vector3)c+new Vector3(.5f,0,.5f))*vis.cellSize;
                foreach(var dir in directions)
                {
                    if(!AnsweringKnock.ClearWall(vis,c,center,dir,mask,out var mount))continue;
                    var right=Vector3.Cross(Vector3.up,dir);
                    if(Physics.CheckBox(mount+right*.56f-(Vector3)dir*.43f+Vector3.up*.77f,
                        new Vector3(.61f,.70f,.32f),Quaternion.LookRotation(dir),mask,QueryTriggerInteraction.Collide))continue;
                    best=cost;tile=c;face=dir;at=mount;
                    break;
                }
            }
            return best<int.MaxValue;
        }

        internal static AdaEncounter Place(DungeonVisualizer vis,PrisonAscent ascent=null)
        {
            var port=vis.Generator.Provision;
            Vector3Int tile;
            Vector3 wall=default,f=default;
            if(port?.room)tile=port.cell;
            else if(!FindWall(vis,out tile,out wall,out f))
            {
                Debug.LogWarning("Ada could not find a clear stretch of wall on this layout.");
                return null;
            }
            var root=new GameObject(RootName){layer=LayerMask.NameToLayer("Props")};
            root.transform.SetParent(port?.room?port.room.transform:vis.transform,false);
            var encounter=root.AddComponent<AdaEncounter>();
            encounter.Hall=port?.room;
            encounter.dungeon=vis;
            encounter.owner=ascent;
            encounter.run=ascent ? Campaign.Run : null;
            encounter.Heard=encounter.run?.Saw(StoryBeat.AdaCounting)==true;
            encounter.Read=encounter.run?.Saw(StoryBeat.Rations)==true;
            encounter.steps=vis.Generator.OpenDistancesFrom(tile);
            encounter.ambience=FindAnyObjectByType<AmbientDirector>();
            encounter.Furnish(wall,f);
            if(encounter.run?.Saw(StoryBeat.PlaceSet)==true && encounter.Hall)
                MemorySession.LeavePlaceSet(encounter.Hall.Mate);
            return encounter;
        }

        void Furnish(Vector3 wall,Vector3 f)
        {
            if(Hall)
                transform.SetLocalPositionAndRotation(new Vector3(0,1.36f,3.50f),Quaternion.Euler(0,180,0));
            else
            {
                var side=Vector3.Cross(Vector3.up,f);
                var table=wall+side*.56f-f*.32f;
                var rail=table+f*.092f+Vector3.up*1.36f;
                transform.SetPositionAndRotation(rail,Quaternion.LookRotation(-f));
                finish=Restoration.ToolMaterial();
                var obj=Instantiate(Resources.Load<GameObject>("Moss/EveningBread"),table,transform.rotation,transform);
                foreach(var mesh in obj.GetComponentsInChildren<MeshRenderer>())mesh.sharedMaterial=finish;
            }
            var trigger=gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger=true;
            trigger.center=new Vector3(0,-.15f,.08f);
            trigger.size=new Vector3(1.1f,.92f,.21f);
            // Only a distant call here. Ada herself is still in the Lower Cells.
            call=new GameObject("Ada’s call").AddComponent<AudioSource>();
            call.transform.SetParent(transform,false);
            call.playOnAwake=false;
            call.clip=Resources.Load<AudioClip>("Moss/AdaVoice/Search");
            call.dopplerLevel=0;
            call.spatialBlend=.8f;
            call.minDistance=3;
            call.maxDistance=Hall?24:17;
            call.rolloffMode=AudioRolloffMode.Linear;
            call.priority=AudioPriority.PlayerAction;
            AudioBus.Route(call,null);
        }

        bool Available=>player && !player.IsDead && !FloorTransition.Active && !DepthCrossing.Streaming &&
            (!bag || !bag.Open) && (!travel || !travel.Channeling) && !PrisonReading.Speaking &&
            !Playing && !Hitstop.Paused && Time.time>=quietUntil && (!ambience || !ambience.InCombat) &&
            (run==null ? !Campaign.Active && !CoopSession.Live :
                owner && owner.enabled && Campaign.Active && run==Campaign.Run &&
                run.depth==4 && run.stage==Campaign.Stage.Expedition);

        public void Interact(Transform interactor)
        {
            if(!interactor || !view || !player || interactor.GetComponentInParent<Health>()!=player || FieldHUD.Hidden ||
                !Available || (view.transform.position-transform.position).sqrMagnitude>25)return;
            call.Stop();
            nextCall=Time.time+10;
            MemorySession.VisitHatch(player.gameObject,run,this);
        }

        void OnDestroy()
        {
            if(player)player.OnDamaged-=Hurt;
            if(finish)Destroy(finish);
        }
        void Hurt(DamageInfo hit)
        {
            if(player.LastDamage>0)quietUntil=Time.time+2.5f;
        }

        void Update()
        {
            if(!view || !player)
            {
                view=Camera.main;
                if(!view)return;
                if(player)player.OnDamaged-=Hurt;
                player=view.GetComponentInParent<Health>();
                if(!player)return;
                player.OnDamaged+=Hurt;
                travel=player.GetComponent<SoulTravel>();
                bag=player.GetComponent<CampaignInventory>();
            }
            if(Heard || !Available || FieldHUD.Hidden || !Ready || Time.time<nextCall)return;
            var eye=view.transform.position-dungeon.transform.position;
            var here=Vector3Int.FloorToInt(eye/dungeon.cellSize);
            bool inside=Hall && dungeon.Generator.Provision.Contains(eye);
            if(!inside && (!steps.TryGetValue(here,out int distance) || distance>5))return;
            // From the route, hear the call through the entrance. Once inside,
            // follow it to the list instead of turning back toward the arch.
            call.transform.position=Hall && !inside?Hall.transform.TransformPoint(0,1.36f,-7.35f):transform.position;
            var v=view.transform.InverseTransformPoint(call.transform.position);
            direction=v.z<-Mathf.Abs(v.x)?" behind you":
                Mathf.Abs(v.x)>.7f*Mathf.Abs(v.z)?(v.x>0?" to your right":" to your left"):"";
            call.Play();
            nextCall=Time.time+10;
        }

        void LateUpdate()
        {
            if(!FieldHUD.Hidden && Available && Speaking)
                FieldHUD.Caption("A girl"+direction+"   ·   Tom?",1,true);
        }
    }
}
