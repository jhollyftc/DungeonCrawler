Shader "Forgotten/Dawn relief"
{
    Properties { _BaseMap("Albedo",2D)="white" {} _Awake("Placed seal",Float)=0 _Soul("Soul shrine",Float)=0 _Stone("Limestone",Float)=0 _Firebox("Firebox",Vector)=(0,0,0,0) _Inlay("Workshop metal",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float _Awake, _Soul, _Stone, _Inlay;
            float4 _Firebox;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float4 col:COLOR; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; float fog:TEXCOORD3; float3 local:TEXCOORD4; };
            struct Attributes
            {
                float4 p:POSITION;
                float3 n:NORMAL;
                float2 uv:TEXCOORD0;
                half4 color:COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.local=input.p.xyz;
                o.world=TransformObjectToWorld(input.p.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(input.n);
                o.fog=ComputeFogFactor(o.pos.z);
                o.col=input.color;
                o.uv=input.uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n), v=normalize(GetWorldSpaceViewDir(i.world));
                n*=dot(n,v)<0?-1:1;
                float3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                if(_Inlay>0)
                {
                    float grain=sin(dot(i.local,float3(116,53,41)))*sin(dot(i.local,float3(57,103,37)));
                    albedo=i.col.rgb*(.24+.32*i.col.rgb)*(.91+.09*grain);
                    // The recovered smith's hammer is seen at arm's length during tempering.
                    if(_Inlay>1.5)
                    {
                        float3 q=i.local-float3(.218,.069,0);
                        float2 bevel=abs(q.xy)*float2(1, .7);
                        float diamond=bevel.x+bevel.y;
                        float etch=max(1-smoothstep(.002,.004,abs(diamond-.045)),1-smoothstep(.013,.016,diamond));
                        float cheek=smoothstep(.06,.083,abs(q.z))*(1-smoothstep(.103,.115,abs(q.y)));
                        float nick=sin(q.y*388+sin(q.x*132))*sin((q.x+q.z)*216);
                        albedo*=.71+.14*nick+.16*grain;
                        if(q.x>-.1)
                        {
                            albedo*=.78+smoothstep(.102,.113,abs(q.y))*.66;
                            float rail=1-smoothstep(.003,.007,abs(abs(q.y)-.101));
                            albedo*=1-.75*cheek*(1-smoothstep(.047,.055,diamond));
                            albedo=lerp(albedo,float3(.61,.27,.061)*(.88+.12*grain),max(cheek*etch,rail));
                        }
                        else albedo*=.83+.17*sin(230*q.x+42*q.z+18*q.y);
                    }
                }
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
                float rim=pow(1-saturate(dot(n,v)),4);
                float glint=pow(saturate(dot(reflect(-v,n),normalize(float3(.3,.89,.5)))),18);
                c+=albedo*(rim*.39+glint*.23);
                c+=_Awake*half3(.21,1.55,1.2)*(.42+albedo.r)*(.73+.22*sin(_Time.y*2));
                if(_Stone>0)
                {
                    half worn=saturate(dot(albedo,float3(.33,.59,.08))*1.87);
                    c=lerp(c,c*half3(.72,.79,.85)*(.78+.22*worn),_Stone);
                }
                if(_Firebox.w>0)
                {
                    float3 d=(i.world-_Firebox.xyz)*float3(1,1.48,1);
                    float heat=saturate(1-dot(d,d)*1.64);
                    c+=_Firebox.w*heat*heat*(half3(.95,.124,.009)+albedo*half3(2,.48,.08));
                }
                if(_Soul>0)
                {
                    float3 p=i.local;
                    float core=1-smoothstep(.074,.121,length(p.xz*float2(1,1.18)));
                    core*=smoothstep(.585,.656,p.y)*(1-smoothstep(.88,.916,p.y));
                    float veins=sin(41*p.y+4*sin(p.x*34+p.y*21)+_Time.y*1.7);
                    c+=half3(.042,1.25,1.12)*core*_Soul*(.94+.22*veins+rim+albedo.g);
                    c+=half3(.21,.81,.71)*_Soul*smoothstep(.42,.53,albedo.g-albedo.r)*1.4;
                }
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
    }
}
