using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        const float IceRadius=3.15f, ShockRadius=5f;
        Vector4 ice, olderIce;
        float thawCheck;
        bool burnt;
        readonly Collider[] contacts=new Collider[64];
        readonly HashSet<Health> touched=new();
        const int Actors=(1<<6)|(1<<8); // NPC and Player
        const int Solid=1|(1<<7)|(1<<10)|(1<<11); // Stone, doors, props and breakables

        bool Wet(Vector3 local)
        {
            float depth=Level(local.z)-local.y;
            return depth>=-.055f && depth<=.65f && Bank(local.x*Hand,local.z)>=0;
        }

        static bool WithinIce(Vector4 patch,Vector3 p)
        {
            if(patch.w<=0 || patch.z<=Time.time)return false;
            float x=p.x-patch.x,z=p.z-patch.y;
            return x*x+z*z<IceRadius*IceRadius;
        }

        bool Frozen(Vector3 p)=>WithinIce(ice,p)||WithinIce(olderIce,p);

        // The stream is a visual mesh. Stop a staff ray on its surface before
        // the solid bed, but never reach past a wall or a direct creature hit.
        internal static bool RiverHit(Power power,Vector3 origin,Vector3 end,out Vector3 hit)
        {
            hit=end;
            if(power is not (Power.Frost or Power.Storm or Power.Flame))return false;
            foreach(var c in rivers){
                if(!c || !c.isActiveAndEnabled || !c.shown)continue;
                var a=c.transform.InverseTransformPoint(origin);
                if(Abs(a.x)>30 || a.z< -6 || a.z>48)continue;
                var b=c.transform.InverseTransformPoint(end);
                int n=Max(1,CeilToInt((b-a).magnitude*5));
                float prev=a.y-Level(a.z);
                for(int j=1;j<=n;j++){
                    var p=Vector3.Lerp(a,b,j/(float)n);
                    float gap=p.y-Level(p.z);
                    if(prev>0 && gap<=0){
                        p=Vector3.Lerp(a,b,(j-1+prev/(prev-gap))/n);
                        if(c.Wet(p)){
                            hit=c.transform.TransformPoint(p);
                            return true;
                        }
                    }
                    prev=gap;
                }
            }
            return false;
        }

        internal static bool Element(Power power,Vector3 start,Vector3 end,GameObject source,Health direct=null)
        {
            if(power is not (Power.Frost or Power.Flame or Power.Storm))return false;
            foreach(var c in rivers){
                if(!c || !c.isActiveAndEnabled || !c.river || !c.shown)continue;
                if(power==Power.Flame)c.IgniteCloud(start,end,source);
                // Keep the flame path to the actual contact for cloud ignition,
                // then transfer heat to the water under a struck creature.
                var p=c.transform.InverseTransformPoint(direct?Feet(direct.transform):end);
                if(!c.Wet(p))continue;
                p.y=Level(p.z);
                var point=c.transform.TransformPoint(p);
                c.Ring(p);
                if(power==Power.Frost){
                    if(!WithinIce(c.ice,p))c.olderIce=c.ice;
                    c.ice=new Vector4(p.x,p.z,Time.time+6,1);
                    c.thawCheck=0;
                }else if(power==Power.Flame){
                    if(WithinIce(c.ice,p))c.ice=default;
                    if(WithinIce(c.olderIce,p))c.olderIce=default;
                }else if(!c.Frozen(p)){
                    c.river.SetVector("_Surge",new Vector4(p.x,p.z,Time.time,ShockRadius));
                    c.Pulse(point,ShockRadius,Power.Storm,source,direct);
                }
                c.river.SetVector("_IceA",c.ice);
                c.river.SetVector("_IceB",c.olderIce);
                return true;
            }
            return false;
        }

        void IgniteCloud(Vector3 start,Vector3 end,GameObject source)
        {
            float age=Time.time-puff;
            if(!fungus || burnt || age<SporeWarning || age>SporeWarning+CloudTime)return;
            var center=fungus.bounds.center+Vector3.up*.48f;
            var line=end-start;
            var nearest=start+line*Clamp01(Vector3.Dot(center-start,line)/Max(.001f,line.sqrMagnitude));
            if((center-nearest).sqrMagnitude>3.24f || Physics.Linecast(nearest,center,Solid,QueryTriggerInteraction.Ignore))return;
            burnt=true;
            if(hazardFX)hazardFX.SporeFlash(center);
            AmbientDirector.Heavy(center);
            OneShotAudioPool.Play(Resources.Load<AudioClip>("CombatProps/Blast"),center,.52f,1.18f,null,AudioSpatial.Default);
            Pulse(center,3.35f,Power.Flame,source);
        }

        // A rock barrier, a dry strip or frozen water breaks the circuit.
        bool Conducts(Vector3 center,Vector3 feet,bool shock)
        {
            var a=transform.InverseTransformPoint(center);
            var b=transform.InverseTransformPoint(feet);
            if(!Wet(b) || (shock && Frozen(b)))return false;
            for(int j=1;j<12;j++){
                var q=Vector3.Lerp(a,b,j/12f);
                if(Bank(q.x*Hand,q.z)<0 || (shock && Frozen(q)))return false;
                var top=transform.TransformPoint(new Vector3(q.x,Level(q.z)-.018f,q.z));
                if(Physics.CheckSphere(top,.018f,Solid,QueryTriggerInteraction.Ignore))return false;
            }
            return true;
        }

        void Pulse(Vector3 center,float radius,Power kind,GameObject source,Health direct=null)
        {
            bool stone=kind==Power.None;
            int count=Physics.OverlapSphereNonAlloc(center,radius+1,contacts,Actors,QueryTriggerInteraction.Ignore);
            touched.Clear();
            for(int i=0;i<count;i++){
                var hp=contacts[i].GetComponentInParent<Health>();
                if(!hp || hp==direct || hp.IsDead || !touched.Add(hp))continue;
                bool hero=explorer && explorer.player==hp.transform;
                if(!hero && !hp.TryGetComponent<NpcBrain>(out _) && !hp.TryGetComponent<DungeonRat>(out _) && !hp.TryGetComponent<StoneToad>(out _) &&
                    !hp.TryGetComponent<ChestMimic>(out _) && !hp.TryGetComponent<ShadowSpirit>(out _))continue;
                var feet=Feet(hp.transform);
                var point=hp.TryGetComponent<Collider>(out var col)?col.bounds.center:feet+Vector3.up*.4f;
                var delta=feet-center;
                if(stone){
                    if(delta.y<-.65f || delta.y>1.75f || delta.x*delta.x+delta.z*delta.z>radius*radius)continue;
                }else if(kind==Power.Flame){
                    if((point-center).sqrMagnitude>radius*radius || Physics.Linecast(center,point,Solid,QueryTriggerInteraction.Ignore))continue;
                }else{
                    if(delta.sqrMagnitude>radius*radius || !Conducts(center,feet,kind==Power.Storm))continue;
                    if(kind==Power.Frost){
                        if(!hero)CreatureElements.Apply(hp,kind,WeaponDefinition.Edge.Rime,feet,gameObject,false,5);
                        continue;
                    }
                    if(hazardFX)hazardFX.WaterArc(center,point);
                }
                float damage=stone?(hero?14:26):kind==Power.Flame?(hero?10:19):(hero?6:11);
                hp.TakeDamage(new DamageInfo{amount=damage,element=kind,point=point,
                    direction=stone?Vector3.down:(point-center).normalized,poiseDamage=stone?35:14,
                    impulse=stone?1.25f:kind==Power.Flame?3:0,type=DamageType.Environment,instigator=source});
                if(!hero && hp.LastDamage>0 && !stone)
                    CreatureElements.Apply(hp,kind,WeaponDefinition.Edge.None,point,source,false,hp.LastDamage,kind==Power.Flame?3:0);
            }
        }

        void ChillWater()
        {
            if(Time.time<thawCheck)return;
            thawCheck=Time.time+.5f;
            void Chill(Vector4 patch){
                if(patch.w>0 && patch.z>Time.time)
                    Pulse(transform.TransformPoint(patch.x,Level(patch.y),patch.y),IceRadius,Power.Frost,gameObject);
            }
            Chill(ice);
            Chill(olderIce);
        }

        internal static void Tremor(Vector3 center,float range)
        {
            foreach(var c in rivers){
                if(!c || !c.isActiveAndEnabled || !c.shown)continue;
                Fracture nearest=null;
                float best=range*range;
                foreach(var f in c.faults){
                    if(f.started>=0 || f.spent)continue;
                    var site=c.transform.TransformPoint(f.shelf?f.origin:f.impact);
                    float d=(center-site).sqrMagnitude;
                    if(d>best || Physics.Linecast(center+Vector3.up,site+Vector3.up,Solid,QueryTriggerInteraction.Ignore))continue;
                    if(f.shelf){
                        if(d<Min(9,range*range))c.StartFall(f,site);
                    }else{best=d;nearest=f;}
                }
                if(nearest!=null)c.StartFall(nearest,c.transform.TransformPoint(nearest.impact));
            }
        }

        void StartFall(Fracture f,Vector3 point)
        {
            f.started=Time.time;
            OneShotAudioPool.Play(Resources.Load<AudioClip>("Feedback/Collapse"),point,.46f,1.19f,null,AudioSpatial.Default);
            if(hazardFX)hazardFX.Scree(point,false);
        }
    }
}
