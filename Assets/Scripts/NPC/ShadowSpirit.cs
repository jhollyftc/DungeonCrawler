using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // A short-lived, interruptible attacker. No pathfinding through other rooms.
    internal sealed partial class ShadowSpirit : MonoBehaviour
    {
        const float Warning=.92f, Emergence=.69f, Windup=.46f, Contact=.16f;
        enum Phase { Gathering, Rising, Rush, Draw, Sweep, Recover, Scatter }
        Phase phase;
        internal bool Dispersing => phase==Phase.Scatter;
        Transform eye;
        Health player, life;
        CapsuleCollider hurtbox;
        Vector3 floor, wall, heading, locked, scatterDirection;
        int solid, hand, strikes;
        float born, since, opacity, reach, lost, recoil;
        bool landed;
        static readonly Vector3 up=Vector3.up;
        static Vector3 Flat(Vector3 v)=>new(v.x,0,v.z);
        static float Ease(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));

        internal static ShadowSpirit Rise(Transform root,Health prey,Transform view,Vector3 site,
            Vector3 fromWall,int mask,int side,int voiceIndex)
        {
            var go=new GameObject("Hollow shade"){layer=LayerMask.NameToLayer("NPC")};
            go.SetActive(false);
            go.transform.SetParent(root,false);
            go.transform.position=site+fromWall;
            go.AddComponent<FactionMember>().faction=Faction.Dungeon;
            var spirit=go.AddComponent<ShadowSpirit>();
            spirit.floor=site;
            spirit.wall=fromWall;
            spirit.eye=view;
            spirit.player=prey;
            spirit.hand=side;
            spirit.solid=mask;
            spirit.born=spirit.since=Time.time;
            spirit.heading=Flat(view.position-go.transform.position).normalized;
            spirit.hurtbox=go.AddComponent<CapsuleCollider>();
            spirit.hurtbox.radius=.35f;
            spirit.hurtbox.height=.74f;
            spirit.hurtbox.center=up*.4f;
            spirit.hurtbox.enabled=false;
            spirit.life=go.AddComponent<Health>();
            spirit.life.max=18;
            spirit.life.debugDamage=false;
            spirit.life.OnDamaged+=spirit.Wounded;
            if(FieldMaterials.Outside)
                spirit.life.OnDied+=_=>FieldMaterials.Drop(spirit.transform.position,FieldMaterials.Spirit);
            spirit.InitTraces();
            go.SetActive(true);
            AmbientDirector.Withdraw(spirit.transform.position,Warning*.86f);
            spirit.ManifestVoice(voiceIndex);
            return spirit;
        }

        AudioSource voice;
        static readonly CritterCue gather=new("ShadeGather",.34f), sweep=new("ShadeSweep");
        int nextCry, departure;
        float voiceGain;
        bool silenced;

        void ManifestVoice(int variant)
        {
            var source=new GameObject("Shade voice").transform;
            source.SetParent(transform,false);
            source.localPosition=up*1.1f;
            voice=source.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.dopplerLevel=0;
            voice.priority=96;
            var spatial=AudioSpatial.Default;
            spatial.minDistance=2.6f;
            spatial.spread=48;
            spatial.ApplyTo(voice);
            AudioOcclusion.Register(voice,0);
            nextCry=variant;
            departure=variant+1;
            Speak("Whisper"+(variant+1),.39f,1);
        }

        void Speak(string cue,float gain,float pitch)
        {
            silenced=false;
            voiceGain=gain;
            voice.clip=Resources.Load<AudioClip>("HollowShade/"+cue);
            voice.pitch=pitch;
            AudioOcclusion.Manager.Begin(voice,gain,AudioOcclusion.Sample(voice.transform.position));
            voice.Play();
        }

        void Enter(Phase next)
        {
            // Cut a cancelled attack short so the cry never promises a phantom hit.
            if(next==Phase.Scatter || (next==Phase.Recover && (phase==Phase.Draw || (phase==Phase.Sweep && !landed))))
                silenced=true;
            phase=next;
            since=Time.time;
        }
        void Wounded(DamageInfo hit)
        {
            if(hit.amount>0 && life.Current>0 && !Dispersing) Tear(hit);
            if(life.Current<=0){BeginImplosion();Disperse(hit.direction);}
            else if(phase!=Phase.Rising && phase!=Phase.Scatter){
                recoil=1;
                Enter(Phase.Recover);
            }
        }

        internal bool Push(Vector3 direction)
        {
            if(phase==Phase.Scatter || phase==Phase.Rising || phase==Phase.Gathering)return false;
            Glide(Flat(direction).normalized*.62f);
            recoil=1;
            Enter(Phase.Recover);
            return true;
        }

        void Disperse(Vector3 dir)
        {
            if(phase==Phase.Scatter)return;
            scatterDirection=dir.normalized;
            hurtbox.enabled=false;
            Enter(Phase.Scatter);
            // The final exhale outlives the mesh.
            string bank=imploding ? "CreatureFoley/ShadeVoid/ShadeVoid" : "HollowShade/Unravel";
            OneShotAudioPool.Play(Resources.Load<AudioClip>(bank+departure),
                transform.position+up,imploding ? .44f : .27f,.96f,null,AudioSpatial.Default);
        }

        bool Glide(Vector3 delta)
        {
            var p=transform.position;
            if(Physics.CapsuleCast(p+up*.37f,p+up*1.36f,.31f,delta.normalized,out _,delta.magnitude+.025f,
                solid,QueryTriggerInteraction.Ignore))return false;
            if(!Physics.Raycast(p+delta+up*.36f,Vector3.down,out var foot,.68f,1,QueryTriggerInteraction.Ignore)
                || foot.normal.y<.7f)return false;
            transform.position=foot.point;
            return true;
        }

        void Update()
        {
            if(!eye || !player){Destroy(gameObject);return;}
            float dt=Time.deltaTime,age=Time.time-since;
            if(silenced && voiceGain>0){
                voiceGain=MoveTowards(voiceGain,0,dt*4.5f);
                AudioOcclusion.SetBaseVolume(voice,voiceGain);
                if(voiceGain<=0)voice.Stop();
            }
            if(phase==Phase.Scatter){
                if(age>(imploding?.72f:.56f))Destroy(gameObject);
                return;
            }
            var p=transform.position;
            var delta=Flat(eye.position-p);
            float range=delta.magnitude;
            var toward=range>.01f?delta/range:heading;
            bool clear=Abs(eye.position.y-p.y)<2.15f &&
                CreatureSight.Clear(p+up*1.08f,eye.position,solid);
            lost=clear?0:lost+dt;
            if(player.IsDead || lost>.53f || range>8 || Time.time-born>12f){
                Disperse(-heading);return;
            }
            recoil=MoveTowards(recoil,0,dt*3);
            if(phase!=Phase.Sweep)heading=Vector3.RotateTowards(heading,toward,dt*10,0);
            switch(phase){
                case Phase.Gathering:
                    if(age>=Warning){
                        gather.Play(transform.position+up,.23f);
                        Enter(Phase.Rising);
                    }
                    break;
                case Phase.Rising:
                    float rise=Ease(0,Emergence,age);
                    transform.position=floor+wall*(1-rise);
                    opacity=Ease(.01f,.4f,age);
                    hurtbox.height=Lerp(.74f,1.62f,rise);
                    hurtbox.center=up*(.09f+hurtbox.height*.5f);
                    hurtbox.enabled=age>=.09f;
                    if(age>=Emergence)Enter(Phase.Rush);
                    break;
                case Phase.Rush:
                    if(range<=2.05f && clear){
                        Enter(Phase.Draw);
                        // All three cries crest near the end of the windup and sweep.
                        Speak("Shriek"+(nextCry+1),.31f,nextCry==1?.98f:1.05f);
                        nextCry=(nextCry+1)%3;
                    }else if(!clear || !Glide(toward*Min(Max(0,range-1.6f),dt*3.05f*Ease(0,.26f,age+dt)))){
                        if(age>1.25f)Disperse(-heading);
                    }
                    break;
                case Phase.Draw:
                    if(age>Windup){
                        locked=heading=toward;
                        reach=Clamp(range-.34f,.65f,1.88f);
                        landed=false;
                        Enter(Phase.Sweep);
                        sweep.Play(transform.position+up*1.25f+locked*.48f,.28f);
                    }
                    break;
                case Phase.Sweep:
                    if(age<Contact && range>1.28f)Glide(locked*Min(range-1.28f,dt*3.2f));
                    reach=Min(reach,Max(.34f,range-.47f));
                    if(!landed && age>=Contact){
                        landed=true;
                        strikes++;
                        if(clear && range<2.13f && Vector3.Dot(locked,toward)>.75f &&
                            !Physics.Linecast(p+up*1.08f,eye.position,solid,QueryTriggerInteraction.Ignore)){
                            player.TakeDamage(new DamageInfo{instigator=gameObject,type=DamageType.Melee,
                                direction=locked,point=eye.position-up*.26f,amount=9,poiseDamage=12,impulse=1.35f});
                            if(player.LastOutcome==DamageOutcome.Parried){Disperse(-locked);return;}
                        }
                    }
                    if(age>.34f)Enter(Phase.Recover);
                    break;
                case Phase.Recover:
                    if(age>.73f){
                        if(strikes>=3)Disperse(-heading);
                        else{hand=-hand;Enter(Phase.Rush);}
                    }
                    break;
            }
        }
    }
}
