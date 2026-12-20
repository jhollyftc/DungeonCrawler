Shader "Dungeon/MistBanks"
{
    Properties { _Strength ("Mist strength", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-25" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END

            struct Input
            {
                float3 pos : POSITION;
                float3 center : TEXCOORD0;
                float3 radii : TEXCOORD1;
                float4 tint : COLOR;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 ray : TEXCOORD0;
                nointerpolation float3 eye : TEXCOORD1;
                nointerpolation float3 scale : TEXCOORD2;
                nointerpolation half4 tint : TEXCOORD3;
            };
            Varyings Vert(Input v)
            {
                Varyings o;
                float3 offset = _WorldSpaceCameraPos - v.center;
                float d = length(offset);
                // Fade each bank before the eye enters its bounds or reaches the draw limit.
                float gap = length(max(0, abs(offset)-v.radii));
                float fade = smoothstep(.25,1.12,gap)*(1-smoothstep(14,22,d));
                o.pos = fade>0 ? TransformWorldToHClip(v.pos) : float4(0,0,0,1);
                o.ray = v.pos - _WorldSpaceCameraPos;
                o.scale = rcp(v.radii);
                o.eye = offset*o.scale;
                o.tint = half4(v.tint.rgb,v.tint.a*fade);
                return o;
            }

            float hash(float2 x)
            {
                float3 p = frac(x.xyx * float3(.1031,.103,.0973));
                p += dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Intersect a world-space camera ray with a unit sphere in bank space.
                float3 dir=normalize(i.ray);
                float3 ray=dir*i.scale;
                float a=dot(ray,ray);
                float b=dot(ray,i.eye);
                float h=b*b-a*(dot(i.eye,i.eye)-1);
                if (h<=0) return 0;
                float dt=sqrt(h)/a;
                float mid=-b/a;
                float enter=mid-dt;
                float eyeDepth=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                float stop=eyeDepth/max(.001,-mul((float3x3)UNITY_MATRIX_V,dir).z);
                float leave=min(mid+dt,stop);
                if (leave<=enter) return 0;

                // Integrate the parabolic density up to the nearest opaque surface.
                float u=(leave-mid)/dt;
                float mass=dt*(h/a)*(u-u*u*u/3+2.0/3.0);
                float3 p=_WorldSpaceCameraPos+dir*((enter+leave)*.5);
                float t=_Time.y;
                float2 uv=p.xz+float2(.8,2.1)*p.y;
                float curl=noise(uv*.58+float2(.028,-.042)*t);
                float wisp=noise(uv*1.28+float2(-.14,.055)*t+curl*1.8);
                float detail=noise(uv*2.8-float2(.19,.08)*t+wisp*2);
                float veil=smoothstep(.25,.8,curl*.35+wisp*.45+detail*.2);
                float alpha=1-exp2(-mass*.72*i.tint.a*veil*_Strength);
                half3 air=lerp(i.tint.rgb,unity_FogColor.rgb,.18h);
                return half4(air*half3(.12,.134,.153),saturate(alpha));
            }
            ENDHLSL
        }
    }
}