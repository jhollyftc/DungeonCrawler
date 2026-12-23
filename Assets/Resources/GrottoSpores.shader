Shader "Dungeon/Grotto spores"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+3" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 tint:COLOR;};
            V Vert(float3 p:POSITION,float4 data:TEXCOORD0){
                V o;
                float t=_Time.y,s=data.z;
                if(data.w>1.5){
                    float3 anchor=TransformObjectToWorld(p);
                    float d=distance(anchor,_WorldSpaceCameraPos);
                    if(data.w>4.5){
                        float radius=.052+.047*frac(s);
                        float3 glowPosition=anchor+radius*(UNITY_MATRIX_I_V._m00_m10_m20*data.x+UNITY_MATRIX_I_V._m01_m11_m21*data.y);
                        o.pos=TransformWorldToHClip(glowPosition);
                        o.uv=data.xy;
                        o.tint=half4(.22,.86,1,(.76+.25*sin(t*.89+s))*(1-smoothstep(9,24,d)));
                        return o;
                    }
                    float size=s*(data.w>3.5?.76:1.12);
                    float3 plane=anchor+size*(UNITY_MATRIX_I_V._m00_m10_m20*data.x+UNITY_MATRIX_I_V._m01_m11_m21*data.y);
                    o.pos=TransformWorldToHClip(plane);
                    o.uv=data.xy;
                    half3 hue=data.w>3.5?half3(.055,.42,1):data.w>2.5?half3(1,.34,.07):half3(.035,1,.58);
                    o.tint=half4(hue,(.16+.017*sin(t*1.18+s*17))*smoothstep(.6,2,d)*(1-smoothstep(6,22,d)));
                    return o;
                }
                float age=frac(t*(.081+.084*frac(s))+s);
                p.y+=.17+age*1.36;
                p.xz+=float2(cos(t*.63+s*11),sin(t*.8+s*2))*(.23+age*.46)+.14*sin(t*1.35+s);
                float3 pos=TransformObjectToWorld(p);
                float d=distance(pos,_WorldSpaceCameraPos);
                float radius=.014+.02*frac(s*3.3);
                o.pos=TransformWorldToHClip(pos+radius*(UNITY_MATRIX_I_V._m00_m10_m20*data.x+UNITY_MATRIX_I_V._m01_m11_m21*data.y));
                o.uv=data.xy;
                o.tint=half4(lerp(half3(.34,1,.76),half3(1,.57,.17),data.w),
                    sin(age*3.14159)*(.78+.32*sin(t*2+s))*smoothstep(.25,.9,d)*(1-smoothstep(4,11,d)));
                return o;
            }
            half4 Frag(V i):SV_Target{
                float r=dot(i.uv,i.uv);
                return half4(i.tint.rgb,i.tint.a*(.23*saturate(1-r)+1.8*exp(-16*r)));
            }
            ENDHLSL
        }
    }
}
