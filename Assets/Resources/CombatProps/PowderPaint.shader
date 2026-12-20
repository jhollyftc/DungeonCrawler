Shader "Dungeon/Powder Paint"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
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
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half fog:TEXCOORD2; };
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=(frac(i.uv)-.5)*float2(1.85,1);
                float2 a=abs(p);
                float edge=a.x+a.y;
                float wear=frac(52.982*frac(dot(floor(i.uv*float2(96,60)),float2(.06711,.005837))));
                clip(.49-a.y-.028*wear);
                float ink=abs(edge-.38)<.028 || abs(a.y-.42)<.021;
                // Split flame stencil in a bone-coloured diamond.
                float x=p.x-.049*sin(p.y*19);
                float blaze=length(float2(x*1.65,p.y+.06))<.196-.29*p.y && (p.y<.05 || x<.033);
                half3 red=half3(.103,.011,.005);
                half3 c=ink+blaze>0 ? half3(.31,.204,.091) : edge<.38 ? half3(.016,.008,.005) : red;
                // Continue the stave seams and uneven grain through the old pigment.
                float seam=abs(frac(i.uv.x*3.2)-.5);
                c*=lerp(.45,1,smoothstep(.005,.028,seam))*(.91+.09*sin(i.uv.x*163+i.uv.y*.72));
                float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                n=faceforward(n,i.world-_WorldSpaceCameraPos,n);
                return half4(LightDetail(c*(.56+.42*wear),i.world,n,i.pos,i.fog),1);
            }
            ENDHLSL
        }
    }
}
