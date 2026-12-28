using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // All target directions are in the creature's space. The FBX has non-uniform bone
    // rolls, so store the imported basis once and solve the chain from shoulder to claw.
    internal sealed class AshPose
    {
        readonly struct Joint
        {
            public readonly Transform bone;
            readonly Quaternion bind;
            readonly Vector3 axis;

            public Joint(Transform actor,Transform node,Vector3 direction)
            {
                bone=node;
                bind=Quaternion.Inverse(actor.rotation)*node.rotation;
                axis=direction;
            }
            public void Aim(Quaternion frame,Vector3 direction) =>
                bone.rotation=frame*Quaternion.FromToRotation(axis,direction)*bind;
            public void Turn(Quaternion frame) => bone.rotation=frame*bind;
        }

        readonly Transform model;
        readonly Joint spine,head;
        readonly Joint[] wake=new Joint[7],upper=new Joint[2],lower=new Joint[2],claw=new Joint[2];
        readonly HeldTorchFire crown;
        readonly HeldTorchFire[] palms=new HeldTorchFire[2];
        readonly Light light;
        Vector3 trailingVelocity;
        internal Vector3 Hand(int side) => palms[side].transform.position;

        internal AshPose(Transform parent)
        {
            model=Object.Instantiate(Resources.Load<GameObject>("FireElemental"),parent,false).transform;
            var bones=model.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            Transform Bone(string id) => System.Array.Find(bones,b=>b.name==id);
            spine=new Joint(parent,Bone("Mantle"),Vector3.up);
            head=new Joint(parent,Bone("Crown"),Vector3.up);
            for(int i=0;i<wake.Length;i++)wake[i]=new Joint(parent,Bone("Wake"+i),Vector3.down);
            for(int i=0;i<2;i++)
            {
                string id=i==0?"A":"B";
                var shoulder=Bone("Upper"+id);
                var elbow=Bone("Lower"+id);
                var wrist=Bone("Claw"+id);
                upper[i]=new Joint(parent,shoulder,parent.InverseTransformDirection(elbow.position-shoulder.position));
                lower[i]=new Joint(parent,elbow,parent.InverseTransformDirection(wrist.position-elbow.position));
                claw[i]=new Joint(parent,wrist,new Vector3(i==0?1:-1,-.34f,.2f));
                palms[i]=RegionalEffects.Flame(parent,Vector3.zero,.32f,.083f);
                palms[i].sparksPerSecond=11;
            }
            crown=RegionalEffects.Flame(parent,Vector3.zero,.41f,.108f);
            crown.sparksPerSecond=13;
            var lamp=new GameObject("Core");
            lamp.transform.SetParent(parent,false);
            light=lamp.AddComponent<Light>();
            light.color=new Color(1,.31f,.058f);
            light.range=4.8f;
        }

        internal void Animate(float t, Vector3 velocity, int side, bool slash, float wind, float strike, float recoil, float flinch=0)
        {
            Quaternion frame=model.parent.rotation;
            float sign=side==0?1:-1;
            float surge=wind*(1-recoil);
            float bob=Sin(t*2.92f);
            model.localPosition=Vector3.up*(.247f+.061f*bob+.088f*surge);
            // The tail and torso settle after a sudden stop against a wall.
            trailingVelocity=Vector3.Lerp(trailingVelocity,velocity,1-Exp(-13*Time.deltaTime));
            var drift=Quaternion.Inverse(frame)*trailingVelocity;
            var twist=sign*surge*Lerp(slash?38:28,slash?-51:-25,strike);
            var lean=Quaternion.Euler(3-23*flinch+drift.z*1.8f+surge*Lerp(-14,19,strike),twist,
                -drift.x*1.9f+2.5f*Sin(t*2)+sign*surge*Lerp(8,-9,strike));
            spine.Turn(frame*lean);
            head.Turn(frame*Quaternion.Euler(5-30*flinch+surge*Lerp(-12,11,strike),twist*.16f,-drift.x*.9f));
            light.transform.position=spine.bone.position+Vector3.up*.12f;
            crown.transform.position=head.bone.position+frame*new Vector3(0,.272f,-.052f);
            crown.height=.40f+.11f*surge+.038f*Sin(t*11);
            light.intensity=3.7f+surge*4.7f+.28f*Sin(17*t);

            // A wave travelling down the taper. Under acceleration the tip blows back.
            for(int i=0;i<wake.Length;i++)
            {
                float q=(i+1f)/wake.Length;
                float a=t*2.74f-q*3.7f;
                wake[i].Aim(frame,Vector3.down+q*(new Vector3(.34f*Sin(a),0,.23f*Cos(a*.87f))-.157f*drift));
            }
            for(int i=0;i<2;i++)
            {
                float s=i==0?1:-1;
                float idle=Sin(t*2.6f+1.8f*i);
                var arm=new Vector3(.58f*s,-.85f,.12f+.11f*idle);
                var fore=new Vector3(.18f*s,-.32f+.21f*idle,.94f);
                var palm=new Vector3(.16f*s,-.67f+.15f*idle,.72f);
                if(i==side)
                {
                    if(slash)
                    {
                        float a=Lerp(105,-85,strike)*Deg2Rad;
                        var sweep=new Vector3(s*Sin(a),Lerp(.22f,-.49f,strike),Cos(a));
                        arm=Vector3.Slerp(arm,sweep+Vector3.right*(s*.37f),surge);
                        fore=Vector3.Slerp(fore,sweep+Vector3.forward*.28f,surge);
                        palm=Vector3.Slerp(palm,sweep+Vector3.down*.12f,surge);
                    }
                    else
                    {
                        arm=Vector3.Slerp(arm,Vector3.Slerp(new Vector3(s,.41f,-.64f),new Vector3(-s*.19f,-.17f,1),strike),surge);
                        fore=Vector3.Slerp(fore,Vector3.Slerp(new Vector3(.09f*s,1,.24f),new Vector3(-s*.21f,-.16f,1),strike),surge);
                        palm=Vector3.Slerp(palm,new Vector3(s*.12f,.66f-strike,1),surge);
                    }
                }
                else
                {
                    arm=Vector3.Slerp(arm,new Vector3(s,-.68f,.65f-1.39f*strike),surge);
                    fore=Vector3.Slerp(fore,new Vector3(.38f*s,-.31f,1-1.4f*strike),surge);
                }
                upper[i].Aim(frame,arm);
                lower[i].Aim(frame,fore);
                claw[i].Aim(frame,palm);
                var fire=palms[i];
                fire.transform.position=claw[i].bone.position+frame*palm.normalized*.134f;
                fire.height=.29f+.04f*idle+(i==side?.25f*surge:0);
                fire.radius=.091f+(i==side?.045f*surge:0);
            }
        }
    }
}
