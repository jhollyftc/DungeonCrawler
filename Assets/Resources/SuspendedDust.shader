Shader "Dungeon/SuspendedDust"
{
    Properties { _Strength ("Dust", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ColorMask RGB
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END
            float4 _DustTorch;
            struct Input
            {
                float3 pos : POSITION;
                float4 uv : TEXCOORD0;
                float4 tint : COLOR;
            };
            struct V
            {
                float4 pos : SV_POSITION;
                half2 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
            };
            V Vert(Input v)
            {
                V o;
                float seed = v.uv.z;
                float t = _Time.y*(.47+.16*sin(seed))+seed;
                float3 p = v.pos + float3(.18*sin(t),.16*cos(t*.83+seed),.13*cos(t*1.31));
                float fade = 1;
                if(v.tint.a < .5)
                {
                    // Tile a world-anchored cloud around the camera, hidden at wrap distance.
                    p -= round((p-_WorldSpaceCameraPos)/9)*9;
                    float3 delta = p-_DustTorch.xyz;
                    fade = saturate(1-dot(delta,delta)/9)*_DustTorch.w;
                    fade *= 1-smoothstep(3.4,4.45,distance(p,_WorldSpaceCameraPos));
                }
                else if(v.tint.a > 1.5)
                {
                    float lift = frac(_Time.y*(.19+.055*cos(seed))+seed);
                    p.y = v.pos.y+lift*1.05-.08;
                    p.xz += lift*float2(.16*cos(t*2),.11*sin(t*3));
                    fade = smoothstep(0,.17,lift)*(1-smoothstep(.32,1,lift));
                }
                float3 view = TransformWorldToView(p);
                float d = -view.z;
                fade *= smoothstep(.46,1.15,d)*(1-smoothstep(5,11,d));
                float radius = max(v.uv.w,d*.0024);
                fade *= min(1,v.uv.w/radius);
                view.xy += radius*v.uv.xy;
                o.pos = fade>0 ? TransformWViewToHClip(view) : float4(0,0,0,1);
                o.uv = v.uv.xy;
                o.light = v.tint.rgb*(_Strength*fade*(.62+.38*cos(t*2.3)));
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half falloff = saturate(1-dot(i.uv,i.uv));
                return half4(i.light*falloff*falloff,0);
            }
            ENDHLSL
        }
    }
}