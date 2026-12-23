using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        sealed class Fracture
        {
            public Transform stone;
            public MeshCollider footing;
            public Mesh mesh;
            public Vector3 origin,impact;
            public float started=-1,travel;
            public bool shelf,spent;
        }

        readonly List<Fracture> faults=new();
        readonly List<MeshRenderer> blooms=new();
        MeshRenderer fungus;
        PlayerRoomTracker explorer;
        DungeonEffects hazardFX;
        float puff=-100;
        bool exposed;
        const float SporeWarning=1.15f,CloudTime=3.4f;

        void BuildHazards(MeshCollider wall)
        {
            explorer=GetComponentInParent<PlayerRoomTracker>();
            if(!explorer)return;
            // Choose a colony close enough to tempt the player, away from the entrance.
            float best=4;
            foreach(var cap in blooms){
                var p=cap.transform.localPosition;
                float score=Abs(Clearance(p)-.38f)+Abs(p.z-19)*.095f;
                if(score>=best)continue;
                fungus=cap;
                best=score;
            }
            if(fungus){
                var paint=new MaterialPropertyBlock();
                paint.SetColor("_BaseColor",new Color(.92f,1,.22f));
                paint.SetColor("_EmissionColor",new Color(3.3f,4.6f,.14f));
                fungus.SetPropertyBlock(paint);
                fungus.name="Bittercap";
            }

            void FractureAt(Vector3 start,Vector3 impact,bool shelf,float length){
                var vertices=new List<Vector3>();
                var tris=new List<int>();
                const int sides=11;
                var profile=shelf?new[]{0f,.79f,1,.94f,0f}:new[]{0f,.13f,.24f,.37f,.46f};
                float[] heights=shelf?new[]{-.52f,-.38f,-.14f,-.035f,0}:null;
                for(int j=0;j<5;j++){
                    float y=shelf?heights[j]:length*(j*.25f-1);
                    float r=profile[j];
                    for(int i=0;i<sides;i++){
                        float a=2*PI*i/sides;
                        float w=r*(1+.092f*Sin(i*4.34f+j*.23f));
                        vertices.Add(new Vector3(w*Cos(a)*(shelf?1.92f:1),y,w*Sin(a)*(shelf?1.22f:1)));
                        if(j==0)continue;
                        int u=j*sides+i,v=j*sides+(i+1)%sides;
                        if(r>0){tris.Add(u-sides);tris.Add(u);tris.Add(v);}
                        if(j>1){tris.Add(u-sides);tris.Add(v);tris.Add(v-sides);}
                    }
                }
                string label=shelf?"Fractured overlook":"Loose stalactite";
                var mesh=Make(label,vertices,tris);
                var go=new GameObject(label);
                go.transform.SetParent(transform,false);
                go.transform.localPosition=start;
                Render(go,mesh);
                faults.Add(new Fracture{stone=go.transform,mesh=mesh,origin=start,impact=impact,
                    travel=start.y-impact.y-length,shelf=shelf});
            }

            var crust=transform.Find("Calcite curtains").GetComponent<MeshCollider>();
            bool Surface(Vector3 from,Vector3 dir,out RaycastHit hit){
                var ray=new Ray(transform.TransformPoint(from),dir);
                if(!wall.Raycast(ray,out hit,18))return false;
                if(crust.Raycast(ray,out var deposit,hit.distance))hit=deposit;
                return true;
            }
            var random=new System.Random(RoundToInt(seed*71)+423);
            foreach(int index in new[]{2,path.Length-4}){
                var node=path[index];
                for(int j=0;j<18;j++){
                    float x=Hand*(node.x+(float)random.NextDouble()*1.4f-.7f);
                    float z=node.y+(float)random.NextDouble()*1.65f-.8f;
                    var from=new Vector3(x,Ground(x,z)+1.6f,z);
                    if(!Surface(from,Vector3.up,out var roof) || roof.normal.y>-.55f ||
                       !Surface(from,Vector3.down,out var floor) || floor.normal.y<.8f || floor.distance>2.15f)continue;
                    float height=roof.point.y-floor.point.y;
                    if(height<4.15f)continue;
                    var at=transform.InverseTransformPoint(floor.point);
                    at.y=Max(at.y,Level(z));
                    FractureAt(transform.InverseTransformPoint(roof.point)+Vector3.up*.37f,at,false,Min(2.65f,height*.37f));
                    break;
                }
            }
            // An optional shelf over the descending bank, outside the main route.
            if(Layout==CavernType.Ravine){
                foreach(float z in new[]{18.7f,17.4f,20.2f,16.8f,21.4f}){
                    Vector3 edge=new(6.25f*Hand,Ground(6.25f*Hand,z)+.8f,z);
                    if(!Surface(edge,Vector3.down,out var bank) || bank.distance>1.2f)continue;
                    var p=transform.InverseTransformPoint(bank.point)+Vector3.up*.065f-Vector3.right*Hand*1.36f;
                    if(!Surface(p,Vector3.down,out var below) || below.distance<.82f)continue;
                    FractureAt(p,transform.InverseTransformPoint(below.point),true,0);
                    break;
                }
            }
        }

        void Start()
        {
            // Add temporary footing after the bake. Agents always use stable ground.
            foreach(var f in faults)if(f.shelf){
                f.footing=f.stone.gameObject.AddComponent<MeshCollider>();
                f.footing.sharedMesh=f.mesh;
            }
        }
        void ReleaseHazards(){
            foreach(var f in faults)Destroy(f.mesh);
        }

        float nextShelfProbe;
        bool HeavyOnShelf(Fracture f,Vector3 point)
        {
            if(Time.time<nextShelfProbe)return false;
            nextShelfProbe=Time.time+.16f;
            int n=Physics.OverlapSphereNonAlloc(point,2.5f,contacts,Actors,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var ogre=contacts[i].GetComponentInParent<OgreEncounter>();
                if(ogre && Physics.Raycast(ogre.transform.position+Vector3.up*.6f,Vector3.down,out var ground,
                    1.15f,1,QueryTriggerInteraction.Ignore) && ground.transform==f.stone)return true;
            }
            return false;
        }

        void TickHazards()
        {
            if(!explorer || !explorer.player || Hitstop.Paused || Time.deltaTime==0)return;
            var body=explorer.player;
            var player=transform.InverseTransformPoint(body.position);
            if(player.z<4 || player.z>38 || Abs(player.x)>17)return;
            if(!body.TryGetComponent<Health>(out var hp) || hp.IsDead)return;
            if(!hazardFX)hazardFX=explorer.GetComponentInChildren<DungeonEffects>();
            ChillWater();
            float now=Time.time;
            void Cue(string clip,Vector3 point,float volume,float pitch){
                OneShotAudioPool.Play(Resources.Load<AudioClip>(clip),point,volume,pitch,null,AudioSpatial.Default);
            }
            if(fungus){
                var source=fungus.bounds.center;
                float d=(source-body.position).sqrMagnitude;
                float age=now-puff;
                if(age>17 && d<2.45f*2.45f && !Physics.Linecast(source,body.position,1,QueryTriggerInteraction.Ignore)){
                    puff=now;
                    age=0;
                    exposed=burnt=false;
                    Cue("Burrow/EggStir",source,.49f,.77f);
                }
                if(!burnt && age<SporeWarning+CloudTime){
                    if(age>=SporeWarning && age-Time.deltaTime<SporeWarning)
                        Cue("StoneSpider/Silk",source,.43f,.68f);
                    if(age>SporeWarning+.38f && !exposed && d<2.08f*2.08f &&
                       !Physics.Linecast(source,body.position,1,QueryTriggerInteraction.Ignore)){
                        SpiderAffliction.For(hp).Poison(gameObject,spores:true);
                        exposed=true;
                    }
                }
            }
            foreach(var f in faults){
                if(f.spent)continue;
                Vector3 mark=f.shelf?f.origin:f.impact;
                var delta=player-mark;
                float d=delta.x*delta.x+delta.z*delta.z;
                Vector3 point=transform.TransformPoint(mark);
                if(f.started<0){
                    if(f.shelf){
                        if((!Physics.Raycast(body.position,Vector3.down,out var support,1.6f,1,QueryTriggerInteraction.Ignore)
                            || support.transform!=f.stone) && !HeavyOnShelf(f,point))continue;
                    }else if(d>2.8f || delta.y<0 || delta.y>2.4f)continue;
                    StartFall(f,point);
                }
                float t=now-f.started;
                float drop=Max(0,t-(f.shelf?1.32f:.87f));
                float fall=4.905f*drop*drop;
                if(drop==0){
                    if(!f.shelf)f.stone.localPosition=f.origin+Vector3.right*.035f*Sin(t*43);
                    continue;
                }
                if(f.footing && f.footing.enabled)f.footing.enabled=false;
                f.stone.localPosition=f.origin-Vector3.up*fall;
                if(f.shelf)f.stone.localRotation=Quaternion.Euler(0,0,Hand*drop*68);
                if(fall<f.travel)continue;
                f.spent=true;
                f.stone.gameObject.SetActive(false);
                var impact=transform.TransformPoint(f.impact);
                if(hazardFX)hazardFX.Scree(impact,true);
                Cue("Feedback/Collapse",impact,.64f,.82f);
                if(d<17 && body.TryGetComponent<CameraKick>(out var kick))
                    kick.Kick(new Vector3(.88f,.21f,-.36f),Vector3.down*.016f);
                if(!f.shelf)Pulse(impact,.965f,WeaponDefinition.Power.None,gameObject);
            }
        }

        internal static void HazardVisuals(DungeonEffects fx,float now)
        {
            foreach(var cave in rivers){
                if(!cave || !cave.shown || cave.hazardFX!=fx)continue;
                float age=now-cave.puff;
                if(cave.fungus && !cave.burnt && age<SporeWarning+CloudTime)
                    fx.BitterCloud(cave.fungus.bounds.center,age-SporeWarning,CloudTime);
                foreach(var f in cave.faults){
                    if(f.started<0 || f.spent)continue;
                    fx.FaultWarning(cave.transform.TransformPoint(f.shelf?f.origin:f.impact),now-f.started,f.shelf);
                }
            }
        }
    }
}
