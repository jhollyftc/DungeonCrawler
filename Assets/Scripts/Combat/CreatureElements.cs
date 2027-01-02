using System.Collections.Generic;
using UnityEngine;
using Power = DungeonGen.WeaponDefinition.Power;
using Edge = DungeonGen.WeaponDefinition.Edge;

namespace DungeonGen
{
    // One owner per living target. Timers, damage and visible coverage use scaled game time.
    [DisallowMultipleComponent]
    public sealed class CreatureElements : MonoBehaviour
    {
        internal static readonly List<CreatureElements> Active = new();
        static readonly int Coat=Shader.PropertyToID("_Affliction");
        MaterialPropertyBlock block;
        Health health;
        NpcLocomotion motor;
        DungeonRat rat;
        StoneToad toad;
        ChestMimic mimic;
        Collider body;
        SkinnedMeshRenderer[] skins;
        readonly Transform[] anchors=new Transform[9];
        Vector3 contact;
        float frostUntil,shockUntil,rootUntil,drainUntil;
        float frostPower,shockPower;
        internal bool Gel {get;private set;}
        internal float Size {get;private set;}
        internal Vector4 Coating {get;private set;}
        internal float Roots {get;private set;}
        internal float Drain {get;private set;}
        internal Edge PoisonKind {get;private set;}

        // Three instalments per hit. Subsequent hits add only their own damage
        // to future pulses and never reset a pending pulse or duplicate a timer.
        struct Dose
        {
            float first,second,third,next,lastPulse;
            GameObject source;
            public void Add(float amount, GameObject attacker)
            {
                if(amount<=0) return;
                source=attacker;
                if(first<=0) next=Time.time+.62f;
                first+=amount/3;
                second+=amount/3;
                third+=amount-2*(amount/3);
            }
            public float Advance(Health hp,Vector3 point)
            {
                while(first>0 && Time.time>=next && !hp.IsDead)
                {
                    var amount=first;
                    first=second; second=third; third=0;
                    next+=.62f;
                    hp.TakePeriodicDamage(new DamageInfo{amount=amount,point=point,direction=Vector3.down,
                        instigator=source,type=DamageType.Environment});
                    if(hp.LastDamage>0) lastPulse=Time.time;
                }
                var pulse=lastPulse>0?Mathf.Clamp01(1-(Time.time-lastPulse)/.21f):0;
                return Mathf.Min(1,(first>0?.39f+.22f*Mathf.Min(2,first):0)+pulse*.45f);
            }
        }
        Dose burn,poison;

        internal static void Apply(Health victim,Power power,Edge edge,Vector3 point,GameObject source,
                                   bool heavy,float damage,float delayed=0,bool drain=false)
        {
            if (!victim || victim.IsDead || !victim.isActiveAndEnabled || damage<=0) return;
            if (power is not (Power.Flame or Power.Frost or Power.Storm or Power.Bloom or Power.Siphon)) return;
            if (power==Power.Siphon && !drain) return;
            if (!victim.TryGetComponent<CreatureElements>(out var state))
                state=victim.gameObject.AddComponent<CreatureElements>();
            state.enabled=true;
            float durationFactor=victim.TryGetComponent<DepthCombat>(out var level)?1-.22f*level.rules.T:1;
            float now=Time.time;
            state.contact=victim.transform.InverseTransformPoint(point);
            float force=Mathf.Clamp01(.35f+damage/24f);
            switch(power)
            {
                case Power.Flame: state.burn.Add(delayed,source);break;
                case Power.Frost:
                    state.frostUntil=Mathf.Max(state.frostUntil,now+(heavy?3.2f:1.55f)*durationFactor);
                    state.frostPower=Mathf.Max(state.Coating.y,force);
                    break;
                case Power.Storm:
                    state.shockUntil=Mathf.Max(state.shockUntil,now+(heavy?1.4f:.9f)*durationFactor);
                    state.shockPower=Mathf.Max(state.Coating.z,force);
                    break;
                case Power.Bloom:
                    if(edge==Edge.Thorn) state.rootUntil=now+1.6f*durationFactor;
                    if(delayed>0)
                    {
                        state.PoisonKind=edge;
                        state.poison.Add(delayed,source);
                    }
                    break;
            }
            if(drain) state.drainUntil=now+.75f;
            state.Slow(now);
        }

        void Awake()
        {
            block=new MaterialPropertyBlock();
            health=GetComponent<Health>();
            motor=GetComponent<NpcLocomotion>();
            rat=GetComponent<DungeonRat>();
            toad=GetComponent<StoneToad>();
            mimic=GetComponent<ChestMimic>();
            body=GetComponent<Collider>();
            Gel=TryGetComponent<SlimeCombat>(out _);
            skins=GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bounds=body?body.bounds:new Bounds(transform.position,Vector3.one);
            Size=Mathf.Clamp(bounds.size.y,.45f,3.4f);
            if(Gel) Size=.45f*transform.lossyScale.y;
            // Cache the nearest joints once. No per-frame skin baking.
            var best=new float[anchors.Length];
            for(int i=0;i<best.Length;i++) best[i]=float.PositiveInfinity;
            foreach(var skin in skins)
            {
                if(!skin.enabled || !skin.sharedMesh)continue;
                foreach(var bone in skin.bones)
                {
                    if(!bone || bone==transform)continue;
                    for(int i=0;i<anchors.Length;i++)
                    {
                        float distance=(bone.position-Fallback(i)).sqrMagnitude;
                        if(distance>=best[i])continue;
                        best[i]=distance;
                        anchors[i]=bone;
                    }
                }
            }
        }

        Vector3 Fallback(int i)
        {
            Vector3 center=body?body.bounds.center:transform.position+Vector3.up*Size*.5f;
            if(Gel)center=transform.position+Vector3.up*Size*.5f;
            float side=(i%3-1)*.16f, height=(i/3-1)*.25f;
            return center+(transform.right*side+Vector3.up*height)*Size;
        }

        internal Vector3 Site(int i)=>anchors[i] && !Gel?anchors[i].position:Fallback(i);

        void OnEnable()
        {
            Active.Add(this);
            health.OnDied+=Died;
        }
        void Died(DamageInfo _) => enabled=false;

        void Slow(float now)
        {
            // Use the strongest slow only. Shoves, knockback and gravity stay physical.
            float factor=now<frostUntil?.46f:now<rootUntil?.60f:now<shockUntil?.7f:1;
            if(motor) motor.ElementSpeed=factor;
            if(rat) rat.ElementSpeed=factor;
            if(toad) toad.ElementSpeed=factor;
            if(mimic) mimic.ElementSpeed=factor;
        }

        void Update()
        {
            float now=Time.time;
            var point=transform.TransformPoint(contact);
            float fire=burn.Advance(health,point);
            if(!isActiveAndEnabled)return;
            float toxin=poison.Advance(health,point);
            if(!isActiveAndEnabled)return;
            Slow(now);
            Roots=Mathf.Clamp01((rootUntil-now)*3);
            Drain=Mathf.Clamp01((drainUntil-now)/.75f);
            Coating=new Vector4(fire,frostPower*Mathf.Clamp01((frostUntil-now)*2.5f),
                shockPower*Mathf.Clamp01((shockUntil-now)*4),toxin);
            if(Coating.sqrMagnitude==0 && Drain<=0 && Roots<=0){enabled=false;return;}
            Paint(Coating);
        }

        void Paint(Vector4 value)
        {
            foreach(var skin in skins)
            {
                if(!skin) continue;
                // The rat already uses an indexed override for its fur.
                if(rat)skin.GetPropertyBlock(block,0);
                else skin.GetPropertyBlock(block);
                block.SetVector(Coat,value);
                if(rat)skin.SetPropertyBlock(block,0);
                else skin.SetPropertyBlock(block);
            }
        }

        void OnDisable()
        {
            health.OnDied-=Died;
            Active.Remove(this);
            burn=poison=default;
            frostUntil=rootUntil=shockUntil=drainUntil=0;
            Roots=Drain=0;
            Coating=Vector4.zero;
            Slow(Time.time);
            Paint(Coating);
        }
    }
}
