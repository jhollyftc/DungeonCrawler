using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        // Validate both the player's approach and the troll's route to the
        // mouth before committing either half of the encounter.
        bool StockDen(Transform actors,Vector3 entry,NavMeshQueryFilter filter,int mask,
            GameObject chest,System.Random finds,ExpeditionLoot loot,out Vector3 hoard)
        {
            hoard=default;
            var troll=Resources.Load<GameObject>("CavernTroll");
            if(!troll || !troll.TryGetComponent<NavMeshAgent>(out var nav))return false;
            var pathCheck=new NavMeshPath();
            Vector3 World(float x,float z)=>transform.TransformPoint(x*Hand,Ground(x*Hand,z),z);
            bool Site(float x,float z,float radius,float height,Vector3 origin,out Vector3 point)
            {
                point=default;
                if(!NavMesh.SamplePosition(World(x,z),out var hit,.63f,filter) ||
                    !NavMesh.CalculatePath(origin,hit.position,filter,pathCheck) ||
                    pathCheck.status!=NavMeshPathStatus.PathComplete ||
                    !Physics.Raycast(hit.position+Vector3.up*.42f,Vector3.down,out var floor,.84f,1,QueryTriggerInteraction.Ignore) ||
                    floor.normal.y<.93f || Physics.CheckCapsule(floor.point+Vector3.up*(radius+.14f),
                        floor.point+Vector3.up*Max(radius+.14f,height-radius),radius,mask,QueryTriggerInteraction.Ignore))
                    return false;
                point=floor.point;
                return true;
            }
            filter.agentTypeID=0;
            var forward=transform.right*Hand;
            bool placed=false;
            for(int i=0;i<12 && !placed;i++){
                float z=29.25f+Sin(i*2.4f)*1.25f;
                placed=Site(-12.72f+.62f*Cos(i*2.4f),z,.59f,1.65f,entry,out hoard) &&
                    NavMesh.SamplePosition(hoard+forward*1.55f,out var stand,.48f,filter) &&
                    !NavMesh.Raycast(stand.position,hoard,out _,filter);
            }
            if(!placed)return false;
            filter.agentTypeID=nav.agentTypeID;
            if(!NavMesh.SamplePosition(World(-3.7f,28.25f),out var mouth,1.36f,filter))return false;
            for(int i=0;i<16;i++){
                if(!Site(-8.75f+.87f*Sin(2.4f*i),28.75f+.84f*Cos(2.4f*i),
                    Max(.69f,nav.radius),Max(2.9f,nav.height),mouth.position,out var post) ||
                    !OpenApproach(post,mouth.position,filter,mask,out var facing))continue;
                var mob=Instantiate(troll,post,Quaternion.LookRotation(facing),actors);
                mob.name="Cavern Troll";
                var brain=mob.GetComponent<NpcBrain>();
                brain.post=new DungeonPopulation.Post(DungeonPopulation.Duty.Guard,post,facing,post);
                brain.cavern=this;
                var senses=mob.GetComponent<NpcPerception>();
                senses.viewRadius=Min(senses.viewRadius,8.5f);
                senses.maxHearRadius=Min(senses.maxHearRadius,5.5f);
                var prize=Instantiate(chest,hoard-Vector3.up*.03f,Quaternion.LookRotation(forward)*chest.transform.rotation,transform);
                prize.name="Troll's hoard";
                TreasureChest.StockExpedition(prize.GetComponent<ChestHinge>(),finds,Layout,loot,true);
                Lamp(-11.4f,1.79f,29.8f,5.6f,3.35f,new Color(1,.56f,.22f));
                Lamp(-7.15f,2.12f,27.8f,6.25f,5.45f,new Color(.33f,.72f,1));
                return true;
            }
            return false;
        }
    }
}
