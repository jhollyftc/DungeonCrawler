using System.Collections;
using UnityEngine;

namespace DungeonGen
{
    // A single live player, camera, HUD and landing. The two outer shutters
    // guard the ends of the common stone corridor during a grid exchange.
    [DefaultExecutionOrder(465)]
    internal sealed partial class DepthCrossing : MonoBehaviour, IGateLock
    {
        static DepthCrossing up,down,streamer;
        internal static bool Streaming=>streamer;
        internal static bool Unavailable=>down && down.unavailable;
        internal static bool InPassage(Transform player)=>up && up.Inside(player) || down && down.Inside(player);
        bool Inside(Transform player)=>vis && port.Contains(player.position-vis.transform.position);
        DungeonVisualizer vis;
        DescentPort port;
        DungeonGenerator pending;
        int targetSeed;
        bool busy,preparing,opening,awaitingCross,unavailable,guarded;
        internal string Phase {get;private set;}
        CampaignPlayer traveller;
        int Side=>port.Upper?0:1;
        public bool IsOpen=>busy || bars.IsOpen;
        public Transform SoundOrigin=>bars.transform;
        internal Lever Control=>handles[Side];
        internal bool AwaitingAnswer=>Campaign.Active && port.Upper && Campaign.Run.depth==port.depth &&
            !unavailable && Campaign.Run.OwesAnswer(port.destination);
        internal DescentPort Port=>port;
        internal bool Prepared=>pending!=null;
        internal Portcullis Grille=>bars;

        static void Retire(DepthCrossing stair)
        {
            if(!stair)return;
            stair.gameObject.SetActive(false);
            Destroy(stair.gameObject);
        }

        internal static void Install(DungeonVisualizer dungeon,DepthCrossing occupied=null)
        {
            var gen=dungeon.Generator;
            DepthCrossing Make(DescentPort connection)
            {
                if(connection==null)return null;
                if(occupied && connection==occupied.port)return occupied;
                var stair=new GameObject(connection.Upper?"The descent":"The return stair").AddComponent<DepthCrossing>();
                stair.vis=dungeon;
                stair.port=connection;
                stair.transform.SetPositionAndRotation(dungeon.transform.position+connection.origin,connection.rotation);
                stair.BuildCore();
                stair.BuildFlight();
                stair.guarded=connection.Upper && Campaign.Run.gear?.RouteClear(connection.destination)==false;
                if(stair.guarded)stair.SetPanel(stair.Side,0);
                return stair;
            }
            if(up!=occupied)Retire(up);
            if(down!=occupied)Retire(down);
            up=Make(gen.Ascent);
            down=Make(gen.Descent);
        }

        void OnDestroy()
        {
            if(up==this)up=null;
            if(down==this)down=null;
            if(streamer==this)streamer=null;
            if(masonry)Destroy(masonry);
            if(iron)Destroy(iron);
        }

        void Update()
        {
            if(!Campaign.Active || !vis || !portMatches()){if(!busy)Destroy(gameObject);return;}
            if(Hitstop.Paused || FloorTransition.Active || Time.timeScale<=0)return;
            if(!traveller)traveller=FindAnyObjectByType<CampaignPlayer>();
            if(!traveller || Campaign.Run.stage!=Campaign.Stage.Expedition)return;
            var p=transform.InverseTransformPoint(traveller.transform.position);
            if(Streaming)return;
            if(guarded)
            {
                if(!Campaign.Run.CanTravel(port.destination))return;
                guarded=false;
                StartCoroutine(RaiseShutter());
            }
            if(awaitingCross && (port.Upper?p.x<5.75f:p.x>6.25f))
            {
                awaitingCross=false;
                traveller.GetComponent<PrisonAscent>()?.AnnounceArrival();
            }
            if(!unavailable && !preparing && pending==null && ((p-port.Door).sqrMagnitude<400 ||
                port.Contains(traveller.transform.position-vis.transform.position)))
                StartCoroutine(Plan());
            if(bars.IsOpen && (port.Upper?p.x<3:p.x>9))bars.Toggle();
        }
        bool portMatches()=>busy || vis.Generator?.Ascent==port || vis.Generator?.Descent==port;

        IEnumerator Plan()
        {
            preparing=true;
            int depth=port.destination;
            var previous=Campaign.Run.Landing(depth);
            targetSeed=previous?.seed ?? DungeonExitPortal.DeriveSeed(vis.seed,depth);
            var copy=vis.config.Next(depth);
            copy.legacyAscent=previous?.legacyAscent==true;
            copy.legacyRegions=Campaign.Run.legacyRegions;
            copy.recipeRooms=previous?.recipeRooms ?? true;
            var next=new DungeonGenerator(copy,targetSeed);
            foreach(var stage in next.GenerateSteps(preparePassages:true))yield return null;
            DescentPort.Reserve(next,depth,previous);
            if((port.Upper?next.Ascent:next.Descent)!=null)
            {
                next.PreparedCave=LimestoneGrotto.Prepare(vis,next,targetSeed,transform);
                pending=next;
            }
            else
            {
                unavailable=true;
                traveller.GetComponent<PrisonAscent>()?.OpenFallback(!port.Upper);
                Debug.LogWarning("No exterior wall available for the next stair.");
            }
            preparing=false;
        }

        internal bool CanPull(Lever handle,Transform user)
        {
            if(Streaming || opening || guarded || !Campaign.Active || Campaign.Run.stage!=Campaign.Stage.Expedition ||
                !traveller || user.GetComponentInParent<CampaignPlayer>()!=traveller || handle!=Control ||
                !traveller.GetComponent<CampaignInventory>().ReadyForRecall)return false;
            var p=transform.InverseTransformPoint(traveller.transform.position);
            if(Mathf.Abs(p.z)>1.58f || p.y<0 || p.y>2.9f || (port.Upper?p.x<2.52f:p.x>9.48f))
            {PlayerMessage.Show("Step closer to the lever");return false;}
            if(unavailable)
            {
                PlayerMessage.Show(port.Upper?"Seek the brass mark in the last hall.":"Seek the brass mark in the first hall.");
                return false;
            }
            if(!pendingReady())
            {
                PlayerMessage.Show("The counterweight is still turning");
                return false;
            }
            var travel=traveller.GetComponent<SoulTravel>();
            if(travel.Channeling || !travel.Checkpoint())return false;
            return true;
        }
        bool pendingReady()=>pending!=null && !preparing && !guarded && Campaign.Active &&
            Campaign.Run.depth==port.depth && Campaign.Run.CanTravel(port.destination);
        public void Toggle()
        {
            if(!Streaming && !opening && !AwaitingAnswer && pendingReady() && traveller)StartCoroutine(Cross());
        }

        IEnumerator Cross()
        {
            Phase="latch";
            busy=true;
            streamer=this;
            // Dispose the other exit and any unfinished prefetched neighbour.
            if(port.Upper){Retire(up);up=null;}
            else {Retire(down);down=null;}
            awaitingCross=false;
            var transfer=Transfer();
            while(true)
            {
                if(Hitstop.Paused || Time.timeScale<=0){yield return null;continue;}
                bool more;
                try{more=transfer.MoveNext();}
                catch(System.Exception error)
                {
                    Debug.LogException(error);
                    // The previous landing remains the atomic checkpoint until
                    // the new well, actors and memory have all initialized.
                    busy=false;
                    streamer=null;
                    if(Campaign.Begin(true))
                        FloorTransition.Begin(Campaign.Run.depth,Campaign.Run.depth,Campaign.Run.seed);
                    yield break;
                }
                if(!more)break;
                yield return null;
            }
        }

        IEnumerator Transfer()
        {
            var run=Campaign.Run;
            var travel=traveller.GetComponent<SoulTravel>();
            var from=Side;
            var next=pending;
            pending=null;
            int depth=port.destination;
            stops[from].enabled=true;
            WorldCue.Gate.Play(seals[from].position,.55f,.8f);
            for(float t=0;t<1;t+=Time.deltaTime*1.65f)
            {
                seals[from].localPosition=Vector3.up*(3.4f*(1-t*t));
                yield return null;
            }
            SetPanel(from,0);
            if(!bars.IsOpen)bars.Toggle();
            tail.gameObject.SetActive(false);
            Destroy(tail.gameObject);
            // Park the occupied landing outside both grids during collision
            // placement. Its relative camera pose and the lever motion persist.
            MoveLanding(new Vector3(-450,60,-450),transform.rotation);
            Phase="unhook";
            travel.LeaveGrid();
            run.Exchange(depth,targetSeed);
            yield return null;
            Phase="carving";
            while(next.PreparedCave && !next.PreparedCave.GeometryReady)yield return null;
            foreach(var stage in vis.Stream(next,targetSeed,depth)){Phase=stage;yield return null;}
            if(vis.FailedPasses.Count!=0)throw new System.InvalidOperationException("Incomplete destination");
            Phase="arrival";
            port=port.Upper?next.Ascent:next.Descent;
            Install(vis,this);
            MoveLanding(vis.transform.position+port.origin,port.rotation);
            BuildFlight();
            SetHandles();
            Physics.SyncTransforms();
            yield return null;
            var arrival=transform.TransformPoint(port.Door+(port.Upper?1:-1)*Vector3.forward*1.54f);
            Phase="restore";
            vis.GetComponent<DungeonMapper>()?.ResetForNewDungeon();
            yield return null;
            travel.EnterGrid(vis,arrival);
            Phase="checkpoint";
            yield return null;
            awaitingCross=true;
            busy=false;
            streamer=null;
            if(!travel.Checkpoint())PlayerMessage.Show("Checkpoint unavailable");
            var animation=RaiseShutter();
            while(animation.MoveNext())yield return animation.Current;
        }

        IEnumerator RaiseShutter()
        {
            opening=true;
            WorldCue.Gate.Play(seals[Side].position,.55f,.92f);
            for(float t=0;t<1;t+=Time.deltaTime*1.15f)
            {
                SetPanel(Side,Mathf.SmoothStep(0,1,t));
                yield return null;
            }
            SetPanel(Side,1);
            opening=false;
        }

        void MoveLanding(Vector3 pos,Quaternion rotation)
        {
            var actor=traveller.transform;
            var body=actor.GetComponent<CharacterController>();
            var local=transform.InverseTransformPoint(actor.position);
            var facing=Quaternion.Inverse(transform.rotation)*actor.rotation;
            bool enabledBefore=body.enabled;
            body.enabled=false;
            transform.SetPositionAndRotation(pos,rotation);
            actor.SetPositionAndRotation(transform.TransformPoint(local),rotation*facing);
            body.enabled=enabledBefore;
            Physics.SyncTransforms();
        }
    }
}
