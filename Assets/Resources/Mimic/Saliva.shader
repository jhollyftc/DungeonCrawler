Shader "Dungeon/MimicSaliva"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 view:TEXCOORD1; float fog:TEXCOORD2; };
            V Vert(float3 p:POSITION, float3 normal:NORMAL)
            {
                V o;
                float3 world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.view=GetWorldSpaceViewDir(world);
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 n=normalize(i.normal), v=normalize(i.view);
                half rim=1-saturate(dot(n,v));
                half shine=pow(saturate(dot(n,normalize(v+float3(-.48,.68,.14)))),18);
                half3 tint=lerp(half3(.19,.21,.155),half3(.71,.8,.69),rim)+shine*.72;
                return half4(MixFog(tint,i.fog),saturate(.39+.41*rim+.4*shine));
            }
            ENDHLSL
        }
    }
}
