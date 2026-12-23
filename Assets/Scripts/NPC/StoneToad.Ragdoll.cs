using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    public sealed partial class StoneToad
    {
        void Ragdoll(DamageInfo hit,Vector3 momentum)
        {
            var shells=new List<SphereCollider>();
            skin.localScale=Vector3.one*1.36f;
            bones[17].localRotation=Quaternion.Euler(12,0,0);
            bones[2].localScale=Vector3.one;
            var hero=tracker && tracker.player?tracker.player.GetComponent<Collider>():null;
            Rigidbody Link(int index,Rigidbody parent,float radius,Vector3 center,float mass,float limit)
            {
                var t=bones[index];
                t.gameObject.layer=LayerMask.NameToLayer("Ignore Raycast");
                var c=t.gameObject.AddComponent<SphereCollider>();
                c.radius=radius;c.center=center;
                foreach(var other in shells)Physics.IgnoreCollision(c,other);
                if(hero)Physics.IgnoreCollision(c,hero);
                shells.Add(c);
                var rb=t.gameObject.AddComponent<Rigidbody>();
                rb.mass=mass;rb.angularDamping=1.55f;
                rb.maxDepenetrationVelocity=2;rb.solverIterations=12;
                rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                if(parent){
                    var joint=t.gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody=parent;
                    joint.enableProjection=true;joint.projectionDistance=.015f;
                    joint.lowTwistLimit=new SoftJointLimit{limit=-limit};
                    joint.highTwistLimit=new SoftJointLimit{limit=limit};
                    joint.swing1Limit=new SoftJointLimit{limit=limit};
                    joint.swing2Limit=new SoftJointLimit{limit=limit};
                }
                return rb;
            }
            var trunk=Link(0,null,.252f,new Vector3(0,0,.036f),4,0);
            Link(1,trunk,.195f,new Vector3(0,-.026f,.064f),2,19);
            for(int i=5;i<=11;i+=6){
                var arm=Link(i,trunk,.073f,bones[i+1].localPosition*.65f,.56f,36);
                Link(i+1,arm,.065f,bones[i+2].localPosition*.88f,.33f,40);
                var leg=Link(i+3,trunk,.127f,bones[i+4].localPosition*.58f,.95f,24);
                var calf=Link(i+4,leg,.081f,bones[i+5].localPosition*.62f,.64f,28);
                int web=i==5?18:19;
                var ankle=Link(i+5,calf,.046f,bones[web].localPosition*.55f,.22f,33);
                Link(web,ankle,.041f,new Vector3(0,-.014f,.102f),.13f,37);
            }
            Vector3 blow=Vector3.ProjectOnPlane(hit.direction,Vector3.up).normalized;
            var spin=Vector3.Cross(Vector3.up,blow)*4+transform.forward*(Vector3.Dot(blow,transform.right)<0?-4:4);
            var velocity=momentum*.68f+blow*Mathf.Clamp(hit.impulse*.3f,1.15f,3)+Vector3.up*1.45f;
            foreach(var shell in shells){
                var rb=shell.attachedRigidbody;
                rb.angularVelocity=spin;
                rb.linearVelocity=velocity+Vector3.Cross(spin,rb.worldCenterOfMass-trunk.worldCenterOfMass);
            }
            StartCoroutine(Settle(shells));
        }

        System.Collections.IEnumerator Settle(List<SphereCollider> shells)
        {
            yield return new WaitForSeconds(8);
            foreach(var shell in shells){
                shell.attachedRigidbody.isKinematic=true;
                shell.enabled=false;
            }
            for(float t=0;t<2.9f;t+=Time.deltaTime){
                skin.position-=Vector3.up*(Time.deltaTime*.55f);
                yield return null;
            }
        }
    }
}
