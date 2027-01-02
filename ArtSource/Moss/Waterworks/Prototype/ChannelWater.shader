Shader "Forgotten/Waterworks current"
{
    Properties { _Past("Restored",Float)=0 _Fall("Outlet",Float)=0 _Flow("Sluice",Vector)=(0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Past, _Fall;
            float4 _Flow;
            CBUFFER_END
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 p:TEXCOORD1; };
            Varying Vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                Varying o;
                o.uv=uv;
                o.p=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.p);
                return o;
            }
            float hash(float2 v)
            {
                float3 p=frac(v.xyx*float3(.1031,.103,.0973));
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float noise(float2 uv)
            {
                float2 a=floor(uv),f=frac(uv);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                    lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            half4 Frag(Varying i):SV_Target
            {
                float t=_Flow.y;
                float x=i.p.x;
                // Periods are separated on the X axis by sixty metres.
                x-=60*_Past;
                float side=x>0?_Flow.x:1-_Flow.x;
                float3 blue=lerp(float3(.009,.032,.052),float3(.023,.071,.093),_Past);
                if(_Fall>.5)
                {
                    float2 p=i.uv;
                    float strands=noise(float2(p.x*40,p.y*3+t*4));
                    float foam=noise(float2(p.x*12,p.y*5+t*9));
                    clip(min(side-.02,side*.47-abs(p.x-.5)+.067*(foam-.5)));
                    clip(.26+side*.67-p.y);
                    float froth=pow(foam*strands,2)*.45+.15*(1-smoothstep(.01,.3,p.y))*strands;
                    return half4(blue*(.48+strands+foam)+froth,1);
                }
                float2 q=float2(x-_Flow.z*.74,i.p.z);
                float a=noise(q*float2(2.4,8)+float2(t*.16,0));
                float b=noise(q*float2(6,31)+float2(-t*.38,a));
                float2 uv=float2(abs(x)-1.62,i.p.z-2.16);
                float d=length(float2(max(0,abs(uv.x)-.33),uv.y));
                float crests=.5+.5*sin(37*d-8*t+a*5);
                float edge=smoothstep(.8,1,abs(i.uv.y*2-1));
                float churn=side*(1-smoothstep(.02,1.35,d));
                float froth=smoothstep(.67,.91,.39*a+.50*b+.37*crests*churn+.087*edge);
                float streak=noise(float2(x*2.5,i.p.z*13)+float2(a*.29,t*.5));
                float amber=exp(-abs(x+3.06+a*.76-.4)*1.6);
                float3 tint=blue*(.35+a*.32+b*.49+churn*crests*.87);
                tint+=float3(.45,.224,.084)*amber*streak*b;
                tint+=pow(streak,6)*float3(.06,.106,.15)+float3(.18,.29,.35)*froth;
                return half4(tint*(1-.64*edge),1);
            }
            ENDHLSL
        }
    }
}
