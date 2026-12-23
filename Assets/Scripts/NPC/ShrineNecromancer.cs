using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    [DisallowMultipleComponent]
    public sealed class ShrineNecromancer : MonoBehaviour
    {
        public GameObject servant;
        internal static readonly List<ShrineNecromancer> Active = new();
        internal const float Radius = 1.16f;
        internal bool Raising { get; private set; }
        internal bool Casting { get; private set; }
        internal Vector3 Site { get; private set; }
        internal float Phase => (Time.time-start)/Duration;
        internal float Duration => Raising ? 1.6f : 1.23f;
        internal float Pose => Casting ? Mathf.SmoothStep(0,1,Phase*3) *
            Mathf.SmoothStep(1,0,(Phase-1)*Duration/.54f) : 0;
        internal Transform Palm { get; private set; }
        internal bool Drained { get; private set; }

        float start, ready;
        bool spent, resolved, recalled;
        internal bool Recalling { get; private set; }
        SkeletonBreakup corpse;
        Health hp, victim;
        NpcLocomotion body;
        NpcBrain brain;
        MeleeAttack melee;
        CreatureAudio sound;
        PlayerRoomTracker tracker;
        Light glow;
        Quaternion graveRotation;
        int walls;
        AudioSource chant;
        AudioClip recall, rejoin, conjure, hex, extract, fracture;

        void Awake()
        {
            hp=GetComponent<Health>();
            body=GetComponent<NpcLocomotion>();
            brain=GetComponent<NpcBrain>();
            melee=GetComponent<MeleeAttack>();
            sound=GetComponent<CreatureAudio>();
            tracker=GetComponentInParent<PlayerRoomTracker>();
            foreach(var t in GetComponent<SkeletonBreakup>().body.bones)
                if(t.name=="mixamorig:RightHand")Palm=t;
            walls=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            recall=Resources.Load<AudioClip>("DeathRites/Recall");
            rejoin=Resources.Load<AudioClip>("DeathRites/Rejoin");
            conjure=Resources.Load<AudioClip>("DeathRites/Conjure");
            hex=Resources.Load<AudioClip>("DeathRites/Hex");
            extract=Resources.Load<AudioClip>("DeathRites/Extract");
            fracture=Resources.Load<AudioClip>("DeathRites/Fracture");
        }

        void OnEnable(){hp.OnDamaged+=Interrupt;}
        void OnDisable(){hp.OnDamaged-=Interrupt;Finish();}
        void OnDestroy(){if(chant)AudioOcclusion.Unregister(chant);}
        void Interrupt(DamageInfo hit)
        {
            if(Casting && (!resolved || hp.Current<=0)){
                if(!resolved)Sound(fracture,Origin,.4f,1);
                Finish();
            }
            ready=Mathf.Max(ready,Time.time+1.65f);
        }

        void Finish()
        {
            Casting=false;
            if(chant)chant.Stop();
            if(corpse && corpse.Claim==this)corpse.Claim=null;
            corpse=null;
            Recalling=false;
            Active.Remove(this);
            if(glow)glow.enabled=false;
        }

        void Sound(AudioClip clip,Vector3 p,float level,float pitch)
        {
            if(clip)OneShotAudioPool.Play(clip,p,level,pitch,sound?sound.combatBus:null,AudioSpatial.Default);
        }

        Vector3 Origin => transform.position+Vector3.up*1.45f;
        bool Clear(Vector3 p)=>!Physics.Linecast(Origin,p,walls,QueryTriggerInteraction.Ignore);
        bool Vacant(Vector3 p)=>!Physics.CheckCapsule(p+Vector3.up*.42f,p+Vector3.up*1.65f,.38f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);

        bool RoomToRise(SkeletonBreakup source,Vector3 p,Quaternion turn)
        {
            foreach(var c in Physics.OverlapCapsule(p+Vector3.up*.42f,p+Vector3.up*1.65f,.38f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!c.transform.IsChildOf(source.transform) && !SkeletonAmbush.IgnoresSkeleton(c))return false;
            return SkeletonAmbush.ClearForRemains(p,turn,walls);
        }

        bool FindRemains(Vector3 feet,out Vector3 site)
        {
            site=default;
            if(recalled || !servant || !tracker)return false;
            float nearest=8*8;
            foreach(var bones in SkeletonBreakup.Fallen){
                if(!bones || bones.Claim || !bones.Pelvis || bones.SettledAt<=0 ||
                   Time.time<bones.SettledAt || bones.transform.parent!=transform.parent)continue;
                var pelvis=bones.Pelvis.position;
                float d=(pelvis-transform.position).sqrMagnitude;
                if(d>=nearest || Mathf.Abs(pelvis.y-transform.position.y)>1.5f ||
                   !NavMesh.SamplePosition(pelvis,out var hit,.85f,body.NavFilter) ||
                   NavMesh.Raycast(transform.position,hit.position,out _,body.NavFilter) ||
                   !Clear(hit.position+Vector3.up*.55f))continue;
                var toward=Vector3.ProjectOnPlane(feet-hit.position,Vector3.up);
                if(toward.sqrMagnitude<1.44f)continue;
                var turn=Quaternion.LookRotation(toward);
                if(!RoomToRise(bones,hit.position,turn)){
                    turn*=Quaternion.Euler(0,90,0);
                    if(!RoomToRise(bones,hit.position,turn))continue;
                }
                nearest=d;
                site=hit.position;
                graveRotation=turn;
                corpse=bones;
            }
            if(!corpse)return false;
            corpse.Claim=this;
            return true;
        }

        bool Grave(Vector3 feet,out Vector3 point)
        {
            point=default;
            if(spent || !servant || !tracker)return false;
            var from=transform.position;
            var dir=Vector3.ProjectOnPlane(feet-from,Vector3.up).normalized;
            for(int i=0;i<8;i++){
                Vector3 aim=from+Quaternion.Euler(0,(i%2==0?1:-1)*(32+i/2*25),0)*dir*2.3f;
                if(!NavMesh.SamplePosition(aim,out var hit,.55f,body.NavFilter) ||
                   NavMesh.Raycast(from,hit.position,out _,body.NavFilter) ||
                   (feet-hit.position).sqrMagnitude<4 || !Vacant(hit.position) ||
                   !Clear(hit.position+Vector3.up*.5f))continue;
                graveRotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(feet-hit.position,Vector3.up).normalized);
                if(Physics.CheckBox(hit.position+Vector3.up*.43f,new Vector3(.56f,.31f,1.04f),
                    graveRotation,walls,QueryTriggerInteraction.Ignore))continue;
                point=hit.position;
                return true;
            }
            return false;
        }

        internal bool TryCast(Transform target,float distance)
        {
            if(!isActiveAndEnabled || !Palm || !melee.CanAttack ||
               distance<2.6f || distance>10 || body.IsPlowed ||
               Vector3.Dot(transform.forward,(target.position-transform.position).normalized)<.76f ||
               !target.TryGetComponent(out Health prey) || prey.IsDead || !Clear(target.position))return false;
            var feet=LimestoneGrotto.Feet(target);
            if(Mathf.Abs(feet.y-transform.position.y)>1.3f)return false;
            // Keep a firing distance while recharging. Closing inside the
            // seal's minimum range forces the caster back into melee.
            if(Time.time<ready)return distance<6.5f && distance>3.15f;
            victim=prey;
            Recalling=FindRemains(feet,out var point);
            Raising=Recalling || Grave(feet,out point);
            if(!Raising){
                if(!Physics.Raycast(feet+Vector3.up*.35f,Vector3.down,out var floor,.85f,walls,QueryTriggerInteraction.Ignore)
                   || floor.normal.y<.8f)return false;
                point=floor.point;
            }
            Site=point;
            Casting=true;
            resolved=Drained=false;
            start=Time.time;
            Active.Add(this);
            if(!glow){
                var lamp=new GameObject("Death rite");
                lamp.transform.SetParent(transform,false);
                glow=lamp.AddComponent<Light>();
                glow.range=3.7f;
                glow.shadows=LightShadows.None;
            }
            glow.enabled=true;
            glow.color=Recalling?new Color(.49f,.24f,1):Raising?new Color(.12f,1,.64f):new Color(1,.09f,.26f);
            if(!chant){
                var voice=new GameObject("Incantation");
                voice.transform.SetParent(transform,false);
                voice.transform.localPosition=Vector3.up*1.45f;
                chant=voice.AddComponent<AudioSource>();
                chant.playOnAwake=false;
                AudioSpatial.Default.ApplyTo(chant);
                AudioBus.Assign(chant,sound?sound.combatBus:null);
                AudioOcclusion.Register(chant,.51f);
            }
            chant.clip=Recalling?recall:Raising?conjure:hex;
            chant.pitch=Recalling?1f:Raising?.98f:1.02f;
            if(chant.clip){
                AudioOcclusion.Manager.Begin(chant,Recalling?.68f:.51f,AudioOcclusion.Sample(Origin));
                chant.Play();
            }
            return true;
        }

        void Update()
        {
            if(!Casting)return;
            if(!brain.isActiveAndEnabled || hp.IsDead || !victim || victim.IsDead || body.IsPlowed || melee.Suppressed){
                Finish();
                ready=Time.time+2;
                return;
            }
            float phase=Phase;
            glow.transform.position=Site+Vector3.up*.61f;
            glow.intensity=(1.4f+phase*3.4f)*Pose;
            body.FaceTowards(Site);
            if(!resolved && phase>=1){
                resolved=true;
                ready=Time.time+(Raising?2.1f:4.5f);
                if(!Clear(Site+Vector3.up*.5f)){Finish();return;}
                Vector3 feet=LimestoneGrotto.Feet(victim.transform);
                if(Raising){
                    if((feet-Site).sqrMagnitude<1.4f){Finish();return;}
                    if(Recalling){
                        if(!corpse || corpse.Claim!=this || !corpse.Pelvis ||
                           (corpse.Pelvis.position-Site).sqrMagnitude>1.44f ||
                           !RoomToRise(corpse,Site,graveRotation)){Finish();return;}
                    }else if(!Vacant(Site)){Finish();return;}
                    var mob=Instantiate(servant,Site,graveRotation,transform.parent);
                    mob.name=Recalling?"Revenant":"Oathbound dead";
                    mob.GetComponent<SkeletonBreakup>().Conjured=true;
                    if(!SkeletonAmbush.Place(mob,tracker,SkeletonAmbush.Rest.Scattered,4,Recalling)){
                        mob.SetActive(false);
                        Destroy(mob);
                        Finish();
                        return;
                    }
                    var rising=mob.GetComponent<SkeletonAmbush>();
                    if(Recalling){
                        rising.Recall(corpse);
                        recalled=true;
                        corpse.gameObject.SetActive(false);
                        Destroy(corpse.gameObject);
                        Sound(rejoin,Site+Vector3.up*.35f,.58f,.95f);
                    }else spent=true;
                    rising.Wake();
                }else{
                    if((feet-Site).sqrMagnitude>Radius*Radius || !Clear(victim.transform.position)){
                        Sound(fracture,Site,.32f,.85f);
                        return;
                    }
                    float before=victim.Current;
                    victim.TakeDamage(new DamageInfo{amount=10,type=DamageType.Projectile,
                        instigator=gameObject,point=victim.transform.position,direction=(victim.transform.position-Origin).normalized});
                    float loss=before-victim.Current;
                    Drained=loss>0;
                    if(Drained)hp.Heal(loss*.7f);
                    Sound(Drained?extract:fracture,Site+Vector3.up*.8f,.43f,1);
                }
            }
            if(Time.time-start>Duration+.54f)Finish();
        }
    }
}

