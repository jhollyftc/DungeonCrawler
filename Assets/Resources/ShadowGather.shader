Shader "Dungeon/Gathering shadow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off ZTest Always Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _Gather;
            float4 Vert(float3 pos:POSITION):SV_POSITION {return TransformObjectToHClip(pos);}
            half4 Frag(float4 position:SV_POSITION):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(position);
                float depth=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 p=TransformWorldToObject(ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP))*2;
                clip(1-max(max(abs(p.x),abs(p.y)),abs(p.z)));
                float t=_Gather.z;
                float2 q=p.xy;
                q.x+=.08*sin(q.y*7+t*3)+.045*sin(q.y*15-t*4);
                q.y+=.05*cos(q.x*13+t*2);
                float r=length(q)+.07*sin(q.x*18+t*3)*cos(q.y*14-t*4);
                float d=r-.76*_Gather.x;
                float falloff=_Gather.y*(1-smoothstep(.54,1,abs(p.z)));
                half ink=1-smoothstep(-.29,.18,d);
                half haze=(1-smoothstep(.01,.23,abs(d)))*smoothstep(-.12,.08,d);
                return half4(half3(.021,.028,.041)*haze*falloff,ink*falloff*.97);
            }
            ENDHLSL
        }
    }
}
