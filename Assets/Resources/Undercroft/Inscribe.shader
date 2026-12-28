Shader "Forgotten/Inscription"
{
    Properties
    {
        _Tint ("Light",Color)=(.42,.68,1,1)
        _Section ("Local coordinates",Vector)=(0,0,1,1)
        _Transfer ("Front and intensity",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend One One
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Section, _Transfer;
            CBUFFER_END
            struct Varying {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fresnel:TEXCOORD1;};
            Varying vert(float3 p:POSITION, float3 n:NORMAL)
            {
                Varying o;
                float3 world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(world);
                o.uv=(p.zy-_Section.xy)*_Section.zw;
                o.fresnel=1-saturate(dot(TransformObjectToWorldNormal(n),GetWorldSpaceNormalizeViewDir(world)));
                return o;
            }
            float stroke(float2 p,float2 a,float2 b)
            {
                float2 v=b-a;
                return length(p-a-v*saturate(dot(p-a,v)/dot(v,v)));
            }
            half4 frag(Varying i):SV_Target
            {
                float t=i.uv.x, delta=t-_Transfer.x;
                float2 grid=float2(t*17,i.uv.y);
                float2 p=float2(frac(grid.x)-.5,grid.y);
                float glyph=fmod(floor(grid.x),4);
                p.x*=glyph>1?-1:1;
                float d=stroke(p,float2(-.14,-.32),float2(-.14,.32));
                float2 fork=float2(.18,.045);
                d=min(d,stroke(p,float2(-.14,.29),fork));
                d=min(d,stroke(p,glyph==0?float2(-.14,.05):float2(-.14,-.19),glyph==1?float2(.18,-.32):fork));
                if(glyph==3)d=min(d,stroke(p,float2(.18,-.29),float2(.18,.29)));
                float runes=1-smoothstep(.021,.025+max(.016,fwidth(d)),d);
                float front=exp2(-abs(delta)*29);
                float fixedBand=1-smoothstep(-.012,.012,delta);
                float energy=front*(1.1+i.fresnel)+fixedBand*(.07+i.fresnel*i.fresnel*.75+runes*1.95);
                return half4((_Tint.rgb*energy+front*front*.55)*_Transfer.y,0);
            }
            ENDHLSL
        }
    }
}
