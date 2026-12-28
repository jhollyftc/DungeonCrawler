Shader "Forgotten/Chains of the Warden"
{
    Properties { _Tide("Ember to soul", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Tide;
            CBUFFER_END
            struct Varyings {
                float4 clip:SV_POSITION;
                float4 col:COLOR;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                float3 p:TEXCOORD2;
                float fog:TEXCOORD3;
            };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL, half4 color:COLOR)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.fog=ComputeFogFactor(o.clip.z);
                o.p=p;
                o.n=TransformObjectToWorldNormal(n);
                o.col=color;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n),v=GetWorldSpaceNormalizeViewDir(i.world);
                float g=frac(52.982*frac(dot(floor(i.p.xy*302+i.p.z*float2(57,261)),float2(.06711,.005837))));
                float bands=sin(90*i.p.x+7*i.p.z+sin(i.p.z*9+i.p.x*13));
                float3 base=pow(i.col.rgb,2.2)*(.86+.2*g+.07*bands);
                half3 lit=.19+.085*n.y;
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,i.world);
                    float diffuse=saturate(dot(n,l.direction));
                    float spec=pow(saturate(dot(n,normalize(l.direction+v))),22);
                    lit+=l.color*min(1.65,l.distanceAttenuation)*(.64*diffuse+spec);
                LIGHT_LOOP_END
                half3 rune=lerp(half3(3.5,.44,.082),half3(.16,2.15,1.7),_Tide);
                half3 rgb=base*lit+pow(1-saturate(abs(dot(n,v))),4)*base*.43;
                rgb+=rune*i.col.a*(.83+.17*sin(2.7*_Time.y-i.p.y*5+i.p.x*3));
                return half4(MixFog(rgb,i.fog),1);
            }
            ENDHLSL
        }
    }
}