Shader "Forgotten/Impact Refraction"
{
    Properties { _Wave ("Phase, profile, strength", Vector) = (0,0,0,0) }
    SubShader
    {
        // Refract only opaque dungeon geometry before smoke, fire, sparks and spell trails.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-55" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Wave;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float2 xy:TEXCOORD0; };

            Varyings Vert(float3 pos:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(pos);
                o.xy=uv*2-1;
                return o;
            }

            float Front(float distance,float width)
            {
                return 1-smoothstep(0,width,abs(distance));
            }

            half4 Frag(Varyings i):SV_Target
            {
                float t=_Wave.x;
                float r=length(i.xy);
                clip(1-r);
                float2 dir=i.xy/max(.001,r);
                float2 tangent=float2(-dir.y,dir.x);
                float distance=r-(.10+.83*(1-(1-t)*(1-t)));
                float force=Front(distance,.145)-.52*Front(distance+.16,.10);
                float curl=0;
                float gain=smoothstep(0,.12,t)*(1-smoothstep(.43,1,t));

                if(_Wave.y==1) // turbulent heat in the wake of the flame front
                {
                    float noise=sin(i.xy.x*23+t*14)*cos(i.xy.y*18-t*21);
                    force=Front(distance+.036*noise,.16)+.36*noise*Front(distance+.26,.26);
                    curl=.32*noise;
                }
                else if(_Wave.y==2) // two closely spaced, crisp ice fractures
                {
                    force=Front(distance,.065)-.73*Front(distance+.105,.05);
                }
                else if(_Wave.y==3) // secondary discharge coincides with the light echo at 180 ms
                {
                    float echo=saturate((t-.46)/.54);
                    float front=.14+.72*saturate(t/.55);
                    force=Front(r-front,.12)*(1-smoothstep(.32,.58,t))
                         -Front(r-.12-.67*echo,.11)*smoothstep(.46,.54,t);
                    curl=.24*sin(48*t);
                    gain=smoothstep(0,.055,t)*(1-smoothstep(.71,1,t));
                }
                else if(_Wave.y==4) // vortex contracts towards the roots
                {
                    force=-Front(r-.86+.74*smoothstep(0,1,t),.19);
                    curl=.72;
                }

                if(_Wave.y==5)
                {
                    float shear=sin(i.xy.x*13+t*7)*cos(i.xy.y*11-t*5);
                    float front=distance+.025*shear;
                    force=Front(front,.11)-.5*Front(front+.105,.16);
                    curl=.15*shear;
                }
                float mask=saturate(abs(force)*1.6)*gain*(1-smoothstep(.83,1,r));
                clip(mask-.008);
                float2 uv=GetNormalizedScreenSpaceUV(i.pos);
                float2 offset=(dir+tangent*curl)*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1);
                #if UNITY_UV_STARTS_AT_TOP
                    offset.y=-offset.y;
                #endif
                float2 sampleUV=uv-offset*(_Wave.z*force*gain);
                float edge=min(min(sampleUV.x,sampleUV.y),min(1-sampleUV.x,1-sampleUV.y));
                mask*=smoothstep(0,.02,edge);
                // Do not drag a nearer wall or creature across the shock front.
                float sceneZ=LinearEyeDepth(SampleSceneDepth(sampleUV),_ZBufferParams);
                mask*=smoothstep(-.1,.06,sceneZ-rcp(i.pos.w));
                return half4(SampleSceneColor(sampleUV),mask*.88);
            }
            ENDHLSL
        }
    }
}
