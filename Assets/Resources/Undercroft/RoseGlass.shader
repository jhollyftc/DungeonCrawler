Shader "Forgotten/Rose of the Forgotten"
{
    Properties
    {
        _BaseMap("Tripo glass and masonry",2D)="white"{}
        _Mending("Repaired panes",Range(0,1))=1
        _Vow("Consecrated",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Mending, _Vow;
            CBUFFER_END
            struct Output {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float2 disc:TEXCOORD3;
                float fog:TEXCOORD4;
            };
            Output Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0)
            {
                Output o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.disc=p.xy*2;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float3 n=normalize(i.normal);
                float3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float3 light=.14+.065*n.y;
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,i.world);
                    light+=min(1.5,l.color*l.distanceAttenuation)*(.08+.38*saturate(dot(n,l.direction)));
                LIGHT_LOOP_END

                // Identify coloured glass from the supplied albedo. The dark lead,
                // outer stone ring and bronze tracery retain the light of the nave.
                float r=length(i.disc);
                float a=atan2(i.disc.x,i.disc.y+.00001);
                float teal=smoothstep(.018,.14,max(albedo.b,albedo.g)-albedo.r);
                float gold=smoothstep(.26,.58,albedo.r-albedo.b)*smoothstep(.12,.3,albedo.g);
                float ruby=smoothstep(.055,.35,albedo.r-max(albedo.g,albedo.b));
                float pane=max(max(teal,gold),ruby)*(1-smoothstep(.735,.77,r));
                // Each of the twelve petals has an inner and outer light. The
                // central crystal remains visible even in the abandoned nave.
                float sector=round(a*12/6.283185);
                float band=step(.57,r);
                float threshold=.13+.52*frac(sector*.618034+.31)+band*.25;
                float whole=max(1-step(.217,r),smoothstep(threshold-.08,threshold+.08,_Mending));
                float crack=abs(frac(a*1.90986+.21*r+.018*sin(58*r))-.35);
                whole*=1-(1-smoothstep(.36,.9,_Mending))*smoothstep(.24,.28,r)*
                    (1-smoothstep(.002,.005+fwidth(crack),crack));
                float3 rim=albedo*(min(light,1.25)+.13*_Mending);
                float3 glass=albedo*(.059+whole*(.76+1.22*_Mending+.085*sin(a*12+5*r+.63*_Time.y)));
                glass+=albedo*whole*_Vow*(.44+.12*sin(_Time.y*1.6));
                float3 color=lerp(rim,glass,pane);
                // Keep the jewel readable down the full nave without brightening the frame.
                float range=distance(GetCameraPositionWS(),TransformObjectToWorld(float3(0,0,0)));
                float clear=1-smoothstep(17,33,range);
                return half4(lerp(MixFog(color,i.fog),color,clear*pane*whole),1);
            }
            ENDHLSL
        }
    }
}
