using System.IO;
using UnityEngine;

namespace DungeonGen
{
    public sealed partial class CoopSession
    {
        FirstPersonController local;
        Health self, partner;
        PlayerGuard guard;
        PlayerMelee melee;
        PlayerWeaponSlots slots;
        PlayerRoomTracker tracker;
        Transform peer, eye;
        Veilwalker rig;
        PlayerExposure peerExposure;
        Vector3 destination;
        Quaternion facing;
        float speed, block, slash, rise, rescue, wipe, remoteHP, poseTime;
        bool swinging, defending;
        int sent, received;
        public static Vector3Int PartnerCell {get;private set;}
        internal static Transform OtherEye => Ally && current.remoteHP>0 ? current.eye:null;
        internal static Transform LocalRoot => Live && current.local && !Down?current.local.transform:null;
        static void Write(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
        static Vector3 Read(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        internal static Transform Closest(Vector3 origin,Transform fallback)
        {
            if(!OtherEye)return fallback;
            return Down || (Ally.position-origin).sqrMagnitude<(fallback.position-origin).sqrMagnitude?Ally:fallback;
        }
        bool Bind()
        {
            local=FindAnyObjectByType<FirstPersonController>();
            if(!local || !local.TryGetComponent(out self))return false;
            // Move the guest beside the host using the real capsule, preserving walls and ledges.
            if(!host && local.TryGetComponent<CharacterController>(out var controller) && controller.enabled)
            {
                var origin=LimestoneGrotto.Feet(local.transform);
                foreach(var axis in new[]{local.transform.right,-local.transform.right,local.transform.forward,-local.transform.forward})
                {
                    var p=origin+axis*1.45f;
                    if(!Physics.Raycast(p+Vector3.up*.35f,Vector3.down,out var floor,.7f,1,QueryTriggerInteraction.Ignore)
                        || floor.normal.y<.85f)continue;
                    var bottom=origin+Vector3.up*(controller.radius+.12f);
                    var top=origin+Vector3.up*(controller.height-controller.radius);
                    if(Physics.CapsuleCast(bottom,top,controller.radius,axis,1.45f,
                        Physics.DefaultRaycastLayers & ~(1<<local.gameObject.layer),QueryTriggerInteraction.Ignore))continue;
                    controller.Move(axis*1.45f);
                    break;
                }
            }
            guard=local.GetComponent<PlayerGuard>();
            melee=local.GetComponent<PlayerMelee>();
            slots=local.GetComponent<PlayerWeaponSlots>();
            tracker=FindAnyObjectByType<PlayerRoomTracker>();
            var go=new GameObject("Veilwalker");
            go.SetActive(false);
            peer=go.transform;
            go.layer=local.gameObject.layer;
            go.AddComponent<FactionMember>().faction=Faction.Player;
            partner=go.AddComponent<Health>();
            partner.max=self.max;
            partner.debugDamage=false;
            var capsule=go.AddComponent<CapsuleCollider>();
            capsule.height=1.77f;capsule.radius=.29f;capsule.center=Vector3.up*.885f;
            capsule.isTrigger=true;
            peerExposure=go.AddComponent<PlayerExposure>();
            eye=new GameObject("Gaze").transform;eye.SetParent(peer,false);
            rig=new GameObject("Mantle").AddComponent<Veilwalker>();
            rig.transform.SetParent(peer,false);
            var gear=Resources.Load<CoopGear>("CoopGear");
            rig.Build(gear.sword,gear.shield);
            hands=local.GetComponent<PlayerCarry>();
            kit=local.GetComponent<PlayerLoadout>();
            belt=local.GetComponent<PotionBelt>();
            IndexWorld();
            PrepareCues();
            rig.PrepareKit(kit);
            Debug.Log($"[Coop] ready {generation} {self.Current} HP, {actors.Count} actors");
            return true;
        }
        void SendPose()
        {
            Send(Msg.Pose,w=>{
                w.Write(++sent);
                var feet=LimestoneGrotto.Feet(local.transform);
                Write(w,feet);
                w.Write(local.transform.eulerAngles.y);
                w.Write(local.cam?local.cam.position.y-feet.y:1.6f);
                w.Write(self.Health01);
                w.Write(guard && guard.IsGuarding);
                w.Write(melee && (melee.IsSwinging || melee.IsBashing) || kit && kit.TorchSwinging);
                Write(w,tracker?(Vector3)tracker.CurrentCell:Vector3.zero);
                w.Write((byte)(kit?kit.Current:PlayerLoadout.Slot.Melee));
                w.Write(kit && kit.bow && kit.bow.isActiveAndEnabled?kit.bow.Draw01:melee?melee.StringDraw:0);
                w.Write(belt?belt.DrinkTime:-1);
                w.Write(belt && belt.BlueDrink);
                w.Write(hands && hands.PickingLock);
                w.Write(slots && slots.CurrentMelee?slots.CurrentMelee.name:"");
                w.Write((byte)Mathf.RoundToInt(255*(kit && kit.torch ? kit.torch.Signature : 0)));
                w.Write(local.IsCrouching);
            },true);
            SendGrip();
        }
        void Pose(BinaryReader b)
        {
            int tick=b.ReadInt32();
            if(tick<=received)return;
            Vector3 p=Read(b);
            float yaw=b.ReadSingle(),height=b.ReadSingle(),hp=b.ReadSingle();
            if(!(p.sqrMagnitude<1e8f && yaw>=0 && yaw<=360 && hp>=0 && hp<=1 && Mathf.Abs(height)<6))return;
            received=tick;
            destination=p;facing=Quaternion.Euler(0,yaw,0);
            eye.localPosition=Vector3.up*height;
            eye.localRotation=Quaternion.identity;
            remoteHP=hp;
            partner.SyncLife(hp*partner.max);
            defending=b.ReadBoolean();
            bool swing=b.ReadBoolean();
            if(swing && !swinging)slash=1;
            swinging=swing;
            PartnerCell=Vector3Int.RoundToInt(Read(b));
            rig.Slot=(PlayerLoadout.Slot)b.ReadByte();
            rig.Draw=b.ReadSingle();
            rig.Sip=b.ReadSingle();
            rig.Blue=b.ReadBoolean();
            rig.Picking=b.ReadBoolean();
            Equip(b.ReadString());
            // Older peers only sent the slot and eye height.
            bool detail=b.BaseStream.Length-b.BaseStream.Position>=2;
            float signature=detail?b.ReadByte()/255f:rig.Slot==PlayerLoadout.Slot.Torch?1:.18f;
            peerExposure.Peer(eye,detail?b.ReadBoolean():height<1.27f,signature);
            poseTime=Time.unscaledTime;
            if(!peer.gameObject.activeSelf || (p-peer.position).sqrMagnitude>16)
            {
                peer.SetPositionAndRotation(p,facing);
                peer.gameObject.SetActive(true);
                if(local.TryGetComponent<CharacterController>(out var cc))
                {
                    var capsule=peer.GetComponent<CapsuleCollider>();
                    Physics.IgnoreCollision(cc,capsule);
                    capsule.isTrigger=false;
                }
                Debug.Log("[Coop] companion "+p);
            }
        }
        void LateUpdate()
        {
            if(!ready || changing || !Ally || !local)return;
            float dt=Time.unscaledDeltaTime,k=1-Mathf.Exp(-17*dt);
            var delta=destination-peer.position;
            speed=Mathf.Lerp(speed,Mathf.Clamp01(delta.magnitude*5),k);
            peer.position+=delta*k;peer.rotation=Quaternion.Slerp(peer.rotation,facing,k);
            slash=Mathf.Max(0,slash-dt*2);
            block=Mathf.MoveTowards(block,defending?1:0,dt*6);
            rise=Mathf.MoveTowards(rise,remoteHP>0?1:.32f,dt*2);
            var separation=Vector3.ProjectOnPlane(peer.position-local.transform.position,Vector3.up);
            bool visible=separation.sqrMagnitude>.44f || Mathf.Abs(peer.position.y-local.transform.position.y)>2.5f;
            if(rig.gameObject.activeSelf!=visible)rig.gameObject.SetActive(visible);
            rig.transform.localScale=new Vector3(1,rise,1);
            if(remoteBody)
            {
                remoteBody.position=Vector3.Lerp(remoteBody.position,gripPoint,k);
                remoteBody.rotation=Quaternion.Slerp(remoteBody.rotation,gripRotation,k);
            }
            rig.Cargo=remoteBody;
            rig.Pose(local.cam?local.cam:local.transform,Time.time,speed,block,
                Mathf.Sin(Mathf.Clamp01((1-slash)*2.5f)*Mathf.PI),Mathf.Sin(Mathf.Clamp01(slash*1.66f)*Mathf.PI));
            if(!host)FollowActors(k);
        }
        bool Near => peer && local && Vector3.Distance(local.transform.position,peer.position)<2.6f;
        void CheckRevive()
        {
            if(!Ally || !self || Time.unscaledTime-poseTime>1)return;
            if(host && Down && remoteHP<=0)
            {
                wipe+=Time.unscaledDeltaTime;
                if(wipe>4 && !FloorTransition.Active)
                {
                    var v=FindAnyObjectByType<DungeonVisualizer>();
                    FloorTransition.Begin(v.config.depth,v.config.depth,seed);
                }
            }
            else wipe=0;
            rescue=!Down && remoteHP<=0 && Near && Input.GetKey(KeyCode.R) && !Hitstop.Paused?
                rescue+Time.unscaledDeltaTime:0;
            if(rescue>=2){Send(Msg.Revive);rescue=0;}
        }
        void OnGUI()
        {
            if(!playing || changing || FloorTransition.Active)return;
            if(!Ally){GUI.Box(new Rect(Screen.width/2-115,40,230,32),"Waiting for companion…");return;}
            var box=new Rect(Screen.width-208,Screen.height-58,190,34);
            GUI.Box(box,Time.unscaledTime-poseTime>1?"Reconnecting…":remoteHP>0?
                "Veilwalker   ·   "+Mathf.CeilToInt(remoteHP*100)+"%":"Veilwalker   ·   Fallen");
            if(Down || remoteHP<=0)
                GUI.Box(new Rect(Screen.width/2-188,Screen.height*.62f,376,36),Down?
                    remoteHP<=0?"Both fallen · Restarting this floor…":"Fallen · Waiting for your companion":
                    Near?"Hold R to revive   "+Mathf.RoundToInt(50*rescue)+"%":"Approach your fallen companion");
        }
    }
}
