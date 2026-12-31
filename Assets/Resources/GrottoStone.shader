Shader "Dungeon/Grotto limestone"
{
    Properties { _Origin("Origin",Vector)=(0,0,0,0) }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/GrottoAir.hlsl"
            // Match the ordinary hallway kit's light bands and fire bounce.
            static const half _Bands=1.81h, _BandSoftness=1, _ShadowSoftness=.7h;
            static const half _SpecPower=9, _SpecSoftness=.3h;
            static const half3 _ShadowTint=half3(.13,.13,.13);
            float4 _DungeonFireReturn;
            #include "Assets/Shaders/DungeonLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _PortalRun;
            float4 _CaveAxis;
            float _CaveStart;
            float4 _Origin;
            CBUFFER_END
            struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float2 mineral:TEXCOORD2;half fog:TEXCOORD3;};
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 mineral:TEXCOORD1){
                V o;o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);
                o.fog=ComputeFogFactor(o.pos.z);
                o.mineral=mineral;
                o.n=TransformObjectToWorldNormal(n);return o;
            }
            float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
            float noise(float3 p){
                float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                float4 a=float4(hash(i),hash(i+float3(0,1,0)),hash(i+float3(0,0,1)),hash(i+float3(0,1,1)));
                i.x++;
                float4 b=float4(hash(i),hash(i+float3(0,1,0)),hash(i+float3(0,0,1)),hash(i+float3(0,1,1)));
                float4 c=lerp(a,b,f.x);
                return lerp(lerp(c.x,c.y,f.y),lerp(c.z,c.w,f.y),f.z);
            }
            half4 Frag(V i):SV_Target{
                float3 p=i.world-_Origin.xyz;
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float3 n=normalize(i.n);
                float3 facet=normalize(cross(ddy(i.world),ddx(i.world)));
                float a=noise(p*float3(.7,1.2,.7));
                float b=noise(p*float3(3.8,1.6,3.8)+a);
                float c=noise(p*13+b*.6);
                float grain=noise(p*51);
                float layers=p.y*2.7+p.x*.52+p.z*.32+a*1.4+b*.42+c*.14;
                float bedding=frac(layers);
                float seam=smoothstep(.035,.15,abs(bedding-.5)+.045*c);
                float calcite=smoothstep(.52,.81,.52*a+.28*b+.2*c);
                float3 base=lerp(float3(.167,.136,.119),float3(.53,.49,.4),calcite);
                base*=.53+.28*b+.24*c+.18*grain;
                base*=lerp(.62+.38*seam,1,abs(n.y));
                base*=.8+.27*smoothstep(.21,.32,c)+.13*smoothstep(.65,.69,grain);
                float wet=saturate(.96-p.y*.14+b-.5);
                base=lerp(base,base*float3(.44,.68,.62),wet*.74);
                float fluting=noise(p*float3(9,.65,9)+a*.35);
                float chalk=saturate(i.mineral.x*(.76+.52*fluting));
                float vein=abs(frac(layers*.39+.11*c)-.5);
                float thread=1-smoothstep(.008,.026+min(.12,fwidth(vein)),vein);
                thread*=smoothstep(.36,.63,b)*saturate(1-fwidth(vein)*9);
                base=lerp(base,float3(.74,.634,.462)*(.38+.52*fluting+.25*c),chalk);
                base+=float3(.37,.32,.245)*thread;
                bool broken=i.mineral.y>1.5;
                base*=1-saturate(i.mineral.y-(broken?2:0));
                float3 dp=ddx(p),dq=ddy(p);
                float height=b*.032+c*.012+grain*.002+chalk*.018*fluting+thread*.003;
                float3 r=cross(dq,n),s=cross(n,dp);
                float det=dot(dp,r);
                float3 grad=(r*ddx(height)+s*ddy(height))*sign(det)/max(abs(det),.000001);
                n=normalize(lerp(n,facet,broken?.83:.27)-grad);
                float3 lit=float3(.053,.078,.12)*(.6+.4*n.y);
                float3 shine=0;
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;inputData.normalWS=n;inputData.viewDirectionWS=view;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                    float3 energy=l.color*min(l.distanceAttenuation,1.7)*l.shadowAttenuation;
                    float d=dot(l.direction,n);
                    lit+=energy*(.045+.31*smoothstep(-.15,.22,d)+.59*smoothstep(.31,.9,d));
                    shine+=energy*pow(saturate(dot(SafeNormalize(view+l.direction),n)),34)*(.04+.26*wet+.17*chalk);
                LIGHT_LOOP_END
                float rim=saturate(dot(n,view));
                float3 col=(lit*base+shine)*lerp(.46,1,smoothstep(.03,.28,rim));
                // All three surfaces (chipped arch, rubble and tunnel lining)
                // share the same field, including the seams between separate meshes.
                float depth=dot(p,_CaveAxis.xyz)+_PortalRun;
                if(_PortalRun>0 && depth<4.8){
                    half3 diffuse,spec;
                    DungeonLighting(i.world,i.pos,n,view,.16h,half3(.03,.03,.03),diffuse,spec);
                    // The grey kit texture has a midtone of 59/255 in sRGB.
                    half3 ashlar=half3(.051,.046,.043)*(.52+.42*b+.27*c+.21*grain);
                    half3 dressed=(ashlar*diffuse+spec)*lerp(.36,1,smoothstep(.025,.25,rim));
                    float limestone=smoothstep(.42,4.25,depth+.74*(b-.5)+.27*(c-.5));
                    col=lerp(dressed,col,limestone);
                }
                return half4(lerp(MixFog(col,i.fog), GrottoMist(col,i.world,_CaveAxis,_CaveStart),
                    GrottoImmersion(_CaveAxis,_CaveStart)),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
