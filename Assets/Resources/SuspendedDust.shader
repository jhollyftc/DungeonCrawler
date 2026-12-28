Shader "Dungeon/SuspendedDust"
{
    Properties { _Strength ("Dust", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            // Ordinary motes output zero alpha and remain additive. Only a
            // gnat's dark body masks the background under its wing highlights.
            Blend One OneMinusSrcAlpha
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
                half2 insect : TEXCOORD2;
                half ash : TEXCOORD3;
            };
            V Vert(Input v)
            {
                V o;
                float seed = v.uv.z;
                float t = _Time.y*(.47+.16*sin(seed))+seed;
                float3 p = v.pos + float3(.18*sin(t),.16*cos(t*.83+seed),.13*cos(t*1.31));
                float fade = 1;
                float mode = floor(v.tint.a);
                float2 aspect = 1;
                o.insect = 0;
                o.ash = 0;
                if(v.tint.a < .5)
                {
                    // Tile a world-anchored cloud around the camera, hidden at wrap distance.
                    p -= round((p-_WorldSpaceCameraPos)/9)*9;
                    float3 delta = p-_DustTorch.xyz;
                    fade = saturate(1-dot(delta,delta)/9)*_DustTorch.w;
                    fade *= 1-smoothstep(3.4,4.45,distance(p,_WorldSpaceCameraPos));
                }
                else if(mode > 18.5)
                {
                    float age=frac(_Time.y*(.42+.13*cos(seed))+seed);
                    p=v.pos+float3(.071*cos(t*3),.39*age*age,.066*sin(t*3));
                    fade=smoothstep(.04,.23,age)*(1-smoothstep(.49,.86,age));
                }
                else if(mode > 16.5)
                {
                    // A few cold, brief flashes among the dull shield rims.
                    fade = pow(saturate(cos(t*1.4)),8);
                    aspect = float2(1.6,.56);
                }
                else if(mode > 15.5)
                {
                    float lift = frac(_Time.y*(.85+.26*sin(seed))+seed);
                    p = v.pos + float3(.09*sin(t*6),lift*(.76+.36*sin(seed)),.09*cos(t*6));
                    aspect = float2(.75,2.4-lift);
                    fade = smoothstep(0,.12,lift)*(1-smoothstep(.18,1,lift));
                }
                else if(mode > 14.5)
                {
                    p.xz += float2(.38*sin(t*.57),.33*cos(t*.61));
                    p.y += .24*sin(t);
                    fade = .55+.45*cos(t*1.18);
                }
                else if(mode > 13.5)
                {
                    float lift = frac(_Time.y*.35+seed);
                    p.y = v.pos.y+.17*lift;
                    p.xz += float2(sin(t*2),cos(t*2))*.19;
                    aspect = float2(2.35-lift,.62+lift*.56);
                    fade = smoothstep(0,.23,lift)*(1-smoothstep(.25,1,lift));
                }
                else if(mode > 12.5)
                {
                    float age = frac(_Time.y*(.19+.072*sin(seed))+seed);
                    float hot = step(1,v.tint.r);
                    p.y = v.pos.y+lerp(1-age,age,hot)*2.6;
                    p.xz += float2(.33*sin(t*2+age),.31*cos(t*2));
                    aspect = float2(.45+.53*abs(sin(5*t)),.75+hot*1.65);
                    o.ash=1-hot;
                    fade = smoothstep(0,.14,age)*(1-smoothstep(.65,1,age));
                }
                else if(mode > 11.5)
                {
                    // Slow, sparse sparks hanging between the votives.
                    float rise = frac(_Time.y*.155+seed);
                    float spin = seed+rise*3.6-_Time.y*.28;
                    p = v.pos+float3(cos(spin)*(.62-.48*rise),rise*2.07,sin(spin)*(.62-.48*rise));
                    aspect = float2(.81,1.5);
                    fade = smoothstep(0,.22,rise)*(1-smoothstep(.72,1,rise));
                }
                else if(mode > 10.5)
                {
                    // A swarm drifts together. Individuals dart, hover and
                    // catch the light on different beats as the player passes.
                    float flight = _Time.y*3.6+seed+.67*sin(_Time.y*5+seed);
                    p += float3(.31*sin(flight)+.22*cos(_Time.y),.17*cos(flight*1.8),.26*cos(flight*1.27));
                    o.insect=half2(1,.19+.76*abs(sin(t*43)));
                    aspect=float2(1.24,.95);
                }
                else if(mode > 9.5)
                {
                    float lag=frac(v.tint.a)/.45;
                    float u=frac(_Time.y*.157+seed);
                    float a=(u-lag*.29)*7.2;
                    float2 dir=float2(sin(seed),cos(seed));
                    float2 travel=dir*(a-3.6)*.61+float2(dir.y,-dir.x)*(.29*cos(a*1.55+seed));
                    p=v.pos+float3(travel.x,.26*sin(a*1.8+seed)+a*.071-.22,travel.y);
                    p.y+=lag*.064*sin(17*lag+t*4);
                    aspect=float2(1,1.24);
                    fade=smoothstep(0,.19,u)*(1-smoothstep(.78,1,u));
                }
                else if(mode > 8.5)
                {
                    p.xz += float2(.4*sin(t*.83),.22*cos(t));
                    fade = .52+.48*sin(t*1.6+seed);
                }
                else if(mode > 7.5)
                {
                    float height=max(.25,frac(v.tint.a)*80-.09);
                    float fall = saturate(frac(_Time.y*(.68+.18*cos(seed))*sqrt(3/height)+seed)*1.45);
                    p = v.pos - float3(.015*fall,height*fall*fall,0);
                    aspect = float2(.53,1.2+fall*4.5);
                    fade = smoothstep(0,.08,fall)*(1-smoothstep(.97,1,fall));
                }
                else if (mode > 6.5)
                {
                    // Seat the glow on the visible glass, just inside the cage rim.
                    p = v.pos + GetWorldSpaceNormalizeViewDir(v.pos)*.128;
                    aspect = float2(.98,1.12+.08*sin(t*15));
                }
                else if (mode > 5.5)
                {
                    // Coals spit up from the firebox and die before the oven door.
                    float lift = frac(_Time.y*(.63+.23*cos(seed))+seed);
                    p = v.pos + float3(.12*sin(t*3),lift*(.37+.21*cos(seed)),.07*cos(t*3));
                    fade = smoothstep(0,.13,lift)*(1-smoothstep(.17,.95,lift));
                    aspect = float2(.68,1.75);
                }
                else if (mode > 4.5)
                {
                    // Brief catches on the gilt fittings, away from the loot glint.
                    p = v.pos + .035*sin(t);
                    fade = pow(saturate(cos(t*3.1)),14);
                }
                else if (mode > 3.5)
                {
                    p = v.pos + float3(.19*sin(t*7), .08*sin(t*12+seed), .17*cos(t*6));
                    fade = .38+.62*abs(sin(t*32));
                }
                else if (mode > 2.5)
                {
                    // Adjacent puffs follow one slowly bending plume above the bowl.
                    float lift = frac(_Time.y*.26+seed);
                    float bend = lift*5-_Time.y*1.14;
                    p = v.pos + float3(.105*lift*sin(bend),lift*1.13,.08*lift*cos(bend*1.2));
                    aspect = float2(.32+lift,.81+lift);
                    fade = smoothstep(0,.1,lift)*(1-smoothstep(.16,1,lift));
                }
                else if(mode > 1.5)
                {
                    float lift = frac(_Time.y*(.19+.055*cos(seed))+seed);
                    p.y = v.pos.y+lift*1.05-.08;
                    p.xz += lift*float2(.16*cos(t*2),.11*sin(t*3));
                    fade = smoothstep(0,.17,lift)*(1-smoothstep(.32,1,lift));
                }
                float3 view = TransformWorldToView(p);
                float d = -view.z;
                fade *= mode==11 ? smoothstep(.13,.54,d) : smoothstep(.46,1.15,d);
                fade *= mode>=8 ? 1-smoothstep(7,15,d) : 1-smoothstep(5,11,d);
                float radius = max(v.uv.w,d*.0024);
                fade *= min(1,v.uv.w/radius);
                float2 quad=radius*v.uv.xy*aspect;
                if(mode==11)
                {
                    float angle=seed+.8*sin(t*9);
                    quad=mul(float2x2(cos(angle),-sin(angle),sin(angle),cos(angle)),quad);
                    quad*=smoothstep(.12,1.2,d)*.85+.15;
                }
                view.xy += quad;
                o.pos = fade>0 ? TransformWViewToHClip(view) : float4(0,0,0,1);
                o.uv = v.uv.xy;
                float glimmer = mode > 6.5 && mode < 7.5 ? .92+.08*sin(t*21) : .62+.38*cos(t*2.3);
                if(mode==10)glimmer=.89+.11*cos(t*3);
                o.ash*=saturate(fade*_Strength);
                o.insect.x*=saturate(fade*_Strength);
                o.light = v.tint.rgb*(_Strength*fade*glimmer);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                if(i.insect.x>0)
                {
                    half2 wing=half2((abs(i.uv.x)-.43)*2.3,(i.uv.y-abs(i.uv.x)*i.insect.y)*4.5);
                    half body=1-smoothstep(.45,1,length(i.uv*half2(3.8,1.32)));
                    return half4(i.light*i.insect.y*saturate(1-dot(wing,wing)),body*i.insect.x);
                }
                if(i.ash>0)
                {
                    half a=(1-smoothstep(.47,.95,length(i.uv)))*i.ash;
                    return half4(i.light*a*.46,a*.62);
                }
                half falloff = saturate(1-dot(i.uv,i.uv));
                return half4(i.light*falloff*falloff,0);
            }
            ENDHLSL
        }
    }
}
