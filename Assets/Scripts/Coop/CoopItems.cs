using System.IO;
using UnityEngine;
namespace DungeonGen
{
    public sealed partial class CoopSession
    {
        static bool Loot(Component c)=>c is GrottoBloom || c is WeaponPickup || c is HealingFlask || c is LockpickPickup;
        static bool Toggle(Component c)=>c is ArchiveSkull || c is Lever;
        internal static bool Intercept(IInteractable item)
        {
            if(!Live || !current.ready || !(item is Component c))return false;
            var s=current;
            if(Toggle(c)){Publish(c);return false;}
            if(!Loot(c))return false;
            int key=s.Register(c);
            if(s.reservations.TryGetValue(key,out float until) && Time.unscaledTime<until)return true;
            if(s.host)return false;
            s.reservations[key]=Time.unscaledTime+2;
            s.Send(Msg.Claim,w=>w.Write(key));
            return true;
        }
        internal static void Taken(Component c)
        {
            if(Live && current.ready)current.Send(Msg.Taken,w=>w.Write(current.Register(c)));
        }
        internal static void Publish(Component c,float value=0)
        {
            if(!Live || !current.ready || current.replay>0)return;
            current.Send(Msg.Use,w=>{w.Write(current.Register(c));w.Write(value);});
        }
        void ReadUse(Msg op,BinaryReader b)
        {
            if(!objects.TryGetValue(b.ReadInt32(),out var c) || !c)return;
            int id=ids[c];
            if(op==Msg.Grant && !host && Loot(c) && reservations.Remove(id))
            {
                if(!Down)((IInteractable)c).Interact(local.transform);
                return;
            }
            if(host && (!peer || (peer.position-c.transform.position).sqrMagnitude>49))return;
            if(op==Msg.Claim && host && Loot(c) && c is Behaviour item && item.isActiveAndEnabled)
            {
                reservations[id]=Time.unscaledTime+3;
                Send(Msg.Grant,w=>w.Write(id));
            }
            if(op==Msg.Taken && Loot(c) && (!host || reservations.Remove(id)))
            {
                if(c is GrottoBloom bloom)bloom.Deplete();
                else {c.gameObject.SetActive(false);Destroy(c.gameObject);}
            }
            if(op!=Msg.Use)return;
            float arg=b.ReadSingle();
            if(!(Mathf.Abs(arg)<=360))return;
            replay++;
            try
            {
                if(c is PhysicsDoor door)door.Unlock();
                else if(c is ChestHinge chest)chest.SyncOpen(arg,peer);
                else if(c is HingedDoor hinge)hinge.SyncOpen(arg);
                else if(Toggle(c))((IInteractable)c).Interact(peer);
            }
            finally{replay--;}
        }
    }
}
