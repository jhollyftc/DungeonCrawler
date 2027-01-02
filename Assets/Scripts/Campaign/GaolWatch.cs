using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        static bool Threat(Health h)=>h && !h.IsDead && !h.GetComponent<NpcBrain>().Disarmed;
        internal bool SafeToPull=>!Threat(lookout) && !Threat(watchmen[0]) && !Threat(watchmen[1]);

        internal void AfterBake(DungeonVisualizer dungeon)
        {
            innerWard=ward ? ward.GetComponent<Collider>() : null;
            if(!Campaign.Run.Prison)return;
            if(drain)drain.OutwardDirection=transform.right;
            if(outlet)outlet.OutwardDirection=transform.forward;
            prisonEffects=dungeon.GetComponentInChildren<DungeonEffects>();
            if(prisonEffects)prisonEffects.PrisonDetails(this);
            if(Campaign.Run.trial)return;
            var baker=dungeon.GetComponent<DungeonNavBaker>();
            guards=new GameObject("Gaolers");
            guards.transform.SetParent(transform,false);
            // Set the loadouts before Awake and keep the pair out of the first
            // guard's call for help. Both groups wake out of sight around bends.
            guards.SetActive(false);
            Health Post(float x,float z,Vector3 forward,bool first=false)
            {
                var p=transform.TransformPoint(x,.08f,z);
                var facing=transform.TransformDirection(forward);
                var npc=Instantiate(baker.npcPrefab,p,Quaternion.LookRotation(facing),guards.transform);
                GoblinProfile.Apply(npc.transform,dungeon,1);
                npc.SetActive(false);
                var brain=npc.GetComponent<NpcBrain>();
                brain.post=new DungeonPopulation.Post(DungeonPopulation.Duty.Guard,p,facing,p);
                brain.goblinFlightChance=0;
                var motion=npc.GetComponent<GoblinBodyLanguage>();
                motion.shieldChance=first?1:0;
                motion.parryChance=first?.09f:.17f;
                if(first)
                {
                    var selector=npc.GetComponent<RandomMeshSelector>();
                    selector.enabled=false;
                    selector.randomizeOnEnable=false;
                    foreach(var o in selector.meshObjects)
                        if(o)o.GetComponent<MeshRenderer>().enabled=o.name=="Sword";
                }
                var hp=npc.GetComponent<Health>();
                hp.max=first?20:23;
                return hp;
            }
            lookout=Post(12.9f,24,Vector3.left,true);
            watchmen[0]=Post(9.17f,34.65f,new Vector3(.97f,0,.23f));
            watchmen[1]=Post(11.42f,34.97f,new Vector3(-.97f,0,-.1f));
            guards.SetActive(true);
            var tracker=dungeon.GetComponent<PlayerRoomTracker>();
            DungeonRat.PrisonScavengers(guards.transform,tracker);
            VineBarrier.PrisonThorns(transform,tracker);
            int crawler=baker.koboldPrefab.GetComponent<NavMeshAgent>().agentTypeID;
            vermin=DungeonRat.Drain(guards.transform,tracker,crawler,transform.TransformPoint(3,.12f,33.5f));
        }

        bool posted,reinforced,disturbed;
        float gossipAt;
        internal void ListenForSteps(Vector3 p)
        {
            if(!guards)return;
            if(!posted && p.z>18)
            {
                posted=true;
                if(lookout)lookout.gameObject.SetActive(true);
            }
            if(!reinforced && p.z>26 && p.x>13)
            {
                reinforced=true;
                foreach(var guard in watchmen)if(guard)guard.gameObject.SetActive(true);
            }
            if(reinforced && p.z>24 && p.z<32.2f && p.x>13 && Time.time>=gossipAt &&
                Threat(watchmen[0]) && Threat(watchmen[1]))
            {
                var a=watchmen[0].GetComponent<NpcBrain>();
                var b=watchmen[1].GetComponent<NpcBrain>();
                gossipAt=Time.time+(a.TalkAtPost(b) ? 11f : .6f);
            }
            if(!disturbed && vermin && (!drain || drain.IsOpen))
            {
                disturbed=true;
                vermin.gameObject.SetActive(true);
            }
        }
    }
}
