using UnityEngine;
using Gesture = DungeonGen.GoblinPersonality.Gesture;

namespace DungeonGen
{
    // Sample the same decisions as the body. NpcFace still owns the pupil shader,
    // vocal envelope and resting bone rotations, including on ragdoll death.
    [DefaultExecutionOrder(45), DisallowMultipleComponent, RequireComponent(typeof(NpcFace))]
    public sealed class GoblinFace : MonoBehaviour
    {
        [Range(0,1)] public float intensity = 1;
        public SkinnedMeshRenderer skin;
        enum Cue { Calm, Chat, Listen, Signal, Taunt, Fear, Victory, Attack, Angry, Hurt, Wounded, Dead }
        static readonly string[] Names = { "ArchLeft","EarLeft","ArchRight","EarRight","EarsBack",
            "Blink","Glare","Snarl","Grin","Smirk","Dismay" };
        readonly int[] slots = new int[Names.Length];
        readonly float[] value = new float[Names.Length];
        readonly float[] goal = new float[Names.Length];
        readonly float[] applied = new float[Names.Length];
        NpcFace face;
        GoblinBodyLanguage body;
        NpcBrain brain;
        NpcPerception senses;
        Health health;
        Cue cue;
        float since, nextBlink, phase, jawWeight, jawMoment;
        bool ready, left;

        void Awake()
        {
            face=GetComponent<NpcFace>();
            body=GetComponent<GoblinBodyLanguage>();
            brain=GetComponent<NpcBrain>();
            senses=GetComponent<NpcPerception>();
            health=GetComponent<Health>();
            if (!skin || !skin.sharedMesh || !brain || !body || !health || !senses) { enabled=false; return; }
            for(int i=0;i<Names.Length;i++)
            {
                slots[i]=skin.sharedMesh.GetBlendShapeIndex(Names[i]);
                if(slots[i]<0) { enabled=false; return; }
            }
            uint seed=unchecked((uint)GetEntityId().GetHashCode()*2654435761u);
            phase=((seed>>9)&255)/255f;
            left=phase<.5f;
            ready=true;
        }

        void OnEnable()
        {
            nextBlink=Time.time+.6f+phase*1.9f;
            since=Time.time;
        }

        void OnDisable()
        {
            if(!ready || !skin) return;
            for(int i=0;i<slots.Length;i++)skin.SetBlendShapeWeight(slots[i],0);
            System.Array.Clear(value,0,value.Length);
            System.Array.Clear(applied,0,applied.Length);
            jawWeight=jawMoment=0;
        }

        Cue Read()
        {
            if(health.IsDead)return Cue.Dead;
            if(face.ReactingToHit)return Cue.Hurt;
            if(body.Combat!=null && body.Combat.Active && body.Combat.Current!=GoblinCombat.Move.Dodge)return Cue.Attack;
            switch(body.Personality?.Current)
            {
                case Gesture.Signal:return Cue.Signal;
                case Gesture.Taunt:return Cue.Taunt;
                case Gesture.Fear:return Cue.Fear;
                case Gesture.Victory:return Cue.Victory;
            }
            if(brain.Disarmed || brain.IsEscaping)return Cue.Fear;
            if(health.Health01<=brain.woundedThreshold)return Cue.Wounded;
            if(body.Examining)return Cue.Fear;
            if(brain.IsAlerted || senses.Awareness01>=.8f)return Cue.Angry;
            if(brain.TalkingTo)return Cue.Chat;
            if(brain.IsInvestigating || brain.IsGlancing || senses.SinceHeard<1.2f || senses.Awareness01>=.4f)return Cue.Listen;
            return Cue.Calm;
        }

        void LateUpdate()
        {
            if(!skin.isVisible && !skin.updateWhenOffscreen)return;
            float now=Time.time;
            Cue next=Read();
            if(next!=cue){ cue=next; since=now; }
            float t=now-since;
            float pulse=.5f-.5f*Mathf.Cos(t*15);
            float arch=0,other=0,ear=0,fold=0,squint=0,glare=0,snarl=0,grin=0,smirk=0,dismay=0,jaw=0;
            switch(cue)
            {
                case Cue.Chat:
                    var talk = body.Dialogue;
                    arch = .39f + .55f*talk.accent;
                    other = talk.Uneasy ? .78f : .14f;
                    ear = talk.Speaking ? .17f : .45f + .48f*talk.accent;
                    fold = talk.Uneasy ? .38f : 0;
                    dismay = talk.Uneasy ? .51f : 0;
                    smirk = talk.Smug && talk.Speaking ? .82f : 0;
                    squint = talk.Uneasy ? 0 : .13f+.28f*talk.accent;
                    break;
                case Cue.Listen:
                    arch=.96f;ear=.74f+.24f*Mathf.Sin(t*12)*Mathf.Exp(-2*t);squint=.1f;jaw=119; break;
                case Cue.Signal:
                    arch=.95f;other=.49f;ear=1;jaw=126+29*pulse;break;
                case Cue.Taunt:
                    arch=.77f;smirk=1;grin=.28f;squint=.26f;ear=.57f;jaw=114+28*pulse;break;
                case Cue.Fear:
                    arch=other=1;fold=1;dismay=.95f;jaw=147+9*pulse;break;
                case Cue.Victory:
                    arch=.6f;other=.28f;grin=.97f;ear=.48f+.36f*pulse;squint=.25f+.25f*pulse;jaw=110+43*pulse;break;
                case Cue.Angry:
                    glare=.76f;snarl=.64f;fold=.38f;
                    if(body.Personality!=null && body.Personality.Cunning)smirk=.58f;
                    break;
                case Cue.Attack:
                    glare=senses.SeesTarget ? .73f : .95f;fold=.77f;snarl=.97f;jaw=body.Combat.Committed?148:100;break;
                case Cue.Hurt:
                    squint=1;fold=1;snarl=.91f;dismay=.55f;break;
                case Cue.Wounded:
                    squint=.38f;fold=.72f;dismay=.76f;arch=.18f;ear=.53f;jaw=115+19*Mathf.Sin(t*6);break;
                case Cue.Dead:
                    squint=1;fold=.9f;dismay=.4f;break;
                default:
                    ear=.26f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(2.9f*t+phase*6)),10);
                    smirk=body.Personality!=null && body.Personality.Cunning ? .29f : 0;break;
            }
            if(now>nextBlink+.18f)nextBlink=now+2.2f+phase*1.5f+.42f*Mathf.Sin(now*3);
            float blink=1-Mathf.SmoothStep(0,1,Mathf.Abs(now-nextBlink-.073f)/.09f);
            int a=left?0:2;
            goal[a]=arch;goal[2-a]=other;goal[a+1]=ear;goal[3-a]=ear*.34f;
            goal[4]=fold;goal[5]=squint;goal[6]=glare;goal[7]=snarl;goal[8]=grin;goal[9]=smirk;goal[10]=dismay;
            float k=1-Mathf.Exp(-(cue==Cue.Hurt?32:14)*Time.deltaTime);
            for(int i=0;i<slots.Length;i++)
            {
                value[i]=Mathf.Lerp(value[i],goal[i],k);
                float w=i==5?Mathf.Max(value[i],blink):value[i];
                float amount=100*intensity*(w<.001f?0:w);
                if(amount==applied[i])continue;
                skin.SetBlendShapeWeight(slots[i],amount);
                applied[i]=amount;
            }
            // Fade a weighted angle. On release the resting jaw takes over
            // without crossing zero degrees or suppressing voice animation.
            jawWeight=Mathf.Lerp(jawWeight,jaw>0?1:0,k);
            jawMoment=Mathf.Lerp(jawMoment,jaw,k);
            if(jawWeight>.001f && face.enabled && face.jaw && cue!=Cue.Dead && cue!=Cue.Hurt)
            {
                var target=Quaternion.AngleAxis(jawMoment/jawWeight,face.jawAxis.normalized);
                face.jaw.localRotation=Quaternion.Slerp(face.jaw.localRotation,target,
                    jawWeight*intensity*(1-face.VoiceWeight));
            }
        }
    }
}
