using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // One existing wall, with no changes to the route or the population seed.
    // In Test Dungeon the two discoveries live only as long as this instance.
    internal sealed class AdaEncounter : MonoBehaviour, IInteractable
    {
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
        float nextCall, quietUntil, watching, began, readUntil;
        string words, direction;
        bool present;
        internal AdaAtTheWall Ada {get;private set;}
        internal bool Playing {get;private set;}
        internal bool Heard {get;private set;}
        internal bool Read {get;private set;}
        public string Prompt=>Read?"Read the ration list again":"Examine the ration list";

        internal void Rehearse()
        {
            if(run!=null || !Heard || Playing)return;
            Heard=false;
            Ada.Interrupt();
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
            if(!FindWall(vis,out var tile,out var wall,out var f))
            {
                Debug.LogWarning("Ada could not find a clear stretch of wall on this layout.");
                return null;
            }
            var root=new GameObject("Ada · A second place"){layer=LayerMask.NameToLayer("Props")};
            root.transform.SetParent(vis.transform,false);
            var encounter=root.AddComponent<AdaEncounter>();
            encounter.dungeon=vis;
            encounter.owner=ascent;
            encounter.run=ascent ? Campaign.Run : null;
            encounter.Heard=encounter.run?.Saw(StoryBeat.AdaCounting)==true;
            encounter.Read=encounter.run?.Saw(StoryBeat.Rations)==true;
            encounter.steps=vis.Generator.OpenDistancesFrom(tile);
            encounter.ambience=FindAnyObjectByType<AmbientDirector>();
            encounter.Furnish(wall,f);
            return encounter;
        }

        void Furnish(Vector3 wall,Vector3 f)
        {
            var side=Vector3.Cross(Vector3.up,f);
            var table=wall+side*.56f-f*.32f;
            var rail=table+f*.092f+Vector3.up*1.36f;
            transform.SetPositionAndRotation(rail,Quaternion.LookRotation(-f));
            var trigger=gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger=true;
            trigger.center=new Vector3(0,-.15f,.08f);
            trigger.size=new Vector3(1.1f,.92f,.21f);
            finish=Restoration.ToolMaterial();
            var obj=Instantiate(Resources.Load<GameObject>("Moss/EveningBread"),table,transform.rotation,transform);
            foreach(var mesh in obj.GetComponentsInChildren<MeshRenderer>())mesh.sharedMaterial=finish;
            if(Heard)return;
            var child=new GameObject("Ada at the wall");
            child.transform.SetParent(transform,false);
            Ada=child.AddComponent<AdaAtTheWall>();
            Ada.Prepare(wall-f*.48f-side*.55f,wall-f*.037f-side*.88f+Vector3.up*1.042f,f);
        }

        bool Available=>player && !player.IsDead && !FloorTransition.Active && !DepthCrossing.Streaming &&
            (!bag || !bag.Open) && (!travel || !travel.Channeling) && !PrisonReading.Speaking &&
            !MemorySession.Playing && Time.time>=quietUntil && (!ambience || !ambience.InCombat) &&
            (run==null ? !Campaign.Active && !CoopSession.Live :
                owner && owner.enabled && Campaign.Active && run==Campaign.Run &&
                run.depth==4 && run.stage==Campaign.Stage.Expedition);

        public void Interact(Transform interactor)
        {
            if(!interactor || !player || interactor.GetComponentInParent<Health>()!=player || FieldHUD.Hidden ||
                !Available || (view.transform.position-transform.position).sqrMagnitude>25)return;
            if(!Read && run!=null && !MossStory.Record(run,StoryBeat.Rations))return;
            Read=true;
            readUntil=Time.time+6;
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
        void Leave()
        {
            if(present)Ada.Interrupt();
            present=Playing=false;
            watching=0;
            words=null;
            Ada.Wait(view.transform.position,false,false);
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
            if(!Ada)return;
            if(Heard && !Playing){Ada.Wait(view.transform.position,false,false);return;}
            if(!Available){Leave();return;}
            if(FieldHUD.Hidden)return;
            Vector3 eye=view.transform.position;
            var here=Vector3Int.FloorToInt((eye-dungeon.transform.position)/dungeon.cellSize);
            if(!steps.TryGetValue(here,out int distance) || distance>(present?7:5)){Leave();return;}
            present=true;
            if(!Playing)
            {
                bool looking=(eye-Ada.transform.position).sqrMagnitude<49 && Ada.InView(view);
                Ada.Wait(eye,true,looking);
                watching=looking && Ada.Revealed ? watching+Mathf.Min(Time.deltaTime,.1f) : 0;
                if(!looking && Time.time>=nextCall && !Ada.Speaking)
                {
                    var v=view.transform.InverseTransformPoint(Ada.transform.position);
                    direction=v.z<-Mathf.Abs(v.x)?" behind you":
                        Mathf.Abs(v.x)>.7f*Mathf.Abs(v.z)?(v.x>0?" to your right":" to your left"):"";
                    Ada.Call();
                    nextCall=Time.time+9;
                }
                words=Ada.Speaking?"A girl"+direction+"   ·   Tom? Are you still there?":null;
                if(watching<1.1f || Ada.Speaking)return;
                AmbientDirector.Withdraw(Ada.transform.position,1.5f);
                Playing=true;
                began=Time.time;
                return;
            }
            float age=Time.time-began;
            Ada.Perform(eye,age);
            words=Ada.Caption(age);
            // Witnessing the last words counts immediately. The following
            // silence and departure can finish without holding the player here.
            if(!Heard && Ada.LastLineHeard)
            {
                Heard=run==null || MossStory.Record(run,StoryBeat.AdaCounting);
                if(!Heard){Leave();return;}
            }
            if(Ada.Finished)Leave();
        }

        void LateUpdate()
        {
            if(FieldHUD.Hidden || !Available)return;
            if(words!=null)FieldHUD.Caption(words,1,true);
            if(Time.time<readUntil)
                FieldHUD.Caption("Evening bread   ·   Thomas Moss     /     Ada Moss\nBoth names struck through. No rations issued.",1,false);
        }
    }
}
