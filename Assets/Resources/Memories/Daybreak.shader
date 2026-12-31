Shader "Forgotten/Daybreak"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct v {float4 p:SV_POSITION;float3 at:TEXCOORD0;};
            v Vert(float4 p:POSITION){v o;o.p=TransformObjectToHClip(p.xyz);o.at=TransformObjectToWorld(p.xyz);return o;}
            float Hash(float x){return frac(sin(x*107.83)*3233.141);}
            float Ridge(float x){float i=floor(x);return lerp(Hash(i),Hash(i+1),smoothstep(0,1,frac(x)));}
            half4 Frag(v o):SV_TARGET{
                float3 v=normalize(o.at-_WorldSpaceCameraPos);
                float2 q=v.xy/max(.01,v.z);
                float r=distance(q,float2(.04,.02));
                float3 sky=lerp(float3(1,.53,.14),float3(.33,.59,.79),smoothstep(0,.73,q.y));
                for(int n=0;n<5;n++){
                    float x=q.x+17*n;
                    float crest=.14*Ridge(x*4)+.055*Ridge(13*x)+.026*Ridge(41*x)+.012*Ridge(x*210);
                    float ridgeY=-.137-n*.072+crest+.18*abs(q.x);
                    float3 c=lerp(float3(.78,.36,.155),float3(.032,.078,.065),n*.234);
                    sky=lerp(sky,c,1-smoothstep(ridgeY-.003,ridgeY+.005,q.y));
                }
                float3 sun=float3(1,.78,.33)*(.37*exp(-r*5)+.73*exp(-r*15))+(1-smoothstep(.056,.062,r))*float3(1,1,.85);
                return half4(sky+sun,1);
            }
            ENDHLSL
        }
    }
}
