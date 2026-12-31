using UnityEngine;

namespace DungeonGen
{
    // The entry lever raises this grille once. Only the encounter can drop
    // the bars or release them again, independent of the dungeon's gate IDs.
    internal sealed class WardenGate : MonoBehaviour, IGateLock
    {
        internal Lever Control {get;private set;}
        internal Vector3 GripPoint=>Control.transform.position-transform.right*.22f;
        internal bool Clear=>!stop.enabled;
        public bool IsOpen=>bars.IsOpen;
        public Transform SoundOrigin=>bars.SoundOrigin;

        Portcullis bars;
        BoxCollider stop;
        bool latched;

        internal bool Inside(Vector3 worldPosition)
        {
            var p=transform.parent.InverseTransformPoint(worldPosition);
            // Wait until the entire player capsule has cleared the teeth.
            // The office and the cells beyond it are behind this same gate.
            return p.z>=OfficePort.Threshold+.64f && p.z<7.5f && p.y>=-.15f && p.y<3 &&
                Mathf.Abs(p.x)<(p.z< -4.5f?7.5f:4.5f);
        }

        internal void Build(DungeonKit kit)
        {
            var frame=Instantiate(kit.portcullisPrefab,transform,false);
            frame.transform.localPosition=Vector3.zero;
            bars=frame.GetComponentInChildren<Portcullis>();
            bars.raiseHeight=2.17f/bars.gate.parent.TransformVector(Vector3.forward).magnitude;
            bars.RestoreGate(false);

            // A fixed stop seals the opening immediately on entry and until
            // the teeth clear the player. It also prevents shots through the
            // ordinary projectile-permeable portcullis before the fight.
            bars.gate.GetComponent<BoxCollider>().enabled=false;
            stop=gameObject.AddComponent<BoxCollider>();
            stop.center=new(0,1.28f,0);
            stop.size=new(2.05f,2.56f,.26f);
            // Bake the closed grille into the NPC route. The same standoff
            // as a locked dungeon door keeps a rushing guard inside as it lifts.
            var guard=new GameObject("Warden standoff"){layer=LayerMask.NameToLayer("DoorStandoff")};
            guard.transform.SetParent(transform,false);
            var wall=guard.AddComponent<BoxCollider>();
            wall.center=new(0,1.28f,.34f);
            wall.size=new(2.05f,2.56f,1.48f);

            var mount=Instantiate(kit.leverPrefab,transform,false).transform;
            // Seat the plate slightly into the cobbles, which vary from
            // 1.28 to 1.31 m along the handle's mounting face.
            mount.localPosition=new(1.32f,kit.leverMountHeight,-1.24f);
            mount.localRotation=Quaternion.Euler(0,-90,0)*mount.localRotation;
            Control=mount.GetComponentInChildren<Lever>();
            Control.Link(this);
            // Lever throws its own handle after Toggle, so latch after the pull.
            Control.OnPulled+=()=>Control.Latch(false);
        }

        public void Toggle()
        {
            if(!latched && !IsOpen)Move(true,false);
        }

        internal void Set(bool open,bool sealedInside,bool immediate=false)
        {
            latched=sealedInside;
            if(open || sealedInside)Control.Latch(immediate);
            else Control.SetAvailable(true);
            if(immediate || IsOpen!=open)Move(open,immediate);
        }

        void Move(bool open,bool immediate)
        {
            stop.enabled=true;
            if(immediate)bars.RestoreGate(open);
            else
            {
                bars.travelTime=open?2.15f:.57f;
                bars.Toggle();
            }
            LateUpdate();
        }

        void LateUpdate()
        {
            var leaf=bars.gate;
            float lift=leaf.position.y-leaf.parent.position.y;
            if(IsOpen && lift>2.06f)stop.enabled=false;
        }
    }
}
