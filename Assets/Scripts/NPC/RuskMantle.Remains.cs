using UnityEngine;

namespace DungeonGen
{
    public sealed partial class RuskMantle
    {
        internal Transform Hips { get; private set; }
        internal Transform Sword { get; private set; }
        Transform shield;

        // All three keys are separate islands of the armor, weighted entirely
        // to this pivot. Shrink just those triangles without replacing the skin.
        internal void HideKeys()=>keys.localScale=Vector3.zero;
        internal void HideSword()=>Sword.gameObject.SetActive(false);

        internal void KeepGear(Rigidbody item)
        {
            // Preserve the real release and impact sound, but keep the long
            // blade from skidding across the court or out past the gate.
            item.transform.SetParent(transform,true);
            item.linearVelocity=Vector3.ClampMagnitude(item.linearVelocity,1.1f);
            item.linearDamping=1.45f;
            item.angularDamping=1.25f;
            if(item.transform!=Sword)return;
            // Match the collectible's separate blade and guard contacts. A
            // single full-width box can leave the edge balanced in mid-air.
            var main=item.GetComponent<BoxCollider>();
            var shapes=GearBook.Lookup(RuskBlade.Key).worldPrefab.GetComponents<BoxCollider>();
            for(int i=0;i<shapes.Length;i++)
            {
                var box=i==0?main:item.gameObject.AddComponent<BoxCollider>();
                box.center=shapes[i].center;
                box.size=shapes[i].size;
                box.excludeLayers=main.excludeLayers;
            }
            item.ResetCenterOfMass();
            item.ResetInertiaTensor();
        }

        internal void Settle()
        {
            void Rest(Transform item)
            {
                if(!item || !item.gameObject.activeSelf || !item.TryGetComponent<Rigidbody>(out var part))return;
                part.collisionDetectionMode=CollisionDetectionMode.Discrete;
                part.isKinematic=true;
                part.detectCollisions=false;
                var delta=item.position-Hips.position;
                if(delta.sqrMagnitude>2.25f || item.position.y<transform.position.y-.08f ||
                    item.position.y>transform.position.y+.72f)PlaceGear(item);
                if(item==Sword)
                {
                    // The floor collider is flat. Give the tapered tip enough
                    // clearance for the raised faces of the individual flagstones.
                    var blade=item.GetComponent<MeshRenderer>().localBounds;
                    var end=blade.center;
                    end.z=blade.min.z;
                    float tip=item.TransformPoint(end).y;
                    end.z=blade.max.z;
                    float low=Mathf.Min(tip,item.TransformPoint(end).y);
                    item.position+=Vector3.up*Mathf.Max(0,transform.position.y+.043f-low);
                }
            }
            Rest(Sword);
            Rest(shield);
            enabled=false;
        }

        // Both pieces have their broad face in the local YZ plane. Place the
        // center of each mesh, not the grip, to keep the sword hilt in reach.
        void PlaceGear(Transform item)
        {
            item.SetParent(transform,true);
            var mesh=item.GetComponent<MeshRenderer>();
            float side=item==Sword?1:-1;
            var center=Hips.position;
            center.y=transform.position.y;
            for(int i=0;i<8;i++)
            {
                var around=Quaternion.AngleAxis(45*i,Vector3.up)*transform.rotation;
                var along=around*Vector3.back;
                var across=around*Vector3.right*side;
                var place=center+across*(side>0?.71f:.8f);
                var turn=Quaternion.LookRotation(along,across);
                if(i<7 && Physics.CheckBox(place+Vector3.up*.17f,new(.12f,.32f,side>0?.8f:.54f),turn,
                    LayerMask.GetMask("Default","Doors","DoorBarred"),QueryTriggerInteraction.Ignore))continue;
                item.SetPositionAndRotation(place,turn);
                var b=mesh.bounds;
                item.position+=place-b.center+Vector3.up*(b.extents.y+.006f);
                break;
            }
        }

        // Re-entering the depth should never replay the fall, sound, damage
        // or reward callbacks. Pose the original articulated model at rest.
        internal void RestoreRemains(bool keysTaken,bool swordTaken)
        {
            life.RestoreDead();
            foreach(var script in GetComponents<Behaviour>())
                if(script!=this && script!=life)script.enabled=false;
            foreach(var col in GetComponentsInChildren<Collider>())col.enabled=false;
            foreach(var part in GetComponentsInChildren<Rigidbody>())
            {
                part.isKinematic=true;
                part.detectCollisions=false;
            }
            var animator=GetComponent<Animator>();
            Transform Bone(HumanBodyBones bone)=>animator.GetBoneTransform(bone);
            void Aim(Transform parent,Transform child,Vector3 direction)
            {
                parent.rotation=Quaternion.FromToRotation(child.position-parent.position,
                    transform.TransformDirection(direction))*parent.rotation;
            }

            // A standing guard can die much closer to a pillar than a prone
            // body fits. Keep the saved root and shift only the resting pose.
            var restAt=transform.position+Vector3.up*.19f;
            var walls=LayerMask.GetMask("Default","Doors","DoorBarred");
            void Clear(Vector3 direction,float reach)
            {
                if(Physics.Raycast(restAt,direction,out var hit,reach,walls,QueryTriggerInteraction.Ignore))
                    restAt-=direction*(reach-hit.distance);
            }
            Clear(transform.forward,1.17f);
            Clear(-transform.forward,1.11f);
            Clear(transform.right,.56f);
            Clear(-transform.right,.56f);
            Hips.position=restAt;
            var neck=Bone(HumanBodyBones.Neck);
            Aim(Hips,neck,Vector3.back);
            var head=Bone(HumanBodyBones.Head);
            Aim(neck,head,new(0,-.26f,-.97f));
            head.rotation=Quaternion.AngleAxis(30,transform.forward)*head.rotation;
            Aim(armL,elbowL,new(-.61f,-.35f,.8f));
            Aim(elbowL,Bone(HumanBodyBones.LeftHand),new(.35f,-.06f,1));
            Aim(armR,elbowR,new(.43f,-.34f,1));
            Aim(elbowR,Bone(HumanBodyBones.RightHand),new(.31f,.08f,1));
            var kneeL=Bone(HumanBodyBones.LeftLowerLeg);
            var kneeR=Bone(HumanBodyBones.RightLowerLeg);
            Aim(Bone(HumanBodyBones.LeftUpperLeg),kneeL,new(-.27f,.04f,1));
            Aim(kneeL,Bone(HumanBodyBones.LeftFoot),new(-.11f,-.25f,1));
            Aim(Bone(HumanBodyBones.RightUpperLeg),kneeR,new(.12f,.24f,1));
            Aim(kneeR,Bone(HumanBodyBones.RightFoot),new(.23f,-.42f,1));

            if(keysTaken)HideKeys();
            if(swordTaken)HideSword();
            else PlaceGear(Sword);
            PlaceGear(shield);
            Pose(.01f,true);
            enabled=false;
        }
    }
}
