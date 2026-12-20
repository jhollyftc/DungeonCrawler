Shader "Dungeon/Transient Details"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+12" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Assets/Shaders/DungeonDetailLight.hlsl"
            struct Varyings { float4 position : SV_POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings Vert(float3 position : POSITION, half4 tint : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformWorldToHClip(position);
                o.tint = tint;
                o.world=position;
                o.fog=ComputeFogFactor(o.position.z);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // The transient batch also carries emissive sparks and first-person effects.
                if (i.uv.x>2)
                {
                    i.uv.x-=4;
                    i.tint.rgb=LightDetail(i.tint.rgb,i.world,half3(0,1,0),i.position,i.fog);
                }
                half falloff = saturate(1 - dot(i.uv,i.uv));
                return half4(i.tint.rgb,i.tint.a * falloff * falloff);
            }
            ENDHLSL
        }
    }
}
