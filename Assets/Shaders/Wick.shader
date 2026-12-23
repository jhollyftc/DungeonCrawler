Shader "Dungeon/Living candle"
{
    Properties
    {
        [HDR] _EmissionColor("Flame",Color)=(3,1.2,.3,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _EmissionColor;
            CBUFFER_END
            float4 _HollowShadeLight;
            struct App {float3 p:POSITION; float3 n:NORMAL; float4 wick:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out {float4 p:SV_POSITION; half4 light:TEXCOORD0; half fog:TEXCOORD1;};
            Out Vert(App a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Out o;
                float3 p=TransformObjectToWorld(a.p);
                float3 origin=GetObjectToWorldMatrix()._m03_m13_m23;
                float phase=dot(origin,float3(7.71,1.91,5.32))+a.wick.y;
                float t=_Time.y;
                float wave=sin(t*5.6+phase)+.42*sin(t*13.7-phase);
                float flutter=sin(t*9.2+phase*.71);
                float h=a.wick.w>.5?a.wick.x:.55;
                float loss=0;
                if(_HollowShadeLight.w>0){
                    float3 d=p-_HollowShadeLight.xyz;
                    d.y*=2.6;
                    float weight=1-smoothstep(9,64,dot(d,d));
                    float offset=dot(p.xz,float2(1.37,.85));
                    float pulse=sin(t*19+offset)*sin(t*8.3-offset*.3);
                    loss=_HollowShadeLight.w*weight*(.69+.23*pulse);
                }
                p.y-=a.wick.z*(.18*(1-h)+.83*h*loss);
                p+=a.wick.z*h*h*float3(.095*wave,.105*flutter+.048*wave,.064*flutter);
                o.p=TransformWorldToHClip(p);
                half rim=abs(dot(TransformObjectToWorldNormal(a.n),GetWorldSpaceNormalizeViewDir(p)));
                o.light=half4(h,rim,(.93+.075*wave+.043*flutter)*(1-loss)*(1-loss),1);
                o.fog=ComputeFogFactor(o.p.z);
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                half h=i.light.x;
                half core=smoothstep(.13,.93,i.light.y)*(1-smoothstep(.29,.85,h));
                half3 tint=_EmissionColor.rgb;
                half3 shell=tint*half3(2.7,.24,.07);
                half3 flame=lerp(shell,tint*1.7+half3(5.8,3.05,1.16),core);
                flame=lerp(flame,half3(.32,.27,.64),1-smoothstep(.015,.19,h));
                flame*=i.light.z*(.7+.38*smoothstep(0,.24,h)-.47*smoothstep(.73,1,h));
                return half4(MixFog(flame,i.fog),1);
            }
            ENDHLSL
        }
    }
}
