using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class CreatureWear
    {
        internal static event System.Action<Hide,Vector3,float,Vector3,Color,float> Shed;
        static readonly CritterCue shellCrack=new("Carapace",.28f), split=new("ChestSplinter",.32f);
        static readonly CritterCue strain=new("ChestStretch",1.6f),gulp=new("ToadGulp",1.55f);
        SlimeCombat gel;
        NpcLocomotion motor;
        CreatureAudio audioBank;
        OgreBodyLanguage ogre;
        float nextLeak, nextBreath;
        int stage;
        static float nextRattle;

        internal static void Sap(Vector3 point,float floor,Vector3 across)=>
            Shed?.Invoke(Hide.Vine,point,floor,across,new Color(.48f,.53f,.07f),1);

        void SetupDetails()
        {
            gel=GetComponent<SlimeCombat>();
            motor=GetComponent<NpcLocomotion>();
            audioBank=GetComponent<CreatureAudio>();
            ogre=GetComponent<OgreBodyLanguage>();
            nextBreath=Time.time+1.46f;
        }

        void Shatter(DamageInfo hit)
        {
            var center=shield.bounds.center;
            Shed?.Invoke(Hide.Shield,center,transform.position.y,hit.direction,default,1);
            split.Play(center,.44f,.88f);
            if(TryGetComponent<PatrolGuard>(out var guard))guard.LoseShield();
            if(TryGetComponent<NpcHitReactions>(out var reactions))reactions.Release(shield,hit);
            else shield.enabled=false;
            shield=null;
        }

        void Advance(DamageInfo hit)
        {
            int band=Min(4,FloorToInt((1-life.Health01)*5+.0001f));
            if(band<=stage)return;
            stage=band;
            if(band<2)return;
            Vector3 p=hit.point;
            if((p-transform.position).sqrMagnitude>size*size*2)p=transform.position+Vector3.up*size*.55f;
            if(hide==Hide.Shell)shellCrack.Play(p,.21f,.81f);
            if(hide==Hide.Wood)
            {
                split.Play(p,.27f,.95f);
                GetComponentInChildren<MimicMouth>()?.Crack(band);
            }
            if(hide==Hide.Bone || hide==Hide.Plate || hide==Hide.Arcane)
            {
                if(Time.time>=nextRattle && !AudioCull.TooFar(p,10))
                {
                    OneShotAudioPool.Play(Resources.Load<AudioClip>("BoneStir"),p,.18f,.9f,null,AudioSpatial.Default);
                    nextRattle=Time.time+.72f;
                }
                if(hide!=Hide.Bone)BreakSection(band,hit);
            }
            if(hide!=Hide.Flesh && hide!=Hide.Gel)
                Shed?.Invoke(hide,p,transform.position.y,hit.direction,default,life.Strain);
        }

        internal float Speed
        {
            get
            {
                float penalty=Has(Zone.LeftLeg)||Has(Zone.RightLeg)?.15f:Has(Zone.Tail)?.07f:.035f;
                float rush=ogre && ogre.cavernTroll?.18f*InverseLerp(.34f,.12f,life.Health01):0;
                return 1-life.Strain*penalty+rush;
            }
        }

        void Present(float loss)
        {
            if(loss==0)stage=0;
            if(loss<.32f || AudioCull.TooFar(transform,15))return;
            float now=Time.time;
            if(now>=nextLeak && (gel || hide==Hide.Arcane))
            {
                nextLeak=now+Lerp(.86f,.21f,loss);
                var p=transform.position+Vector3.up*(gel?.14f:1.22f);
                var axis=transform.right*Sin(now*7);
                Shed?.Invoke(hide,p+axis*.2f,transform.position.y,axis,gel?gel.Tint:default,-loss);
            }
            if(loss<.56f || now<nextBreath || AudioCull.TooFar(transform,7))return;
            nextBreath=now+Lerp(8,4.6f,loss)+Repeat(size*3,.83f);
            if(audioBank)audioBank.Exhaustion();
            else if(hide==Hide.Wood)strain.Play(transform.position,.14f,.81f);
            else if(hide==Hide.Shell && TryGetComponent<StoneToad>(out _))gulp.Play(transform.position,.11f,.88f);
        }
    }
}
