Shader "Dungeon/Grotto springs"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-31" "RenderType"="Transparent"}
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/Shaders/GrottoAir.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _CaveAxis;
            float _CaveStart;
            float4 _IceA,_IceB,_Surge;
            float4 _Breach,_Jet;
            float4 _Paddle0,_Paddle1,_Paddle2,_Paddle3,_Paddle4;
            float4 _Spring,_Pool,_Ring0,_Ring1,_Ring2;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float4 uv:TEXCOORD1; float4 local:TEXCOORD2; float rapid:TEXCOORD3; half fog:TEXCOORD4; };
            float hash(float2 p){float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
            float noise(float2 p){
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            V Vert(float3 p:POSITION,float4 uv:TEXCOORD0,float4 attr:TEXCOORD1){
                V o;
                float t=_Time.y,k=uv.z,id=uv.w;
                float2 size=0;
                float alpha=1;
                if(k>=6){
                    float age=max(0,t-_Breach.w);
                    float power=_Jet.z;
                    float2 dir=attr.xy;
                    float back=1-.4*dot(dir,_Jet.xy);
                    p=_Breach.xyz;
                    if(k==6){
                        float u=uv.y;
                        float h=max(0,(5.3*id*back*power-7.4*age)*age);
                        float curl=u*u*(.36+.13*attr.w)+sin(u*3.14)*.065*attr.z;
                        p.xz+=dir*(.29+age*(.95+.32*attr.z)+curl*power);
                        p.xz+=float2(-dir.y,dir.x)*(.092*attr.z*u*u);
                        p.y+=u*h-.012;
                        alpha=saturate(h*7)*saturate(1-age*1.4);
                    }else if(k==7){
                        float a=max(0,age-id*.105);
                        float speed=(2.1+attr.z*3.75)*sqrt(back*power);
                        p.xz+=dir*(.36+a*(.56+attr.w*1.85));
                        p.y+=a*(speed-5.5*a);
                        alpha=saturate((p.y-_Breach.y)*13)*.94;
                        size=float2(.006+.013*id,.011+.006*abs(speed-11*a))*power;
                    }else{
                        p.xz+=dir*(.34+age*(.48+attr.w));
                        p.y+=.035+age*(.39+.58*attr.z);
                        size=(.14+age*.47)*power;
                        alpha=.17*saturate(age*12)*saturate(1-age*1.22);
                    }
                }else if(k==1){
                    float travel=uv.y*uv.y*17-t*12+id*7;
                    p.xz+=attr.xy*(.019*sin(travel)+.022*sin(travel*2.1))*uv.y;
                }else if(k==2){
                    float age=frac(id+t*(1.17+attr.x*1.1));
                    float life=.28+.47*attr.z;
                    float a=attr.y*6.283;
                    p.xz+=float2(cos(a),sin(a))*age*(.22+attr.x*.78);
                    p.y+=4.905*life*life*age*(1-age);
                    size=float2(.011,.027)*(.49+attr.y);
                    alpha=.78*(1-age);
                }else if(k==3){
                    float age=frac(id+t*(.25+attr.x*.35));
                    p.xz+=float2(cos(attr.z*6.28),sin(attr.z*6.28))*(.1+age)*1.14;
                    p.y+=age*(.38+attr.y*.72);
                    size=(.2+.66*age)*attr.w;
                    alpha=sin(age*3.14159)*.085;
                }else if(k==4){
                    float age=fmod(t+id,3.6+.18*id);
                    alpha=step(age*age*4.905,attr.x);
                    p.y-=min(attr.x,age*age*4.905);
                    size=float2(.014,.022+.085*age);
                }
                o.world=TransformObjectToWorld(p)+UNITY_MATRIX_I_V._m00_m10_m20*(size.x*uv.x)+UNITY_MATRIX_I_V._m01_m11_m21*(size.y*uv.y);
                o.local=float4(p.xz,attr.x,alpha);
                o.rapid=k==0?attr.y:0;
                o.pos=TransformWorldToHClip(o.world);
                o.fog=ComputeFogFactor(o.pos.z);
                o.uv=uv;return o;
            }
            float paddle(float2 p,float4 r){
                float age=_Time.y-r.z;
                float2 offset=p-r.xy;
                if(age>.84 || dot(offset,offset)>.36) return 0;
                float d=length(offset)-(.052+age*.42)*min(1.23,r.w);
                return cos(d*91)*saturate(1-abs(d)*10)*saturate(1-age*1.2)*r.w;
            }
            float ring(float2 p,float4 r){
                float age=_Time.y-r.z;
                float d=length(p-r.xy)-age*1.06;
                return sin(d*46)*saturate(1-abs(d)*4)*saturate(1-age)*r.w;
            }
            float fallDist(float2 p,float4 source){return length((p-source.xy)/source.z);}
            // Short screen-space ray against the opaque cave. Fade at screen
            // edges and use the colour of the cavern air for missing hits.
            float3 reflected(float3 origin,float3 ray){
                float3 tint=float3(.033,.108,.143);
                float4 a=TransformWorldToHClip(origin);
                float4 b=mul(UNITY_MATRIX_VP,float4(ray,0));
                [loop]for(int j=1;j<=9;j++){
                    float4 hit=a+b*(.19*j*j);
                    if(hit.w<.1)break;
                    float2 uv=hit.xy/hit.w*float2(.5,.5*_ProjectionParams.x)+.5;
                    float edge=max(abs(uv.x-.5),abs(uv.y-.5));
                    if(edge>.496)break;
                    float z=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                    float delta=hit.w-z;
                    if(delta>=0 && delta<.45*j && z>a.w+.09){
                        tint=lerp(tint,SampleSceneColor(uv),1-smoothstep(.39,.49,edge));
                        break;
                    }
                }
                return tint;
            }
            float iceMask(float2 p,float4 patch,float t){
                float left=patch.z-t;
                if(left<=0 || patch.w==0)return 0;
                float d=length(p-patch.xy)+.26*(noise(p*4)-.5);
                float radius=3.15*smoothstep(0,.32,6-left);
                return (1-smoothstep(radius-.19,radius+.06,d))*smoothstep(0,.68,left);
            }
            half4 Frag(V i):SV_Target{
                float t=_Time.y;
                float2 screen=GetNormalizedScreenSpaceUV(i.pos);
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float3 n=float3(0,1,0);
                float2 p=i.local.xy;
                float kind=i.uv.z;
                float alpha=i.local.w,foam=0,depth=0;
                float3 tint=float3(.014,.137,.132);
                float2 offset=0;
                float gloss=0;
                bool spring=kind==5;
                if(kind==0 || spring){
                    float basin=saturate(i.local.z);
                    float2 q=spring?i.uv.xy:float2(i.uv.x*(1+basin),p.y);
                    float2 drift=float2(0,t);
                    float2 ripples=float2(noise(q*float2(7,3)-drift*3.1),noise(p*5+drift.yx*.9))-.5;
                    float d=min(fallDist(p,_Spring),fallDist(p,_Pool))+.17*ripples.x;
                    float waves=spring?0:sin(d*28-t*11)*exp(-max(d,0)*1.35);
                    float stepWave=ring(p,_Ring0)+ring(p,_Ring1)+ring(p,_Ring2);
                    if(!spring){
                        float wake=paddle(p,_Paddle0)+paddle(p,_Paddle1)+paddle(p,_Paddle2)
                                  +paddle(p,_Paddle3)+paddle(p,_Paddle4);
                        stepWave+=wake*1.48;
                        foam+=.27*max(0,wake);
                    }
                    if(_Jet.w>0 && !spring){
                        float age=t-_Breach.w;
                        float rim=length(p-_Breach.xz)-.33-1.45*age;
                        float strength=_Jet.z*saturate(1-age*.88);
                        stepWave+=sin(31*rim)*saturate(1-abs(rim)*2.5)*strength*2.2;
                        foam+=smoothstep(.1,.7,noise(p*12-t))*strength*saturate(1-abs(rim+.12)*3.3);
                    }
                    float2 slope=ripples*lerp(.28,.104,basin)+.19*waves+.14*stepWave;
                    n=TransformObjectToWorldDir(float3(slope.x,1,slope.y+.16*(1-basin)));
                    depth=max(0,LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams)-LinearEyeDepth(i.pos.z,_ZBufferParams));
                    offset=mul((float3x3)UNITY_MATRIX_V,n-float3(0,1,0)).xy*.062*saturate(depth*6);
                    foam+=.86*(1-smoothstep(.23,.78,d+(.23*ripples.y)))+.38*abs(waves)+.19*abs(stepWave);
                    if(spring){
                        float flow=noise(q*float2(8,3)-drift*3.4);
                        float lip=1-smoothstep(.04,.95,-q.y+.18*ripples.x);
                        foam=(.14+.5*flow)*lip+.09*smoothstep(.63,.86,flow);
                        tint=float3(.012,.168,.165);
                    }
                    foam+=.22*(1-smoothstep(.015,.105,depth))*smoothstep(-.25,.35,ripples.y);
                    foam+=.17*smoothstep(.32,.51,ripples.x)*(1-basin);
                    if(i.rapid>.01){
                        float2 rush=float2(i.uv.x*23+1.2*ripples.x,(p.y-t*1.42)*2.6);
                        foam+=i.rapid*.68*smoothstep(.51,.88,noise(rush)+ripples.y*.29);
                    }
                    gloss=pow(1-saturate(dot(view,n)),3);
                    alpha=.96*smoothstep(-.33,.02,i.uv.w);
                    if(spring){
                        // Hand off to the accelerating strands over an irregular
                        // crest. Hide the underside when viewed from the basin.
                        alpha*=smoothstep(-.13,.24,-q.y+.13*ripples.y)*smoothstep(-.02,.11,view.y);
                    }
                    clip(alpha-.005);
                }else if(kind==1){
                    float2 q=float2(i.uv.x*.61+i.uv.w*27,i.uv.y*i.uv.y*4.2-t*4.25);
                    float streak=noise(q)+.55*noise(q*float2(3,1.4));
                    float churn=noise(float2(i.uv.w*10,q.y*3.4))+noise(q*float2(3,8))*.43;
                    foam=smoothstep(.48,1.35,streak*.53+.5*churn+.15*i.uv.y);
                    foam+=.56*smoothstep(.81,1,i.uv.y);
                    alpha=(1-.91*smoothstep(.48,1,abs(i.uv.x)))*(.22+.39*foam);
                    alpha*=smoothstep(-.14,.015,i.uv.y+.026*(streak-.75));
                    tint=float3(.043,.176,.224);
                    n=normalize(view+float3(.53*i.uv.x,.27,.31*streak));
                    offset=float2(streak-.75,i.uv.x)*.008;
                }else{
                    if(kind==6){
                        float2 tex=i.uv.xy*float2(44,4);
                        float froth=noise(tex+float2(0,-t*6))*.63+noise(tex*2.7)*.37;
                        float rim=i.uv.y+.72*(froth-.48);
                        float holes=noise(tex*float2(2,4)+t*.64);
                        alpha*=smoothstep(.12,.37,holes+.28-i.uv.y*.42);
                        alpha*=smoothstep(.04,.27,i.uv.y)*(1-smoothstep(.88,1.06,rim));
                        clip(alpha-.012);
                        float crest=smoothstep(.48,.9,rim);
                        foam=.2+.7*crest+.26*froth;
                        alpha*=.61+.39*crest;
                        tint=float3(.04,.34,.41);
                        n=normalize(view+.44*float3(froth-.5,i.uv.y,.15));
                    }else{
                    float r=dot(i.uv.xy,i.uv.xy);
                    clip(1-r);
                    if(kind==3 || kind==8){
                        float soft=saturate((LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams)-LinearEyeDepth(i.pos.z,_ZBufferParams))*3);
                        alpha*=soft*(1-r)*(.26+noise(i.uv.xy*3+t*.34));
                    }else alpha*=1-r*r;
                    clip(alpha-.002);
                    foam=.95;
                    }
                }
                float3 lit=float3(.065,.13,.165),spec=0;
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;inputData.normalWS=n;inputData.viewDirectionWS=view;inputData.normalizedScreenSpaceUV=screen;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                    float3 energy=l.color*min(1.25,l.distanceAttenuation)*l.shadowAttenuation;
                    lit+=energy*(.11+.62*saturate(dot(n,l.direction)));
                    spec+=energy*pow(saturate(dot(n,SafeNormalize(view+l.direction))),73);
                LIGHT_LOOP_END
                float3 col=lit*tint;
                if(kind==0 || spring){
                    float density=.18+.67*saturate(depth*1.24);
                    col=lerp(SampleSceneColor(saturate(screen+offset)),col,density);
                    if(gloss>.014)col=lerp(col,reflected(i.world,reflect(-view,n)),saturate(gloss*1.21));
                    col+=gloss*float3(.023,.073,.082)+.67*spec;
                }else if(kind==1){
                    col=lerp(SampleSceneColor(saturate(screen+offset)),col,.74)+.14*spec;
                }
                col=lerp(col,float3(.67,.8,.81)*(.13+lit*.54),saturate(foam));
                if(kind==6)col+=.31*spec+.13*foam;
                if(kind==7)col+=float3(.17,.25,.29)*(1-saturate(i.uv.y))*.83;
                if(kind==0){
                    float ice=max(iceMask(p,_IceA,t),iceMask(p,_IceB,t));
                    if(ice>0){
                        float2 q=p+.07*float2(noise(p*7),noise(p*4+9));
                        float vein=abs(noise(q*2.5)+.22*noise(q*6)-.61);
                        float lines=1-smoothstep(.002,.022,vein);
                        float frost=.25+.5*noise(q*3)+.24*noise(p*31)+.46*lines;
                        float3 crystal=float3(.16,.48,.64)*frost*(.45+lit)+float3(.08,.23,.29)*lines;
                        col=lerp(col,crystal,ice*.96);
                    }
                    float age=t-_Surge.z;
                    if(_Surge.w>0 && age>=0 && age<.86 && ice<.1){
                        float r=length(p-_Surge.xy);
                        float jitter=noise(p*3+floor(age*22))-.5;
                        float wire=abs(noise(p*1.8+jitter*.45)-.5);
                        float glow=(1-smoothstep(.004,.04,wire))+.13;
                        float pulse=saturate((age*32-r)*3)*(1-smoothstep(.18,.86,age));
                        col+=float3(.38,.65,1.8)*pulse*glow*(1-smoothstep(_Surge.w-.7,_Surge.w,r));
                    }
                }
                return half4(lerp(MixFog(col,i.fog), GrottoMist(col,i.world,_CaveAxis,_CaveStart),
                    GrottoImmersion(_CaveAxis,_CaveStart)),alpha);
            }
            ENDHLSL
        }
    }
}
