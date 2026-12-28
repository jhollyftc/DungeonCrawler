Shader "Forgotten/Reclaimed Stone"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma multi_compile_fog
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Output {float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 rgb:TEXCOORD1; float fog:TEXCOORD2;};
            Output Vert(float4 pos:POSITION,float4 color:COLOR)
            {
                Output o;
                o.pos=TransformObjectToHClip(pos.xyz);
                o.p=pos.xyz+float3(3,5,58.5);
                o.rgb=color.rgb;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float3 normal=normalize(cross(ddy(i.p),ddx(i.p)));
                float grain=sin(dot(i.p,float3(29,11,43))+sin(27*i.p.x))*sin(i.p.y*54+i.p.z*39);
                float shade=.15+.34*saturate(normal.y+.23)+.35*saturate(dot(normal,normalize(float3(3-i.p.x,3,68-i.p.z))));
                shade=floor(shade*6)*.16667+.042*grain;
                return half4(MixFog(i.rgb*shade,i.fog),1);
            }
            ENDHLSL
        }
    }
}
