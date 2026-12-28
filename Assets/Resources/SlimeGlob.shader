Shader "Forgotten/Slime Glob"
{
    Properties { _GlobTint("Gel", Vector) = (.56,.91,.052,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _GlobTint;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float fog : TEXCOORD2;
            };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL)
            {
                Varyings o;
                float3 wobble = sin(9.0*p.yzx + _Time.y*float3(11,14,16));
                o.world = TransformObjectToWorld(p*(1.0+wobble*.065));
                o.normal = TransformObjectToWorldNormal(n + .075*wobble);
                o.pos = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            // A curved pocket of air under the skin, with a dark lower edge
            // and a pin of reflected light. Fade when smaller than a pixel.
            float Pocket(float2 uv, float2 offset, float radius)
            {
                float2 q=(uv-offset)/radius;
                float r=length(q);
                float aa=max(.06,fwidth(r));
                float rim=1-smoothstep(.0,.2+aa,abs(r-.86));
                float light=1-smoothstep(.03,.19+aa,length(q-float2(-.31,.42)));
                return (rim*q.y*.32+light*.67)*saturate(1-aa);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.normal);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float facing=saturate(dot(n,v));
                float rim=1-smoothstep(.2,.62,facing);
                float3 halfDir=normalize(v+normalize(float3(-.54,1,.32)));
                float spec=saturate(dot(n,halfDir));
                float glint=smoothstep(.952,.964,spec)*.32+smoothstep(.985,.991,spec)*1.2;
                float core=smoothstep(.69,.99,facing-.16*n.y);
                float band=smoothstep(.34,.47,n.y+.15*n.x);
                float2 uv=TransformWorldToViewDir(n).xy;
                float2 drift=.055*sin(_Time.y*float2(8,13));
                float air=Pocket(uv,float2(.23,.11)+drift,.157)
                        +Pocket(uv,float2(.39,.36)-drift,.073)
                        +Pocket(uv,float2(-.34,-.23)-drift,.108)
                        +Pocket(uv,float2(.03,-.5)+drift,.06);
                float ripple=sin(20*n.y+sin(n.x*19)+n.z*17+_Time.y*7);
                float3 col=_GlobTint.rgb*(.16+.14*band+.38*core+.58*rim+.035*ripple);
                col+=max(-.05,air)*(.34+_GlobTint.rgb);
                col+=glint*lerp(float3(1,1,1),_GlobTint.rgb,.23);
                col*=lerp(.14,1.,smoothstep(.06,.19,facing));
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
