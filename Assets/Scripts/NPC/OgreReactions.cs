using UnityEngine;

namespace DungeonGen
{
    public sealed partial class OgreBodyLanguage
    {
        struct Recoil
        {
            public double time;
            public float power, side, high, compression;
            public Vector3 push;
        }

        // Keep overlapping flinches continuous without restarting the stagger clock.
        readonly Recoil[] flinches = new Recoil[3];
        int nextFlinch;
        Health vitality;
        Poise stability;
        Recoil broken;
        bool bracing, stepped, returned;
        float rush;
        int braceFoot;
        float recoilWeight, fold, shock, guard, pain, blinkPain;
        Vector3 recoilAngles, headAngles, catchStep;
        const float StaggerDuration = 1.55f;
        public bool Staggered { get; private set; }
        internal bool Incapacitated => Staggered || (vitality && vitality.IsDead);

        void ListenForHits()
        {
            vitality=GetComponent<Health>();
            stability=GetComponent<Poise>();
            if(vitality)
            {
                vitality.OnDamaged+=Flinch;
                vitality.OnDied+=BeginFall;
                if(vitality.IsDead && !Falling) BeginFall(default);
            }
            if(stability) stability.OnPoiseBreak+=LoseBalance;
        }

        void OnDisable()
        {
            DropBoulder();
            if(vitality)
            {
                vitality.OnDamaged-=Flinch;
                vitality.OnDied-=BeginFall;
            }
            if(stability) stability.OnPoiseBreak-=LoseBalance;
            StopReactions(default);
        }

        void StopReactions(DamageInfo hit)
        {
            EndAttack();
            System.Array.Clear(flinches,0,flinches.Length);
            Staggered=false;
            catchStep=recoilAngles=headAngles=Vector3.zero;
            pain=blinkPain=recoilWeight=guard=shock=fold=0;
        }

        Recoil ReadHit(DamageInfo hit)
        {
            Vector3 push=transform.InverseTransformDirection(hit.direction);
            push.y=0;
            if(push.sqrMagnitude<.001f) push=Vector3.back;
            push.Normalize();
            Vector3 point=hit.point==Vector3.zero ? Vector3.up*.64f :
                transform.InverseTransformPoint(hit.point)/height;
            return new Recoil {
                time=Time.timeAsDouble, push=push, compression=hit.DownwardStrike,
                side=Mathf.Clamp(point.x*5-push.x*.55f,-1,1),
                high=Ease(.55f,.84f,point.y),
                power=Mathf.Clamp(.35f+hit.impulse*.085f+hit.poiseDamage*.009f,.36f,1)
            };
        }

        void Flinch(DamageInfo hit)
        {
            if(hit.amount<=0 || vitality.Current<=0)return;
            // A follow-up hit can still make him wince during resistance.
            if(Staggered && Time.timeAsDouble-broken.time<.01)return;
            flinches[nextFlinch]=ReadHit(hit);
            nextFlinch=(nextFlinch+1)%flinches.Length;
        }

        void LoseBalance(DamageInfo hit)
        {
            if(Staggered || (vitality && vitality.Current<=0))return;
            broken=ReadHit(hit);
            rush=run;
            Staggered=true;
            // While running, the gait planner already owns the braking steps.
            bracing=walk<.05f && swing<0 && stompOffset.sqrMagnitude<.001f;
            braceFoot=broken.push.x>=0 ? 1 : 0;
            stepped=returned=false;
            CancelAttack();
        }

        void AdvanceReactions()
        {
            recoilAngles=headAngles=catchStep=Vector3.zero;
            pain=blinkPain=recoilWeight=fold=shock=guard=0;
            double now=Time.timeAsDouble;
            foreach(var hit in flinches)
            {
                float t=(float)(now-hit.time);
                if(hit.power==0 || t>.56f)continue;
                float snap=Hold(t,0,.083f,.105f,.36f);
                float bounce=Hold(t,.21f,.35f,.37f,.56f);
                float force=hit.power*(snap-.23f*bounce);
                float pitch=hit.push.z*(hit.high*27-13)+hit.compression*13;
                recoilAngles+=new Vector3(pitch,hit.side*20,-hit.push.x*16)*force;
                headAngles+=new Vector3(14*hit.push.z,hit.side*17,-hit.push.x*14)*force;
                pain=Mathf.Max(pain,hit.power*Hold(t,0,.065f,.18f,.5f));
                blinkPain=Mathf.Max(blinkPain,Hold(t,0,.04f,.09f,.22f));
            }
            if(!Staggered)return;
            float age=(float)(now-broken.time);
            if(age>=StaggerDuration){ Staggered=false; return; }
            recoilWeight=Hold(age,0,.15f,.79f,StaggerDuration);
            shock=Hold(age,0,.16f,.21f,.59f);
            fold=Hold(age,.19f,.51f,.68f,1.36f);
            guard=Hold(age,.38f,.8f,1.03f,StaggerDuration);
            pain=Mathf.Max(pain,Hold(age,0,.075f,.43f,1.18f));
            blinkPain=Mathf.Max(blinkPain,Hold(age,0,.06f,.22f,.52f));
            if(!bracing)return;
            float outStep=Hold(age,.09f,.39f,.97f,1.32f);
            float up=.083f*Hold(age,.09f,.23f,.25f,.39f)+.057f*Hold(age,.97f,1.14f,1.16f,1.32f);
            catchStep=(broken.push*.158f+Vector3.right*(braceFoot==1 ? .028f : -.028f))*outStep+Vector3.up*up;
            if(!stepped && age>=.39f)
            {
                stepped=true;
                if(feedback) feedback.Land(transform.TransformPoint(Rest(braceFoot)+catchStep*height),transform.rotation,.96f,braceFoot);
            }
            if(!returned && age>=1.32f)
            {
                returned=true;
                if(feedback) feedback.Land(transform.TransformPoint(Rest(braceFoot)),transform.rotation,.52f,braceFoot);
            }
        }

        void ReactTorso()
        {
            if(Staggered)
            {
                Vector3 v=broken.push;
                float low=1-broken.high;
                Vector3 shift=v*(.076f*shock+.045f*fold);
                shift.y=-.052f-.094f*fold-(.052f*low+.025f*broken.compression)*shock;
                shift.z+=rush*.067f*fold;
                bones[0].localPosition=Vector3.Lerp(bones[0].localPosition,pelvis+height*shift,recoilWeight);
                float twist=broken.side*(26*shock-12*fold)+rush*15*fold;
                float bend=11+v.z*(36-74*low-19*rush)*shock+(31-24*low+9*rush)*fold;
                float tilt=-v.x*(28*shock+8*fold)-rush*13*fold;
                BraceRotation(0,0,twist*.21f,tilt*.16f);
                BraceRotation(1,bend*.55f,twist*.45f,tilt*.45f);
                BraceRotation(2,bend*.45f,twist*.34f,tilt*.39f);
                BraceRotation(3,-9-(15-25*low)*shock+10*fold-20*guard,-twist*.5f,tilt*.38f);
            }
            float strength=(1-recoilWeight)*(1-.91f*attackWeight);
            if (strength<=0 || recoilAngles==Vector3.zero && headAngles==Vector3.zero) return;
            Vector3 twistHit=Vector3.ClampMagnitude(recoilAngles,28)*strength;
            bones[1].localRotation*=Quaternion.Euler(twistHit*.39f);
            bones[2].localRotation*=Quaternion.Euler(twistHit*.61f);
            bones[3].localRotation*=Quaternion.Euler(Vector3.ClampMagnitude(headAngles,27)*strength);
        }

        void BraceRotation(int index,float x,float y,float z) =>
            bones[index].localRotation=Quaternion.Slerp(bones[index].localRotation,Quaternion.Euler(x,y,z),recoilWeight);

        void ReactArm(int arm,int side)
        {
            float weight=Mathf.Max(recoilWeight,guard)*(1-attackWeight);
            float lead=side*broken.side;
            float low=(1-broken.high)*shock;
            float spread=.51f+.62f*shock-.22f*guard-.72f*low;
            float upper=10-33*shock+25*fold+10*guard+lead*17+52*low+side*rush*18*fold;
            float fore=46+16*shock+28*fold+48*guard-lead*15+35*low;
            Quaternion a=bones[arm+1].rotation,b=bones[arm+2].rotation;
            AimArmBone(arm+1,side*spread,upper,a,weight);
            AimArmBone(arm+2,side*(.14f+.59f*shock-.66f*guard-1.55f*low),fore,b,weight);
            bones[arm+4].localRotation=Quaternion.Slerp(bones[arm+4].localRotation,
                Quaternion.Euler(0,0,-side*(25+56*guard)),weight);
        }

        internal void ReactionFace(out float hurt,out float shut,out float anger)
        {
            float effort=Falling ? 0 : strain;
            hurt=Mathf.Max(pain,effort*(.34f+.64f*pant));
            shut=Mathf.Max(blinkPain,effort*(.11f+.23f*pant));
            anger=Mathf.Max(guard,effort*.62f);
        }
    }
}
