Shader "Dungeon/WindowLight"
{
    Properties { _Strength ("Scattering", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            // Render the exit face so the eye can pass through a beam.
            Blend One One
            ColorMask RGB
            Cull Front ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END
            struct Input
            {
                float3 pos : POSITION;
                float3 source : TEXCOORD0;
                float4 axis : TEXCOORD1;
                float4 extent : TEXCOORD2;
                float4 tint : COLOR;
            };
            struct V
            {
                float4 pos : SV_POSITION;
                float3 ray : TEXCOORD0;
                float3 local : TEXCOORD1;
                nointerpolation float3 eye : TEXCOORD2;
                nointerpolation half4 tint : TEXCOORD3;
            };
            // Shear into a unit box along the incoming light direction.
            float3 projectBeam(float3 p, Input v)
            {
                float z = dot(p.xz,v.axis.xy);
                float x = dot(p.xz,float2(v.axis.y,-v.axis.x));
                return float3((float2(x,p.y)-z*v.axis.zw)*v.extent.xy,z*v.extent.z);
            }
            V Vert(Input v)
            {
                V o;
                float3 eye = _WorldSpaceCameraPos-v.source;
                float fade = 1-smoothstep(13,22,length(eye));
                o.pos = fade>0 ? TransformWorldToHClip(v.pos) : float4(0,0,0,1);
                o.ray = v.pos-_WorldSpaceCameraPos;
                o.local = projectBeam(o.ray,v);
                o.eye = projectBeam(eye,v);
                o.tint = half4(v.tint.rgb*fade*_Strength,v.tint.a);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 inv = rcp(i.local + lerp(-1e-6,1e-6,step(0,i.local)));
                float3 entry = (float3(-1,-1,0)-i.eye)*inv;
                float3 exitT = (1-i.eye)*inv;
                float3 nearT = min(entry,exitT);
                float start = max(0,max(nearT.x,max(nearT.y,nearT.z)));
                float depth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                float stop = min(1,depth/max(.001,-mul((float3x3)UNITY_MATRIX_V,i.ray).z));
                if (stop<=start) return 0;

                // Integrate the feathered light profile only up to visible masonry.
                float mass = 0;
                [unroll] for(int j=0;j<8;j++)
                {
                    float3 p = i.eye+i.local*lerp(start,stop,(j+.5)/8);
                    float2 q = p.xy/(.63+.36*p.z);
                    float shape = saturate(1-dot(q,q));
                    float ribs = .66+.34*cos(12*q.x+i.tint.a+sin(q.y*3)*.23);
                    float veil = .9+.1*sin(p.y*6+p.x*4+_Time.y*.43+i.tint.a);
                    mass += shape*sqrt(shape)*ribs*veil*(1-smoothstep(.12,1,p.z))*smoothstep(0,.055,p.z);
                }
                return half4(i.tint.rgb*(mass*(stop-start)*length(i.ray)/8),0);
            }
            ENDHLSL
        }
    }
}