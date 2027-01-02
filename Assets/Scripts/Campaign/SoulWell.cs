using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // A single living spring per expedition depth. The cathedral's garden
    // fountain is never a candidate, even on the first walk out of the prison.
    internal sealed class SoulWell : MonoBehaviour, IInteractable
    {
        FountainFlow stream;
        SoulEffect spirits;
        AudioSource whisper;
        Light glow;
        float nextCall;
        Transform listener;
        internal Vector3 Mouth=>transform.position;
        internal Vector3 Facing=>transform.forward;
        internal float Draw;
        internal Vector3 Target;
        internal bool Spent=>Campaign.Run.wellSpent;
        public string Prompt=>SoulProgress.Live?.lost>0 && !Campaign.Run.trial?"Recover "+SoulProgress.Live.lost+" lost soul fragments":Campaign.Run.trial?"Well of Souls   ·   No vessel to hold its light":
            Spent?"Well of Souls   ·   The water is still":
            Campaign.Run.charge>=100?"Well of Souls   ·   Gem fully charged":"Draw from the Well of Souls";

        public void Interact(Transform actor)
        {
            if(!actor || !Campaign.Active || !actor.GetComponentInParent<SoulTravel>())return;
            if(!Campaign.Run.trial && FieldMaterials.Outside && SoulProgress.Live is {lost:>0} s)
            {
                int n=s.lost;
                s.fragments+=n;s.lost=0;
                if(!Campaign.Save()){s.fragments-=n;s.lost=n;PlayerMessage.Show("Could not recover the fragments. Try again.");return;}
                PlayerMessage.Show("Recovered "+n+" soul fragments");
                return;
            }
            if(!Campaign.Run.CanCharge){PlayerMessage.Show(Prompt);return;}
            actor.GetComponentInParent<SoulTravel>().DrawFrom(this);
        }

        static bool Route(Vector3 from,Vector3 to,NavMeshPath path)
        {
            if(!NavMesh.SamplePosition(to,out var end,.92f,NavMesh.AllAreas) ||
               !NavMesh.CalculatePath(from,end.position,NavMesh.AllAreas,path) ||
               path.status!=NavMeshPathStatus.PathComplete)return false;
            var points=path.corners;
            for(int i=1;i<points.Length;i++)
            {
                var segment=points[i]-points[i-1];
                foreach(var h in Physics.RaycastAll(points[i-1]+Vector3.up*.83f,segment,segment.magnitude,~0,QueryTriggerInteraction.Ignore))
                    if(h.collider.GetComponentInParent<PrisonDoorMarker>() ||
                       h.collider.GetComponentInParent<PhysicsDoor>() is PhysicsDoor door && door.IsLocked ||
                       h.collider.GetComponentInParent<HingedDoor>() is HingedDoor hinge && hinge.locked ||
                       h.collider.GetComponentInParent<Portcullis>() || h.collider.GetComponentInParent<VineBarrier>())return false;
            }
            return true;
        }

        // A wall opening into an external wing still has Empty on the other
        // side in the voxel grid. Protect the entire landing and the approach,
        // including when restoring a fallback fountain saved by an older build.
        internal static bool ClearOfPassages(DungeonVisualizer vis,Vector3 point)
        {
            var gen=vis.Generator;
            var p=(point-vis.transform.position)/vis.cellSize-new Vector3(.5f,0,.5f);
            bool Blocks(Vector3Int cell,Vector3Int outward)
            {
                var delta=p-cell;
                float along=Vector3.Dot(delta,outward);
                float across=delta.x*outward.z-delta.z*outward.x;
                return Mathf.Abs(delta.y)<.75f && Mathf.Abs(across)<.69f && along>-.93f && along<1.65f;
            }
            return !(gen.Descent is DescentPort port && Blocks(port.cell,port.direction) ||
                     gen.Ascent is DescentPort up && Blocks(up.cell,up.direction) ||
                     gen.Refuge is SanctuaryLink link && Blocks(link.cell,link.outside) ||
                     gen.Road is SanctuaryRoad road && Blocks(road.cell,road.direction) ||
                     gen.Cavern is {} cave && Blocks(cave.Cell,cave.Direction));
        }

        internal static SoulWell Install(Transform player,Vector3 landing,DungeonMapper map)
        {
            var run=Campaign.Run;
            var vis=FindAnyObjectByType<DungeonVisualizer>();
            var floor=landing-Vector3.up*.96f;
            var gen=vis.Generator;
            var entry=gen.StairAt(floor-vis.transform.position);
            if(entry!=null)
                floor=vis.transform.position+((Vector3)entry.cell+new Vector3(.5f,0,.5f))*vis.cellSize;
            bool foundStart=NavMesh.SamplePosition(floor,out var start,2,NavMesh.AllAreas);
            bool saved=run.wellPoint!=default && ClearOfPassages(vis,run.wellPoint) &&
                ClearOfPassages(vis,run.wellPoint-run.wellFacing*.89f);
            var path=new NavMeshPath();
            FountainFlow chosen=null;
            float best=float.MaxValue;
            // Aim for a short detour beyond the landing, not the furthest dead end.
            foreach(var flow in vis.GetComponentsInChildren<FountainFlow>(true))
            {
                if(flow.GetComponentInParent<CampaignWing>(true))continue;
                var t=flow.transform;
                var basin=t.position-t.right*.89f;
                if(!ClearOfPassages(vis,t.position) || !ClearOfPassages(vis,basin))continue;
                if(saved && (basin-run.wellPoint).sqrMagnitude<.16f){chosen=flow;break;}
                var to=t.position-t.right*1.93f;
                if(saved)continue;
                float score=Mathf.Abs(Vector3.Distance(to,floor)-26)+Mathf.Abs(to.y-floor.y)*2;
                if(score>=best || !foundStart || !Route(start.position,to,path))continue;
                chosen=flow;
                best=score;
            }
            if(!chosen)
            {
                // The decor roll can omit every fountain. Search clear wall
                // bays by the landing, leaving the centre of the room free.
                var asset=Resources.Load<CampaignKit>("CampaignKit")["Fountain_Wall_P"];
                Vector3 at=default,face=default;
                if(saved && run.wellFacing.sqrMagnitude>.9f)
                {
                    face=run.wellFacing;
                    at=run.wellPoint-face*.89f;
                    best=0;
                }
                // Prefer a reachable wall on this floor. The extended search
                // can use another floor, but never relax the clearance checks.
                Vector3 recess=default,recessFace=default;
                float nearest=float.MaxValue;
                for(int pass=0;pass<2 && face==default;pass++)
                foreach(var room in gen.Rooms)
                {
                    if(room.SecretVault || room.Type==RoomType.ChestVault)continue;
                    var zones=RoomPropPlacer.ComputeZones(gen,room);
                    foreach(var c in zones.Floor)
                    {
                        if(gen.Grid[c]!=CellType.Room || zones.Reserved.Contains(c) || PropSnap.NearStair(gen.Grid,c) ||
                           !gen.NeedsSlabBetween(c+Vector3Int.down,c) || gen.IsCrawlwayMouth(c))continue;
                        var center=vis.transform.position+((Vector3)c+new Vector3(.5f,0,.5f))*vis.cellSize;
                        float d=Vector3.Distance(center,floor);
                        if(pass==0 && (d>45 || Mathf.Abs(center.y-floor.y)>.65f))continue;
                        foreach(var dir in directions)
                        {
                            var other=c+dir;
                            if(gen.OutsidePassage(c,dir) || gen.Grid.InBounds(other) && gen.Grid[other]!=CellType.Empty)continue;
                            var normal=-(Vector3)dir;
                            var pos=center-normal*(vis.cellSize*.5f-.22f);
                            if(!ClearOfPassages(vis,pos) || !ClearOfPassages(vis,pos+normal*.89f))continue;
                            float cost=Mathf.Abs(d-15)+Mathf.Abs(center.y-floor.y)*2;
                            if(cost>=best)continue;
                            if(Physics.CheckBox(pos+normal*.75f+Vector3.up*1.09f,new Vector3(.9f,1,.73f),
                               Quaternion.LookRotation(normal),~0,QueryTriggerInteraction.Ignore))continue;
                            if(foundStart ? !Route(start.position,pos+normal*2,path) : room.Type!=RoomType.Start)
                            {
                                if(d<nearest){recess=pos;recessFace=normal;nearest=d;}
                                continue;
                            }
                            at=pos;face=normal;best=cost;
                        }
                    }
                }
                if(face==default){at=recess;face=recessFace;}
                if(face==default)
                {
                    // No room for solid masonry. Keep the spring usable as a
                    // nonblocking pool of spirits in the start room.
                    var room=gen.Rooms.Find(r=>r.Type==RoomType.Start);
                    var p=vis.transform.position+((Vector3)room.InteriorFloorCell+new Vector3(.5f,0,.5f))*vis.cellSize;
                    foreach(var c in RoomPropPlacer.ComputeZones(gen,room).Floor)
                    {
                        var q=vis.transform.position+((Vector3)c+new Vector3(.5f,0,.5f))*vis.cellSize;
                        if(!ClearOfPassages(vis,q) || !NavMesh.SamplePosition(q,out var hit,.6f,NavMesh.AllAreas))continue;
                        p=q;
                        break;
                    }
                    return Bind(player,map,vis,null,p,Vector3.forward);
                }
                var fountain=Instantiate(asset,at,Quaternion.LookRotation(face)*asset.transform.rotation,vis.transform);
                fountain.name="Spring masonry";
                FountainFlow.Install(fountain,run.seed,true);
                chosen=fountain.GetComponent<FountainFlow>();
                var stop=new GameObject("Basin stone").AddComponent<BoxCollider>();
                stop.transform.SetPositionAndRotation(at+face*.58f+Vector3.up*.76f,Quaternion.LookRotation(face));
                stop.size=new Vector3(1.65f,1.52f,1.2f);
                stop.transform.SetParent(fountain.transform,true);
            }
            var source=chosen.transform;
            return Bind(player,map,vis,chosen,source.position-source.right*.89f,Vector3.ProjectOnPlane(-source.right,Vector3.up).normalized);
        }

        static SoulWell Bind(Transform player,DungeonMapper map,DungeonVisualizer vis,FountainFlow chosen,Vector3 point,Vector3 normal)
        {
            var run=Campaign.Run;
            var well=new GameObject("Well of Souls").AddComponent<SoulWell>();
            run.wellFacing=chosen?normal:default;
            run.wellPoint=point;
            well.transform.SetPositionAndRotation(point+Vector3.up*.76f,Quaternion.LookRotation(normal));
            well.transform.SetParent(vis.transform,true);
            well.listener=player;
            well.stream=chosen;
            well.gameObject.layer=LayerMask.NameToLayer("Props");
            var hit=well.gameObject.AddComponent<BoxCollider>();
            hit.size=new Vector3(1.55f,1.86f,1.05f);
            hit.center=new Vector3(0,.28f,.09f);
            hit.isTrigger=true;
            if(map)map.MarkWell(run.wellPoint);
            if(run.wellSpent){well.Exhaust();return well;}
            if(chosen)chosen.SetState(FountainFlow.State.Enchanted);
            well.spirits=SoulEffect.Make(well.transform,false);
            well.glow=well.spirits.Glow;
            well.whisper=well.gameObject.AddComponent<AudioSource>();
            well.whisper.clip=Resources.Load<AudioClip>("HollowShade/Whisper2");
            well.whisper.spatialBlend=1;
            well.whisper.rolloffMode=AudioRolloffMode.Linear;
            well.whisper.minDistance=1.4f;
            well.whisper.maxDistance=9;
            well.whisper.pitch=.82f;
            well.whisper.volume=.145f;
            AudioOcclusion.Register(well.whisper,.145f);
            return well;
        }

        static readonly Vector3Int[] directions={Vector3Int.left,Vector3Int.right,Vector3Int.forward,Vector3Int.back};
        internal void Exhaust()
        {
            if(stream)stream.SetState(FountainFlow.State.Dry);
            if(spirits)spirits.gameObject.SetActive(false);
            if(whisper)whisper.Stop();
            FindAnyObjectByType<DungeonMapper>()?.MarkWell(Campaign.Run.wellPoint);
        }

        void Update()
        {
            if(!listener || !Campaign.Active || Spent || !spirits)return;
            float distance=(listener.position-Mouth).sqrMagnitude;
            bool near=distance<35*35;
            if(spirits.gameObject.activeSelf!=near)spirits.gameObject.SetActive(near);
            if(!near)return;
            spirits.Pull=Draw;
            spirits.Target=Target;
            glow.intensity=2.15f+.34f*Mathf.Sin(Time.time*3)+3*Draw;
            if(distance<72 && Time.time>=nextCall && Draw<=0)
            {
                nextCall=Time.time+14;
                whisper.Play();
            }
        }
        void OnDestroy(){if(whisper)AudioOcclusion.Unregister(whisper);}
    }
}
