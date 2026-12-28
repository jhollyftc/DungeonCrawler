Shader "Dungeon/Hall runoff"
{
    Properties { _Site("Kind, seed, extent, height",Vector)=(0,0,1.43,1.31) }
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
            CBUFFER_START(UnityPerMaterial)
            float4 _Site,_WakeA,_WakeB;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 uv:TEXCOORD1; float fog:TEXCOORD2; float3 axis:TEXCOORD3; };
            float hash(float2 p){float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
            float noise(float2 p){
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            V Vert(float3 p:POSITION){
                V o;
                float t=_Time.y+_Site.y,id=p.z,u=p.y;
                bool rain=_Site.x==3;
                float level=rain?.078:_Site.x>1.5?.108:.065;
                o.uv=float3(p.x,u,id);o.axis=0;
                if(id<.5){
                    p=float3(p.x*_Site.z,level,3*u-1.5);
                    o.uv.xy=p.xz;
                }else if(id==40){
                    // Stepped iron collar with a rolled rim and a dark throat.
                    float j=round(u*6);
                    float radius=j<.5?.167:j<1.5?.16:j<2.5?.145:j<3.5?.127:j<4.5?.089:j<5.5?.079:0;
                    float z=j<.5?-1.61:j<1.5?-1.36:j<2.5?-1.34:j<3.5?-1.317:j<4.5?-1.317:-1.35;
                    float2 radial=float2(cos(p.x),sin(p.x));
                    o.axis=TransformObjectToWorldDir(float3(radial*(j<3?1:.25),j<1.5?.1:1));
                    p=float3(radial*radius+float2(0,_Site.w-.125),z);
                }else if(id<5.5){
                    float side=id-3;
                    float a=hash(float2(id,_Site.y));
                    float flow=sin(22*u-16*t+a*19);
                    float width=(id==3?.055:.015)*(.99-.5*u)*(.96+.10*flow);
                    if(id==1 || id==5)width*=.52;
                    if(_Site.x==1)width*=.53;
                    float3 normal=float3(cos(p.x),0,0)+sin(p.x)*normalize(float3(0,.58,2*_Site.w*u));
                    o.axis=TransformObjectToWorldDir(normal);
                    float f=saturate((u-.33)*2);
                    float origin=_Site.x==1?-1.56:-1.35;
                    p=float3(side*(.008+.035*f)+.012*flow*u,lerp(_Site.w-(_Site.x==1?0:.125),level-.006,u*u),
                        lerp(origin,-.99+.12*(a-.5)*f,u)+.008*flow*u)+width*normal;
                    if(rain){
                        normal=float3(cos(o.uv.x),0,sin(o.uv.x));
                        o.axis=TransformObjectToWorldDir(normal);
                        p=float3(side*.081+.009*flow,lerp(_Site.w+.03,level,u*u),
                            (a-.5)*.25+.012*sin(9*u-5*t)) + normal*width*(.19+.23*frac(_Site.y));
                    }
                }else{
                    float a=hash(float2(id,4))*6.283;
                    float h=hash(float2(id,8));
                    float age=frac(t*(2.3+1.95*h)+id*.618);
                    float r=(.004+h*.006)*(1-age*.55);
                    float2 offset=float2(cos(a),sin(a))*(.05+.24*age);
                    p=float3(offset.x+r*p.x,level+.5*h*age*(1-age)+r*(u-.5)*3,-.97+offset.y+r*p.x*.6);
                    if(rain){p.z+=.97;p.y+=.32*h*age*(1-age);}
                }
                o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);
                o.fog=ComputeFogFactor(o.pos.z);return o;
            }
            float wake(float2 p,float4 center){
                float age=_Time.y-center.z;
                float d=length(p-center.xy)-age*.86;
                return sin(d*52)*saturate(1-abs(d)*5)*saturate(1-age);
            }
            half4 Frag(V i):SV_Target{
                float2 p=i.uv.xy,screen=GetNormalizedScreenSpaceUV(i.pos);
                float t=_Time.y+_Site.y;
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float3 n=float3(0,1,0);
                float2 offset=0;
                float collar=0;float foam=0,opacity=.5,edge=1;
                if(i.uv.z<.5){
                    float mid=.19*sin(3*p.y+_Site.y)*cos(1.12*p.y);
                    float x=abs(p.x-mid);
                    float dist=.39+.1*sin(p.y*5+_Site.y)-x;
                    if(_Site.x==1)dist=.5*(1-x*x/.56-(p.y+1.17)*(p.y+1.17)/.64);
                    if(_Site.x==2)dist=1-x*x/(_Site.z*_Site.z*.83)-p.y*p.y/2.56;
                    if(_Site.x==3)
                    {
                        // Irregular wet seams with a feathered, broken edge.
                        float banks=noise(p*3+_Site.y)*.61+noise(p*8)*.21;
                        dist=.55+banks-x*x/(_Site.z*_Site.z*.72)-p.y*p.y/(.56+.55*frac(_Site.y*3));
                    }
                    float grain=noise(p*7)*.12+noise(p*22)*.055-.089;
                    dist+=grain;
                    edge=_Site.x==3?smoothstep(-.03,.41,dist):smoothstep(-.04,.052,dist);
                    clip(edge-.01);
                    float2 uv=float2(p.x-mid,p.y-t*(_Site.x==0?.83:.22));
                    float2 ripple=float2(noise(uv*float2(16,6)),noise(uv*float2(7,14)+t*.32))-.5;
                    float2 impact=_Site.x==3?p:p+float2(0,.97);
                    float d=length(impact)+grain*.41;
                    float ring=sin(d*47-t*18)*exp(-max(0,d)*3.6);
                    float foot=wake(p,_WakeA)+wake(p,_WakeB);
                    float2 slope=.23*ripple+impact/max(.04,length(impact))*.29*ring+foot*.24;
                    n=TransformObjectToWorldDir(float3(slope.x,1,slope.y));
                    offset=mul((float3x3)UNITY_MATRIX_V,n-float3(0,1,0)).xy*.035*edge;
                    foam=.61*(1-smoothstep(.05,.24,d))+.13*saturate(ring)+.16*abs(foot);
                    foam+=smoothstep(.36,.49,ripple.x)*.12;
                    opacity=(_Site.x==2?.44:.32)+.11*ripple.y;
                }else{
                    if(i.uv.z>39){
                        clip(abs(_Site.x-1)-.1);
                        n=normalize(i.axis);collar=1;
                    }else if(i.uv.z>5.5){
                        clip(1-dot(float2(p.x,p.y*2-1),float2(p.x,p.y*2-1)));foam=.48;
                    }else{
                        n=normalize(i.axis);
                        clip(dot(n,view));
                        float r=1-saturate(dot(n,view));

                        float current=noise(float2(i.uv.z,p.y*10-t*8));
                        if(_Site.x==3)
                        {
                            float flow=noise(float2(i.uv.z+_Site.y,p.y*_Site.w*3-t*9));
                            clip(flow-(i.uv.z==3?.38:.68));
                        }
                        else if(_Site.x==1 || i.uv.z!=3)clip(current-.34);
                        foam=.24*r+.21*current;
                        opacity=.32+current*.28;
                        offset=mul((float3x3)UNITY_MATRIX_V,n).xy*.012;
                    }
                }
                float3 ambient=float3(.105,.145,.16)+max(0,SampleSH(n))*.42;
                float3 spec=0;
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;inputData.normalWS=n;inputData.viewDirectionWS=view;inputData.normalizedScreenSpaceUV=screen;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                    float3 radiance=l.color*min(1.5,l.distanceAttenuation)*l.shadowAttenuation;
                    ambient+=radiance*(.12+.67*saturate(dot(n,l.direction)));
                    spec+=radiance*pow(saturate(dot(n,SafeNormalize(view+l.direction))),48)*1.35;
                LIGHT_LOOP_END
                float fresnel=pow(1-saturate(dot(view,n)),3);
                float3 bed=SampleSceneColor(saturate(screen+offset));
                float3 tint=lerp(float3(.054,.153,.135),float3(.64,.76,.71),foam);
                float3 col=lerp(bed,ambient*tint,saturate(opacity+foam*.7))+spec*(i.uv.z<.5?.32:.17);
                col+=fresnel*float3(.045,.085,.098)+foam*.075;
                if(_Site.x==3)
                {
                    // Keep the flagstones visible beneath shallow rainwater.
                    float3 reflected=min(ambient,1.35)*float3(.018,.038,.047);
                    float shine=.14+fresnel*.78;
                    col=bed*.76+reflected*shine+min(spec,1)*.095;
                    col+=foam*float3(.12,.18,.22);
                    if(i.uv.z>.5)col+=float3(.018,.046,.06)*(.42+foam);
                }
                if(collar>.5){
                    float grain=noise(float2(12*cos(p.x),p.y*23));
                    col=(ambient*float3(.081,.061,.044)*(.6+grain)+spec*.25)*(1-smoothstep(.65,.83,p.y));
                    col+=ambient*.031*(1-smoothstep(.0,.05,abs(p.y-.49)));
                }
                return half4(MixFog(col,i.fog),edge*.94);
            }
            ENDHLSL
        }
    }
}
