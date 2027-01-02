using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        // The same banks and fittings in both periods. The listening bells
        // face down the room, so their mouths stay visible from the wheel.
        static readonly Vector3 Valve=new(0,1.06f,-.16f);
        static readonly Vector3 RoseCentre=new(0,3.68f,6.86f);
        static Vector3 Mouth(int sign)=>new(2.25f*sign,1.34f,-.3f);
        ChannelHall channelHall,pastChannel;
        Beat beyondWater;
        int wheelMotion,channelPlays,bank=-1;
        float valvePosition,waterTime;
        bool hearing;

        // Looking at the wheel lets the player test the repetition themselves.
        // Return to the same choice after each turn without building more beats.
        bool TryWheelAgain(Beat listen)
        {
            var eye=lens.transform;
            var delta=Valve-eye.localPosition;
            if(delta.magnitude>2.15f || Vector3.Dot(eye.forward,delta.normalized)<.92f ||
                Vector3.Dot(eye.forward,(listen.aim-eye.localPosition).normalized)>
                Vector3.Dot(eye.forward,delta.normalized))return false;
            reticle.text="◇";
            tip.text="[ "+use+" ]   Turn the wheel back";
            help.text=(bank>0?"Listen at the right pipe":"Listen at the left pipe")+"   ·   Esc   Leave memory";
            if(accept || Input.GetKeyDown(use))
            {
                index=wheelMotion-1;
                Advance();
            }
            return true;
        }

        float ChannelPan(Vector3 location)=>.87f*Vector3.Dot(lens.transform.right,
            (location-lens.transform.localPosition).normalized);

        AudioSource RunningWater(string name,float rate)
        {
            var flow=gameObject.AddComponent<AudioSource>();
            flow.ignoreListenerPause=true;
            flow.loop=true;
            flow.clip=Resources.Load<AudioClip>(name);
            flow.volume=0;
            flow.pitch=rate;
            flow.Play();
            return flow;
        }

        void ChannelLine(string key,float volume,float room,float pan,float trim=0)
        {
            voice.clip=Clip(key);
            voice.time=trim;
            voice.volume=volume;
            voice.pitch=1;
            voice.panStereo=pan;
            voice.Play();
            if(room<=0)return;
            var tail=channels[nextChannel++%(channels.Length-2)];
            tail.clip=Clip(key+"Room");
            tail.time=trim;
            tail.volume=room;
            tail.pitch=1;
            tail.panStereo=pan*.22f;
            tail.Play();
        }

        void Plea()
        {
            Scene(5.34f,null,()=>{
                ++channelPlays;
                hearing=true;
                ChannelLine("Matthias",.94f,.23f,ChannelPan(Mouth(bank)),.14f);
            },t=>{
                string source=bank<0?"Left pipe":"Right pipe";
                string line=t<.45f || t>4.88f?"":t<2.01f?"Please…":
                    t<3.01f?"[shallow breath]":"Could I have some water?";
                caption.text=line.Length==0?"":source+"   ·   "+line;
            });
            Scene(1.46f,null,()=>hearing=false);
        }

        void Channel()
        {
            muted=true;
            walk=new Rect(-7,-7,14,6.78f);
            startAt=new(0,1.57f,-5.7f);
            startFocus=new(-.7f,1.46f,.2f);
            channelHall=ChannelHall.Make(stage,false);
            pastChannel=ChannelHall.Make(stage,true);
            var now=channelHall.transform;
            var then=pastChannel.transform;
            var works=Fittings(now,false);
            var clean=Fittings(then,true);
            SetLayer(now);
            SetLayer(then);
            then.localPosition=Vector3.right*60;
            then.gameObject.SetActive(false);
            lens.transform.SetParent(now,false);
            Dust();

            var flow=RunningWater("FountainCurrent",.79f);
            var spray=RunningWater("FountainTrickle",.9f);
            float wash=1,volume=0,pan=0,nextDrop=6.35f;
            atmosphere+=dt=>{
                volume=Lerp(volume,hearing?.18f:1,1-Exp(-dt*(hearing?2.7f:1.15f)));
                float wet=volume*phase*wash;
                flow.volume=.041f*wet;
                spray.volume=.023f*wet;
                pan=Lerp(pan,ChannelPan(Vector3.Lerp(Mouth(-1),Mouth(1),valvePosition)),dt*9);
                spray.panStereo=pan;
                if(hearing)voice.panStereo=ChannelPan(Mouth(bank));
                if(clock>nextDrop && !hearing && !leaving && Waiting)
                {
                    Sound("DungeonAtmosphere/Drop3",.17f,-.58f*Cos(clock));
                    nextDrop=clock+7.3f+Sin(clock)*2;
                }
                waterTime+=dt*(2*valvePosition-1);
                float breath=hearing?Exp(-Pow((age-2.36f)*4.2f,2)):0;
                works.Flow(valvePosition,clock,waterTime,breath);
                clean.Flow(valvePosition,clock,waterTime);
            };

            // A single half-heard word draws the player to the near bank.
            Scene(2.32f,null,()=>{
                ChannelLine("Matthias",.32f,0,ChannelPan(Mouth(-1)),.14f);
            },t=>{
                voice.panStereo=ChannelPan(Mouth(-1));
                voice.volume=.32f*(1-SmoothStep(0,1,InverseLerp(1.16f,1.63f,t)));
                if(t>=1.63f && voice.isPlaying)voice.Stop();
                caption.text=t<.5f || t>1.86f?"":"In the distance   ·   Please…";
            });
            Act("Listen to the left pipe",Mouth(-1),null,2.06f);
            DriftTo(new(-2.25f,1.49f,-1.39f),Mouth(-1),55,1.27f);
            Plea();
            Scene(1.02f,null,()=>atCounter=false,t=>{
                float u=SmoothStep(0,1,t/1.02f);
                height=Lerp(1.49f,1.57f,u);
                lens.fieldOfView=Lerp(55,61,u);
            });
            Act("Turn the sluice wheel",Valve,null,2.15f);
            wheelMotion=beats.Count;
            Scene(4.74f,null,()=>{
                Sound("ChannelWheel",.64f,ChannelPan(Valve));
                bank=-bank;
            },t=>{
                float f=Clamp01(t/2.75f);
                float pull=SmoothStep(0,1,f)+.013f*Sin(f*6*PI)*Sin(f*PI);
                valvePosition=bank>0?pull:1-pull;
                caption.text=t<1.23f?"[iron strains]":t<3.74f?
                    (bank>0?"The current shifts to the right.":"The current shifts to the left."):"";
                wash=1-.75f*SmoothStep(0,1,InverseLerp(2.74f,4.14f,t));
            });
            Plea();
            Scene(2.13f,null,()=>Sound("DungeonAtmosphere/Drop3",.23f,ChannelPan(Mouth(bank))),
                t=>wash=Lerp(.25f,1,t/2.13f));
            Act("Listen beyond the water",Mouth(1),null,2.16f,start:()=>beyondWater.aim=Mouth(bank));
            beyondWater=beats[^1];

            // The bell and steps belong to the Chapel above. Let the listener
            // turn freely, even looking away from the Rose during either change.
            float rise=0,turn=0,last=0;
            Scene(5.94f,null,()=>{
                Sound("ChannelChapel",.5f);
                var aim=Quaternion.LookRotation(RoseCentre-lens.transform.localPosition).eulerAngles;
                rise=DeltaAngle(pitch,aim.x);
                turn=DeltaAngle(yaw,aim.y);
            },t=>{
                float u=SmoothStep(0,1,InverseLerp(.18f,2.86f,t));
                pitch=Clamp(pitch+rise*(u-last),-83,85);
                yaw+=turn*(u-last);
                last=u;
                Pose();
                wash=Lerp(1,.12f,Clamp01(t/2));
                caption.text=t<2.56f?"[a bell overhead]":t<5.17f?"[footsteps on stone above]":"";
                if(t>.53f)ChangeRoom(then,RoseCentre,Clamp01((t-.53f)/4.76f),false);
            });
            Scene(4.48f,null,()=>ChannelLine("ChannelEleanor",.71f,.34f,0),t=>{
                caption.text=t<.32f || t>3.57f?"":"A woman above   ·   Everyone deserves a name.";
                voice.panStereo=.37f*ChannelPan(RoseCentre);
            });
            Scene(2.36f);
            Scene(5.18f,null,()=>Sound("Moss/VeilDepart",.13f),t=>{
                ChangeRoom(now,RoseCentre,t/5.18f,true);
                wash=Lerp(.12f,.43f,t/5.18f);
            });
            Scene(1.8f);
            Scene(3.6f,null,()=>Sound("OfficeDrop",.56f,ChannelPan(Mouth(bank))));
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal Vector3 ReviewAim=>beats[index].aim;
        internal Vector3 ReviewWheel=>Valve;
        internal bool ChannelRestored=>lens.transform.parent==pastChannel.transform;
        internal int ChannelPlays=>channelPlays;
        internal void ReviewTurn()=>accept=true;
        internal void ReviewChannelPose(Vector3 eye,Vector3 aim)
        {
            if((eye-lens.transform.localPosition).sqrMagnitude>1e-6f && clock>=stepTime)
            {
                Boot(.24f);
                stepTime=clock+.53f;
            }
            Look(eye,aim);
            Pose();
        }
#endif
    }
}
