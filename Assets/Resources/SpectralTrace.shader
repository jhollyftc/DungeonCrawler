Shader "Dungeon/SpectralTrace"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-28" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ HOLLOW_WOUND
            #ifdef HOLLOW_WOUND
            float4 _Wound, _Slice, _Decay;
            float grain(float2 p)
            {
                float2 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float4 n=dot(cell,float2(37,79))+float4(0,37,79,116);
                n=frac(n*.1031);
                n*=n+33.33;
                n=frac(n*(n+n));
                return lerp(lerp(n.x,n.y,f.x),lerp(n.z,n.w,f.x),f.y);
            }
            #endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; half2 uv:TEXCOORD0; half4 color:COLOR;
                #ifdef HOLLOW_WOUND
                float3 local:TEXCOORD1;
                #endif
             };
            V Vert(float3 p:POSITION, half2 uv:TEXCOORD0, half4 color:COLOR)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                #ifdef HOLLOW_WOUND
                o.local=p;
                #endif
                o.uv=uv;
                o.color=color;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half f=saturate(1-dot(i.uv,i.uv));
                half4 c=i.color*f*f*f;
                #ifdef HOLLOW_WOUND
                float2 q=float2(dot(_Slice.xyz,i.local-_Wound.xyz),dot(_Decay.xyz,i.local-_Wound.xyz));
                float2 uv=q+float2(0,-_Time.y*.21);
                float n=grain(uv*9)*.69+grain(uv*22)*.31;
                float cut=abs(q.y+.116*(n-.5))+.078*abs(q.x)+.36*max(0,abs(q.x)-.29);
                float edge=cut-_Wound.w*(.041+n*.030);
                float slit=smoothstep(-.012,.012,edge);
                float rim=(1-smoothstep(.002,.028,abs(edge)))*_Wound.w;
                float gaps=smoothstep(.54*_Decay.w-.12,.54*_Decay.w+.08,n);
                c*=slit*lerp(1,gaps,_Decay.w);
                c.rgb+=half3(.018,.032,.047)*_Decay.w*(4*gaps*(1-gaps))*f*f;
                c.rgb+=half3(.19,.32,.45)*rim*f*f*.21;
                #endif
                return half4(c.rgb,saturate(c.a));
            }
            ENDHLSL
        }
    }
}
