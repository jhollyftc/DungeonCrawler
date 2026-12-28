Shader "Dungeon/Transient Details"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+12" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Assets/Shaders/DungeonDetailLight.hlsl"
            struct Varyings { float4 position : SV_POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings Vert(float3 position : POSITION, half4 tint : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformWorldToHClip(position);
                o.tint = tint;
                o.world=position;
                o.fog=ComputeFogFactor(o.position.z);
                o.uv = uv;
                return o;
            }
            float ArcHash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float ArcNoise(float2 p)
            {
                float2 b=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(ArcHash(b),ArcHash(b+float2(1,0)),f.x),
                            lerp(ArcHash(b+float2(0,1)),ArcHash(b+1),f.x),f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if(i.uv.x < -2 && i.uv.x > -6)
                {
                    float2 q=i.uv+float2(4,0);
                    float2 p=q*3+float2(i.tint.r,-_Time.y*4);
                    float noise=ArcNoise(p)*.64+ArcNoise(p*2.45)*.26+ArcNoise(p*5)*.1;
                    float heat=.73-dot(q,q)+1.7*(noise-.58)-.31*q.y;
                    half3 fire=lerp(half3(.72,.015,.005),half3(3,.30,.008),smoothstep(.08,.38,heat));
                    fire=lerp(fire,half3(4,2.45,.47),smoothstep(.42,.67,heat));
                    half opacity=i.tint.a*smoothstep(.04,.18,heat)*saturate((1-dot(q,q))*4);
                    return half4(fire*opacity*2.4,opacity);
                }
                // Directional pressure dust shares the transient mesh.
                if(i.uv.x < -6)
                {
                    float2 q=i.uv+float2(8,0);
                    float2 coord=(i.world.xz+i.world.y*float2(.37,1.13))*5;
                    float2 flow=coord-float2(.32,1.4)*_Time.y;
                    float n=ArcNoise(flow)*.7+ArcNoise(flow*2.3)*.3;
                    float edge=saturate(1-dot(q,q));
                    half alpha=i.tint.a*edge*edge*smoothstep(.18,.74,n);
                    return half4(i.tint.rgb*alpha,alpha);
                }
                // Swept edge strips carry age along X and blade reach along Y.
                if(i.uv.x>=16)
                {
                    float style=floor((i.uv.x-16)*.5);
                    float age=i.uv.x-16-style*2;
                    float reach=i.uv.y;
                    float2 p=float2(age*6+_Time.y*2.1,reach*4);
                    float grain=ArcNoise(p)+.34*ArcNoise(p*2.8);
                    float edge=reach+(grain-.67)*.13*age;
                    float ridge=exp2(-680*(edge-.90)*(edge-.90));
                    float body=smoothstep(.16,.94,edge)*smoothstep(0,.09,1-reach);
                    float wisps=smoothstep(.49,.98,grain)*body;
                    if(style==1) wisps+=body*.34*step(.64,frac(reach*9+age*.36));
                    if(style==2) ridge=exp2(-2200*pow(abs(reach-.68-.29*grain),2));
                    if(style==3) wisps+=.31*body*(1+sin(49*edge+age*7));
                    if(style>=4) wisps*=smoothstep(.29,.83,grain)*1.6;
                    float fade=(1-age)*(1-age)*i.tint.a;
                    half3 radiance=i.tint.rgb*(.14*body+.46*wisps+.87*ridge);
                    return half4((radiance+ridge*.35)*fade,0);
                }
                // Rime facets occupy the unused gap between beams and blade trails.
                // World-space faults run across adjacent faces of a single shard.
                if(i.uv.x>13.25)
                {
                    float2 uv = i.uv-float2(14.5,0);
                    float2 plane=(i.world.xz+float2(.52,.27)*i.world.y)*7.3;
                    float grain=ArcNoise(plane*float2(6,1.5));
                    float veins=abs(ArcNoise(plane*.76)+.22*ArcNoise(plane*2.4)-.63);
                    float fracture=(1-smoothstep(.004,.026,veins))*(.3+grain);
                    float rim=pow(saturate(max(abs(uv.x),abs(uv.y))),12);
                    float body=.38+.52*grain+.24*uv.y;
                    half3 ice=i.tint.rgb*body+half3(.18,.6,.92)*(fracture+rim*.48);
                    half opacity=i.tint.a*(.78+.15*grain);
                    return half4(ice*opacity,opacity);
                }
                // Add HDR radiance before bloom without darkening the lit surface underneath.
                // Band 12 is a continuous soft edge across a beam, band 8 a core or halo.
                if(i.uv.x>10)
                {
                    half edge=exp2(-4.8*i.uv.y*i.uv.y);
                    return half4(i.tint.rgb*i.tint.a*edge*2.1,0);
                }
                if(i.uv.x>6)
                {
                    float2 q=i.uv-float2(8,0);
                    half edge=saturate(1-dot(q,q));
                    half alpha=edge*edge*i.tint.a;
                    return half4(i.tint.rgb*alpha*3.05,alpha*.33);
                }
                // The transient batch also carries emissive sparks and first-person effects.
                if (i.uv.x>2)
                {
                    i.uv.x-=4;
                    i.tint.rgb=LightDetail(i.tint.rgb,i.world,half3(0,1,0),i.position,i.fog);
                }
                half falloff = saturate(1 - dot(i.uv,i.uv));
                half a=i.tint.a * falloff * falloff;
                return half4(i.tint.rgb*a,a);
            }
            ENDHLSL
        }
    }
}
