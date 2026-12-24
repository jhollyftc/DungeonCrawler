using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DungeonGen
{
    public sealed partial class CoopSession
    {
        readonly Dictionary<Rigidbody,int> carryKeys=new();
        PlayerCarry hands;
        Carryable remoteHold, requested;
        Rigidbody remoteBody;
        CollisionDetectionMode oldDetection;
        Vector3 gripPoint;
        Quaternion gripRotation;
        int localTurn,remoteTurn,lastGrip;
        float requestUntil;
        bool granted;
        static bool Sharing=>Live && current.ready && !current.changing && current.peerReady;

        void ResetHands()
        {
            FreeRemote();
            requested=null;
            carryKeys.Clear();
            localTurn=remoteTurn=lastGrip=0;
            requestUntil=0;
            sounds.Clear();
        }
        internal static bool Cut(VineBarrier barrier,Vector3 point,Vector3 direction,int index,int joint)
        {
            if(!Sharing)return false;
            var s=current;
            s.Send(Msg.Cut,w=>{
                w.Write(s.Register(barrier));Write(w,point);Write(w,direction);
                w.Write(index);w.Write(joint);
            });
            return !s.host;
        }
        internal static void Detached(CrawlwayGrate grate,Carryable loose)
        {
            if(!Sharing)return;
            var s=current;
            int key=s.Register(grate);
            if(loose && !s.ids.ContainsKey(loose))
            {
                // Use the socket's identity. The detached metal can be at different
                // positions by the time each peer attaches its Rigidbody.
                int prop=key^0x45b78cd;
                while(s.objects.ContainsKey(prop))prop++;
                s.objects[prop]=loose;s.ids[loose]=prop;
                if(loose.Body)
                {
                    s.carryKeys[loose.Body]=prop;
                    if(!s.bodies.Contains(loose.Body))s.bodies.Add(loose.Body);
                }
            }
            if(s.replay==0)s.Send(Msg.Grate,w=>w.Write(key));
        }
        internal static bool CanLift(PlayerCarry owner,Carryable item)
        {
            if(!Live)return true;
            var s=current;
            if(!Sharing || s.remoteHold==item || owner!=s.hands || Down)return false;
            if(s.granted)return true;
            if(!s.host && s.requested && Time.unscaledTime<s.requestUntil)return false;
            s.requested=item;s.requestUntil=Time.unscaledTime+3;
            int turn=++s.localTurn;
            s.Send(Msg.Hold,w=>{w.Write(s.Register(item));w.Write(turn);w.Write(false);});
            return s.host;
        }
        void Acquire(Carryable item,int turn)
        {
            if(!item || !item.Body || item.Body.isKinematic)return;
            FreeRemote();
            remoteTurn=turn;lastGrip=0;remoteHold=item;remoteBody=item.Body;
            gripPoint=remoteBody.position;gripRotation=remoteBody.rotation;
            oldDetection=remoteBody.collisionDetectionMode;
            remoteBody.collisionDetectionMode=CollisionDetectionMode.Discrete;
            remoteBody.isKinematic=true;
        }
        void FreeRemote()
        {
            if(remoteBody)
            {
                remoteBody.isKinematic=false;
                remoteBody.collisionDetectionMode=oldDetection;
                remoteBody.WakeUp();
            }
            remoteBody=null;remoteHold=null;
        }
        void SendGrip()
        {
            if(!hands || !hands.Held || !hands.Held.Body)return;
            if(Down){hands.Drop();return;}
            var rb=hands.Held.Body;
            Send(Msg.Held,w=>{
                w.Write(Register(hands.Held));w.Write(localTurn);w.Write(sent);
                Write(w,rb.position);Write(w,rb.rotation.eulerAngles);
            },true);
        }
        internal static void Released(Carryable item,bool thrown)
        {
            if(!Sharing || !item.Body)return;
            var s=current;
            var rb=item.Body;
            s.requested=null;
            s.Send(Msg.Release,w=>{
                w.Write(s.Register(item));w.Write(s.localTurn);
                Write(w,rb.position);Write(w,rb.rotation.eulerAngles);
                Write(w,rb.linearVelocity);Write(w,rb.angularVelocity);w.Write(thrown);
            });
            if(s.host)s.activeUntil[rb]=s.frame+12;
        }
        internal static void Toss(int index)
        {
            if(Sharing)current.Send(Msg.Toss,w=>w.Write(index));
        }
        internal static void Shove(PushableProp prop,Vector3 p,Vector3 dir,float force,bool burst)
        {
            if(!Sharing || !Guest || current.replay!=0)return;
            current.Send(Msg.Shove,w=>{
                w.Write(current.Register(prop));Write(w,p);Write(w,dir);w.Write(force);w.Write(burst);
            },!burst);
        }
        void ReadAction(Msg op,BinaryReader b)
        {
            if(op==Msg.Toss){rig.TossBottle(b.ReadInt32(),combatAudio?combatAudio.CombatGroup:null);return;}
            if(op==Msg.Sound){Hear(b);return;}
            int id=b.ReadInt32();
            if(!objects.TryGetValue(id,out var obj) || !obj)return;
            if(op==Msg.Shove && host && obj is PushableProp prop)
            {
                var point=Read(b);var direction=Read(b);float force=b.ReadSingle();bool burst=b.ReadBoolean();
                if(!Valid(point,6) || !Valid(prop.transform.position,8) || !(direction.sqrMagnitude<5 && force>0 && force<900))return;
                if(prop.TryGetComponent<PropPhysicsSleep>(out var sleeper))sleeper.Wake();
                if(burst)prop.PushBurst(point,direction,force);
                else prop.Push(point,direction,force);
                return;
            }
            if(op==Msg.Cut && obj is VineBarrier vine)
            {
                var point=Read(b);var direction=Read(b);
                int index=b.ReadInt32(),joint=b.ReadInt32();
                if(!(direction.sqrMagnitude<100))return;
                if(!host)vine.Sever(index,joint,direction);
                else if(remoteHP>0 && Valid(point,5) && (point-vine.transform.position).sqrMagnitude<36)
                    vine.Chop(point,direction);
                return;
            }
            if(op==Msg.Grate && obj is CrawlwayGrate grate)
            {
                if(!host || Valid(grate.transform.position,7))
                {
                    replay++;
                    try{grate.DetachRemote();}finally{replay--;}
                }
                return;
            }
            if(obj is not Carryable item || !item.Body)return;
            int turn=b.ReadInt32();
            if(op==Msg.Hold)
            {
                if((!host || Valid(item.Body.position,7)) && item.TryGetComponent<PropPhysicsSleep>(out var sleeper))
                    sleeper.Wake();
                if(host)
                {
                    if(remoteHold || !Valid(item.Body.position,7) || item.Body.isKinematic ||
                        !item.isActiveAndEnabled || remoteHP<=0 || hands && hands.Held==item)
                    {
                        Send(Msg.CancelHold,w=>{w.Write(id);w.Write(turn);});
                        return;
                    }
                    Acquire(item,turn);
                    Send(Msg.Hold,w=>{w.Write(id);w.Write(turn);w.Write(true);});
                }
                else if(b.ReadBoolean())
                {
                    granted=true;
                    try
                    {
                        if(!hands || requested!=item || turn!=localTurn || !hands.TryPickUp(item))
                            Send(Msg.CancelHold,w=>{w.Write(id);w.Write(turn);});
                    }
                    finally{granted=false;requested=null;}
                }
                else Acquire(item,turn);
                return;
            }
            if(op==Msg.CancelHold)
            {
                if(host && item==remoteHold && turn==remoteTurn)FreeRemote();
                if(!host && requested==item && turn==localTurn)requested=null;
                return;
            }
            if(!remoteBody || item!=remoteHold || turn!=remoteTurn)return;
            if(op==Msg.Held)
            {
                int tick=b.ReadInt32();if(tick<=lastGrip)return;
                var p=Read(b);var angles=Read(b);
                if(!Valid(p,7) || !(angles.sqrMagnitude<400000))return;
                lastGrip=tick;gripPoint=p;gripRotation=Quaternion.Euler(angles);
            }
            else if(op==Msg.Release)
            {
                var p=Read(b);var angles=Read(b);var speed=Read(b);var spin=Read(b);bool thrown=b.ReadBoolean();
                var body=remoteBody;
                FreeRemote();
                if(!(Valid(p,7) && angles.sqrMagnitude<400000 && speed.sqrMagnitude<2500 && spin.sqrMagnitude<10000))return;
                body.position=p;body.rotation=Quaternion.Euler(angles);
                body.linearVelocity=speed;body.angularVelocity=spin;
                if(host)
                {
                    activeUntil[body]=frame+12;
                    if(thrown)body.GetComponent<ThrownDamage>()?.Arm(peer.gameObject);
                }
            }
        }
    }
}
