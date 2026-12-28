Shader "Dungeon/Fountain water"
{
    Properties {
        [Normal] _BumpMap ("Surface",2D)="bump"{}
        _Cascade("Falling water",Float)=0
        _Flow("Pressure, phase, silt, magic",Vector)=(1,0,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _Flow;
            float4 _AbbeyBasin;
            float _Cascade;
            CBUFFER_END
            struct Varyings {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                float3 normalWS:TEXCOORD1;
                float3 coord:TEXCOORD2;
                float fog:TEXCOORD3;
            };
            float Pressure(float t) {
                float slow=sin(t*1.35+_Flow.y);
                return _Flow.x*(_Flow.x<.5 ? .09+.91*smoothstep(-.65,.1,slow):1+.045*slow);
            }
            float Reach(float t){return .48+.475*sqrt(Pressure(t));}
            Varyings Vert(float3 p:POSITION,float4 seed:TEXCOORD0){
                Varyings o;
                float t=_Time.y,clock=t+_Flow.y;
                o.normalWS=float3(0,1,0);
                o.coord=float3(-p.yx*200,0);
                if(_AbbeyBasin.y>0)o.coord=float3(p.x,(p.z-_AbbeyBasin.x)/_AbbeyBasin.y,0);
                if(_Cascade>.5){
                    float pressure=Pressure(t-.3*seed.x);
                    if(seed.z<.5){
                        float u=seed.x;
                        float3 tangent=normalize(float3(0,-.93*u,Reach(t-u*.3)-.48));
                        float3 n=p.x*float3(1,0,0)+p.y*float3(0,tangent.z,-tangent.y);
                        float travel=u*.3-clock;
                        float noise=sin(71*travel+seed.y*12.566)+.63*sin(135*travel-u*5);
                        float radius=.047*pressure*rsqrt(1+1.4*u)*(1+noise*(.042+.065*u));
                        float3 centre=float3(.005*u*sin(46*travel),.978-.476*u*u,lerp(.48,Reach(t-u*.3),u));
                        p=centre+n*radius;
                        o.normalWS=TransformObjectToWorldNormal(n);
                        o.coord=float3(seed.xy,noise);
                    }else{
                        float a=seed.y*6.283185;
                        float2 dir=float2(sin(a),cos(a));
                        float age=frac(clock*(1.27+seed.w*1.8)+seed.x);
                        float r=(.003+.006*seed.x)*sqrt(pressure);
                        float3 centre;
                        if(seed.z<1.5){
                            float life=(.16+.21*seed.w)*sqrt(pressure);
                            float sec=life*age;
                            centre=float3(0,.505,Reach(t-sec-.3));
                            centre.xz+=dir*(.023+sec*(.19+seed.x*.42));
                            centre.y+=4.905*sec*(life-sec);
                        }else{
                            float u=sqrt(age);
                            centre=float3(0,.513-.012*u,Reach(t-.3));
                            centre.xz+=dir*(.02+u*(.048+seed.x*.087));
                            r*=1.87*sin(age*3.14159);
                        }
                        o.normalWS=TransformObjectToWorldNormal(p);
                        p=centre+p*r*float3(1,seed.z<1.5?1.55:.56,1);
                        o.coord=float3(age,a,3);
                    }
                }
                o.positionWS=TransformObjectToWorld(p);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input):SV_Target{
                clip(_Flow.x-.001);
                float clock=_Time.y+_Flow.y;
                float2 screen=GetNormalizedScreenSpaceUV(input.positionCS);
                float3 view=GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 n=normalize(input.normalWS);
                float2 uv=input.coord.xy;
                float foam=0,glow=0;
                float3 pigment=lerp(float3(.089,.19,.151),float3(.156,.142,.054),_Flow.z);
                float alpha=.74;
                float2 distortion=0;
                if(_Cascade<.5){
                    float2 noise=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv*1.34+clock*float2(.067,.043))).xy;
                    noise+=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv.yx*2.7-clock*float2(.11,.027))).yx*.59;
                    float2 delta=uv-float2(0,Reach(_Time.y-.3));
                    float dist=length(delta)+.021*noise.x+.009*sin(delta.x*33+clock*4)*sin(delta.y*29-clock*2);
                    float strength=Pressure(_Time.y-.3);
                    float wave=dist*44-clock*17+noise.y*.62;
                    float decay=exp(-dist*3.65)*strength;
                    float2 slope=delta/max(.036,length(delta))*decay*(.36*cos(wave)+.18*sin(wave*1.8))+.29*noise;
                    // Rotation only, independent of the original FBX conversion scale.
                    n=normalize(float3(0,1,0)+SafeNormalize(TransformObjectToWorldDir(float3(-slope.y,-slope.x,0),false))*length(slope));
                    if(_AbbeyBasin.y>0)n=normalize(float3(0,1,0)+TransformObjectToWorldDir(float3(-slope.x,0,-slope.y),false));
                    distortion=slope*.025;
                    float depth=max(0,LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams)-LinearEyeDepth(input.positionCS.z,_ZBufferParams));
                    float edge=1-smoothstep(.002,.048,depth);
                    foam=smoothstep(.52,1.08,decay+noise.x*.35)*.62+edge*saturate(.19+noise.y*.36);
                    foam+=smoothstep(.88,1,sin(wave))*decay*.16;
                    glow=decay*(.42+.38*sin(wave));
                    pigment*=lerp(.97,.49,saturate(depth*3.7))*(1+.24*noise.y);
                    alpha=lerp(.31,.72,saturate(depth*2.6));
                }else{
                    clip(dot(n,view));
                    bool drop=input.coord.z>2;
                    float2 flowUV=float2(uv.y,uv.x*.54-clock*1.78);
                    float2 streak=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,flowUV)).xy;
                    n=normalize(n+float3(streak.x*.36,streak.y*.19,streak.x*.24));
                    pigment=lerp(pigment,float3(.32,.47,.46),.5+.25*streak.x);
                    foam=drop?.5:smoothstep(.15,.63,streak.y)*.34;
                    distortion=mul((float3x3)UNITY_MATRIX_V,n).xy*.009;
                    alpha=drop?.9:.48;
                }
                half3 diffuse=half3(.13,.16,.17)+max(0,SampleSH(n))*.55;
                half3 shine=0;
                InputData inputData=(InputData)0;
                inputData.positionWS=input.positionWS;
                inputData.normalWS=n;
                inputData.viewDirectionWS=view;
                inputData.normalizedScreenSpaceUV=screen;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
                    float3 radiance=l.color*min(1.4,l.distanceAttenuation)*l.shadowAttenuation;
                    float h=saturate(dot(n,SafeNormalize(view+l.direction)));
                    diffuse+=radiance*(.12+.72*smoothstep(.05,.78,dot(n,l.direction)));
                    shine+=radiance*(.18*pow(h,14)+1.4*smoothstep(.965,.999,h));
                LIGHT_LOOP_END
                float rim=pow(1-saturate(abs(dot(n,view))),3);
                float3 color=lerp(pigment,float3(.57,.64,.56),saturate(foam))*diffuse+shine;
                color+=rim*(.075+.26*diffuse)*float3(.59,.84,.88);
                color+=_Flow.w*float3(.024,.25,.33)*(.36+glow+rim);
                if(_Cascade>.5) color+=float3(.24,.35,.37)*(.22+rim+foam);
                float3 background=SampleSceneColor(saturate(screen+distortion));
                color=lerp(background,color,saturate(alpha+.5*foam+rim*.3));
                return half4(MixFog(color,input.fog),_Cascade>.5?.78:.94);
            }
            ENDHLSL
        }
    }
}
