using System.Collections;
using UnityEngine;

namespace DungeonGen
{
    // A single live player, camera, HUD and landing. The two outer shutters
    // guard the ends of the common stone corridor during a grid exchange.
    [DefaultExecutionOrder(465)]
    internal sealed partial class DepthCrossing : MonoBehaviour, IGateLock
    {
        static DepthCrossing live;
        internal static bool Streaming=>live && live.busy;
        internal static bool Unavailable=>live && live.unavailable;
        internal static bool InPassage(Transform player)=>live && live.port.Contains(player.position-live.vis.transform.position);
        DungeonVisualizer vis;
        DescentPort port;
        DungeonGenerator pending;
        int targetSeed;
        bool busy,preparing,opening,awaitingCross,unavailable;
        internal string Phase {get;private set;}
        CampaignPlayer traveller;
        int Side=>port.Upper?0:1;
        public bool IsOpen=>busy || bars.IsOpen;
        public Transform SoundOrigin=>bars.transform;
        internal Lever Control=>handles[Side];
        internal DescentPort Port=>port;
        internal bool Prepared=>pending!=null;
        internal Portcullis Grille=>bars;

        internal static void Install(DungeonVisualizer dungeon)
        {
            if(live){live.gameObject.SetActive(false);Destroy(live.gameObject);}
            var stair=new GameObject("The descent").AddComponent<DepthCrossing>();
            stair.vis=dungeon;
            stair.port=dungeon.Generator.Passage;
            stair.transform.SetPositionAndRotation(dungeon.transform.position+stair.port.origin,stair.port.rotation);
            stair.BuildCore();
            stair.BuildFlight();
            live=stair;
        }

        void OnDestroy()
        {
            if(live==this)live=null;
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
            if(busy)return;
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
        bool portMatches()=>busy || vis.Generator.Passage==port;

        IEnumerator Plan()
        {
            preparing=true;
            var previous=Campaign.Run.adjacent;
            int depth=5-port.depth;
            targetSeed=previous?.seed ?? DungeonExitPortal.DeriveSeed(vis.seed,depth);
            var copy=vis.config.Next(depth);
            copy.legacyAscent=previous?.legacyAscent==true;
            copy.legacyRegions=Campaign.Run.legacyRegions;
            copy.recipeRooms=previous?.recipeRooms ?? true;
            var next=new DungeonGenerator(copy,targetSeed);
            foreach(var stage in next.GenerateSteps(preparePassages:true))yield return null;
            next.Passage=DescentPort.Plan(next,depth);
            if(next.Passage!=null)
            {
                next.PreparedCave=LimestoneGrotto.Prepare(vis,next,targetSeed,transform);
                pending=next;
            }
            else
            {
                unavailable=true;
                if(port.Upper)traveller.GetComponent<PrisonAscent>()?.OpenFallback();
                Debug.LogWarning("No exterior wall available for the next stair.");
            }
            preparing=false;
        }

        internal bool CanPull(Lever handle,Transform user)
        {
            if(busy || opening || !Campaign.Active || Campaign.Run.stage!=Campaign.Stage.Expedition ||
                !traveller || user.GetComponentInParent<CampaignPlayer>()!=traveller || handle!=Control ||
                !traveller.GetComponent<CampaignInventory>().ReadyForRecall)return false;
            var p=transform.InverseTransformPoint(traveller.transform.position);
            if(Mathf.Abs(p.z)>1.58f || p.y<0 || p.y>2.9f || (port.Upper?p.x<2.52f:p.x>9.48f))
            {PlayerMessage.Show("Step closer to the lever");return false;}
            if(unavailable)
            {
                PlayerMessage.Show("The stair is sealed. Seek the brass mark.");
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
        bool pendingReady()=>pending!=null && !preparing && Campaign.Active && Campaign.Run.gear.RouteClear(5-port.depth);
        public void Toggle()
        {
            if(!busy && !opening && pendingReady() && traveller)StartCoroutine(Cross());
        }

        IEnumerator Cross()
        {
            Phase="latch";
            busy=true;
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
            int depth=5-port.depth;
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
            var returning=run.adjacent;
            run.adjacent=run.memory;
            run.memory=returning;
            run.wellPoint=returning?.wellPoint??default;
            run.wellFacing=returning?.wellFacing??default;
            run.wellSpent=returning?.wellSpent==true;
            run.legacyAscent=next.Config.legacyAscent;
            if(depth>run.depth)run.gear.FinishRoute(run.depth);
            run.depth=depth;
            run.seed=targetSeed;
            run.gear.highestLanding=Mathf.Max(depth,run.gear.highestLanding);
            yield return null;
            Phase="carving";
            while(next.PreparedCave && !next.PreparedCave.GeometryReady)yield return null;
            foreach(var stage in vis.Stream(next,targetSeed,depth)){Phase=stage;yield return null;}
            if(vis.FailedPasses.Count!=0)throw new System.InvalidOperationException("Incomplete destination");
            Phase="arrival";
            port=next.Passage;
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
            opening=true;
            busy=false;
            if(!travel.Checkpoint())PlayerMessage.Show("Checkpoint unavailable");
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
