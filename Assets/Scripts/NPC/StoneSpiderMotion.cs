using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // Poses are rebuilt from bind rotations, including when returning from culling.
    internal sealed class StoneSpiderMotion
    {
        readonly Transform root, chest, abdomen;
        readonly Vector3 rest;
        readonly Dictionary<string,Transform> bones=new();
        readonly List<(Transform bone,Quaternion rotation)> bind=new();
        readonly Leg[] legs=new Leg[8];
        readonly Transform[] fangs=new Transform[2], palps=new Transform[2];
        Vector3 previous;
        Quaternion facing;
        float cycle, moving, seed, guard;
        internal const float Warning=.66f;
        internal const float Cast=.81f;
        internal bool Flip;
        internal Health vitality;
        internal Vector3 Spinneret => abdomen.position-root.forward*.22f;

        sealed class Leg
        {
            public Transform hip,knee,heel,toe;
            public Vector3 home,anchor,start,end;
            public float swing=1, lastStep=-2;
            public Vector3 deathStart;
        }

        public StoneSpiderMotion(Transform actor,Transform model,float phase)
        {
            root=actor;
            seed=phase;
            foreach(var t in model.GetComponentsInChildren<Transform>()){
                bones[t.name]=t;
                if(t!=model)bind.Add((t,t.localRotation));
            }
            chest=bones["Thorax"];
            abdomen=bones["Abdomen"];
            rest=chest.localPosition;
            // The abdomen joint can sit at the root pivot. Measure the actual bite axis.
            var jaws=(bones["FangL"].position+bones["FangR"].position)*.5f;
            if(Vector3.Dot(jaws-abdomen.position,root.forward)<0)
                model.localRotation=Quaternion.Euler(0,180,0)*model.localRotation;
            previous=root.position;
            facing=root.rotation;
            for(int i=0;i<8;i++){
                string side=i<4?"L":"R", k=side+(i%4);
                var toe=bones["Toe"+k];
                legs[i]=new Leg{hip=bones["Hip"+k],knee=bones["Knee"+k],
                    heel=bones["Heel"+k],toe=toe,home=root.InverseTransformPoint(toe.position),anchor=toe.position};
                fangs[i/4]=bones["Fang"+side];
                palps[i/4]=bones["Palp"+side];
            }
        }

        static float Ease(float t)=>SmoothStep(0,1,t);
        public void Pose(DungeonRat.State state,float age,float airborne=0,float silk=-1)
        {
            foreach(var j in bind)j.bone.localRotation=j.rotation;
            chest.localPosition=rest;
            float dt=Time.deltaTime,t=Time.time+seed;
            var delta=root.position-previous;
            float travel=delta.magnitude+.005f*Quaternion.Angle(facing,root.rotation);
            var oldFacing=facing;
            previous=root.position;facing=root.rotation;
            float speed=Min(3,travel/Max(dt,.001f));
            moving=MoveTowards(moving,Clamp01(speed*2),dt*9);
            cycle+=Min(.32f,travel/.63f);
            bool biting=state==DungeonRat.State.Bite;
            bool recovering=state==DungeonRat.State.Recover;
            bool web=state==DungeonRat.State.Web;
            // Load the rear legs, rise, then hold long enough to read the fangs.
            float wind=state==DungeonRat.State.Threat || web ? age : 0;
            float load=Sin(PI*Clamp01(wind/.18f));
            float rear=biting?1-Ease(age/.15f):Ease((wind-.068f)/.345f);
            if(web)rear*=1-Ease((age-Cast+.17f)/.17f);
            if(state==DungeonRat.State.Hurt)rear=MoveTowards(guard,0,dt*7);
            guard=rear;
            float display=rear*rear*Sin(11*t);
            float arch=rear*(web?43:58)+display*2.5f;
            float strike=biting?Ease(age/.15f):recovering?1-Ease(age/.27f):0;
            float recoil=state==DungeonRat.State.Hurt?Sin(PI*Clamp01(age/.39f))*Exp(-3*age):0;
            bool dying=state==DungeonRat.State.Dead;
            float dead=dying?Ease(age/(Flip?.55f:.31f)):0;
            float roll=Flip?180*dead+12*Sin(dead*PI*2):0;
            var turn=Quaternion.AngleAxis(roll,root.forward);
            float pulse=Sin(t*3.2f)*.008f+moving*.012f*Sin(cycle*4*PI);
            chest.position+=root.up*((pulse-.034f*load+.174f*rear+.009f*display-.039f*strike+.06f*recoil)*(1-dead)-dead*(Flip?-.045f:.112f)+Sin(PI*dead)*(Flip?.38f:.024f))
                +root.forward*(.125f*strike-.147f*rear-.12f*recoil);
            chest.rotation=turn*root.rotation*Quaternion.Euler(-arch+12*strike-19*recoil,0,
                moving*(1-dead)*3*Sin(cycle*2*PI)+recoil*14)*Quaternion.Inverse(root.rotation)*chest.rotation;
            abdomen.Rotate(root.right,(5*Sin(t*2.2f)+arch*.68f-9*strike)*(1-dead),Space.World);
            for(int i=0;i<2;i++){
                float sign=Sign(root.InverseTransformPoint(fangs[i].position).x);
                fangs[i].Rotate(root.forward,sign*(28*rear-7*strike+(1-dead)*3*Sin(t*6+i)),Space.World);
                palps[i].Rotate(root.right,-15*rear+8*strike+(1-dead)*6*Sin(t*4+i*2),Space.World);
            }
            for(int i=0;i<8;i++){
                var l=legs[i];
                var home=root.TransformPoint(l.home);
                int pair=i%4;
                if(dying){
                    if(l.deathStart==Vector3.zero)l.deathStart=root.InverseTransformPoint(l.anchor);
                    float settle=Ease((age-.031f*pair)/(Flip?.59f:.34f));
                    var end=Flip?new Vector3(l.home.x*.28f,-.105f,l.home.z*.46f)
                        :new Vector3(l.home.x*1.38f,.008f,l.home.z*1.32f);
                    var foot=root.TransformPoint(Vector3.Lerp(l.deathStart,end,settle));
                    if(Flip){
                        var pivot=root.position+root.up*.28f;
                        foot=pivot+turn*(foot-pivot)+root.up*(.38f*Sin(PI*dead)+.045f*dead);
                    }
                    Solve(l,foot);
                    if(!Flip){
                        // Let each segment lose its arch and settle along the stone.
                        var outwards=root.TransformDirection(new Vector3(l.home.x,0,l.home.z).normalized);
                        void Relax(Transform joint,Transform tip,float height,float bend){
                            var axis=tip.position-joint.position;
                            var down=Clamp((root.position.y+height-joint.position.y)/axis.magnitude,-.92f,.92f);
                            var along=Quaternion.AngleAxis(bend*Sign(l.home.x),root.up)*outwards;
                            var dir=along*Sqrt(1-down*down)+root.up*down;
                            joint.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,dir),settle)*joint.rotation;
                        }
                        Relax(l.hip,l.knee,.117f,-12);
                        Relax(l.knee,l.heel,.059f,6);
                        Relax(l.heel,l.toe,.013f,14);
                    }else{
                        // Fold the tarsus across the belly after the larger joints tuck.
                        var tip=chest.position+turn*root.TransformDirection(
                            new Vector3(.036f*Sign(l.home.x),-.19f,l.home.z*.38f));
                        var fold=Quaternion.FromToRotation(l.toe.position-l.heel.position,tip-l.heel.position);
                        l.heel.rotation=Quaternion.Slerp(Quaternion.identity,fold,(.54f+.045f*pair)*Ease((age-.24f-.029f*pair)/.44f))*l.heel.rotation;
                    }
                    continue;
                }
                if(silk>=0){
                    // No planted feet while suspended. Rear tarsi gather
                    // thread, front legs unfold in a slower searching motion.
                    float wave=silk*2.35f+pair*.81f+(i<4?0:PI);
                    float grip=Pow(.5f+.5f*Cos(wave),3);
                    Vector3 foot=l.home;
                    foot.x*=.77f-.19f*grip;
                    foot.y+=.09f+.065f*Sin(wave);
                    foot.z+=pair>=2?.145f*grip:.085f*Cos(wave);
                    l.anchor=root.TransformPoint(foot);l.swing=1;
                    Solve(l,l.anchor);
                    continue;
                }
                if(airborne>0){
                    float reach=Sin(t*9+i*1.7f);
                    l.anchor=home;l.swing=1;
                    Solve(l,home+airborne*(root.up*(.13f+.05f*reach)+
                        root.forward*(pair==0?.21f:pair==3?-.09f:.035f*reach)));
                    continue;
                }
                float error=Vector3.Distance(home,l.anchor);
                // Opposite tetrapods, with a small rear-to-front ripple.
                // A foot stays locked in world space through the support stroke.
                float beat=cycle+.5f*((i+i/4)&1)+pair*.041f;
                float stride=Floor(beat);
                bool due=stride>l.lastStep && Repeat(beat,1)<.32f;
                if(error>.48f){l.anchor=home;l.swing=1;}
                else if(l.swing>=1 && ((due && error>.025f)||error>.265f||(speed<.02f && error>.024f))){
                    l.lastStep=stride;
                    l.start=l.anchor;
                    float lead=Min(.18f,speed*.32f);
                    l.end=home+Vector3.ClampMagnitude(delta.normalized*lead+
                        (root.rotation*Quaternion.Inverse(oldFacing)*(home-root.position)-(home-root.position))*
                        Min(6,.095f/Max(.001f,dt)),.19f);
                    l.swing=0;
                }
                float lift=0;
                if(l.swing<1){
                    l.swing=Min(1,l.swing+dt*Max(4.7f,speed/.255f));
                    l.anchor=Vector3.Lerp(l.start,l.end,Ease(l.swing));
                    lift=(pair==0?.121f:.086f)*Sin(PI*l.swing)*Min(1,Vector3.Distance(l.start,l.end)*5);
                }
                float lame=vitality && vitality.Wear && pair==2 && Sign(l.home.x)==Sign(vitality.Wear.Side)
                    ? vitality.Strain*(1-guard)*(1-strike) : 0;
                var goal=l.anchor+root.up*lift;
                if(lame>0)goal=Vector3.Lerp(goal,home+root.up*(.089f+.017f*Sin(t*17))-root.forward*.092f,lame);
                if(pair==0)goal+=root.up*(strike*.032f)+root.forward*(strike*.14f);
                Solve(l,goal);
                if(pair<2 && rear>0){
                    // The long front pair frames the face. The next pair guards the flanks.
                    float side=Sign(l.home.x);
                    float flare=Sin(t*9+side*1.7f)*.095f;
                    float weight=Ease(pair==0?rear*1.14f:(rear-.13f)/.87f);
                    float spread=web?.39f:0;
                    if(pair==0){
                        Raise(l.hip,l.knee,side*.51f,.84f,-.19f,weight);
                        Raise(l.knee,l.heel,side*(.48f+flare+spread),.88f,-.31f,weight);
                        Raise(l.heel,l.toe,side*(.32f+flare+spread),.92f+flare,web?.24f:.04f,weight);
                    }else{
                        Raise(l.hip,l.knee,side*.85f,.64f,.14f,weight);
                        Raise(l.knee,l.heel,side*.69f,.54f,.51f,weight);
                        Raise(l.heel,l.toe,side*(.64f+flare),.22f+flare,.78f,weight);
                    }
                }
            }
        }

        void Raise(Transform joint,Transform tip,float x,float y,float z,float amount)
        {
            var turn=Quaternion.FromToRotation(tip.position-joint.position,root.TransformDirection(x,y,z));
            joint.rotation=Quaternion.Slerp(Quaternion.identity,turn,amount)*joint.rotation;
        }

        // Analytic two-link solve. The stone ankle keeps its sculpted bend.
        static void Solve(Leg l,Vector3 goal)
        {
            Vector3 a=l.hip.position,b=l.knee.position,c=l.toe.position;
            float upper=(b-a).magnitude,lower=(c-b).magnitude;
            Vector3 axis=(goal-a).normalized;
            float d=Clamp((goal-a).magnitude,Abs(upper-lower)+.001f,upper+lower-.001f);
            float along=(d*d+upper*upper-lower*lower)/(2*d);
            Vector3 pole=Vector3.ProjectOnPlane(b-a,c-a).normalized;
            pole=Vector3.ProjectOnPlane(pole,axis).normalized;
            Vector3 elbow=axis*along+pole*Sqrt(Max(0,upper*upper-along*along));
            l.hip.rotation=Quaternion.FromToRotation(b-a,elbow)*l.hip.rotation;
            l.knee.rotation=Quaternion.FromToRotation(l.toe.position-l.knee.position,goal-l.knee.position)*l.knee.rotation;
        }
    }
}
