Shader "Dungeon/Skeleton Eyes"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Pulse, _EmberHue;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            V Vert(float3 pos:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                pos.xy += _Pulse.xy;
                o.pos=TransformObjectToHClip(pos);
                o.uv=uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv;
                float r=length(p*float2(.94,1.12));
                float core=1-smoothstep(.08,.235,r/max(.63,_Pulse.w));
                float halo=pow(saturate(1-length(p)),3.5);
                half3 color=half3(.48,.91,1)*core+half3(.028,.63,1.25)*halo*1.55;
                color=lerp(color,lerp(_EmberHue.rgb,1,.28)*core+_EmberHue.rgb*halo*1.65,_EmberHue.a);
                color*= _Pulse.z * smoothstep(.05,.35,dot(normalize(GetWorldSpaceViewDir(TransformObjectToWorld(float3(0,0,0)))),TransformObjectToWorldDir(float3(0,0,1))));
                return half4(MixFogColor(color,half3(0,0,0),i.fog),0);
            }
            ENDHLSL
        }
    }
}