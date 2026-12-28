Shader "Forgotten/Recall Crystal"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position : SV_POSITION; half3 tint : COLOR; float3 local : TEXCOORD0; float3 normal : TEXCOORD1; float3 eye : TEXCOORD2; };
            Varyings Vert(float4 position : POSITION, half4 tint : COLOR, float3 normal : NORMAL)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.tint = tint.rgb;
                o.local = position.xyz;
                o.normal = TransformObjectToWorldNormal(normal);
                o.eye = GetWorldSpaceViewDir(TransformObjectToWorld(position.xyz));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 base = i.tint * i.tint * 2.75h;
                if (i.tint.b > i.tint.r)
                {
                    float3 n = normalize(i.normal);
                    float3 view = normalize(i.eye);
                    float streak = pow(saturate(abs(dot(n, normalize(view + float3(-.41,.62,.45))))),48);
                    float vein = sin(72*i.local.y + 25*i.local.x + 3*sin(_Time.y*2 + i.local.z*52));
                    base *= .87 + .13*vein;
                    base += half3(.3,.89,.77)*pow(abs(dot(view,n)),12);
                    base += half3(.86,1,.83)*streak*3;
                }
                return half4(base,1);
            }
            ENDHLSL
        }
    }
}
