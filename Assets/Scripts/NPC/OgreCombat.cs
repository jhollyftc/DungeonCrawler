using UnityEngine;

namespace DungeonGen
{
    // Attack poses share the gait skeleton. A gameplay controller can subscribe to
    // Contact for the single impact cue, even when the renderer is culled.
    public sealed partial class OgreBodyLanguage
    {
        public enum Attack { None, Hook, Slam, Stomp }
        public Attack CurrentAttack { get; private set; }
        public bool Attacking => CurrentAttack != Attack.None;
        public event System.Action<Attack> Contact;
        internal Vector3 GroundContact
        {
            get
            {
                var local = CurrentAttack == Attack.Stomp ? Rest(1)+stompOffset*height : Vector3.forward*(height*.274f);
                local.y = 0;
                return transform.TransformPoint(local);
            }
        }
        public float ContactTime => CurrentAttack switch {
            Attack.Hook => .66f, Attack.Slam => 1.08f, Attack.Stomp => .86f, _ => 0
        };
        public float AttackDuration => CurrentAttack switch {
            Attack.Hook => 1.78f, Attack.Slam => 2.48f, Attack.Stomp => 2.02f, _ => 0
        };
        float AttackAge => (float)(Time.timeAsDouble-attackStart);
        double attackStart;
        bool contacted, cancelling;
        float cancelledAt, attackWeight, wind, drive, follow, rebound, stompPitch;
        Vector3 stompOffset;

        public bool TryAttack(Attack move)
        {
            if (!isActiveAndEnabled || Incapacitated || Attacking || (int)move<1 || (int)move>(int)Attack.Stomp) return false;
            attackStart=Time.timeAsDouble;
            CurrentAttack=move;
            cancelling=contacted=false;
            if(motor && motor.isActiveAndEnabled) motor.BrakeForAttack();
            return true;
        }

        public void CancelAttack()
        {
            if (!Attacking || cancelling) return;
            cancelledAt=AttackAge;
            cancelling=true;
        }



        void EndAttack()
        {
            CurrentAttack=Attack.None;
            stompOffset=Vector3.zero;
            attackWeight=stompPitch=0;
        }

        void AdvanceAttack()
        {
            if (!Attacking) return;
            float age=AttackAge;
            float t=cancelling?cancelledAt:age;
            float hit=ContactTime;
            float fade=cancelling?1-Ease(0,.36f,age-t):1;
            if (fade<=0 || (t>=AttackDuration && contacted)) { EndAttack(); return; }
            attackWeight=Hold(t,0,.32f,hit+.34f,AttackDuration)*fade;
            wind=Ease(0,hit-.24f,t);
            float end=CurrentAttack==Attack.Hook ? .72f : hit;
            drive=Ease(end-(CurrentAttack==Attack.Slam ? .315f : .225f),end+.012f,t);
            follow=Ease(end-.04f,end+.16f,t);
            rebound=Hold(t,hit,hit+.13f,hit+.16f,hit+.44f);
            if (CurrentAttack!=Attack.Stomp) return;
            float raise=Hold(t,.19f,.64f,.68f,hit);
            float reach=Hold(t,.22f,.75f,1.24f,1.72f);
            float reset=Hold(t,1.24f,1.46f,1.48f,1.72f);
            stompOffset=new Vector3(.028f*reach,.242f*raise+.053f*reset,.155f*reach)*fade;
            stompPitch=(17*raise-9*reset)*fade;
        }

        void CheckContact()
        {
            if (!Attacking || cancelling || contacted || AttackAge<ContactTime) return;
            contacted=true;
            if (feedback && CurrentAttack!=Attack.Hook)
            {
                bool stomp=CurrentAttack==Attack.Stomp;
                var audio = GetComponent<CreatureAudio>();
                var clips = audio ? (stomp ? audio.stomp : audio.slam) : null;
                feedback.Land(GroundContact,transform.rotation,1,1,stomp ? 0 : .21f*height*transform.lossyScale.x,
                    !audio || !audio.isActiveAndEnabled || clips == null || clips.Length == 0);
            }
            Contact?.Invoke(CurrentAttack);
        }

        void CombatTorso(ref float lift)
        {
            float d=drive, w=wind, r=rebound;
            float pitch,yaw,roll;
            Vector3 shift;
            if(CurrentAttack==Attack.Hook)
            {
                float swing=Ease(.43f,.86f,cancelling?cancelledAt:AttackAge);
                yaw=56*w-123*swing+14*rebound;
                pitch=10+8*w+12*d-8*follow;
                roll=-9*w+22*d;
                shift=new Vector3(.064f*w-.129f*d,-.064f-.023f*w+.031f*d,-.055f*w+.125f*d);
            }
            else if(CurrentAttack==Attack.Slam)
            {
                yaw=0;
                roll=0;
                pitch=12-30*w+107.8f*d-10*r-6*follow;
                shift=new Vector3(0,-.069f+.057f*w-.2275f*d+.016f*r+.04f*follow,-.055f*w+.166f*d);
            }
            else
            {
                yaw=-15*w+29*d;
                roll=10*w-20*d;
                pitch=11-20*w+44*d-11*r;
                shift=new Vector3(-.115f*w+.17f*d,-.045f+.02f*w-.09f*d+.03f*r,.066f*d);
            }
            float a=attackWeight;
            lift*=1-a;
            bones[0].localPosition=Vector3.Lerp(bones[0].localPosition,pelvis+height*shift,a);
            BlendLocal(0,0,.25f*yaw,.24f*roll);
            BlendLocal(1,.58f*pitch,.43f*yaw,.43f*roll);
            BlendLocal(2,.42f*pitch,.32f*yaw,.33f*roll);
            BlendLocal(3,Mathf.Clamp(-.75f*pitch+7,-38,19),-.68f*yaw,-.5f*roll);
        }

        void BlendLocal(int i,float x,float y,float z) =>
            bones[i].localRotation=Quaternion.Slerp(bones[i].localRotation,Quaternion.Euler(x,y,z),attackWeight);

        void CombatArm(int arm,int side)
        {
            float w=wind, d=drive, r=rebound;
            float upper,fore,spread,inward;
            float tuck=0;
            if(CurrentAttack==Attack.Slam)
            {
                float arc=w*(1-attackWeight);
                upper=14+132*w-59*d+11*r-112*arc;
                fore=48+139*w-95*d+7*r-94*arc;
                // Carry the elbows forward and lead with the little-finger edge of each fist.
                // Release the tuck before ground contact, including during a cancellation.
                float t=cancelling ? cancelledAt : AttackAge;
                tuck=Hold(t,.18f,.78f,.81f,ContactTime-.02f)*attackWeight;
                upper-=25*tuck;
                fore-=24*tuck;
                spread=.48f-.28f*w+.15f*d+.08f*tuck;
                inward=-.31f+.33f*d-.205f*tuck;
            }
            else if(CurrentAttack==Attack.Hook && side>0)
            {
                upper=15-38*w+100*d-23*follow;
                fore=60+21*w+28*d-23*follow;
                spread=.63f+.82f*w-1.25f*d;
                inward=-.18f-.39f*d;
            }
            else if(CurrentAttack==Attack.Hook)
            {
                upper=28+26*w-83*d;
                fore=100+24*w-71*d;
                spread=.5f;
                inward=-.45f+.58f*d;
            }
            else
            {
                upper=7+side*41*w-side*65*d;
                fore=54+side*53*w-side*75*d;
                spread=.55f+.89f*w-.71f*d;
                inward=.46f*w-.53f*d;
            }
            Quaternion shoulder=bones[arm+1].rotation, elbow=bones[arm+2].rotation;
            BlendLocal(arm,0,-side*(10*d+37*tuck),side*(9*w+4*r+25*tuck));
            CombatBone(arm+1,side*spread,upper,shoulder,-side*105*tuck);
            CombatBone(arm+2,side*inward,fore,elbow,-side*154*tuck);
            BlendLocal(arm+3,0,-side*6,-side*5);
            BlendLocal(arm+4,0,0,-side*(CurrentAttack==Attack.Stomp?49:83+33*tuck));
        }

        void CombatBone(int i,float x,float angle,Quaternion from,float roll)
        {
            float rad=angle*Mathf.Deg2Rad;
            var dir=new Vector3(x,-Mathf.Cos(rad),Mathf.Sin(rad));
            var target=bones[2].rotation*Quaternion.FromToRotation(bones[i+1].localPosition,dir);
            // Apply axial roll after blending so an interrupted lift cannot
            // switch the shortest path through the shoulder or elbow.
            Quaternion pose=Quaternion.Slerp(from,target,attackWeight);
            if (roll!=0) pose*=Quaternion.AngleAxis(roll,bones[i+1].localPosition);
            bones[i].rotation=pose;
        }

        internal float CombatExpression(out float roar)
        {
            roar=CurrentAttack==Attack.Slam ? .25f+.72f*wind-.67f*drive :
                .11f+.56f*drive-.48f*follow+.16f*wind;
            return attackWeight;
        }
    }
}
