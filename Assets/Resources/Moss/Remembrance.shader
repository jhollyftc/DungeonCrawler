Shader "Forgotten/Remembrance"
{
    Properties {
        _Fade("Presence",Range(0,1))=1
        _Pulse("Knock",Range(0,1))=0
        _Marks("Incisions",Float)=2
        _Strike("Current incision",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Fade,_Pulse,_Marks,_Strike;
            CBUFFER_END
            struct Varyings { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float fog:TEXCOORD1; };
            Varyings vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.p=TransformObjectToHClip(p);
                o.uv=uv;
                o.fog=ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 q=i.uv-.5;
                float x=q.x*4-.22*q.y+(_Marks-1)*.5;
                float n=clamp(round(x),0,_Marks-1);
                float h=q.y+.026*sin(n*4);
                float d=abs(x-n+.012*sin(h*20+n))+.18*abs(h);
                float cut=(1-smoothstep(.059,.112,d))*(1-smoothstep(.27,.36,abs(h)));
                float glow=exp(-d*7-h*h*12)*(1-smoothstep(.38,.5,abs(q.y)));
                // Each sound lights its own incision. The other cuts remain readable.
                float strike=_Pulse*saturate(1-abs(n-_Strike));
                half3 c=lerp(half3(.89,.61,.30),half3(1.65,1.32,.84),strike);
                return half4(MixFog(c,i.fog)*_Fade*(cut+glow*(.44+strike)),cut*_Fade);
            }
            ENDHLSL
        }
    }
}
