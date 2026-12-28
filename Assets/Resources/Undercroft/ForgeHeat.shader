Shader "Dungeon/ForgeHeat"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Blade, _Temper;
            struct V {
                float4 pos:SV_POSITION;
                float3 metal:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float3 eye:TEXCOORD2;
            };
            V Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.metal=(p-float3(0,0,_Blade.x))*_Blade.y;
                o.normal=TransformObjectToWorldNormal(n);
                o.eye=GetWorldSpaceViewDir(TransformObjectToWorld(p));
                return o;
            }
            float grain(float2 p)
            {
                float3 k=frac(p.xyx*float3(.17,.19,.107));
                k+=dot(k,k.zxy+23.91);
                return frac((k.x+k.y)*k.z);
            }
            float scale(float2 p)
            {
                float2 b=floor(p),f=smoothstep(0,1,frac(p));
                return lerp(lerp(grain(b),grain(b+float2(1,0)),f.x),
                            lerp(grain(b+float2(0,1)),grain(b+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Temper.x;
                float u=i.metal.z/_Blade.z;
                float2 p=float2(i.metal.x*.81+i.metal.y,i.metal.z);
                float mottling=.6*scale(p*37)+.4*scale(p*129);
                float edge=pow(saturate(1-abs(dot(normalize(i.normal),normalize(i.eye)))),2);
                float glow=smoothstep(.02,.46,t)*(1-smoothstep(.25+.46*t,.65+.49*t,u));
                float core=saturate(.09+t*.94+edge*.15+.35*(mottling-.58)-u*u*.42+.15*_Temper.w);
                float3 hot=lerp(float3(.58,.018,.003),float3(2.35,.29,.018),smoothstep(.08,.79,core));
                hot+=float3(.55,1.1,.21)*smoothstep(.76,1,core);
                hot*=.66+.42*mottling+.037*sin(22*_Temper.y+u*6);
                float sweep=1-smoothstep(.01,.125,abs(u-1.4*_Temper.z+.19));
                float3 glint=float3(.6,.88,1.1)*(edge*.32+.2+sweep*(.56+edge));
                return half4((hot*glow*_Blade.w+glint*smoothstep(0,.21,_Temper.z))*(1-smoothstep(.88,1.12,u)),1);
            }
            ENDHLSL
        }
    }
}
