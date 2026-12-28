Shader "Forgotten/Gilt"
{
    Properties { _BaseMap("Pigment",2D)="white" {} _Cloth("Tailored",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float _Cloth;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float4 col:COLOR; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; float fog:TEXCOORD3; float3 local:TEXCOORD4; };
            Varyings Vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Varyings o;
                o.local=p.xyz;
                o.world=TransformObjectToWorld(p.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.fog=ComputeFogFactor(o.pos.z);
                o.col=color;
                o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n), v=normalize(GetWorldSpaceViewDir(i.world));
                n*=dot(n,v)<0?-1:1;
                float3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float3 p=i.local;
                float weave=sin(dot(p,float3(73,88,191)))*sin(138*p.y+27*sin(4*p.z));
                float grain=frac(52.982*frac(dot(floor(p.xy*920+p.zz*61),float2(.06711,.005837))));
                albedo=lerp(albedo,pow(i.col.rgb,2.15)*(.84+.09*weave+.16*grain),saturate(_Cloth));
                half3 light=.23+.19*n.y;
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,i.world);
                    light+=min(half3(1.6,1.6,1.6),l.color*l.distanceAttenuation)*(.11+.57*floor(4*saturate(dot(n,l.direction)*.83+.17))*.25);
                LIGHT_LOOP_END
                float edge=smoothstep(.07,.37,dot(n,v));
                half3 c=albedo*(min(light,1.44)+.14)*lerp(.12,1,edge);
                if(_Cloth>.5)
                {
                    float side=.62+.38*saturate(dot(n,normalize(float3(.6,.9,.3))));
                    c*=side*(.81+.12*floor(3*saturate(n.y+.2)));
                }
                // A moving, warm specular stripe helps silver read against old wood.
                // Keep the blue opal and the gold filigree in their own palette.
                if(_Cloth<.5)
                {
                    float3 offset=i.world-TransformObjectToWorld(float3(0,0,0));
                    float sweep=dot(offset,float3(2.5,6,.8))+3*frac(_Time.y*.29)-1.5;
                    float gleam=saturate(1-abs(sweep)*6);
                    float rim=pow(1-saturate(dot(n,v)),3);
                    half3 metal=lerp(half3(1,.69,.28),half3(.39,.76,1),saturate((albedo.b-albedo.r)*5));
                    c+=metal*edge*(.052+.46*rim+.28*gleam*gleam);
                }
                float glint=pow(saturate(dot(reflect(-v,n),normalize(float3(.3,.89,.5)))),22);
                c+=glint*.22*max(albedo.r,albedo.b);
                if(_Cloth>.5 && i.col.g>.82 && i.col.b>.7)c=half3(.21,2.9,2.38);
                if(_Cloth>1.5 && i.col.r>.98 && i.col.b<.08)
                {
                    float pulse=.85+.12*sin(_Time.y*4+6*p.x+5*p.z);
                    c=_Cloth>2.5 ? lerp(half3(1.65,.085,.008),half3(4.3,1.24,.09),i.col.g)*pulse : half3(.04,.028,.023);
                }
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
    }
}
