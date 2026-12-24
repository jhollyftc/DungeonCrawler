using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace DungeonGen
{
    public sealed partial class CoopSession
    {
        readonly List<Component> pending=new();
        readonly List<Rigidbody> bodies=new();
        readonly Dictionary<Rigidbody,int> bodyTicks=new();
        internal static void Created(Component c)
        {
            if(Live && current.ready && !current.changing)current.pending.Add(c);
        }
        void RefreshObjects()
        {
            foreach(var c in pending)if(c && c!=partner && c!=self)Register(c);
            pending.Clear();
        }
        internal static void Push(PhysicsDoor door,Vector3 point,Vector3 direction,float strength)
        {
            if(!Guest || !current.ready)return;
            current.Send(Msg.Push,w=>{w.Write(current.Register(door));Write(w,point);Write(w,direction);w.Write(strength);},true);
        }
        internal static void Drop(WeaponPickup item)
        {
            if(!Live || !current.ready || !item.weapon)return;
            current.Send(Msg.Drop,w=>{
                w.Write(current.Register(item));w.Write(item.weapon.name);
                Write(w,item.transform.position);Write(w,item.transform.eulerAngles);
            });
        }
        internal static void Manifest(Vector3 p,Vector3 wall,int mask,int side,int voice,bool guestTarget)
        {
            if(Live && current.host && current.ready)
                current.Send(Msg.Shade,w=>{w.Write(guestTarget);Write(w,p);Write(w,wall);w.Write(mask);w.Write(side);w.Write(voice);});
        }
        internal static void Shoot(Vector3 p,Vector3 velocity)
        {
            if(Live && current.ready)current.Send(Msg.Arrow,w=>{Write(w,p);Write(w,velocity);});
        }
        void Cast(WeaponDefinition.Power power,Vector3 p,Vector3 end,float radius,WeaponDefinition.Edge edge)
        {
            if(ready && replay==0)Send(Msg.Effect,w=>{
                w.Write((byte)power);Write(w,p);Write(w,end);w.Write(radius);w.Write((byte)edge);
            });
        }
        internal static void Mark(Vector3Int cell,int type,string note,Vector2? precise)
        {
            if(!Live || !current.ready)return;
            current.Send(Msg.Mark,w=>{
                Write(w,cell);w.Write(type);w.Write(note);w.Write(precise.HasValue);
                if(precise.HasValue)Write(w,precise.Value);
            });
        }
        bool Valid(Vector3 p,float reach=65)=>peer && (p-destination).sqrMagnitude<reach*reach;
        internal static bool Predicting=>Guest && current.replay==0;
        internal static void Strike(Component source,int move,bool wounded=false,float side=1)
        {
            if(!Live || !current.host || !current.ready || !source.TryGetComponent<Health>(out var life))return;
            current.Send(Msg.Strike,w=>{
                w.Write(current.Register(life));w.Write(move);w.Write(wounded);w.Write(side);
            });
        }
        void PlayStrike(BinaryReader b)
        {
            if(host || !actors.TryGetValue(b.ReadInt32(),out var a) || !a.life || a.life.IsDead)return;
            int move=b.ReadInt32();bool wounded=b.ReadBoolean();float side=b.ReadSingle();
            var h=a.life;
            replay++;
            try
            {
                if(move==-1 && h.TryGetComponent<MeleeAttack>(out var melee))melee.TryAttack();
                else if(h.TryGetComponent<SlimeCombat>(out var slime))slime.PlayMove((SlimeCombat.Move)move,wounded?local.transform:peer);
                else if(h.TryGetComponent<SkeletonCombat>(out var bones))
                {
                    bones.PlayMove((SkeletonCombat.Move)move);
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
                    if(simulate)Debug.Log("[Probe] received attack "+bones.Current);
#endif
                }
                else if(h.TryGetComponent<KoboldEncounter>(out var kobold))kobold.PlayMove((KoboldBodyLanguage.Attack)move);
                else if(h.TryGetComponent<OgreEncounter>(out var ogre))ogre.PlayMove((OgreBodyLanguage.Attack)move);
                else if(h.TryGetComponent<GoblinBodyLanguage>(out var goblin))goblin.Combat?.Begin((GoblinCombat.Move)move,wounded,side);
            }
            finally{replay--;}
        }
        void ReadEvent(Msg op,BinaryReader b)
        {
            if(op==Msg.Strike){PlayStrike(b);return;}
            if(op==Msg.Mark)
            {
                var cell=Vector3Int.RoundToInt(Read(b));int type=b.ReadInt32();string note=b.ReadString();
                Vector2? point=b.ReadBoolean()?(Vector2)Read(b):(Vector2?)null;
                if(note.Length<=256 && type>=-1 && type<6 && cell.sqrMagnitude<1000000)
                    FindAnyObjectByType<DungeonMapper>()?.ReceivePin(cell,type,note,point);
                return;
            }
            if(op==Msg.Shade && !host)
            {
                var root=FindAnyObjectByType<ShadowAmbush>();
                bool mine=b.ReadBoolean();
                if(root)ShadowSpirit.Rise(root.transform,mine?self:partner,mine?local.cam:eye,Read(b),Read(b),b.ReadInt32(),b.ReadInt32(),b.ReadInt32());
                return;
            }
            if(op==Msg.Effect)
            {
                var power=(WeaponDefinition.Power)b.ReadByte();
                var start=Read(b);var end=Read(b);float r=b.ReadSingle();var edge=(WeaponDefinition.Edge)b.ReadByte();
                if(!Valid(start) || !Valid(end) || !(r>=0 && r<12) || (int)power>9 || (int)edge>7)return;
                replay++;try{PlayerMelee.ReplaySpell(power,start,end,r,edge);}finally{replay--;}
                return;
            }
            if(op==Msg.Arrow)
            {
                var p=Read(b);var velocity=Read(b);
                var bow=local.GetComponentInChildren<PlayerBow>(true);
                if(!bow || !bow.arrowPrefab || !Valid(p,5) || !(velocity.sqrMagnitude>0 && velocity.sqrMagnitude<40000))return;
                var go=Instantiate(bow.arrowPrefab,p,Quaternion.LookRotation(velocity));
                if(go.TryGetComponent<Arrow>(out var arrow))arrow.enabled=false;
                foreach(var collider in go.GetComponentsInChildren<Collider>())collider.enabled=false;
                if(go.TryGetComponent<Rigidbody>(out var rb)){rb.isKinematic=false;rb.linearVelocity=velocity;}
                Destroy(go,1.4f);
                return;
            }
            if(op==Msg.Drop)
            {
                int id=b.ReadInt32();
                if(objects.TryGetValue(id,out var existing) && existing)return;
                if(!weapons.TryGetValue(b.ReadString(),out var weapon) || !weapon.worldPrefab)return;
                var pos=Read(b);var angles=Read(b);
                if(!Valid(pos,6) || !(angles.sqrMagnitude<400000))return;
                var go=Instantiate(weapon.worldPrefab,pos,Quaternion.Euler(angles));
                if(!go.TryGetComponent<WeaponPickup>(out var pickup))pickup=go.AddComponent<WeaponPickup>();
                pickup.weapon=weapon;
                ids[pickup]=id;objects[id]=pickup;
                if(go.TryGetComponent<Rigidbody>(out var rb))bodies.Add(rb);
                return;
            }
            if(op==Msg.Push && host)
            {
                if(!objects.TryGetValue(b.ReadInt32(),out var obj) || obj is not PhysicsDoor door || !door)return;
                var p=Read(b);var dir=Read(b);float power=b.ReadSingle();
                if(Valid(p,6) && Valid(door.transform.position,7) && dir.sqrMagnitude<5 && power>0 && power<900)
                    door.Push(p,dir,power);
                return;
            }
            if(op==Msg.Bodies && !host)
            {
                int tick=b.ReadInt32();
                while(b.BaseStream.Position<b.BaseStream.Length)
                {
                    int key=b.ReadInt32();var p=Read(b);var angles=Read(b);
                    if(!objects.TryGetValue(key,out var obj) || !obj || !obj.TryGetComponent<Rigidbody>(out var rb))continue;
                    if(hands && hands.Held && hands.Held.Body==rb || remoteBody==rb)continue;
                    if(bodyTicks.TryGetValue(rb,out int seen) && seen>=tick)continue;
                    bodyTicks[rb]=tick;
                    if(rb.isKinematic && rb.TryGetComponent<PropPhysicsSleep>(out var sleeper))sleeper.Wake();
                    if(!rb.isKinematic && p.sqrMagnitude<1e8f && angles.sqrMagnitude<400000)
                    {
                        rb.position=p;
                        rb.rotation=Quaternion.Euler(angles);
                    }
                }
                return;
            }
            ReadUse(op,b);
        }
        readonly Dictionary<Rigidbody,int> activeUntil=new();
        void SendBodies()
        {
            foreach(var rb in bodies)
            {
                if(!rb || rb.isKinematic || !rb.gameObject.activeInHierarchy)continue;
                if(!rb.IsSleeping() && rb.linearVelocity.sqrMagnitude+rb.angularVelocity.sqrMagnitude>.001f)activeUntil[rb]=frame+7;
                if(!activeUntil.TryGetValue(rb,out int until) || until<frame)continue;
                Component c=rb.GetComponent<PhysicsDoor>();
                if(!c)c=rb.GetComponent<WeaponPickup>();
                if(!c)c=rb.GetComponent<Health>();
                if(!c)c=rb.GetComponent<PushableProp>();
                if(!carryKeys.TryGetValue(rb,out int id) && (!c || !ids.TryGetValue(c,out id)))continue;
                Send(Msg.Bodies,w=>{w.Write(frame);w.Write(id);Write(w,rb.position);Write(w,rb.rotation.eulerAngles);},true);
            }
        }
    }
}
