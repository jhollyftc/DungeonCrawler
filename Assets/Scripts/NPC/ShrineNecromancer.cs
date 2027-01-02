using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    [DisallowMultipleComponent]
    public sealed class ShrineNecromancer : MonoBehaviour
    {
        public GameObject servant;
        internal static readonly List<ShrineNecromancer> Active = new();
        internal const float Touch = 1.52f;
        internal Power Element { get; private set; }
        internal float Area => Raising ? .87f : Element==Power.Storm ? .54f : Element==Power.Frost ? 1.64f : 1.16f;
        internal Vector3 LaneStart { get; private set; }
        Power nextAttack=Power.Storm;
        bool allowSummon;
        internal bool Raising { get; private set; }
        internal bool Casting { get; private set; }
        internal Vector3 Site { get; private set; }
        internal float Phase => (Time.time-start)/Duration;
        internal float Duration => Raising || Element==Power.Frost ? 1.92f : 1.76f;
        internal float After => Time.time-start-Duration;
        const float Recovery=.8f;
        internal float Pose => Casting ? Mathf.SmoothStep(0,1,Phase*3) *
            Mathf.SmoothStep(1,0,After/Recovery) : 0;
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
        Light glow, handLight;
        Quaternion graveRotation;
        int walls;
        AudioSource chant;
        AudioClip recall, rejoin, conjure, hex, extract, fracture, storm, rime, thunder, shatter, gravebreak, dissipate;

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
            recall=Resources.Load<AudioClip>("DeathRites/ChantWake");
            rejoin=Resources.Load<AudioClip>("DeathRites/Rejoin");
            conjure=Resources.Load<AudioClip>("DeathRites/ChantRaise");
            hex=Resources.Load<AudioClip>("DeathRites/ChantHunger");
            storm=Resources.Load<AudioClip>("DeathRites/ChantStorm");
            rime=Resources.Load<AudioClip>("DeathRites/ChantRime");
            thunder=Resources.Load<AudioClip>("DeathRites/Thunder");
            shatter=Resources.Load<AudioClip>("DeathRites/Shatter");
            extract=Resources.Load<AudioClip>("DeathRites/Extract");
            gravebreak=Resources.Load<AudioClip>("DeathRites/Gravebreak");
            dissipate=Resources.Load<AudioClip>("DeathRites/Dissipate");
            fracture=Resources.Load<AudioClip>("DeathRites/Fracture");
        }

        void OnEnable(){hp.OnDamaged+=Interrupt;}
        void OnDisable(){hp.OnDamaged-=Interrupt;Finish();}
        void OnDestroy(){if(chant)AudioOcclusion.Unregister(chant);}
        void Interrupt(DamageInfo hit)
        {
            if(Casting && (!resolved || hp.Current<=0)){
                if(!resolved)OneShotAudioPool.Play(fracture,Origin,.4f,1,sound?sound.combatBus:null,AudioSpatial.Default);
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
            if(handLight)handLight.enabled=false;
        }

        void Impact(AudioClip clip,float gain)
        {
            // The release must carry at least as far as the chant, including
            // when a dodge puts the impact several metres behind the listener.
            var spatial=AudioSpatial.Default;
            spatial.rolloff=AudioRolloffMode.Linear;
            spatial.minDistance=4.5f;
            spatial.maxDistance=20;
            spatial.spread=58;
            OneShotAudioPool.Play(clip,Site+Vector3.up*(Raising?.48f:.82f),gain,1,
                sound?sound.combatBus:null,spatial,AudioPriority.WorldImpact);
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

        internal bool CanEngage(Vector3 feet,float distance)
        {
            return distance<=12f && Mathf.Abs(feet.y-transform.position.y)<=(distance<=Touch?.85f:1.3f)
                && Clear(feet+Vector3.up);
        }

        internal void TryCast(Transform target,Vector3 feet)
        {
            if(!Palm || Casting || !melee.CanAttack || body.IsPlowed || Time.time<ready ||
               Vector3.Dot(transform.forward,Vector3.ProjectOnPlane(feet-transform.position,Vector3.up).normalized)<.76f ||
               !target.TryGetComponent(out Health prey) || prey.IsDead)return;

            // Leave each voice room to announce its attack in a group.
            foreach(var other in Active)
                if(other.victim==prey && Time.time-other.start<.78f)return;

            Vector3 point=default;
            Recalling=allowSummon && FindRemains(feet,out point);
            Raising=Recalling || (allowSummon && Grave(feet,out point));
            if(!Raising){
                if(!Physics.Raycast(feet+Vector3.up*.35f,Vector3.down,out var floor,1.65f,
                    walls,QueryTriggerInteraction.Ignore) || floor.normal.y<.65f)return;
                point=floor.point;
                // Aim the warning rune ahead of a moving target once. The rune
                // stays fixed for the full chant and cannot track a dodge.
                if(nextAttack!=Power.Storm && TryGetComponent<DepthCombat>(out var caster) &&
                    caster.rules.d>=9 && prey.TryGetComponent<CharacterController>(out var runner))
                {
                    var lead=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(runner.velocity,Vector3.up)*.19f,.65f*caster.rules.T);
                    if(Physics.Raycast(point+lead+Vector3.up*.4f,Vector3.down,out var predicted,.8f,walls,
                       QueryTriggerInteraction.Ignore) && predicted.normal.y>.7f && Clear(predicted.point+Vector3.up*.5f))
                        point=predicted.point;
                }
            }
            victim=prey;
            Element=Raising?Power.Bloom:nextAttack;
            LaneStart=transform.position;
            Site=point;
            Casting=true;
            resolved=Drained=false;
            start=Time.time;
            Active.Add(this);
            if(!glow){
                var lamp=new GameObject("Death rite");
                lamp.transform.SetParent(transform,false);
                glow=lamp.AddComponent<Light>();
                glow.range=5.2f;
                glow.shadows=LightShadows.None;
                var source=new GameObject("Invocation light");
                source.transform.SetParent(transform,false);
                handLight=source.AddComponent<Light>();
                handLight.shadows=LightShadows.None;
                handLight.range=3.65f;
            }
            glow.enabled=true;
            glow.color=Recalling?new Color(.49f,.24f,1):Raising?new Color(.12f,1,.64f):
                Element==Power.Storm?new Color(.64f,.28f,1):Element==Power.Frost?new Color(.12f,.73f,1):new Color(1,.09f,.26f);
            glow.transform.position=Site+Vector3.up*.61f;
            glow.intensity=0;
            handLight.enabled=true;
            handLight.intensity=0;
            handLight.color=Color.Lerp(glow.color,Color.white,.18f);
            if(!chant){
                var voice=new GameObject("Incantation");
                voice.transform.SetParent(transform,false);
                voice.transform.localPosition=Vector3.up*1.45f;
                chant=voice.AddComponent<AudioSource>();
                chant.playOnAwake=false;
                AudioSpatial.Default.ApplyTo(chant);
                chant.minDistance=3.5f;
                chant.maxDistance=20;
                chant.rolloffMode=AudioRolloffMode.Linear;
                chant.priority=AudioPriority.NearbyWarning;
                chant.dopplerLevel=0;
                AudioBus.Assign(chant,sound?sound.combatBus:null);
                AudioOcclusion.Register(chant,.8f);
            }
            chant.clip=Recalling?recall:Raising?conjure:Element==Power.Storm?storm:Element==Power.Frost?rime:hex;
            chant.pitch=Raising?.98f:1f;
            if(chant.clip){
                if(sound)sound.BeginChant(Duration);
                AmbientDirector.Telegraph(transform.position);
                AudioOcclusion.Manager.Begin(chant,.8f,AudioOcclusion.Sample(Origin));
                chant.Play();
            }
        }

        void ReleaseAttack(Vector3 feet)
        {
            bool bolt=Element==Power.Storm, ice=Element==Power.Frost;
            nextAttack=bolt?Power.Frost:ice?Power.Siphon:Power.Storm;
            var hit=Site;
            if(bolt){
                // The violet lane is fixed at the first syllable. Stepping
                // toward the caster stays in it, strafing leaves it.
                var span=Vector3.ProjectOnPlane(Site-LaneStart,Vector3.up);
                float u=Mathf.Clamp01(Vector3.Dot(feet-LaneStart,span)/Mathf.Max(.001f,span.sqrMagnitude));
                hit=Vector3.Lerp(LaneStart,Site,u);
            }
            var offset=feet-hit;
            if(Mathf.Abs(offset.y)<=1.3f && offset.x*offset.x+offset.z*offset.z<=Area*Area &&
               Clear(feet+Vector3.up) && (bolt || !Physics.Linecast(Site+Vector3.up*.5f,feet+Vector3.up,walls,QueryTriggerInteraction.Ignore))){
                float before=victim.Current;
                victim.TakeDamage(new DamageInfo{
                    amount=bolt?15:ice?12:10,element=Element,spell=true,type=DamageType.Projectile,
                    affliction=Element==Power.Siphon?Affliction.Curse:Affliction.None,
                    impulse=bolt?2:ice?3.2f:0,poiseDamage=bolt?16:ice?10:0,
                    instigator=gameObject,point=feet+Vector3.up,direction=(feet+Vector3.up-Origin).normalized});
                float loss=before-victim.Current;
                Drained=Element==Power.Siphon && loss>0;
                if(Drained)hp.Heal(loss*.7f);
            }
            Impact(bolt?thunder:ice?shatter:Drained?extract:dissipate,bolt||ice||Drained?.86f:.73f);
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
            float flash=Mathf.Exp(-Mathf.Max(0,After)*9f);
            // A second light pulse follows the physical event in each recording.
            float second=Recalling?.36f:Raising?.14f:Element==Power.Frost?.28f:Element==Power.Storm?.16f:.59f;
            float echo=Mathf.Exp(-Mathf.Abs(After-second)*23);
            glow.intensity=(phase<1?2+phase*4:3+39*flash+16*echo)*Pose;
            glow.transform.position=Site+Vector3.up*(.61f+(phase<1?0:Mathf.Sin(Mathf.PI*Mathf.Clamp01(After/Recovery))*(Raising?.76f:.34f)));
            handLight.transform.position=Origin+transform.forward*.82f+transform.right*.28f;
            handLight.intensity=(phase<1?4+phase*6+Mathf.Sin(phase*29):3+12*flash+(Drained?17*echo:0))*Pose;
            body.FaceTowards(Site);
            if(!resolved && phase>=1){
                resolved=true;
                ready=Time.time+(Raising?1.9f:1.55f);
                allowSummon=!Raising;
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
                    }else spent=true;
                    Impact(Recalling?rejoin:gravebreak,.85f);
                    rising.Wake();
                }else ReleaseAttack(feet);
            }
            if(After>Recovery)Finish();
        }
    }
}

