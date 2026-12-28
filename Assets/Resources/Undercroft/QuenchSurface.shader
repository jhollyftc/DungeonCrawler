Shader "Dungeon/QuenchSurface"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Disturbance; // seconds from immersion, position on long axis, withdrawal, time
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.p=uv*2-1;
                return o;
            }
            float ripples(float d,float t)
            {
                float wave=d-t*.67;
                return smoothstep(0,.08,t)*exp(-9*abs(wave)-.83*t)*sin(wave*65);
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.p*float2(.74,.315);
                float t=_Disturbance.w;
                float small=sin(p.y*64+t*2+sin(p.x*13-t))*sin(p.x*21+p.y*27+t);
                float2 hit=p-float2(_Disturbance.y,0);
                float d=length(hit)+.007*small;
                float water=ripples(d,_Disturbance.x)+ripples(length(hit-float2(.122,.043)),_Disturbance.x-.12)*.57+
                    ripples(d,_Disturbance.z)*.77+.12*small;
                float3 ink=float3(.011,.058,.085)+saturate(water+.07)*float3(.16,.29,.31);
                ink+=float3(.49,.66,.7)*smoothstep(.38,.76,water);
                ink+=float3(.76,.23,.04)*exp(-5*abs(hit.x)-10*abs(p.y))*
                    (1-smoothstep(.22,.6,_Disturbance.x));
                return half4(ink,.8*(1-smoothstep(.78,1,max(abs(i.p.x),abs(i.p.y)))));
            }
            ENDHLSL
        }
    }
}
