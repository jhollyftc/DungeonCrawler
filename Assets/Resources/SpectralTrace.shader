Shader "Dungeon/SpectralTrace"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-28" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; half2 uv:TEXCOORD0; half4 color:COLOR; };
            V Vert(float3 p:POSITION, half2 uv:TEXCOORD0, half4 color:COLOR)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.uv=uv;
                o.color=color;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half f=saturate(1-dot(i.uv,i.uv));
                half4 c=i.color*f*f*f;
                return half4(c.rgb,saturate(c.a));
            }
            ENDHLSL
        }
    }
}