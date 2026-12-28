using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Gameplay light is sampled once per player, never per observer. Fixed lamps
    // retain their authored output even if the renderer retires their shadows.
    [DisallowMultipleComponent]
    public sealed class PlayerExposure : MonoBehaviour
    {
        struct Lamp
        {
            public Light light;
            public Vector3 position;
            public float power, range;
            public bool fixedLamp;
            public WallEmber ember;
        }

        static readonly List<Lamp> lamps=new();
        static readonly List<PlayerExposure> players=new();
        readonly Vector3[] points=new Vector3[6];
        readonly float[] weights=new float[6];
        Transform eye;
        FirstPersonController motor;
        PlayerTorch torch;
        int blockers;
        float noiseUntil, next, previousTime, lift, remoteSpeed, remoteLift;
        Vector3 previous;
        bool remoteCrouch;
        internal float Light01 {get;private set;}
        internal float Motion {get;private set;}
        internal bool Low => motor ? motor.IsCrouching : remoteCrouch;
        internal float Noise {get;private set;}
        internal float Raised => lift;
        internal float AmbushUntil {get;private set;}

        internal void TryAmbush(Transform victim,ref DamageInfo hit)
        {
            if(!Low || hit.type!=DamageType.Melee || !victim.TryGetComponent<NpcBrain>(out var brain)
                || !brain.isActiveAndEnabled || brain.IsAlerted || brain.Disarmed ||
                !victim.TryGetComponent<NpcPerception>(out var senses) || !senses.isActiveAndEnabled ||
                senses.SeesTarget || senses.Awareness01>=.85f || Time.time<senses.GuardedUntil)return;
            var delta=transform.position-victim.position;
            if(delta.sqrMagnitude>3.15f*3.15f)return;
            delta.y=0;
            if(Vector3.Dot(delta.normalized,victim.forward)>-.60f)return;
            hit.amount*=2.5f;
            hit.poiseDamage*=2;
            AmbushUntil=Time.time+.55f;
        }
        internal float Exposure => Mathf.Max(lift,Light01*(Low?.69f:1));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSources(){lamps.Clear();players.Clear();}

        internal static void Register(Light source,bool fixedLamp=false)
        {
            if (!source) return;
            lamps.Add(new Lamp {light=source,position=source.transform.position,ember=fixedLamp?source.GetComponent<WallEmber>():null,
                power=source.intensity,range=source.range,fixedLamp=fixedLamp});
        }

        void OnEnable()
        {
            motor=GetComponent<FirstPersonController>();
            blockers=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            players.Add(this);
            if(motor)NoiseBus.OnNoise+=HearSelf;
            previousTime=-1;
        }
        void OnDisable()
        {
            players.Remove(this);
            NoiseBus.OnNoise-=HearSelf;
        }
        void HearSelf(NoiseEvent e)
        {
            if (e.source && e.source.IsChildOf(transform) && e.faction==Faction.Player)
            {
                Noise=Mathf.Max(Noise,e.loudness);
                noiseUntil=Time.time+.16f;
            }
        }
        internal void Peer(Transform gaze,bool crouching,float signature)
        {
            eye=gaze;
            remoteCrouch=crouching;
            remoteLift=signature;
        }

        void LateUpdate()
        {
            if(Time.deltaTime<=0)return;
            if(motor)
            {
                eye=motor.cam;
                if (!torch) torch=GetComponent<PlayerTorch>();
                lift=torch && torch.isActiveAndEnabled && torch.torchLight && torch.torchLight.isActiveAndEnabled
                    ? torch.Signature : 0;
                if(Time.time>noiseUntil) Noise=Mathf.MoveTowards(Noise,0,Time.deltaTime*1.35f);
            }
            else lift=Mathf.MoveTowards(lift,remoteLift,Time.deltaTime*3);
            if(!eye || Time.time<next)return;
            next=Time.time+.1f;
            Sample(eye.position);
        }

        void Sample(Vector3 head)
        {
            float elapsed=Time.time-previousTime;
            bool warp=previousTime<0 || (head-previous).sqrMagnitude>4;
            if(!motor)
            {
                var delta=head-previous;
                delta.y=0;
                remoteSpeed=warp?0:delta.magnitude/Mathf.Max(.05f,elapsed);
            }
            float speed=motor?motor.StrideSpeed:remoteSpeed;
            Motion=Mathf.InverseLerp(.08f,motor?motor.sprintSpeed:3.55f,speed);
            previous=head;previousTime=Time.time;
            System.Array.Clear(weights,0,weights.Length);
            for(int i=lamps.Count-1;i>=0;i--)
            {
                var item=lamps[i];
                var light=item.light;
                if(!light)
                {
                    lamps[i]=lamps[lamps.Count-1];
                    lamps.RemoveAt(lamps.Count-1);
                    continue;
                }
                if(item.fixedLamp)
                {
                    if((head-item.position).sqrMagnitude>item.range*item.range)continue;
                    if(!light.gameObject.activeInHierarchy || (item.ember && item.ember.Out))continue;
                    Consider(head,item.position,item.power*(1-ShadeLight.Loss(item.position)),item.range);
                }
                else if(light.isActiveAndEnabled)
                    Consider(head,light.transform.position,light.intensity,light.range);
            }
            foreach(var other in players)
                if(other!=this && other.eye && other.lift>.25f)
                    Consider(head,other.eye.position,2.2f*other.lift,6);
            float sum=0;
            Vector3 chest=head-Vector3.up*(Low?.29f:.48f);
            for(int i=0;i<weights.Length && weights[i]>0 && sum<2.8f;i++)
            {
                var p=points[i];
                if(!Physics.Linecast(head,p,blockers,QueryTriggerInteraction.Ignore))sum+=weights[i]*.55f;
                if(!Physics.Linecast(chest,p,blockers,QueryTriggerInteraction.Ignore))sum+=weights[i]*.45f;
            }
            float value=1-Mathf.Exp(-sum);
            Light01=warp?value:Mathf.Lerp(Light01,value,1-Mathf.Exp(-elapsed*(value>Light01?13:6)));
        }

        void Consider(Vector3 eyePoint,Vector3 point,float power,float range)
        {
            float d=(eyePoint-point).sqrMagnitude;
            if(power<=0 || d>=range*range)return;
            float edge=1-d/(range*range);
            float w=power*2.15f*edge*edge/(1+d*.55f);
            if(w<.013f || w<=weights[^1])return;
            int i=weights.Length-1;
            while(i>0 && w>weights[i-1])
            {
                weights[i]=weights[i-1];points[i]=points[i-1];i--;
            }
            weights[i]=w;points[i]=point;
        }
    }
}
