Shader "Dungeon/Region pools"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-32" "RenderType"="Transparent"}
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V {float4 pos:SV_POSITION; float3 ws:TEXCOORD0;float4 data:TEXCOORD1;float fog:TEXCOORD2;};
            V Vert(float3 pos:POSITION,float4 data:TEXCOORD0)
            {
                V o;
                o.ws=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.ws);
                o.data=data;o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 a=floor(p),b=frac(p);
                b=b*b*(3-2*b);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),
                    lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.data.xy;
                float seed=i.data.z, mode=i.data.w, time=_Time.y;
                float2 v=p*3.1+seed;
                float grain=noise(v)+.41*noise(v*2.13)+.17*noise(v*5.26);
                float dist=length(p);
                float safe=1-smoothstep(.9,1,dist);
                if(mode>1.5)
                {
                    // Soft edge and longer fingers move on different beats.
                    float t=time*.79+seed;
                    float size=.54+.18*sin(t)+.09*sin(t*1.7);
                    float shift=noise(v*.7+float2(t*.22,-.1*t));
                    float shape=length(p*float2(.87,1.2))-.22*grain-.24*shift;
                    float a=1-smoothstep(size-.18,size+.085,shape);
                    // Cold penumbra draws attention to the slowly advancing black edge.
                    float veil=smoothstep(size-.19,size,shape)*(.38+.52*shift);
                    float3 ink=lerp(float3(.0002,.0002,.0007),float3(.016,.044,.075),veil);
                    return half4(MixFog(ink,i.fog),a*safe*.97);
                }
                float slime=step(.5,mode);
                float d=dist+.17-.38*grain-.12*slime;
                float edge=1-smoothstep(.48,.52,d);
                // Smaller drops survive just outside the main wet edge.
                float2 drops=p*8+seed;
                float splat=length(frac(drops)-.5)-.16*hash(floor(drops));
                edge=max(edge,(1-smoothstep(-.02,.025,splat))*step(.83,hash(floor(drops)+2)));
                clip(edge*safe-.02);
                float2 x=i.ws.xz;
                float2 wobble=float2(noise(x*5+time*.18),noise(x*6-time*.23))-.5;
                float2 cell=x*3.2+seed;
                float age=frac(time*.61+hash(floor(cell)));
                float bubble=length(frac(cell)-.5);
                float rim=slime*(1-smoothstep(.01,.052,abs(bubble-age*.32)))
                    *smoothstep(.02,.22,age)*(1-smoothstep(.51,1,age))*step(.77,hash(floor(cell)+5));
                float wave=.17*sin(24*dist-time*2+seed)*exp(-dist*3);
                float2 slope=wobble*.21+p*wave+.58*p*smoothstep(.39,.54,d);
                float3 n=normalize(float3(slope.x,1,slope.y));
                float3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                float3 light=.13+max(0,SampleSH(n))*.28;
                float3 spec=0;
                InputData inputData=(InputData)0;
                inputData.positionWS=i.ws;inputData.normalWS=n;inputData.viewDirectionWS=view;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,i.ws,half4(1,1,1,1));
                    float3 energy=l.color*min(1.3,l.distanceAttenuation)*l.shadowAttenuation;
                    light+=energy*(.11+.64*saturate(dot(n,l.direction)));
                    spec+=energy*pow(saturate(dot(n,SafeNormalize(view+l.direction))),58);
                LIGHT_LOOP_END
                float f=pow(1-saturate(dot(n,view)),4);
                // Compress strong point lights so the reflection stays separate from
                // the pigment. Expose more of the wet stone through thin residue.
                float3 pigment=lerp(float3(.22,.005,.009),float3(.079,.172,.008),slime);
                float3 diffuse=light/(.74+light);
                float3 c=pigment*diffuse*(.35+.47*grain)+.27*spec/(1+.92*spec);
                c+=f*float3(.028,.033,.039);
                c+=slime*float3(.085,.19,.018)*(rim+.14*smoothstep(.34,.51,d));
                float opacity=lerp(.87,.52+.19*grain,slime);
                return half4(MixFog(c,i.fog),edge*safe*opacity);
            }
            ENDHLSL
        }
    }
}
