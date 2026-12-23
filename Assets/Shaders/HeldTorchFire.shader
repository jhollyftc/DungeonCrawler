Shader "Dungeon/HeldTorchFire"
{
    Properties { _Field ("Flame volume", 3D) = "white" {}
                 _Noise ("Seamless turbulence", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off ZTest LEqual Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE3D(_Field); SAMPLER(sampler_Field);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float _TimeSeconds;
                float _Step;
                float _ShadeLoss;
            CBUFFER_END
            struct Input { float3 offset : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; float3 local : TEXCOORD1; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Output Vert(Input i)
            {
                Output o;
                o.pos = TransformObjectToHClip(i.offset);
                o.local = i.offset;
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float2 q = i.uv * 2 - 1;
                if (i.color.r > .5)
                {
                    half ember = saturate(1-dot(q,q)) * i.color.a * (1-_ShadeLoss);
                    return half4(lerp(half3(5,1.8,.21),half3(1,.072,.002),i.color.g)*ember,0);
                }
                // Sample the same moving density field on every depth slice.
                // Object-space sampling keeps the turbulence locked to the fuel.
                float h = i.uv.y;
                float2 section = float2(i.uv.x, (0.5-i.color.g)*3.5);
                float t = _TimeSeconds;
                float3 p = i.local * float3(3.7,1.69,3.7);
                float3 curl = SAMPLE_TEXTURE3D(_Field,sampler_Field,p*.61 + float3(.09*t,-.46*t,.07*t)).rgb - .5;
                float3 flow = p + .20*curl + float3(-.04*t,-.72*t,.08*t);
                float4 gas = SAMPLE_TEXTURE3D(_Field,sampler_Field,flow)-.5;
                float2 threads = SAMPLE_TEXTURE2D(_Noise,sampler_Noise,flow.xz*.81 + .31*gas.rg + float2(.26,.37)*flow.y).rg-.5;
                float detail = threads.r;
                float y = saturate(h);
                float2 v = section + (curl.xz * 1.19 + gas.yz * .54)*(.13+y*1.08);
                float r = length(v);
                float binding = 1-smoothstep(.02,.32,h);
                float outer = .84 - .91*y + .026*sin(y*5.2) - r;
                // Narrow, hotter jets rising from separate patches of burning cloth.
                float wick = 1.014-length(section) + threads.g*.34;
                outer = lerp(outer,wick,binding*.85);
                // Thin flickering flame skirts climb around the head below the central fire.
                float fuel = smoothstep(-.42,-.083,h+.21*gas.g+.098*detail+.055*threads.g-.24*max(0,r-.84));
                float turbulence = (.65*gas.r + .26*gas.a + .37*detail) * (1-.55*binding);
                float heat = outer + turbulence + .17*curl.y;
                float jet = .092-abs(r-.80+.49*y) + threads.g*.43 + gas.a*.34 - y*.38;
                heat = max(heat, min(jet,.71-y));
                float density = smoothstep(.01,.18,heat)*fuel*(1-smoothstep(.99,1.38,h));
                float core = smoothstep(.14,.66,heat+.28*gas.b-.16*y+.09*binding);
                half3 color = lerp(half3(1.38,.041,.001),half3(2.55,.35,.007),smoothstep(.015,.37,heat));
                color = lerp(color,half3(3.9,1.96,.41),core);
                float a = density * (.215+.16*core) * (1-.28*binding) * _Step;
                float haze = exp2(-3.3*dot(section,section)-6*(h-.08)*(h-.08))*.022*_Step;
                float smoke = saturate(.63-r+gas.b)*smoothstep(.46,1,h)*.022*_Step;
                float feather = (1-smoothstep(1.42,1.73,length(section))) * (1-smoothstep(1.16,1.42,h)) * smoothstep(-.48,-.4,h);
                return half4((color*a + half3(1,.16,.009)*haze)*(1-_ShadeLoss) + half3(.14,.093,.078)*smoke, a+smoke)*feather;
            }
            ENDHLSL
        }
    }
}