using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class StoneToad
    {
        const int Rings=36, Sides=12;
        Mesh tongue;
        MeshRenderer tongueView;
        Vector3[] points;
        Vector3 aim, tip;
        static readonly CritterCue snap=new("ToadWhip"), reel=new("ToadReel"), gulp=new("ToadGulp");
        float gape, cooldown;
        bool contacted;
        FirstPersonController caught;
        float pullAge;
        Vector3 stickyPad;
        MimicSaliva saliva;
        Mesh fluid;
        Material wet;
        float clearFluidAt;

        void PrepareSaliva()
        {
            var go=new GameObject("Saliva");
            go.transform.SetParent(bones[17],false);
            go.layer=gameObject.layer;
            fluid=new Mesh{name="Toad saliva"};
            go.AddComponent<MeshFilter>().sharedMesh=fluid;
            wet=new Material(Resources.Load<Shader>("Mimic/Saliva"));
            var view=go.AddComponent<MeshRenderer>();
            view.sharedMaterial=wet;
            view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows=false;
            saliva=new MimicSaliva(bones[17],bones[1],fluid,toad:true);
            for(int i=-5;i<=5;i++){
                float x=i*.031f;
                float z=.451f-2.28f*x*x;
                float y=.364f-.83f*x*x;
                saliva.Anchor(true,i,new Vector3(x,y-.346f,z-.18f));
                saliva.Anchor(false,i,new Vector3(x,y-.303f,z-.229f));
            }
        }

        void LateUpdate()
        {
            if(saliva==null || Hitstop.Paused)return;
            bool showing=phase==Phase.Lash && tongueView.enabled;
            bool biting=phase==Phase.Bite;
            if(showing || biting)clearFluidAt=Time.time+.7f;
            if(Time.time>clearFluidAt)return;
            if(showing){
                for(int i=0;i<3;i++){
                    var p=points[(12+i*9)*(Sides+1)+9];
                    saliva.Anchor(false,i-5,bones[17].InverseTransformPoint(tongueView.transform.TransformPoint(p)));
                }
            }
            saliva.Pose(Time.time,(showing || biting)?gape*58:0,bones[17].InverseTransformPoint(stickyPad),
                showing?1:0,showing && !biting && clock>.76f && clock<1.28f?1:0,transform.position.y);
        }

        // Reassert a horizontal pull through the character controller. No
        // transform warp or input lock. Let go on obstruction or interruption.
        void Reel(Vector3 start,Vector3 feet)
        {
            pullAge+=Time.deltaTime;
            var toward=Vector3.ProjectOnPlane(transform.position-feet,Vector3.up);
            float remaining=toward.magnitude-1.04f;
            if(!caught.isActiveAndEnabled || !target || target.IsDead || target.transform!=caught.transform ||
               remaining>4.45f || pullAge>1.12f || Abs(feet.y-transform.position.y)>1.25f){
                caught=null;return;
            }
            var cc=caught.GetComponent<CharacterController>();
            if(!cc || !cc.enabled){caught=null;return;}
            var center=cc.bounds.center;
            var contact=center+toward.normalized*cc.radius;
            if(Physics.SphereCast(start,.065f,contact-start,out var wall,Vector3.Distance(contact,start),
                walls,QueryTriggerInteraction.Ignore)){
                tip=wall.point;
                caught=null;return;
            }
            tip=contact;
            if(remaining<=.04f && Clear(feet) && toward.sqrMagnitude>.04f){
                heading=-toward.normalized;
                transform.rotation=Quaternion.LookRotation(heading);
                Enter(Phase.Bite);
                Play(gulp,.39f,1);
                return;
            }
            if(remaining<=.04f){caught=null;return;}
            // Wait for actual tension after contact. Short or obstructed catches stay quiet.
            if(pullAge>=.16f && pullAge-Time.deltaTime<.16f)
                reel.Play(Vector3.Lerp(start,tip,.68f),.28f);
            clock=Min(clock,.98f);
            float speed=SmoothStep(0,5.6f,pullAge/.2f)*ElementSpeed;
            caught.SetSustainedVelocity(toward.normalized*Min(speed,remaining/Max(.09f,2*Time.deltaTime)));
        }

        void PrepareTongue()
        {
            var filter=skin.GetComponentInChildren<MeshFilter>();
            tongueView=filter.GetComponent<MeshRenderer>();
            tongueView.enabled=false;
            PrepareSaliva();
            points=new Vector3[(Rings+1)*(Sides+1)];
            var uv=new Vector2[points.Length];
            var indices=new int[Rings*Sides*6];
            int n=0;
            for(int i=0;i<=Rings;i++)
            for(int j=0;j<=Sides;j++){
                int k=i*(Sides+1)+j;
                uv[k]=new Vector2((float)j/Sides,i*2f/Rings);
                if(i==0 || j==0)continue;
                indices[n++]=k-Sides-2;indices[n++]=k-Sides-1;indices[n++]=k;
                indices[n++]=k-Sides-2;indices[n++]=k;indices[n++]=k-1;
            }
            tongue=new Mesh{name="Stone toad tongue"};
            tongue.MarkDynamic();
            tongue.vertices=points;tongue.uv=uv;tongue.triangles=indices;
            filter.sharedMesh=tongue;
        }

        void OnDestroy()
        {
            if(tongue)Destroy(tongue);
            if(fluid)Destroy(fluid);
            if(wet)Destroy(wet);
        }

        // Aim freezes before launch. Sweep the growing tongue, including the
        // distance covered between frames, and stop at the first obstruction.
        void Lash(Vector3 feet,float dt)
        {
            if(clock<.52f){
                var toward=feet-transform.position;toward.y=0;
                if(toward.sqrMagnitude>.01f)heading=toward.normalized;
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(heading),dt*440);
                aim=feet+Vector3.up*.92f;
            }
            var start=bones[1].TransformPoint(0,-.039f,.135f);
            // The sticky pad rests on the lower jaw before it unfurls.
            var folded=bones[17].TransformPoint(0,.058f,.168f);
            if(clock<.76f){
                if(gape>.32f)DrawTongue(start,folded,0);
                return;
            }
            if(clock-dt<.76f)Play(snap,.62f,Random.Range(.95f,1.04f));
            float extend=Clamp01((clock-.76f)/.17f);

            var ray=(aim-start).normalized;
            float length=Min(4.85f,Vector3.Distance(aim,start)+.42f);
            if(!contacted){
                tip=start+ray*(length*(1-Pow(1-extend,2)));
                if(Physics.SphereCast(start,.067f,ray,out var wall,Vector3.Distance(start,tip),walls,QueryTriggerInteraction.Ignore)){
                    tip=start+ray*wall.distance;
                    contacted=true;
                }
                if(target && !target.IsDead && target.TryGetComponent<Collider>(out var c) &&
                   c.Raycast(new Ray(start,ray),out var hit,Vector3.Distance(start,tip)) && Clear(feet)){
                    contacted=true;
                    tip=hit.point;
                    target.TakeDamage(new DamageInfo{amount=8,poiseDamage=10,point=tip,type=DamageType.Melee,
                        direction=ray,instigator=gameObject,impulse=.7f});
                    if(target.LastOutcome==DamageOutcome.Parried){Push(-ray);return;}
                    if(phase!=Phase.Lash)return;
                    if(target.LastOutcome==DamageOutcome.None && target.LastDamage>0 && !target.IsDead){
                        caught=target.GetComponent<FirstPersonController>();
                        if(caught)latch.Play(tip,.36f);
                        pullAge=0;
                    }
                }
                if(extend>=1)contacted=true;
            }
            if(caught)Reel(start,feet);
            if(phase!=Phase.Lash)return;
            float retract=SmoothStep(0,1,(clock-1.01f)/.36f);
            if(clock>=1.56f){Enter(Phase.Recover);return;}
            if(retract>=1 && gape<.32f){tongueView.enabled=false;return;}
            DrawTongue(start,Vector3.Lerp(tip,folded,retract),retract);
        }

        void DrawTongue(Vector3 start,Vector3 end,float retract)
        {
            var axis=end-start;
            tongueView.enabled=axis.sqrMagnitude>.001f;
            if(!tongueView.enabled)return;
            var side=Vector3.Cross(Vector3.up,axis).normalized;
            var up=Vector3.Cross(axis,side).normalized;
            var local=tongueView.transform.worldToLocalMatrix;
            float length=axis.magnitude;
            float fold=1-SmoothStep(0,1,(length-.2f)/.51f);
            for(int i=0;i<=Rings;i++){
                float t=(float)i/Rings;
                float bend=Sin(PI*t)*Min(1,length);
                var center=start+axis*t+side*(.145f*bend*Sin(PI*(t+retract))*retract)
                    -up*(bend*(.045f+.24f*retract));
                float pad=Exp(-Pow((t-.935f)/.067f,2));
                float radius=(.053f+.059f*Exp(-t*10)+.068f*pad)*Sqrt(Clamp01((1-t)*18));
                radius=Lerp(radius,.134f*Sqrt(Clamp01((1-t)*2.6f))*gape,fold);
                for(int j=0;j<=Sides;j++){
                    float a=2*PI*j/Sides;
                    var offset=side*Cos(a)+up*(Sin(a)*Lerp(.72f-.14f*pad,.33f,fold));
                    points[i*(Sides+1)+j]=local.MultiplyPoint3x4(center+offset*radius);
                }
            }
            stickyPad=tongueView.transform.TransformPoint(points[(Rings-2)*(Sides+1)+9]);
            tongue.vertices=points;
            tongue.RecalculateNormals();tongue.RecalculateBounds();
        }
    }
}
