Shader "Dungeon/ThresholdLight"
{
    Properties { _Tint ("Spill",Vector)=(1,1,1,1) _Door ("Aperture",Vector)=(0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-35" "RenderType"="Transparent" }
        Pass
        {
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
                float4 _Tint;
                float4 _Door;
            CBUFFER_END

            struct V { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            V Vert(float3 positionOS:POSITION)
            {
                V o;
                float3 world = TransformObjectToWorld(positionOS);
                o.pos = TransformWorldToHClip(world);
                o.ray = world - _WorldSpaceCameraPos;
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float depth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                float3 world = _WorldSpaceCameraPos+i.ray*(depth/max(.001,-mul((float3x3)UNITY_MATRIX_V,i.ray).z));
                float3 p = TransformWorldToObject(world);
                clip(min(min(1.48-abs(p.x),.68-abs(p.y)),min(2.85-p.z,p.z+.43)));
                float opened = _Door.x;
                float bars = _Door.y;
                float z = max(0,p.z);
                float x = p.x/(1+.32*z);
                float edge = abs(x)/_Door.z;
                float width = 1-smoothstep(.67,1.01,edge);
                float low = 1-smoothstep(.15,.36,abs(p.y));
                float grain = .89+.11*sin(p.x*23+p.z*3)*sin(p.x*41-p.z);
                // A narrow hot seam at the door bottom, then a penumbra on uneven paving.
                float seam = exp2(-10*abs(p.z-.14)-22*abs(p.y-_Door.w+.025));
                float closed = width*(seam*2.7+low*exp2(-2.55*z)*.55)*grain;
                float slat = smoothstep(.1,.74,cos((x+.06*z)*25));
                float grate = lerp(.16,1,slat)*(1-smoothstep(.6,2.4,z));
                float pool = (1-smoothstep(.15,1.06,edge))*(1-smoothstep(.16,.5,abs(p.y)))
                    *exp2(-1.12*z)*(1-smoothstep(1.55,2.79,z));
                float spill = lerp(closed,pool*grate*.96,bars);
                spill = lerp(spill,pool*.28,opened);
                spill *= smoothstep(-.4,-.05,p.z);
                return half4(_Tint.rgb*spill,0);
            }
            ENDHLSL
        }
    }
}