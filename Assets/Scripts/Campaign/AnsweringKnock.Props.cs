using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    internal sealed partial class AnsweringKnock
    {
        // These props are outside the expedition's indexed population. They are
        // restored from the campaign's witnessed events even if the seed changes.
        sealed class Act
        {
            internal CampaignAction target;
            internal Transform moving;
            internal StoryBeat fact;
            internal string caption;
            internal float seconds;
            internal Vector3 rest;
            internal Vector3 destination;
            internal Quaternion rotation;
        }

        readonly List<Act> offers=new();
        readonly List<Vector3> occupied=new();
        Act act;
        float started;
        int steps;
        KeyCode hold;
        Transform desk;
        Material finish;
        GameObject matchedBowl;
        bool KeptSignet=>RepairPart.Signet.Installed() || RepairPart.Signet.Secured() ||
            (bag.Items!=null && RepairPart.Signet.Carried(bag.Items));

        Transform Model(string asset,Vector3 at,Vector3 forward,Transform parent=null)
        {
            var obj=Instantiate(Resources.Load<GameObject>("Moss/"+asset),parent?parent:transform,false);
            obj.transform.SetPositionAndRotation(at,Quaternion.LookRotation(-forward));
            foreach(var r in obj.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=finish;
            return obj.transform;
        }

        Transform Register(Vector3 at,Vector3 forward)
        {
            // Retain the register's own wood, brass, paper and leather material.
            var instance=Instantiate(Resources.Load<GameObject>("Moss/WardenRegister"),transform,false);
            instance.transform.SetPositionAndRotation(at,Quaternion.LookRotation(-forward));
            return instance.transform;
        }

        const float Uneven=-12f;
        static void Tilt(Transform beam,float degrees)
        {
            beam.localRotation=Quaternion.Euler(0,0,degrees);
            // Each hanging pan stays plumb under its own hook.
            for(int i=0;i<beam.childCount;i++)
                beam.GetChild(i).localRotation=Quaternion.Inverse(beam.localRotation);
        }

        void OfferAct(StoryBeat fact,string prompt,string caption,Vector3 at,Vector3 f,Transform moving,
            float seconds=2.6f,float width=.68f,Vector3 destination=default)
        {
            if(run.Saw(fact))return;
            var target=Target(prompt,at,new Vector3(width,.42f,.37f),f);
            target.gameObject.SetActive(true);
            offers.Add(new Act{target=target,moving=moving,fact=fact,caption=caption,seconds=seconds,
                rest=moving.position,rotation=moving.rotation,destination=destination});
            var glint=new GameObject("Trace of candlelight").AddComponent<Light>();
            glint.transform.SetParent(target.transform,false);
            glint.transform.localPosition=new Vector3(0,.28f,-.18f);
            glint.color=new Color(.58f,.91f,1);
            glint.range=1.26f;glint.intensity=.93f;
        }

        // Fit a small footprint along an unobstructed edge with standing room.
        // Avoid doorways, workshop pickups, the boss floor and either travel lane.
        bool Spot(DungeonVisualizer vis,RoomType kind,Vector3 near,out Vector3 p,out Vector3 f,bool chained=false)
        {
            var gen=vis.Generator;
            float best=float.PositiveInfinity;
            p=f=default;
            int mask=LayerMask.GetMask("Props","Doors","DoorBarred","Default","Destructible");
            foreach(var room in gen.Rooms)
            {
                if(room.Type==RoomType.Exit)continue;
                var zones=RoomPropPlacer.ComputeZones(gen,room);
                foreach(var c in zones.Floor)
                {
                    if(gen.Grid[c]!=CellType.Room || zones.Reserved.Contains(c) || gen.NearStair(c,0) ||
                        !gen.NeedsSlabBetween(c+Vector3Int.down,c) || gen.IsCrawlwayMouth(c))continue;
                    var center=vis.transform.position+((Vector3)c+new Vector3(.5f,0,.5f))*vis.cellSize;
                    foreach(var dir in new[]{Vector3Int.forward,Vector3Int.back,Vector3Int.left,Vector3Int.right})
                    {
                        Vector3 pos=center+(Vector3)dir*.75f;
                        bool edge=!room.Bounds.Contains(c+dir);
                        float score=(near-pos).sqrMagnitude+(edge?0:240)+(room.Type==kind?0:near==default?0:kind==RoomType.Generic?0:100000);
                        if(score>=best || occupied.Exists(q=>(q-pos).sqrMagnitude<6.25f))continue;
                        if(chained)
                        {
                            if(!edge || !ClearWall(vis,c,center,dir,mask,out pos))continue;
                        }
                        else if(Physics.CheckBox(pos+Vector3.up*.69f,new Vector3(.65f,.62f,.34f),Quaternion.LookRotation(dir),
                                mask,QueryTriggerInteraction.Collide))continue;
                        if(!NavMesh.SamplePosition(center-(Vector3)dir*.58f,out var hit,.58f,NavMesh.AllAreas) ||
                            Mathf.Abs(hit.position.y-pos.y)>.35f ||
                            Physics.CheckCapsule(center+Vector3.up*.45f,center+Vector3.up*1.46f,.33f,mask,QueryTriggerInteraction.Ignore))continue;
                        best=score;p=pos;f=dir;
                    }
                }
            }
            if(f==default)return false;
            if(Physics.Raycast(p+Vector3.up*.35f,Vector3.down,out var floor,.65f,
                LayerMask.GetMask("Default","Ground"),QueryTriggerInteraction.Ignore) && floor.normal.y>.9f)
                p.y=floor.point.y;
            occupied.Add(p);
            return true;
        }

        // The bracket needs flat masonry at shoulder height. Reserve room for
        // the extended legs, the cup's full slide and a player facing the cup.
        internal static bool ClearWall(DungeonVisualizer vis,Vector3Int cell,Vector3 center,Vector3Int dir,
            int mask,out Vector3 mount)
        {
            mount=default;
            var grid=vis.Generator.Grid;
            var faces=vis.WallFaces;
            int index=grid.Index(cell);
            if(grid.InBounds(cell+dir) && grid[cell+dir]!=CellType.Empty ||
                faces!=null && (!faces.WallPropsAllowed(index,dir) || !faces.PropsAllowed(index,dir) ||
                faces.IsClaimed(index,dir)))return false;
            Vector3 right=Vector3.Cross(Vector3.up,dir);
            float half=vis.cellSize*.5f;
            if(!Physics.Raycast(center+right*.49f+Vector3.up*1.09f,dir,out var hit,half+.05f,1,
                QueryTriggerInteraction.Ignore) || hit.distance<half-.34f || Vector3.Dot(hit.normal,dir)>-.94f)return false;
            // A flat collision shell can hide substantial masonry relief. Test
            // the actual stone under the plate, rejecting an edge or a recess.
            float depth=hit.distance;
            if(KitSurface.Refine(hit.collider,hit.point,hit.normal,dir,.35f,out var stone))
            {
                depth=Vector3.Dot(stone-center,dir);
                if(depth>half+.04f)return false;
                foreach(float offset in new[]{-.075f,.075f,-.53f})
                {
                    if(!KitSurface.Refine(hit.collider,hit.point+right*offset,hit.normal,dir,.35f,out var edge) ||
                        Mathf.Abs(Vector3.Dot(edge-stone,dir))>.036f)return false;
                }
            }
            else if(vis.geometryMode!=DungeonVisualizer.GeometryMode.GeneratedMesh)depth-=.041f;
            mount=center+(Vector3)dir*(depth+.009f);
            var volume=center+(Vector3)dir*(Mathf.Min(depth,hit.distance)-.53f)-right*.235f+Vector3.up*.637f;
            if(Physics.CheckBox(volume,new Vector3(.89f,.597f,.489f),Quaternion.LookRotation(dir),
                mask,QueryTriggerInteraction.Collide))return false;
            var stand=mount-right*.99f-(Vector3)dir*1.95f;
            return NavMesh.SamplePosition(stand,out var floor,.36f,NavMesh.AllAreas) &&
                !Physics.CheckCapsule(stand+Vector3.up*.42f,stand+Vector3.up*1.5f,.34f,mask,QueryTriggerInteraction.Ignore);
        }

        void Furnish(DungeonVisualizer vis,Vector3 exit,Vector3 direction)
        {
            finish=Restoration.ToolMaterial();
            occupied.Add(exit);
            if(cell!=null)occupied.Add(cell.Hall);
            hold=ascent.GetComponentInChildren<PlayerInteractor>().key;
            if(depth==2)
            {
                var port=vis.Generator.Descent;
                if(port!=null)
                {
                    var at=vis.transform.position+port.origin+port.rotation*new Vector3(3.13f,0,.805f);
                    desk=Register(at,road.forward);
                    road.tom=desk.TransformPoint(-.32f,0,.41f);
                    road.call=desk.TransformPoint(.02f,1.14f,-.105f);
                    road.reply=desk.TransformPoint(-.115f,1.14f,-.105f);
                    // The lever remains the sole control at this station.
                }
                else desk=Register(exit+direction*.79f-Vector3.Cross(Vector3.up,direction)*.47f,direction);
                var well=travel.Well;
                if(well && Spot(vis,RoomType.Generic,well.Mouth,out var scale,out var dir))
                {
                    var pos=scale;
                    // Prefer the actual basin when one of its shoulders is free.
                    foreach(int sign in new[]{1,-1})
                    {
                        var q=well.Mouth-Vector3.up*.76f+well.Facing*.47f+well.transform.right*(1.16f*sign);
                        if(!NavMesh.SamplePosition(q,out var ground,.32f,NavMesh.AllAreas) ||
                           Physics.CheckBox(q+Vector3.up*.68f,new Vector3(.46f,.65f,.30f),Quaternion.LookRotation(well.Facing),
                               LayerMask.GetMask("Default","Doors","Props","DoorBarred","Destructible"),QueryTriggerInteraction.Collide))continue;
                        pos=q;dir=-well.Facing;break;
                    }
                    var balance=Instantiate(Resources.Load<GameObject>("Moss/OrraBalance"),pos,
                        Quaternion.LookRotation(-dir),transform).transform;
                    var beam=balance.Find("Beam");
                    if(!run.Saw(StoryBeat.Orra))
                    {
                        Tilt(beam,Uneven);
                        if(!run.Saw(StoryBeat.Impression) && !KeptSignet)
                        {
                            var wax=Model("Impression",balance.Find("Wax seat").position,dir);
                            OfferAct(StoryBeat.Impression,"Lift Orra’s imprint",
                                "A ring pressed into red wax. The letters read ORRA, ASSAYER.",
                                wax.position+Vector3.up*.11f,dir,wax,3.3f);
                        }
                        OfferAct(StoryBeat.Orra,"Let the empty balance settle",
                            "Orra, the assayer   ·   They took the ring. The wax still knows my name.",
                            pos+Vector3.up*.98f,dir,beam,3.7f,.88f);
                        offers[offers.Count-1].target.gameObject.SetActive(run.Saw(StoryBeat.Impression) || KeptSignet);
                    }
                }
            }
            if((depth==1 || depth==2 && !run.Saw(StoryBeat.Merrit)) &&
                Spot(vis,depth==1?RoomType.Start:RoomType.Barracks,exit,out var mount,out var normal,chained:true))
            {
                var memory=Instantiate(Resources.Load<GameObject>("Moss/Merrit"),mount,Quaternion.LookRotation(normal),transform).transform;
                // Leave a low pool of light after the interaction glint disappears.
                var light=new GameObject("Reflected lamplight").AddComponent<Light>();
                light.transform.SetParent(memory,false);
                light.transform.localPosition=new Vector3(-.47f,.72f,-1.05f);
                light.color=new Color(1,.72f,.46f);
                light.range=1.95f;
                light.intensity=1.48f;
                var cup=memory.Find("Cup");
                var end=memory.Find("Within reach").position;
                if(run.Saw(StoryBeat.Merrit))cup.position=end;
                OfferAct(StoryBeat.Merrit,"Slide the cup within reach",
                    "Merrit, the turnkey   ·   He asked me for water. I was told to leave it there.",
                    cup.position+Vector3.up*.14f,normal,cup,3.85f,.48f,end);
            }
            if(depth==3)
            {
                if(ink)
                {
                    var at=exit+direction*.62f;
                    desk=Register(at,direction);
                    desk.gameObject.SetActive(!run.Guarded);
                    ink.transform.position=desk.TransformPoint(0,.85f,.09f);
                    ink.GetComponent<BoxCollider>().size=new Vector3(1.27f,.72f,.76f);
                }
                void Slips(Vector3 station,Vector3 intoWall)
                {
                    var rail=Model("TransferRail",station,intoWall);
                    OfferAct(StoryBeat.TransferSheet,"Read the transfer slips",
                        "Thomas Moss   ·   Moved to the High Gallery.\nAda Moss   ·   Remain in the Lower Cells.",
                        station-intoWall*.04f,intoWall,rail,4.2f,1.12f);
                }
                bool mounted=false;
                foreach(var approach in approaches)
                {
                    var right=Vector3.Cross(Vector3.up,approach.forward);
                    foreach(var wallDir in new[]{-right,right})
                    {
                        if(!Physics.Raycast(approach.call,wallDir,out var wall,1.68f,1,QueryTriggerInteraction.Ignore)
                            || Vector3.Dot(wall.normal,wallDir)>-.9f)continue;
                        Slips(wall.point-wallDir*.237f+Vector3.up*.25f,wallDir);
                        mounted=true;
                        break;
                    }
                    if(mounted)break;
                }
                if(!mounted && Spot(vis,RoomType.Generic,exit,out var railSite,out var sideWall))
                {
                    var stand=Register(railSite,sideWall);
                    OfferAct(StoryBeat.TransferSheet,"Read the transfer slips",
                        "Thomas Moss   ·   Moved to the High Gallery.\nAda Moss   ·   Remain in the Lower Cells.",
                        railSite+Vector3.up*1.18f,sideWall,stand,4.2f,1.12f);
                }
                if(Spot(vis,RoomType.Kitchen,exit,out var hatch,out var face))
                {
                    var right=Vector3.Cross(Vector3.up,face);
                    Model("ServingHatch",hatch,face);
                    var top=hatch+Vector3.up*.752f;
                    Model("PottersBowl",top-right*.214f,face);
                    matchedBowl=Model("PottersBowl",top+right*.214f,face).gameObject;
                    matchedBowl.SetActive(run.Saw(StoryBeat.Tovin));
                    OfferAct(StoryBeat.Tovin,"Set down the matching bowl",
                        "Tovin, the potter   ·   Two bowls every night. Even when the list said one.",
                        top+right*.214f+Vector3.up*.09f,face,matchedBowl.transform,3.8f);
                    if(!run.Saw(StoryBeat.Bowl) && Spot(vis,RoomType.Start,hatch,out var find,out var toward))
                    {
                        var bowl=Model("PottersBowl",find+Vector3.up*.117f,toward);
                        bowl.rotation*=Quaternion.Euler(180,0,0);
                        OfferAct(StoryBeat.Bowl,"Take the upturned bowl",
                            "A second bowl. A potter’s mark under the rim. Look for its mate at the serving hatch.",
                            find+Vector3.up*.17f,toward,bowl,3.5f);
                    }
                }
                void Passage(Vector3 at,Vector3 f)
                {
                    Model("Wicket",at,f);
                    var bolt=Model("PassageBolt",at,f);
                    OfferAct(StoryBeat.Guard,"Hold the passage open",
                        "Running footsteps   ·   Keep holding until the last pair passes.",
                        at-f*.12f,f,bolt,3.45f,.89f);
                }
                if(vis.Generator.Ascent is DescentPort up)
                    Passage(vis.transform.position+up.origin+up.rotation*new Vector3(9.15f,1.13f,1.095f),up.rotation*Vector3.forward);
                else if(Spot(vis,RoomType.Start,exit,out var guard,out var facing))
                    Passage(guard+Vector3.up*1.13f,facing);
            }
            if(desk)
            {
                var candle=new GameObject("Lamplight on the ledger").AddComponent<Light>();
                candle.transform.SetParent(desk,false);
                candle.transform.localPosition=new Vector3(.19f,1.48f,.24f);
                candle.color=new Color(1,.59f,.28f);candle.intensity=1.4f;candle.range=2.25f;
            }
        }

        void StopAct()
        {
            if(act==null)return;
            act.moving.SetPositionAndRotation(act.rest,act.rotation);
            if(act.fact==StoryBeat.Orra)Tilt(act.moving,Uneven);
            if(act.fact==StoryBeat.Tovin)matchedBowl.SetActive(false);
            act=null;
        }

        bool UseProp(CampaignAction action)
        {
            var found=offers.Find(a=>a.target==action);
            if(found==null)return false;
            if(act!=null || !action.gameObject.activeSelf || run.Saw(found.fact) ||
               (eye.position-action.transform.position).sqrMagnitude>20 || continueRoute)return true;
            if(ambience && ambience.InCombat){PlayerMessage.Show("Wait until the fighting stops.");return true;}
            if(found.fact==StoryBeat.Tovin && !run.Saw(StoryBeat.Bowl))
            {
                PlayerMessage.Show("One bowl missing. Look for its mate near the entrance to the High Gallery.");
                return true;
            }
            Leave();
            act=found;started=Time.time;steps=0;
            if(act.fact==StoryBeat.Tovin)matchedBowl.SetActive(true);
            if(act.fact==StoryBeat.Orra && KeptSignet)
                act.caption="Orra, the assayer   ·   You kept my mark. That’s all I wanted back.";
            sound.transform.position=action.transform.position;
            string cue=act.fact switch {
                StoryBeat.Merrit=>"Cup1", StoryBeat.Guard=>"IronStop2",
                StoryBeat.Orra=>"Chalice1",StoryBeat.TransferSheet=>"LooseBolt1",_=>"Bowl1"};
            sound.PlayOneShot(Resources.Load<AudioClip>("WorldFoley/"+cue),.47f);
            return true;
        }

        bool PlayAct(bool holding)
        {
            if(act==null)return false;
            float age=Time.time-started;
            var item=act.moving;
            if((eye.position-act.target.transform.position).sqrMagnitude>25 ||
               act.fact==StoryBeat.Guard && !holding)
            {StopAct();return false;}
            float t=Mathf.SmoothStep(0,1,age/.86f);
            switch(act.fact)
            {
                case StoryBeat.Guard:
                    item.position=act.rest+item.right*(.26f*t);
                    if(steps<9 && age>.38f+steps*.34f)
                    {
                        sound.transform.position=act.rest+item.forward*1.3f+item.right*(steps*.62f-2.5f);
                        sound.PlayOneShot(Resources.Load<AudioClip>("Playtest/Wood/Boot"+(steps%8)),.65f);
                        steps++;
                    }
                    break;
                case StoryBeat.Orra:
                    Tilt(item,age>=act.seconds?0:Uneven*Mathf.Cos(age*6)*Mathf.Exp(-1.3f*age));
                    break;
                case StoryBeat.Merrit:item.position=Vector3.Lerp(act.rest,act.destination,t);break;
                case StoryBeat.Impression:
                case StoryBeat.Bowl:item.position=act.rest+Vector3.up*t*.36f;break;
                case StoryBeat.Tovin:item.position=act.rest+Vector3.up*(1-t)*.27f;break;
            }
            if(age<act.seconds)return true;
            if(!Remember(act.fact)){StopAct();return false;}
            if(act.fact==StoryBeat.Bowl || act.fact==StoryBeat.Impression)item.gameObject.SetActive(false);
            if(act.fact==StoryBeat.Impression)offers.Find(a=>a.fact==StoryBeat.Orra).target.gameObject.SetActive(true);
            if(act.fact==StoryBeat.Guard)
            {
                item.position=act.rest;
                sound.PlayOneShot(Resources.Load<AudioClip>("WorldFoley/IronClose2"),.36f);
            }
            act.target.gameObject.SetActive(false);
            PlayerMessage.Show("The Second Roll   ·   Updated in inventory");
            act=null;
            return true;
        }
    }
}
