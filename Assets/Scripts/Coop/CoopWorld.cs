using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    public sealed partial class CoopSession
    {
        class Actor
        {
            public int id, tick, damageTick;
            public Health life;
            public Vector3 position;
            public Quaternion rotation;
            public NavMeshAgent agent;
            public bool moving;
        }
        readonly Dictionary<int,Actor> actors=new();
        readonly Dictionary<Component,int> ids=new();
        readonly Dictionary<int,Component> objects=new();
        readonly Dictionary<string,WeaponDefinition> weapons=new();
        readonly Dictionary<int,float> reservations=new();
        readonly List<Actor> moving=new();
        string equipped;
        int frame, replay;
        float scan;
        void ResetWorld()
        {
            ResetHands();
            bodies.Clear();activeUntil.Clear();bodyTicks.Clear();pending.Clear();
            actors.Clear();ids.Clear();objects.Clear();moving.Clear();weapons.Clear();reservations.Clear();
            equipped=null;scan=0;sent=received=frame=0;rescue=wipe=0;rise=1;
        }
        static int Key(Component c)
        {
            // Stable across processes. Instance ids and runtime string hashes aren't.
            unchecked
            {
                int h=17;
                foreach(char ch in c.GetType().Name+"|"+c.name)h=h*31+ch;
                if(c is Health && c.transform.parent && (c.GetComponent<NpcBrain>() || c.GetComponent<NavMeshAgent>()))
                {
                    // Spawn order is stable within each generator container, even when patrols have started.
                    foreach(char ch in c.transform.parent.name)h=h*31+ch;
                    return h*31+c.transform.GetSiblingIndex();
                }
                // A captive pickup sways independently on each peer.
                var p=c.TryGetComponent<VinePrize>(out var prize)?prize.Anchor:c.transform.position;
                h=h*31+Mathf.RoundToInt(p.x*10);
                h=h*31+Mathf.RoundToInt(p.y*10);
                return h*31+Mathf.RoundToInt(p.z*10);
            }
        }
        int Register(Component c)
        {
            if(ids.TryGetValue(c,out int key))return key;
            key=Key(c);
            while(objects.TryGetValue(key,out var old) && old)key++;
            ids[c]=key;objects[key]=c;
            if(c is Carryable prop && prop.TryGetComponent<Rigidbody>(out var body))carryKeys[body]=key;
            if((c is Health || c is WeaponPickup || c is PhysicsDoor || c is PushableProp || c is Carryable) && c.TryGetComponent<Rigidbody>(out var rb) && !bodies.Contains(rb))
                bodies.Add(rb);
            if(c is Health h)
            {
                bool mobile=h.GetComponent<NpcBrain>() || h.GetComponent<NavMeshAgent>() ||
                    FactionMember.Of(h.transform)==Faction.Dungeon;
                var a=new Actor{id=key,life=h,agent=h.GetComponent<NavMeshAgent>(),moving=mobile};
                actors[key]=a;
                if(mobile)
                {
                    moving.Add(a);
                    if(host && !h.IsDead)h.ScaleForPair();
                }
            }
            return key;
        }
        void IndexWorld()
        {
            foreach(var c in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if(c==self || c==partner)continue;
                if(c is Health || c is IInteractable || c is PhysicsDoor || c is PushableProp || c is VineBarrier)Register(c);
            }
            foreach(var w in Resources.FindObjectsOfTypeAll<WeaponDefinition>())weapons[w.name]=w;
            Debug.Log($"[Coop] world {objects.Count} records {moving.Count} mobile");
        }
        void Equip(string item)
        {
            if(item==equipped)return;
            equipped=item;
            MeshFilter model=null;
            if(weapons.TryGetValue(item,out var w) && w && w.worldPrefab)
                model=w.worldPrefab.GetComponentInChildren<MeshFilter>(true);
            rig.SetWeapon(model?model:Resources.Load<CoopGear>("CoopGear").sword);
        }
        readonly List<Actor> batch=new(24);
        void SendWorld()
        {
            ++frame;
            SendBodies();
            batch.Clear();
            foreach(var a in moving)
            {
                if(!a.life || a.life.IsDead || !a.life.gameObject.activeInHierarchy)continue;
                if((a.life.transform.position-destination).sqrMagnitude>42*42 && (frame+a.id)%10!=0)continue;
                batch.Add(a);
                if(batch.Count==24)Flush();
            }
            if(batch.Count>0)Flush();
        }
        void Flush()
        {
            Send(Msg.Actors,w=>{
                w.Write(frame);w.Write((byte)batch.Count);
                foreach(var a in batch)
                {
                    w.Write(a.id);Write(w,a.life.transform.position);
                    w.Write(a.life.transform.eulerAngles.y);
                    w.Write(a.life.Current);w.Write(a.life.max);
                }
            },true);
            batch.Clear();
        }
        int matched,missed;
        void Snapshot(BinaryReader b)
        {
            int tick=b.ReadInt32(),n=b.ReadByte();
            for(int i=0;i<n;i++)
            {
                int key=b.ReadInt32();var p=Read(b);float angle=b.ReadSingle(),hp=b.ReadSingle(),max=b.ReadSingle();
                if(!actors.TryGetValue(key,out var a) || !a.life){if(missed++<3)Debug.Log($"[Coop] missing {key} at {p}");continue;}
                if(a.tick>=tick || a.life.IsDead || !(p.sqrMagnitude<1e8f))continue;
                if(a.tick==0)matched++;
                a.tick=tick;a.position=p;a.rotation=Quaternion.Euler(0,angle,0);
                if(tick>a.damageTick){a.life.max=max;a.life.SyncLife(hp);}
            }
        }
        void FollowActors(float k)
        {
            foreach(var a in moving)
            {
                if(a.tick==0 || !a.life || a.life.IsDead)continue;
                var tr=a.life.transform;
                var p=(a.position-tr.position).sqrMagnitude>4?a.position:Vector3.Lerp(tr.position,a.position,k);
                if(a.agent && a.agent.isActiveAndEnabled && a.agent.isOnNavMesh)a.agent.nextPosition=p;
                tr.SetPositionAndRotation(p,Quaternion.Slerp(tr.rotation,a.rotation,k));
            }
        }
        float nextPeerStone;
        internal static void CastStone(Vector3 start,Vector3 aim)
        {
            if(Sharing)current.Send(Msg.Stone,w=>{Write(w,start);Write(w,aim);});
        }
        internal static void SetEmber(WallEmber lamp,bool extinguish,bool received=false)
        {
            if(!Guest || received)lamp.SetOut(extinguish);
            if(Sharing && (!received || current.host))
                current.Send(Msg.Ember,w=>{Write(w,lamp.Wick);w.Write(extinguish);});
        }
        static void Blow(BinaryWriter w,DamageInfo d)
        {
            w.Write(d.amount);Write(w,d.point);Write(w,d.direction);w.Write((int)d.type);
            w.Write((int)d.element);w.Write(d.impulse);w.Write(d.poiseDamage);
        }
        static DamageInfo Blow(BinaryReader b)=>new DamageInfo{
            amount=b.ReadSingle(),point=Read(b),direction=Read(b),type=(DamageType)b.ReadInt32(),
            element=(WeaponDefinition.Power)b.ReadInt32(),impulse=b.ReadSingle(),poiseDamage=b.ReadSingle()};
        internal static bool Route(Health victim,DamageInfo d,bool periodic)
        {
            var s=current;
            if(!Live || !s.ready || s.changing)return false;
            if(victim==s.partner)
            {
                if(s.host && s.remoteHP>0 && (!d.instigator || FactionMember.Of(d.instigator.transform)!=Faction.Player))
                    s.Send(Msg.Hurt,w=>Blow(w,d));
                return true;
            }
            if(victim==s.self)
            {
                if(Down || d.instigator==s.peer.gameObject)return true;
                return !s.host && s.replay==0 && d.instigator && FactionMember.Of(d.instigator.transform)==Faction.Dungeon;
            }
            if(s.host)return false;
            if(d.type==DamageType.Thrown && d.instigator && d.instigator.GetComponentInParent<FirstPersonController>())return true;
            if(!periodic && s.replay==0 && !Down && d.instigator &&
                (d.instigator.GetComponentInParent<FirstPersonController>() || FactionMember.Of(d.instigator.transform)==Faction.Player))
                s.Send(Msg.Hit,w=>{w.Write(s.Register(victim));Blow(w,d);w.Write(d.openingStrike);});
            return true;
        }
        internal static bool Outcome(Health victim,DamageInfo blow,bool periodic,Vector3 site)
        {
            if(!Live || !current.ready || current.changing)return false;
            if(victim==current.self)return true;
            if(current.host && victim!=current.partner)
                current.Send(Msg.Result,w=>{w.Write(current.Register(victim));w.Write(victim.Current);Blow(w,blow);
                    w.Write((byte)victim.LastOutcome);w.Write(periodic);Write(w,site);w.Write(current.frame);w.Write(victim.max);});
            return false;
        }
        // The host decides which blows landed, who heard a cry and who fled.
        // Send only changes, leaving each client to animate its own eye material.
        internal static void GoblinTemper(Health life,GoblinBodyLanguage.Aggression level)
        {
            if (!Sharing || !current.host || !life || life.IsDead) return;
            current.Send(Msg.GoblinTemper,w=>{w.Write(current.Register(life));w.Write((byte)level);});
        }

        void ReadWorld(Msg op,BinaryReader b)
        {
            // Resolve reliable events against objects spawned since the previous registry scan.
            if(pending.Count!=0 && op!=Msg.Pose && op!=Msg.Actors)RefreshObjects();
            switch(op)
            {
                case Msg.GoblinTemper:
                    if (!host && actors.TryGetValue(b.ReadInt32(),out var guard) && guard.life &&
                        guard.life.TryGetComponent<GoblinBodyLanguage>(out var goblin))
                        goblin.SetTemper((GoblinBodyLanguage.Aggression)b.ReadByte());
                    return;
                case Msg.GoblinTalk:
                    if (!host) HearTalk(b);
                    return;
                case Msg.GoblinLine:
                    if (!host && actors.TryGetValue(b.ReadInt32(), out var actor) && actor.life &&
                        actor.life.TryGetComponent<NpcCombatAudio>(out var voice))
                        voice.Goblin?.HearPeer((GoblinLine)b.ReadByte());
                    return;
                case Msg.Ember:
                    var lamp=WallEmber.Find(Read(b));
                    bool extinguish=b.ReadBoolean();
                    if(lamp && (!host || (OtherEye && lamp.Reachable(OtherEye.position) &&
                        (extinguish || peerExposure.Raised>.5f))))SetEmber(lamp,extinguish,true);
                    return;
                case Msg.Stone:
                    var start=Read(b);
                    var aim=Read(b);
                    if(OtherEye && Time.time>=nextPeerStone && (OtherEye.position-start).sqrMagnitude<2.25f &&
                       Mathf.Abs(aim.sqrMagnitude-1)<.01f)
                    {
                        nextPeerStone=Time.time+3;
                        LureStone.Throw(host?OtherEye.position:start,aim);
                    }
                    return;
                case Msg.Pose: Pose(b);return;
                case Msg.Actors: if(!host)Snapshot(b);return;
                case Msg.Revive:
                    if(Down && Near && remoteHP>0)self.Recover();
                    return;
                case Msg.Hurt:
                    if(!host){replay++;try{self.TakeDamage(Blow(b));}finally{replay--;}}
                    return;
                case Msg.Result:
                case Msg.Hit:
                    if(host!=(op==Msg.Hit))return;
                    if(!actors.TryGetValue(b.ReadInt32(),out var a) || !a.life || a.life.IsDead)return;
                    float remaining=host?0:b.ReadSingle();
                    var d=Blow(b);
                    if(host)
                    {
                        float reach=d.type==DamageType.Melee?6:55;
                        if(remoteHP<=0 || !(d.amount>=0 && d.amount<=350 && d.impulse>=0 && d.impulse<100 &&
                            Mathf.Abs(d.poiseDamage)<1000 && d.direction.sqrMagnitude<10 &&
                            (destination-d.point).sqrMagnitude<reach*reach &&
                            (a.life.transform.position-d.point).sqrMagnitude<64))return;
                        d.instigator=peer.gameObject;
                        if(b.ReadBoolean() && peerExposure)peerExposure.TryAmbush(a.life.transform,ref d);
                        a.life.TakeDamage(d);
                    }
                    else
                    {
                        d.instigator=peer.gameObject;
                        var outcome=(DamageOutcome)b.ReadByte();
                        bool pulse=b.ReadBoolean();
                        Vector3 site=Read(b);
                        // A delayed movement snapshot from before a wound must not heal it.
                        a.damageTick=b.ReadInt32();
                        a.life.max=b.ReadSingle();
                        replay++;
                        try{a.life.Replicate(remaining,d,outcome,pulse,site);}
                        finally{replay--;}
                    }
                    return;
                default:if(op>=Msg.Cut)ReadAction(op,b);else ReadEvent(op,b);return;
            }
        }
    }
}
