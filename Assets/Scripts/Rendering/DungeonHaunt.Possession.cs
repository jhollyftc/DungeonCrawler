using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class DungeonHaunt
    {
        // Seconds from the first ground streak. Use the same clock for the rig and the light.
        internal const float Entry=1.14f, Settle=2.78f;
        internal static float Rise(float t)=>Ease(Entry,2.05f,t);
        internal static float Lift(float t)=>.31f*Ease(Entry,1.97f,t)*(1-Ease(2.17f,Settle,t));

        // The killing blow tears the spirit loose at the last animated chest position.
        internal void Burst(Vector3 origin,Vector3 blow,float time,int seed)
        {
            var cam=Camera.main;
            if(!cam)return;
            vertices.Clear();colors.Clear();coords.Clear();triangles.Clear();
            var x=cam.transform.right;
            var y=cam.transform.up;
            var up=Vector3.up;
            var fire=new Color(1,.043f,.012f);
            var core=new Color(1,.65f,.37f);
            float flash=Exp(-10*time);
            glow.enabled=true;
            glow.cullingMask=solid|LayerMask.GetMask("NPC");
            glow.transform.position=origin+up*time;
            glow.range=4;
            glow.color=Color.Lerp(fire,core,flash);
            glow.intensity=flash*15+2*Exp(-4*time);
            Trace(origin,x*1.2f,y*1.2f,fire,flash*1.25f);
            Trace(origin,x*.35f,y*.35f,core,flash*3);
            for(int i=0;i<7;i++){
                float angle=seed*1.83f+i*2.4f;
                float speed=1+.19f*Sin(angle*4);
                float age=time*speed;
                float fade=1-Ease(.41f,1.08f,age);
                if(fade<=0)continue;
                var ray=new Vector3(Cos(angle),0,Sin(angle));
                var side=Vector3.Cross(up,ray);
                Vector3 At(float t){
                    float kick=1-Exp(-7*t);
                    return origin+(ray*(.86f+.41f*Cos(angle*3))+blow*.32f)*kick+
                        up*(kick*(.12f+.43f*Sin(angle*2))+t*t*2.6f)+
                        side*(.27f*Sin(t*9+angle)*kick);
                }
                var head=At(age);
                Trace(head,x*.38f,y*.38f,fire,.25f*fade);
                Trace(head,x*.12f,y*.13f,fire,fade);
                Trace(head,x*.05f,y*.065f,core,fade*2);
                var last=head;
                for(int j=1;j<=36;j++){
                    float u=j/36f;
                    float t=age-u*.33f;
                    if(t<=0)break;
                    var p=At(t);
                    var delta=Vector3.ProjectOnPlane(last-p,cam.transform.forward);
                    var axis=delta.sqrMagnitude>.000001f?delta.normalized:y;
                    var across=Vector3.Cross(cam.transform.forward,axis);
                    float f=fade*(1-u);
                    var curl=across*(.071f*u*Sin(12*u+angle+age*8));
                    Trace(p,x*.19f,y*.19f,fire,.068f*f);
                    Trace(p+curl,delta*1.45f+axis*.046f,across*.067f,fire,.49f*f);
                    Trace(p-curl,delta*1.35f+axis*.029f,across*.027f,core,.22f*f);
                    last=p;
                }
            }
            for(int j=0;j<53;j++){
                float a=j*2.4f;
                var v=new Vector3(Cos(a),Sin(a*3)+.46f,Sin(a))*(2+1.7f*Sin(a*4));
                var p=origin+v*time-up*(2.6f*time*time);
                Trace(p,x*.018f,y*.027f,core,1.9f*(1-Ease(.04f,.57f,time)));
            }
            Present(1);
        }

        // Sample the whole wake analytically so its curvature survives frame drops.
        internal void Possess(Transform host,float time,float size,int seed)
        {
            var cam=Camera.main;
            if(!cam)return;
            vertices.Clear();colors.Clear();coords.Clear();triangles.Clear();
            var x=cam.transform.right*size;
            var y=cam.transform.up*size;
            var up=Vector3.up;
            var origin=host.position;
            var fire=new Color(1,.055f,.018f);
            var core=new Color(1,.76f,.49f);
            float flash=Ease(1,1.18f,time)*(1-Ease(1.18f,1.56f,time));
            float burn=Ease(.68f,Entry,time)*(1-Ease(2.08f,Settle,time));
            float fade=Ease(0,.24f,time)*(1-Ease(2.26f,Settle,time));
            glow.enabled=true;
            glow.cullingMask=solid | LayerMask.GetMask("NPC");
            glow.range=3.35f*size;
            glow.transform.position=origin+size*(up*(.31f+Rise(time)+Lift(time))+cam.transform.forward*-.64f);
            glow.color=Color.Lerp(fire,new Color(1,.57f,.34f),.35f+.55f*flash);
            glow.intensity=size*size*fade*(1.8f+burn*5+flash*6);
            Vector3 Path(float t,float angle,float reach)
            {
                float approach=Clamp01(t/Entry);
                float wrap=Clamp01((t-Entry)/1.26f);
                float a=angle+.46f*Sin(approach*PI)+wrap*(11+3*wrap);
                float radius=(1-approach*approach)*reach+
                    (.46f+.08f*Sin(10*wrap+angle))*Ease(0,.2f,wrap)*(1-Ease(.67f,1,wrap));
                float h=.15f+.055f*Sin(10*t+angle)+.52f*Ease(.82f,Entry,t)+
                    Lift(t)+wrap*.79f+.12f*Sin(PI*wrap*3);
                return origin+size*new Vector3(radius*Cos(a),h,radius*Sin(a));
            }
            for(int i=0;i<4;i++){
                float angle=seed*2.19f+i*1.571f+.21f;
                float reach=4.5f+1.1f*Cos(angle*3);
                float t=time-.045f*i;
                var head=Path(t,angle,reach);
                float power=fade*(1+burn*.48f)*(1-Ease(2.28f,2.48f,t));
                Trace(head,x*.55f,y*.55f,fire,.23f*power);
                Trace(head,x*.16f,y*.16f,fire,.84f*power);
                Trace(head,x*.061f,y*.072f,core,2.5f*power);
                var previous=head;
                for(int j=0;j<52;j++){
                    float u=j/52f;
                    var p=Path(t-u*.39f,angle,reach);
                    float phase=angle+u*11-t*8;
                    float r=.083f-.045f*u;
                    float f=fade*(1-u)*(1-Ease(2.39f,2.72f,t-u*.39f));
                    Trace(p,x*.22f,y*.21f,fire,.053f*f);
                    var curl=(x*Sin(phase)+y*Cos(phase*.8f))*(.022f+.105f*u);
                    // Stretch each filament along its projected velocity, including fast floor passes.
                    var delta=previous-p;
                    previous=p;
                    var along=Vector3.ProjectOnPlane(delta,cam.transform.forward);
                    var tangent=along.sqrMagnitude>.000001f?along.normalized:cam.transform.right;
                    var across=Vector3.Cross(cam.transform.forward,tangent)*size;
                    var span=along*1.55f+tangent*(r*size);
                    Trace(p+curl,span,across*r,fire,.26f*f);
                    Trace(p-curl,span,across*.035f,core,.125f*f);
                }
            }
            var heart=origin+up*((.72f+.59f*Rise(time)+Lift(time))*size);
            Trace(heart,x*1.3f,y*1.45f,fire,flash*.62f);
            for(int j=0;j<46;j++){
                float a=j*2.4f+time*3;
                float u=Repeat(j*.618f+time*.78f,1);
                var p=heart+size*new Vector3(.58f*Cos(a),1.9f*u-.76f,.58f*Sin(a));
                Trace(p,x*.015f,y*.049f,core,burn*Sin(u*PI)*1.7f);
            }
            Present(fade);
        }
    }
}
