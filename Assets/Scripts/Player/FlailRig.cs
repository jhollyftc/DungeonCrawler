using UnityEngine;

namespace DungeonGen
{
    // Each ring is rigid. Orient it from its own hinge to the next, preserving
    // the alternating planes and spacing authored in the Blender assembly.
    [DefaultExecutionOrder(85)]
    public sealed class FlailRig : MonoBehaviour
    {
        Transform[] links;
        float[] lengths;
        Vector3[] directions;
        PlayerMelee owner;
        // Four articulated spans drive the rings. The last mass sits inside
        // the spiked ball, beyond its swivel, so the head can rock separately.
        const int Spans=4, Ball=Spans+1;
        const float HeadRadius=.085f;
        readonly Vector3[] joint=new Vector3[Ball+1], speed=new Vector3[Ball+1], old=new Vector3[Ball+1];
        float spanLength;
        Vector3 lastRoot,lastBody,localPivot;
        bool reset;
        AudioSource jingle;
        AudioClip chain;
        internal Transform Head=>links[^1];

        void Awake()
        {
            links=GetComponent<SkinnedMeshRenderer>().bones;
            lengths=new float[links.Length];
            directions=new Vector3[links.Length];
            localPivot=links[1].localPosition;
            for(int i=2;i<links.Length;i++)
            {
                lengths[i]=Vector3.Distance(links[i-1].localPosition,links[i].localPosition);
                spanLength+=lengths[i];
            }
            spanLength/=Spans;
            owner=GetComponentInParent<PlayerMelee>();
            jingle=gameObject.AddComponent<AudioSource>();
            jingle.playOnAwake=false;
            jingle.spatialBlend=0;
            var audio=GetComponentInParent<PlayerMeleeAudio>();
            if(audio)AudioBus.Route(jingle,audio.CombatGroup);
            chain=Resources.Load<AudioClip>("WorldFoley/LooseBolt3");
        }

        void OnEnable()=>reset=true;

        internal void Snap(bool heavy)
        {
            if(!chain)return;
            jingle.pitch=heavy?.72f:.93f;
            jingle.PlayOneShot(chain,heavy?.18f:.12f);
        }

        float Length(int i)=>i==Ball ? HeadRadius : spanLength;

        void Step(float dt,Vector3 pivotVelocity,Vector3 haft)
        {
            // Positions are measured from the moving eye in world axes.
            // Keep velocities in world space so stopping produces overshoot.
            float drag=Mathf.Exp(-3.65f*dt);
            for(int i=1;i<=Ball;i++)
            {
                old[i]=joint[i];
                var v=(speed[i]-pivotVelocity)*drag+Vector3.down*(10.8f*dt);
                joint[i]+=v*dt;
            }
            for(int pass=0;pass<8;pass++)
            {
                for(int i=Ball;i>=1;i--)
                {
                    var line=joint[i]-joint[i-1];
                    float length=line.magnitude;
                    if(length<.00001f)continue;
                    var stretch=line*(1-Length(i)/length);
                    float share=i==1?1:i==Ball?.2f:.5f;
                    joint[i]-=stretch*share;
                    joint[i-1]+=stretch*(1-share);
                }
                // A folded chain can bring the head back into the swivel.
                if(joint[Ball].sqrMagnitude<.20f*.20f)
                    joint[Ball]=joint[Ball].normalized*.20f;
                // Deflect the weight around the handle during sudden turns.
                // Leave room for the spikes and the curve between sampled rings.
                for(int i=1;i<=Ball;i++)
                {
                    float depth=Vector3.Dot(joint[i],haft);
                    if(depth<=0)continue;
                    var offset=joint[i]-haft*depth;
                    // The first ring is attached to the eye. Give it a
                    // smaller clearance so it can hang freely at the pivot.
                    float clearance=i==Ball?.15f:i==1?.032f:.047f;
                    if(offset.sqrMagnitude>=clearance*clearance)continue;
                    var normal=offset.sqrMagnitude>1e-8f?offset.normalized:transform.up;
                    joint[i]=haft*depth+normal*clearance;
                }
            }
            for(int i=1;i<=Ball;i++)
                speed[i]=Vector3.ClampMagnitude((joint[i]-old[i])/dt,3.5f)+pivotVelocity;
        }

        void LateUpdate()
        {
            float dt=Time.deltaTime;
            if(!owner || !owner.swordSway || dt<=0 || Hitstop.Paused)return;
            var view=owner.swordSway.transform.parent.rotation;
            var root=transform.TransformPoint(localPivot);
            var body=owner.transform.position;
            var stride=body-lastBody;
            var hand=root-lastRoot-stride;
            var motion=owner.ChainMotion(out float frame);
            float weight=Mathf.SmoothStep(0,1,frame/8);
            // Gravity stays in world space even when the player looks up or down.
            if(reset || dt>.125f || stride.sqrMagnitude>1)
            {
                for(int i=1;i<=Ball;i++)
                {
                    joint[i]=joint[i-1]+Vector3.down*Length(i);
                    speed[i]=Vector3.zero;
                }
                reset=false;
            }
            else if(weight<1)
            {
                // Scale the character's stride separately from turns, bob,
                // attack travel and wall retraction. Ignore teleport impulses.
                var pivot=Vector3.ClampMagnitude(stride*(.37f/dt),1.55f)
                         +Vector3.ClampMagnitude(hand*(.65f/dt),1.45f);
                int steps=Mathf.CeilToInt(dt*120);
                var haft=transform.forward;
                for(int i=0;i<steps;i++)Step(dt/steps,pivot,haft);
            }
            lastRoot=root;
            lastBody=body;

            // Blend from the moving chain only after launch. Drive the actual
            // joints so recovery starts where the head stopped on hit or miss.
            if(motion!=null)
            {
                var point=Vector3.zero;
                for(int i=1;i<=Ball;i++)
                {
                    point+=view*motion.Direction(frame,i)*Length(i);
                    // Repeated contact frames stop the weight. A miss leaves
                    // tangential velocity for the pendulum to carry through.
                    if(weight>=1)
                        speed[i]=Vector3.ClampMagnitude((point-joint[i]+hand)/dt,2.3f);
                    joint[i]=Vector3.Lerp(joint[i],point,weight);
                }
            }
            float along=0;
            var centre=Vector3.zero;
            for(int i=1;i<links.Length;i++)
            {
                bool crown=i==links.Length-1;
                float u=crown?Spans:(along+lengths[i+1]*.5f)/spanLength-.5f;
                int k=Mathf.Clamp(Mathf.FloorToInt(u),0,Spans-1);
                var line=Vector3.Lerp(joint[k+1]-joint[k],joint[k+2]-joint[k+1],u-k);
                directions[i]=line.sqrMagnitude>1e-8f?line.normalized:Vector3.down;
                float length=crown?HeadRadius:lengths[i+1];
                centre+=directions[i]*length;
                along+=length;
            }

            // Smoothing the spans into individual rings can bring the head
            // closer than the simulated mass. Correct the whole arc as one
            // rotation so the rings stay interlocked at their authored spacing.
            var clearance=ClearHandle(centre);
            var basis=view*Quaternion.FromToRotation(Vector3.back,Vector3.down);
            for(int i=1;i<links.Length;i++)
            {
                var d=clearance*directions[i];
                var turn=Quaternion.FromToRotation(view*Vector3.down,d)*basis;
                links[i].SetPositionAndRotation(root,turn);
                if(i+1<links.Length)root+=d*lengths[i+1];
            }
        }

        Quaternion ClearHandle(Vector3 centre)
        {
            const float radius=.122f;
            var haft=transform.forward;
            float depth=Vector3.Dot(centre,haft);
            if(depth<=0)return Quaternion.identity;
            var radial=centre-depth*haft;
            if(radial.sqrMagnitude>=radius*radius)return Quaternion.identity;
            var away=radial.sqrMagnitude>1e-8f?radial.normalized:transform.up;
            var axial=Mathf.Sqrt(Mathf.Max(0,centre.sqrMagnitude-radius*radius));
            return Quaternion.FromToRotation(centre,away*radius+haft*axial);
        }
    }
}
