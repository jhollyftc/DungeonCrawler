using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    public sealed partial class SlimeCombat
    {
        internal static event System.Action<Vector3, Vector3, Color> Splatter;
        internal float FlightTime { get; private set; }
        const float Gravity = 7.8f, Radius = .16f;
        static int cover, players;
        float nextSpit, airtime;
        bool flying;
        Vector3 aim, glob, velocity;
        WeaponDefinition cargo;
        Color gel;
        CreatureAudio sounds;

        internal bool CanSpit(float distance) =>
            distance >= 2.55f && distance <= 7.2f && isActiveAndEnabled && !Active && !flying &&
            !Staggered && !body.IsPlowed && !health.IsDead && !CoopSession.Predicting &&
            Time.time >= readyAt && Time.time >= nextSpit;

        Vector3 Lip => transform.position + Vector3.up*.6f + transform.forward*.32f;

        static void PrepareMasks()
        {
            if (cover!=0) return;
            cover=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            players=LayerMask.GetMask("Player");
        }

        internal bool TrySpit(Transform target)
        {
            var forward = Vector3.ProjectOnPlane(target.position-transform.position,Vector3.up);
            if (Vector3.Dot(transform.forward,forward.normalized)<.965f ||
                !target.TryGetComponent<Health>(out var hp) || hp.IsDead ||
                !hp.TryGetComponent<Collider>(out var shape) || !shape.enabled) return false;
            PrepareMasks();
            // A line to the eyes alone can clear a crate that blocks the slime.
            if (Physics.Linecast(transform.position+Vector3.up*.5f,shape.bounds.center,cover,
                QueryTriggerInteraction.Ignore)) return false;
            victim=hp;
            capsule=shape;
            Current=Move.Spit;
            CoopSession.Strike(this,(int)Current,target==CoopSession.Ally);
            BeginMove();
            return true;
        }

        void PrimeSpit()
        {
            PrepareMasks();
            // Take a single bearing before the wind-up. No tracking after this point.
            aim=capsule.bounds.center;
            FlightTime=Mathf.Clamp(Vector3.Distance(Lip,aim)/7.6f,.42f,.94f);
            nextSpit=Time.time+6.3f-(TryGetComponent<DepthCombat>(out var profile)?profile.rules.T:0);
            if (!sounds) sounds=GetComponent<CreatureAudio>();
            gel=Tint.a>0 ? Tint : new Color(.64f,.81f,.077f);
        }

        void ReleaseGlob()
        {
            glob=Lip;
            airtime=0;
            cargo=Infusion;
            // A door can close against the slime during its windup. Check
            // the short section inside the lip before sweeping the flight.
            var throat=glob-transform.forward*.32f;
            if (Physics.SphereCast(throat,Radius,transform.forward,out var contact,.32f,cover,
                QueryTriggerInteraction.Ignore))
            {
                if (sounds && sounds.isActiveAndEnabled) sounds.SpitSound(contact.point,true);
                Splatter?.Invoke(contact.point,contact.normal,gel);
                return;
            }
            velocity=(aim-glob)/FlightTime + Vector3.up*(Gravity*.5f*FlightTime);
            flying=true;
            if (sounds && sounds.isActiveAndEnabled) sounds.SpitSound(glob,false);
            AdvanceGlob(Mathf.Max(0,Age-ImpactTime));
        }

        void AdvanceGlob(float dt)
        {
            // Sweep short pieces of the arc even when a frame stalls. A missed
            // shot carries on to the stones. Only the host resolves damage.
            while (dt>0 && flying)
            {
                float h=Mathf.Min(.04f,dt);
                dt-=h;
                airtime+=h;
                var step=velocity*h-Vector3.up*(.5f*Gravity*h*h);
                velocity.y-=Gravity*h;
                if (Physics.SphereCast(glob,Radius,step.normalized,out var hit,step.magnitude,
                    cover|players,QueryTriggerInteraction.Ignore))
                {
                    flying=false;
                    var other=hit.collider.GetComponentInParent<Health>();
                    bool player=other && !other.IsDead && (players & (1 << hit.collider.gameObject.layer))!=0;
                    if (player && !CoopSession.Guest)
                    {
                        victim=other;
                        ApplyHit(Move.Spit,hit.point,step.normalized,cargo);
                    }
                    else if (sounds && sounds.isActiveAndEnabled) sounds.SpitSound(hit.point,true);
                    var point=hit.point;
                    if (player) point-=step.normalized*.26f;
                    Splatter?.Invoke(point,hit.normal,gel);
                    return;
                }
                glob+=step;
                if (airtime>1.65f) flying=false;
            }
        }

        static Material film;
        static Mesh sphere;
        static MaterialPropertyBlock properties;
        static readonly int GlobTint=Shader.PropertyToID("_GlobTint");

        void LateUpdate()
        {
            if (!Forked && !flying && (Current!=Move.Spit || resolved || Age<=.33f)) return;
            if (!film)
            {
                film=new Material(Resources.Load<Shader>("SlimeGlob")) {hideFlags=HideFlags.HideAndDontSave};
                sphere=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                properties=new MaterialPropertyBlock();
            }
            var draw=new RenderParams(film) {
                matProps=properties, shadowCastingMode=ShadowCastingMode.Off, receiveShadows=false,
                lightProbeUsage=LightProbeUsage.Off, motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            if(Forked)
            {
                properties.SetVector(GlobTint,Tint.a>0?Tint:new Color(.64f,.81f,.077f));
                float t=Age/ImpactTime;
                float spread=Mathf.SmoothStep(0,1,t)*(1-Mathf.SmoothStep(0,1,(t-1)*3));
                for(int sign=-1;sign<=1;sign+=2){
                    var lobe=transform.position+Vector3.up*(.16f+.44f*Mathf.Sin(Mathf.PI*Mathf.Min(1,t)))+
                        transform.right*(1.29f*sign*spread);
                    if(spread>.03f)Graphics.RenderMesh(draw,sphere,0,Matrix4x4.TRS(lobe,transform.rotation,
                        new Vector3(.74f,.47f,.74f)*spread));
                }
                if(!flying)return;
            }
            properties.SetVector(GlobTint,gel);
            if (!flying)
            {
                float swell=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,.8f,Age));
                Vector3 p=Lip-transform.forward*(.17f*(1-swell))+Vector3.up*(.16f*Mathf.Sin(swell*Mathf.PI));
                Graphics.RenderMesh(draw,sphere,0,Matrix4x4.TRS(p,transform.rotation,Vector3.one*(.34f*swell)));
                return;
            }

            var axis=Quaternion.LookRotation(velocity);
            float pulse=.08f*Mathf.Sin(airtime*27);
            Graphics.RenderMesh(draw,sphere,0,Matrix4x4.TRS(glob,axis,
                new Vector3(.32f+pulse*.4f,.31f-pulse*.42f,.42f+pulse)));
            // Successively smaller pearls follow the actual ballistic arc.
            for (int i=1;i<=4;i++)
            {
                float lag=i*(.017f+i*.004f);
                if (lag>airtime) break;
                Vector3 tail=glob-velocity*lag-Vector3.up*(Gravity*.5f*lag*lag);
                tail+=axis*new Vector3(.018f*i*Mathf.Sin(21*airtime-i),-.006f*i*i,0);
                float size=.18f*Mathf.Pow(.68f,i-1);
                Graphics.RenderMesh(draw,sphere,0,Matrix4x4.TRS(tail,axis,new Vector3(size,size,1.58f*size)));
            }
        }
    }
}
