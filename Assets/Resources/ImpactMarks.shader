Shader "Dungeon/Impact Marks"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 center : TEXCOORD0;
                float4 along : TEXCOORD1;
                float4 across : TEXCOORD2;
            };
            Varyings Vert(float3 pos:POSITION,float4 c:TEXCOORD0,float4 a:TEXCOORD1,float4 b:TEXCOORD2)
            {
                Varyings o;
                o.position=TransformWorldToHClip(pos);
                o.center=c; o.along=a; o.across=b;
                return o;
            }
            float Hash(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.103,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            float Noise(float2 p)
            {
                float2 i=floor(p), f=smoothstep(0,1,frac(p));
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(i.position);
                float depth=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 delta=world-i.center.xyz;
                float3 n=normalize(cross(i.along.xyz,i.across.xyz));
                float2 p=float2(dot(delta,i.along.xyz),dot(delta,i.across.xyz));
                bool stone=i.across.w<.5;
                bool wood=abs(i.across.w-3)<.5;
                float dz=abs(dot(delta,n))/(stone?.135:.064);
                clip(1-max(max(abs(p.x),abs(p.y)),dz));
                float strength=i.along.w;
                float seed=i.center.w;
                float grain=Noise(p*float2(17,9)+seed);
                float chip=Noise(p*float2(6,4)-seed);
                float ridge=p.y+(chip-.5)*(stone?.41:.19)+.14*(grain-.5);
                float width=(1-p.x*p.x)*(.08+.16*strength)*(stone?1.23:1);
                float d=abs(ridge)-width*(.35+1.25*grain);
                float side=abs(abs(ridge)-.36*(1-abs(p.x))-.18*(chip-.5));
                float cracks=(1-smoothstep(.012,.065,side))*smoothstep(.32,.69,grain);
                float mask=max(1-smoothstep(-.03,.05,d),cracks*.78);
                float lip=smoothstep(-.14,-.02,d)*(ridge<0?.96:.46);
                if(stone)
                {
                    // Let the lit masonry show through a broken mineral scuff.
                    float flake=smoothstep(.28,.68,chip+.24*grain);
                    float worn=mask*flake*smoothstep(.08,.36,strength)*(1-smoothstep(.56,.96,dz))*(1-smoothstep(.54,.97,abs(p.x)));
                    float3 dust=lerp(float3(.077,.056,.038),float3(.26,.205,.143),grain);
                    return half4(dust,worn*(.18+.31*lip));
                }
                float3 exposed=wood?float3(.44,.2,.065):stone?float3(.35,.32,.26):float3(.57,.51,.4);
                float3 color=lerp(float3(.009,.005,.003),exposed*(.35+.65*grain),lip);
                return half4(color,mask*smoothstep(0,.18,strength)*(1-smoothstep(.76,1,dz))*(1-smoothstep(.78,1,abs(p.x))));
            }
            ENDHLSL
        }
    }
}
