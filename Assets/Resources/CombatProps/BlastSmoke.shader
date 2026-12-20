Shader "Dungeon/BlastSmoke"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 c:COLOR;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 c:COLOR)
            {
                V o;
                o.pos=TransformObjectToHClip(p);o.uv=uv;o.c=c;
                return o;
            }
            float hash(float2 p)
            {
                float3 v=frac(p.xyx*float3(.103,.109,.097));
                v+=dot(v,v.yzx+33.3);
                return frac((v.x+v.y)*v.z);
            }
            float noise(float2 p)
            {
                float2 b=floor(p),f=smoothstep(0,1,frac(p));
                return lerp(lerp(hash(b),hash(b+float2(1,0)),f.x),
                    lerp(hash(b+float2(0,1)),hash(b+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float d=length(i.uv*2-1);
                if(i.c.r>.8) return half4(i.c.rgb*4,i.c.a*(1-smoothstep(.2,1,d)));
                float v=noise(6*i.uv+_Time.y*.3)*.66+.34*noise(i.uv*15);
                return half4(i.c.rgb*(.52+v),i.c.a*smoothstep(0,.63,.53+.48*v-d));
            }
            ENDHLSL
        }
    }
}