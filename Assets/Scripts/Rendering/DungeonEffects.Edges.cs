using UnityEngine;
using static UnityEngine.Mathf;
using Edge = DungeonGen.WeaponDefinition.Edge;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        MeshRenderer magicBlade;
        MaterialPropertyBlock edgeBlock;
        static readonly int MagicId=Shader.PropertyToID("_EdgeMagic");

        static Color EdgeColor(Edge kind,float alpha) => kind switch
        {
            Edge.Ember => new Color(3.7f,.43f,.025f,alpha),
            Edge.Rime => new Color(.12f,1.42f,2.9f,alpha),
            Edge.Volt => new Color(1.06f,.34f,3.6f,alpha),
            Edge.Tithe => new Color(3.1f,.022f,.17f,alpha),
            Edge.Venom => new Color(.055f,1.75f,.48f,alpha),
            Edge.Fang => new Color(1.13f,2.25f,.036f,alpha),
            _ => new Color(.34f,1.72f,.28f,alpha)
        };

        void BladeAura(Transform grip, float length, Edge kind, float now)
        {
            float strength=.67f+.13f*Sin(now*4)+melee.Focus*.57f+(melee.BladeMoving?.44f:0);
            if(!magicBlade || magicBlade.transform!=grip) magicBlade=grip.GetComponent<MeshRenderer>();
            if(magicBlade)
            {
                // Preserve the independently updated blood coating on this instance.
                edgeBlock??=new MaterialPropertyBlock();
                magicBlade.GetPropertyBlock(edgeBlock);
                edgeBlock.SetColor(MagicId,EdgeColor(kind,strength));
                magicBlade.SetPropertyBlock(edgeBlock);
            }
            Vector3 At(float u) => grip.TransformPoint(0,0,-length*u);
            for(int i=0;i<8;i++)
                Glow(At(.36f+i*.087f),.119f,EdgeColor(kind,.032f*strength));

            if(kind==Edge.Volt)
            {
                Vector3 last=At(.33f);
                float tick=Mathf.Floor(now*14);
                for(int j=1;j<=18;j++)
                {
                    float u=j/18f;
                    var q=At(.33f+u*.66f)+Radial(j*4.42f+tick*1.73f)*(.025f+.055f*Sin(u*PI));
                    RayStroke(last,q,.0027f,melee.Equipped.power,.72f*strength);
                    if(j%6==3)Line(q,q+up*.053f+right*Sin(j+tick)*.06f,.002f,EdgeColor(kind,.55f),0);
                    last=q;
                }
            }
            for(int i=0;i<19;i++)
            {
                float t=Repeat(i*.618f+now*(.73f+i%4*.24f),1);
                float a=i*2.4f+3*t;
                float f=Sin(PI*t)*strength;
                var p=At(.34f+.61f*Repeat(i*.381f,1));
                var offset=(right*Cos(a)+up*Sin(a))*(.045f+.058f*t);
                var q=p+offset;
                var c=EdgeColor(kind,.58f*f);
                switch(kind)
                {
                    case Edge.Ember:
                        if(i%2==0) FlameCloud(p+Y*t*.064f,.048f*f,.093f*f,.44f*f,i);
                        q+=Y*t*.15f;
                        Line(q,q-Y*.021f,.0033f*f,c,0);
                        break;
                    case Edge.Rime:
                        q-=Y*t*t*.075f;
                        Line(q-up*.013f,q+up*.013f,.0016f,c);
                        Line(q-right*.009f,q+right*.009f,.0015f,c);
                        break;
                    case Edge.Tithe:
                        q=At(.98f-.67f*t)+offset*.74f;
                        Line(q,q+grip.forward*.038f,.004f*f,c,0);
                        break;
                    case Edge.Venom:
                        q+=Y*t*.116f;
                        Glow(q,.057f,EdgeColor(kind,.058f*f));
                        break;
                    case Edge.Fang:
                        q=p+offset*.44f-Y*(t*t*.153f);
                        Line(q,q+Y*.035f*t,.005f*f,c,0);
                        break;
                }
                Glow(q,.013f*f,c);
            }
        }

        // Subdivide fast arcs in camera space so a low frame rate doesn't cut
        // straight across the swing. The texture flows continuously between samples.
        void ElementSweep(Transform view,BladeFrame a,BladeFrame b,float now,float lifetime,Edge kind)
        {
            Vector3 from=a.tip-a.heel,to=b.tip-b.heel;
            float travel=(a.tip-b.tip).magnitude;
            int steps=Clamp(CeilToInt(travel/.086f),1,12);
            float alpha=Clamp01(travel/Max(.001f,(b.time-a.time)*3.7f));
            if(alpha<.01f) return;
            var h0=view.TransformPoint(a.heel);
            var t0=view.TransformPoint(a.tip);
            // Seed the wake by elapsed time, independent of the render frame rate.
            for(int tick=CeilToInt(a.time*120);tick<b.time*120;tick++)
            {
                float born=tick/120f;
                float age=Clamp01((now-born)/lifetime);
                float u=Mathf.InverseLerp(a.time,b.time,born);
                float noise=Sin(tick*17.37f);
                var local=Vector3.Lerp(a.heel,b.heel,u)+Vector3.Slerp(from,to,u)*(.79f+.19f*noise);
                if(local.z<.21f) continue;
                float f=(1-age)*alpha;
                var origin=view.TransformPoint(local);
                var drift=up*(kind==Edge.Ember?.23f:kind==Edge.Tithe?.05f:-.15f)+right*(.13f*noise);
                var q=origin+drift*age;
                var c=EdgeColor(kind,f);
                if(kind==Edge.Ember) FlameCloud(q,.043f*f,.096f*f,.52f*f,tick%13);
                else if(kind==Edge.Volt)
                {
                    Vector3 kink=origin+right*noise*.08f+up*.049f;
                    Line(origin,kink,.004f*f,c);
                    Line(kink,q,.002f*f,c,0);
                }
                else if(kind==Edge.Rime) Line(q,q+drift*.39f,.013f*f,c,0);
                else if(kind==Edge.Tithe) Line(q,origin,.009f*f,c,0);
                else
                {
                    Line(q,origin,.008f*f,c,0);
                    Glow(q,.042f*f,EdgeColor(kind,.1f*f));
                }
                Glow(q,.022f*f,c);
            }
            float age0=Clamp01((now-a.time)/lifetime);
            float band=16+2*((int)kind-1);
            for(int j=1;j<=steps;j++)
            {
                float u=j/(float)steps;
                var heel=Vector3.Lerp(a.heel,b.heel,u);
                var end=heel+Vector3.Slerp(from,to,u);
                var h1=view.TransformPoint(heel);
                var t1=view.TransformPoint(end);
                float age1=Clamp01((now-Mathf.Lerp(a.time,b.time,u))/lifetime);
                if(end.z>.075f && Vector3.Dot(t0-eye,view.forward)>.075f)
                {
                    int k=uv.Count;
                    Quad(h0,t0,t1,h1,EdgeColor(kind,alpha*(melee.HeavyBlade?1:.75f)));
                    uv[k]=new(band+age0,0);
                    uv[k+1]=new(band+age0,1);
                    uv[k+2]=new(band+age1,1);
                    uv[k+3]=new(band+age1,0);
                }
                h0=h1;t0=t1;age0=age1;
            }
        }

        void EdgeSparks(Vector3 p,Edge kind,float age)
        {
            float t=Clamp01(age/.47f),f=1-t;
            if(f<=0) return;
            bool poison=kind==Edge.Venom || kind==Edge.Fang;
            Glow(p,.31f,EdgeColor(kind,(poison?.065f:.12f)*f*f));
            for(int j=0;j<21;j++)
            {
                float a=j*2.4f;
                var d=Radial(a)*(.25f+.36f*Abs(Sin(j*13)))+Y*(Sin(a*6)*.49f+.14f);
                var q=p+d*(1-f*f)-Y*t*t*.34f;
                var c=EdgeColor(kind,f);
                if(kind==Edge.Tithe) q=Vector3.Lerp(q,eye+right*.26f-up*.28f,t*t*.86f);
                if(kind==Edge.Ember && j%4==0) FlameCloud(q,.114f*f,.21f*f,.62f*f,j);
                if(kind==Edge.Volt && j%3==0)
                {
                    var arc=Vector3.Lerp(p,q,.6f)+Y*.073f;
                    Line(p,arc,.008f*f,c);
                    Line(arc,q,.005f*f,c,0);
                }
                if(kind==Edge.Rime) Line(q,q+d*.32f,.026f*f,c,0);
                if(poison)
                {
                    q=p+(q-p)*(.45f+.37f*Abs(Sin(j*8)))-Y*t*t*.28f;
                    float size=.006f+.007f*Abs(Sin(j*17));
                    Line(q,q-(d-Y*t)*(.125f*f),size*f,EdgeColor(kind,.68f*f),.12f);
                    Glow(q,.032f*f,EdgeColor(kind,.26f*f));
                }
                else Glow(q,.039f*f,c);
            }
        }
    }
}
