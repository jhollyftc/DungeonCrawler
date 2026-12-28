using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    // Fuse, short flash and lingering fire share one clock. The effect lives
    // beside the prop so fracture can retire it without cutting the fire short.
    public sealed class HazardFire : MonoBehaviour
    {
        internal static event System.Action<Vector3> Detonated;
        enum Phase { Fuse, Blast, Wood }
        Phase phase;
        PowderBarrel powder;
        Collider fuel;
        Health wood;
        SurfaceLibrary library;
        float began, duration, nextTick;
        int hops;
        Light glow;
        AudioSource hiss;
        float floorOffset;
        HeldTorchFire flame;
        static readonly Collider[] nearby = new Collider[128];
        static readonly RaycastHit[] blockers = new RaycastHit[32];
        readonly HashSet<Health> reached = new();
        const int Cover = (1<<0)|(1<<7)|(1<<10);
        const int Targets = (1<<6)|(1<<8)|(1<<10)|(1<<0);

        internal static HazardFire LightFuse(PowderBarrel barrel,Collider shell,float delay)
        {
            var fire=Create(shell,Phase.Fuse,delay);
            fire.powder=barrel;
            fire.FollowingSound("Fuse",.39f);
            return fire;
        }

        static HazardFire Create(Collider hull,Phase kind,float seconds)
        {
            var prop=hull.GetComponentInParent<DestructibleProp>();
            var root=new GameObject("Burning "+prop.name);
            root.transform.SetParent(prop.transform.parent,true);
            root.transform.position=hull.bounds.center;
            var fire=root.AddComponent<HazardFire>();
            fire.fuel=hull;
            fire.phase=kind;
            fire.library=prop.surfaceLibrary;
            fire.began=Time.time;
            fire.duration=seconds;
            fire.nextTick=Time.time+.75f;
            var plume=new GameObject("Flame");
            plume.SetActive(false);
            plume.transform.SetParent(root.transform,false);
            fire.flame=plume.AddComponent<HeldTorchFire>();
            fire.flame.worldFire=true;
            fire.flame.fire=Resources.Load<Material>("CombatProps/WorldFire");
            fire.flame.sparksPerSecond=27;
            plume.SetActive(true);
            fire.glow=root.AddComponent<Light>();
            PlayerExposure.Register(fire.glow);
            fire.glow.color=new Color(1,.34f,.074f);
            fire.glow.shadows=LightShadows.None;
            return fire;
        }

        void FollowingSound(string clip,float level)
        {
            if(!library) return;
            hiss=gameObject.AddComponent<AudioSource>();
            hiss.clip=Resources.Load<AudioClip>("CombatProps/"+clip);
            library.impactSpatial.ApplyTo(hiss);
            hiss.outputAudioMixerGroup=library.impactMixerGroup;
            hiss.volume=level;
            hiss.Play();
        }

        void Update()
        {
            float age=Time.time-began;
            if (phase!=Phase.Blast)
            {
                if (!fuel || !fuel.enabled || !fuel.gameObject.activeInHierarchy)
                {
                    Destroy(gameObject);
                    return;
                }
                transform.position=fuel.bounds.center;
            }
            if (phase==Phase.Fuse && age>=duration)
            {
                phase=Phase.Blast;
                began=Time.time;
                age=0;
                duration=4.25f;
                nextTick=Time.time+.9f;
                hops=2;
                powder.Burst();
                LimestoneGrotto.Tremor(transform.position,5f);
                LimestoneGrotto.Element(WeaponDefinition.Power.Flame,transform.position,transform.position,gameObject);
                AmbientDirector.Heavy(transform.position);
                Detonated?.Invoke(transform.position);
                if (hiss) hiss.Stop();
                if (library) OneShotAudioPool.Play(Resources.Load<AudioClip>("CombatProps/Blast"),
                    transform.position,.76f,1,library.impactMixerGroup,library.impactSpatial);
                // A thrown barrel can burst above a pit. Only leave a pool
                // of burning fuel when there is a floor just below the blast.
                if (Physics.Raycast(transform.position,Vector3.down,out var ground,1.4f,1,QueryTriggerInteraction.Ignore))
                    floorOffset=.13f-ground.distance;
                else duration=.84f;
                NoiseBus.Emit(transform.position,1,transform,Faction.Neutral);
                AffectArea(true);
                DebrisCleanup.Scatter(transform.position,Vector3.zero,10);
                HazardSmoke.Burst(transform);
            }
            if (age>=duration) { Destroy(gameObject); return; }
            if (phase!=Phase.Fuse && Time.time>=nextTick)
            {
                nextTick=Time.time+.85f;
                AffectArea(false);
                if (phase==Phase.Wood && wood && !wood.IsDead)
                    Damage(wood,transform.position,Vector3.zero,9,0);
            }

            float fade=Mathf.Clamp01((duration-age)*1.4f);
            float flash=phase==Phase.Blast ? Mathf.Exp(-age*5) : 0;
            float flicker=.86f+.14f*Mathf.Sin(34*age);
            bool fuse=phase==Phase.Fuse;
            float size=fuse ? .18f+.21f*age/duration : fade;
            float y=fuse ? fuel.bounds.extents.y : phase==Phase.Wood ? fuel.bounds.extents.y*.68f :
                Mathf.Lerp(floorOffset,.2f,flash);
            flame.transform.position=transform.position+Vector3.up*y;
            flame.height=size*.83f+flash*.79f;
            flame.radius=.35f*size+flash*.56f;
            if(phase==Phase.Blast)
                glow.color=Color.Lerp(new Color(1,.32f,.045f),new Color(1,.76f,.43f),flash);
            glow.range=fuse ? 2.2f : 3.2f+flash*3;
            glow.intensity=flicker*(fuse ? 1+size*8 : 5*fade+flash*145);
        }

        void AffectArea(bool blast)
        {
            Vector3 center=transform.position;
            if (!blast && phase==Phase.Blast) center.y+=floorOffset;
            float radius=blast ? 3.65f : phase==Phase.Blast ? 1.43f : 1.06f;
            reached.Clear();
            int count=Physics.OverlapSphereNonAlloc(center,radius,nearby,Targets,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var c=nearby[i];
                if (!c || !c.enabled) continue;
                var hp=c.GetComponentInParent<Health>();
                if (!hp || hp==wood || hp.IsDead || reached.Contains(hp)) continue;
                bool prop=hp.TryGetComponent<DestructibleProp>(out var item);
                if (prop && (!item.isActiveAndEnabled || (!blast && Surface.Of(hp.transform)!=SurfaceType.Wood))) continue;
                if (!prop && !hp.GetComponent<NpcBrain>() && !hp.GetComponent<FirstPersonController>() && !hp.TryGetComponent<DungeonRat>(out _)) continue;
                Vector3 point=c.ClosestPoint(center);
                float d=Vector3.Distance(center,point);
                if (d>=radius || Obstructed(c.bounds.center,hp)) continue;
                reached.Add(hp);
                float power=1-d/radius;
                Vector3 direction=(c.bounds.center-center).normalized;
                if (prop)
                {
                    if (hp.TryGetComponent<PowderBarrel>(out var barrel))
                    {
                        barrel.Ignite(true);
                        continue;
                    }
                    if (blast) Damage(hp,point,direction,5+28*power,4*power);
                    if (hp.IsDead || hops<=0 || d>2.3f || hp.NextBurnTime>Time.time || Surface.Of(hp.transform)!=SurfaceType.Wood) continue;
                    var burning=Create(c,Phase.Wood,4.8f);
                    burning.wood=hp;
                    burning.hops=hops-1;
                    hp.NextBurnTime=Time.time+5;
                    burning.FollowingSound("Crackle",.19f);
                }
                else if(blast || hp.NextBurnTime<=Time.time)
                {
                    hp.NextBurnTime=Time.time+.8f;
                    bool player=hp.GetComponent<FirstPersonController>();
                    Damage(hp,point,direction,blast ? Mathf.Lerp(3,player ? 36 : 58,power) : 5,blast ? power*6 : 0);
                }
            }
        }

        bool Obstructed(Vector3 point,Health victim)
        {
            Vector3 delta=point-transform.position;
            int n=Physics.RaycastNonAlloc(transform.position,delta.normalized,blockers,delta.magnitude,Cover,QueryTriggerInteraction.Ignore);
            for(int j=0;j<n;j++)
            {
                var hit=blockers[j].collider;
                if (hit==fuel || hit.transform.IsChildOf(victim.transform) ||
                    (wood && hit.transform.IsChildOf(wood.transform))) continue;
                if (!hit.GetComponentInParent<DestructibleProp>()) return true;
            }
            return n==blockers.Length;
        }

        void Damage(Health hp,Vector3 point,Vector3 dir,float amount,float force)
        {
            hp.TakeDamage(new DamageInfo {type=DamageType.Environment,element=WeaponDefinition.Power.Flame,point=point,direction=dir,
                amount=amount,instigator=gameObject,impulse=force,poiseDamage=force*5});
        }
    }
}
