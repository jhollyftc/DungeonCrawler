using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed class AshElemental : MonoBehaviour
    {
        enum Attack { None, Hurl, Rake }
        const float Cast=.91f, Draw=.62f, Sweep=.34f, Radius=.16f;
        const float Range=2.16f;
        static readonly int solid=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
        static readonly int obstacles=solid | LayerMask.GetMask("Player");
        PlayerRoomTracker tracker;
        Health life;
        DungeonEffects effects;
        Transform halo;
        AshPose pose;
        AudioClip send, slash, impact;
        Vector3 velocity,aim,escape;
        float escapeUntil;
        Bounds territory;
        Attack attack;
        float start,ready,phase,switchAt,orbit=1,travel,flight;
        float flinch=-1;
        bool released,spent;
        int side;
        internal Vector3 Ball { get; private set; }
        internal Vector3 Bearing { get; private set; }
        internal bool Flying => flight>0;
        internal float Charge { get; private set; }
        internal Vector3 Palm => pose.Hand(side);
        internal float Arc { get; private set; } = -1;
        internal float HandSign => side==0?1:-1;
        Vector3 Chest => transform.position+Vector3.up*1.51f;
        float Windup => attack==Attack.Rake?Draw:Cast;

        internal static bool Stock(Transform root,PlayerRoomTracker tracker,List<Vector3> cells,int depth)
        {
            Vector3 mid=Vector3.zero;
            foreach(var v in cells)mid+=v;
            mid/=cells.Count;
            var candidates=new List<Vector3>(cells);
            candidates.Sort((a,b)=>(a-mid).sqrMagnitude.CompareTo((b-mid).sqrMagnitude));
            foreach(var p in candidates)
            {
                if(!NavMesh.SamplePosition(p,out var hit,.65f,NavMesh.AllAreas))continue;
                Vector3 anchor=hit.position;
                if(Physics.CheckCapsule(anchor+Vector3.up*.55f,anchor+Vector3.up*1.8f,.5f,solid,QueryTriggerInteraction.Ignore))continue;
                var go=new GameObject("Ash elemental"){layer=LayerMask.NameToLayer("NPC")};
                go.SetActive(false);
                go.transform.SetParent(root,false);
                go.transform.position=anchor;
                go.AddComponent<FactionMember>().faction=Faction.Dungeon;
                var body=go.AddComponent<CapsuleCollider>();
                body.center=Vector3.up*1.28f;body.radius=.38f;body.height=1.96f;
                var spirit=go.AddComponent<AshElemental>();
                spirit.life=go.AddComponent<Health>();
                spirit.life.max=28+depth*2;
                spirit.life.debugDamage=false;
                spirit.tracker=tracker;
                spirit.phase=anchor.x+anchor.z;
                spirit.territory=new Bounds(anchor,Vector3.zero);
                foreach(var tile in cells)spirit.territory.Encapsulate(tile);
                spirit.territory.Expand(new Vector3(2,1.8f,2));
                go.SetActive(true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(DepthReviewProbe.Active)Debug.Log("Regional residents Embers: Ash elemental");
#endif
                return true;
            }
            return false;
        }

        void Start()
        {
            halo=new GameObject("Living flame").transform;
            halo.SetParent(transform,false);
            pose=new AshPose(halo);
            pose.Animate(phase,Vector3.zero,side,false,0,0,0);
            effects=GetComponentInParent<DungeonVisualizer>()?.GetComponentInChildren<DungeonEffects>();
            if(effects)effects.elementals.Add(this);
            send=Resources.Load<AudioClip>("Feedback/Flame");
            slash=Resources.Load<AudioClip>("Feedback/Edges/EmberSwing");
            impact=Resources.Load<AudioClip>("Feedback/Edges/EmberHit");
            life.OnDamaged+=Stagger;
            life.OnDied+=Extinguish;
            ready=Time.time+2;
        }

        void OnDestroy()
        {
            if(effects)effects.elementals.Remove(this);
        }

        static void Sound(AudioClip clip,Vector3 at,float gain,float pitch) =>
            OneShotAudioPool.Play(clip,at,gain,pitch,null,AudioSpatial.Default);

        void Stagger(DamageInfo hit)
        {
            if(effects)effects.EmberBurst(hit.point);
            if(attack!=Attack.None && !released && (hit.poiseDamage>=10 || hit.element==WeaponDefinition.Power.Frost))
            {
                ResetAttack();
                flinch=Time.time;
                ready=Time.time+2;
                Sound(impact,Chest,.49f,.79f);
            }
        }

        void Extinguish(DamageInfo hit)
        {
            GetComponent<Collider>().enabled=false;
            halo.gameObject.SetActive(false);
            if(effects)
            {
                effects.EmberBurst(Chest,true);
                effects.EmberBurst(pose.Hand(0));
                effects.EmberBurst(pose.Hand(1));
            }
            Sound(impact,Chest,.83f,.66f);
            enabled=false;
        }

        void ResetAttack()
        {
            attack=Attack.None;
            Charge=0;
            Arc=-1;
        }

        void Update()
        {
            if(life.IsDead){Extinguish(default);return;}
            if(Flying)Advance(Time.deltaTime);
            if(!tracker || !tracker.player)return;
            var player=CoopSession.Closest(transform.position,tracker.player);
            var feet=LimestoneGrotto.Feet(player);
            var delta=feet-transform.position;
            bool near=delta.sqrMagnitude<21*21;
            if(halo.gameObject.activeSelf!=near)halo.gameObject.SetActive(near);
            if(!near){ ResetAttack(); velocity=Vector3.zero; return; }

            float now=Time.time;
            var target=player.TryGetComponent<Collider>(out var body)?body.bounds.center:feet+Vector3.up;
            var flat=Vector3.ProjectOnPlane(delta,Vector3.up);
            float range=flat.magnitude;
            bool visible=range<13 && Abs(delta.y)<1.75f &&
                !Physics.Linecast(Chest,target,solid,QueryTriggerInteraction.Ignore);
            if(attack==Attack.None)
            {
                if(visible && range>.01f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),425*Time.deltaTime);
                if(visible && now>ready && !Flying && Vector3.Dot(flat.normalized,transform.forward)>.96f)
                {
                    attack=range<Range?Attack.Rake:Attack.Hurl;
                    side=1-side;
                    aim=target;
                    start=now;
                    spent=released=false;
                    Sound(slash,Chest,.32f,.56f);
                }
            }
            float age=now-start;
            bool raking=attack==Attack.Rake;
            bool active=attack!=Attack.None;
            Move(flat.normalized,range,visible && (!active || age<Windup*.53f),now);
            if(active && age<Windup*.56f && visible)
            {
                aim=target;
                if(range>.01f)transform.rotation=Quaternion.LookRotation(flat);
            }
            float length=raking?Sweep:.24f;
            float wind=active?SmoothStep(0,1,age/(Windup-.15f)):0;
            float strike=SmoothStep(0,1,(age-Windup+(raking?0:.17f))/length);
            float recoil=SmoothStep(0,1,(age-Windup-length)/.49f);
            pose.Animate(now+phase,velocity,side,raking,wind,strike,recoil,Clamp01(1-(now-flinch)/.47f));
            if(!active)return;

            Charge=!raking && !released?wind:0;
            if(age>=Windup && !released)
            {
                released=true;
                if(raking)Sound(slash,Palm,.89f,.91f);
                else Throw();
            }
            if(raking && released)
            {
                float previous=Arc;
                Arc=(age-Draw)/Sweep;
                if(!spent && previous<1 && range<Range && Abs(delta.y)<1.2f)
                {
                    // Compare the target to the entire angular interval traversed this frame.
                    float angle=HandSign*Vector3.SignedAngle(transform.forward,flat,Vector3.up);
                    float a=Lerp(105,-85,SmoothStep(0,1,previous));
                    float b=Lerp(105,-85,strike);
                    if(Abs(angle)<81 && angle>=b-17 && angle<=a+17 &&
                        !Physics.Linecast(Chest,target,solid,QueryTriggerInteraction.Ignore))
                    {
                        spent=true;
                        Hit(player,target,flat.normalized,true);
                    }
                }
            }
            if(recoil>=1)
            {
                ResetAttack();
                ready=now+(raking?.78f:1.21f);
            }
        }

        void Move(Vector3 forward,float range,bool mobile,float now)
        {
            if(Time.deltaTime<=0)return;
            var desired=Vector3.zero;
            if(mobile)
            {
                if(now<escapeUntil)desired=escape;
                else
                {
                    if(now>=switchAt)Reverse(now);
                    float chase=Clamp((range-5)*1.6f,-3,4.1f);
                    if(range<Range && now>=ready)chase=0;
                    var tangent=Vector3.Cross(Vector3.up,forward);
                    desired=forward*chase+tangent*(orbit*(range<Range?1.4f:3.95f));
                }
                if(attack!=Attack.None)desired*=.25f;
            }
            velocity=Vector3.MoveTowards(velocity,Vector3.ClampMagnitude(desired,4.9f),24*Time.deltaTime);
            if(velocity.sqrMagnitude<.001f)return;
            var p=transform.position;
            if(ClearStep(p,velocity*Time.deltaTime,out var nav))
            {
                transform.position=nav.position;
                return;
            }

            // A blocked frame must never inject full-speed motion in the other direction.
            // If a new obstruction cuts off our escape, pause before choosing again.
            velocity=Vector3.zero;
            escape=Vector3.zero;
            if(now<escapeUntil || !mobile)return;
            escapeUntil=now+.48f;
            if(attack!=Attack.None)return;
            ChooseEscape(p,forward,range,now);
        }

        void ChooseEscape(Vector3 p,Vector3 forward,float range,float now)
        {
            // Test a full stretch of floor, not just the next frame's displacement.
            // Peel off the wall diagonally, or hold ground if all lanes are blocked.
            var tangent=Vector3.Cross(Vector3.up,forward)*orbit;
            var inward=Vector3.ProjectOnPlane(territory.center-p,Vector3.up).normalized;
            if(TryLane(tangent+forward*.56f) || TryLane(tangent))return;
            if(TryLane(-tangent+forward*.56f) || TryLane(-tangent))
            {
                Reverse(now);
                return;
            }
            if(TryLane(inward) || (range>3.4f && TryLane(forward)))return;
            TryLane(-forward);

            bool TryLane(Vector3 axis)
            {
                if(axis.sqrMagnitude<.01f)return false;
                axis.Normalize();
                if(!ClearStep(p,axis*1.6f,out _))return false;
                escape=axis*3.75f;
                switchAt=now+1.3f;
                return true;
            }
        }

        bool ClearStep(Vector3 p,Vector3 step,out NavMeshHit nav)
        {
            // Never project a strafe onto a different island or through a moving door.
            nav=default;
            return territory.Contains(p+step) && NavMesh.SamplePosition(p+step,out nav,.34f,NavMesh.AllAreas) &&
                Vector3.Dot(nav.position-p,step)>=step.sqrMagnitude*.35f &&
                !NavMesh.Raycast(p,nav.position,out _,NavMesh.AllAreas) &&
                !Physics.CapsuleCast(p+Vector3.up*.61f,p+Vector3.up*1.84f,.45f,step.normalized,
                    step.magnitude+.055f,obstacles,QueryTriggerInteraction.Ignore);
        }

        void Reverse(float now)
        {
            orbit=-orbit;
            switchAt=now+1.59f+.45f*Sin(phase+now);
        }

        void Throw()
        {
            Charge=0;
            Ball=Palm;
            var reach=Ball-Chest;
            Sound(send,Ball,.81f,1.08f);
            if(Physics.SphereCast(Chest,Radius,reach.normalized,out var hit,reach.magnitude,obstacles,QueryTriggerInteraction.Ignore))
            {
                Burst(hit);
                return;
            }
            Bearing=(aim-Ball).normalized;
            flight=1.65f;
            travel=0;
        }

        void Advance(float dt)
        {
            float distance=Min(dt,flight)*10.5f;
            flight=Max(0,flight-dt);
            if(Physics.SphereCast(Ball,Radius,Bearing,out var hit,distance,obstacles,QueryTriggerInteraction.Ignore))
            {
                Burst(hit);
                return;
            }
            Ball+=Bearing*distance;
            travel+=distance;
        }

        internal float Trail => Min(1.35f,travel);

        void Burst(RaycastHit hit)
        {
            flight=0;
            var p=hit.point+hit.normal*.1f;
            if(effects)effects.EmberBurst(p,true);
            Sound(impact,p,.86f,.93f);
            if(hit.collider.gameObject.layer==LayerMask.NameToLayer("Player"))
                Hit(hit.collider.transform,p,(p-Chest).normalized,false);
        }

        void Hit(Transform victim,Vector3 point,Vector3 direction,bool melee)
        {
            if(CoopSession.Guest)return;
            var target=victim.GetComponentInParent<Health>();
            if(!target)return;
            target.TakeDamage(new DamageInfo{amount=melee?16:13,instigator=gameObject,point=point,
                direction=direction,type=melee?DamageType.Melee:DamageType.Projectile,spell=!melee,
                poiseDamage=melee?9:5,element=WeaponDefinition.Power.Flame});
        }
    }
}
