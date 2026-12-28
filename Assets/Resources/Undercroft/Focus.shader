Shader "Forgotten/Faceted focus"
{
    Properties
    {
        _Tint ("Crystal", Color) = (0.55,0.46,1,1)
        _Dissolve ("Transfer", Range(0,1)) = 0
        _Pulse ("Pulse", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Dissolve, _Pulse;
            CBUFFER_END
            struct Varying { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 norm:TEXCOORD1; float fog:TEXCOORD2; };
            Varying vert(float3 pos:POSITION, float3 normal:NORMAL)
            {
                Varying v;
                v.world=TransformObjectToWorld(pos); v.pos=TransformWorldToHClip(v.world);
                v.norm=TransformObjectToWorldNormal(normal); v.fog=ComputeFogFactor(v.pos.z);
                return v;
            }
            half4 frag(Varying i):SV_Target
            {
                float3 p=i.world-TransformObjectToWorld(float3(0,0,0));
                float layer=sin(74*p.x+sin(53*p.z)+p.y*38)+cos(86*p.z-43*p.y);
                float edge=.5+1.5*p.y+.105*layer-1.12*_Dissolve;
                if(_Dissolve>0)clip(edge);
                half3 n=normalize(i.norm), v=GetWorldSpaceNormalizeViewDir(i.world);
                half rim=pow(1-saturate(dot(n,v)),2);
                half flash=pow(saturate(dot(reflect(-v,n),half3(-.4,.8,.43))),16);
                half vein=1-smoothstep(.015,.085,abs(layer-.45));
                half3 col=_Tint.rgb*(.16+.6*saturate(n.y)+1.3*rim+.14*layer+.6*vein+_Pulse);
                col+=flash*2+(_Dissolve>0?3*(1-smoothstep(0,.12,edge)):0);
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
