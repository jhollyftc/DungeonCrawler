Shader "Dungeon/Prisoners' scratches"
{
    Properties { _MainTex("Scratches",2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-12" }
        Pass
        {
            // Scale the underlying lit stone. No independent light in dark cells.
            Blend DstColor OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off ZTest Always Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _Strip;
            float Grain(float2 p)
            {
                float2 f=frac(p);
                f=f*f*(3-2*f);
                float2 cell=floor(p);
                float4 h=dot(cell,float2(37,113))+float4(0,37,113,150);
                h=frac(h*.1031);
                h*=h+33.33;
                h=frac(h*(h+h));
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            float4 Vert(float3 p:POSITION):SV_POSITION {return TransformObjectToHClip(p);}
            half4 Frag(float4 position:SV_POSITION):SV_Target
            {
                float2 screen=GetNormalizedScreenSpaceUV(position);
                float depth=SampleSceneDepth(screen);
                #if !UNITY_REVERSED_Z
                depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 world=ComputeWorldSpacePosition(screen,depth,UNITY_MATRIX_I_VP);
                float3 p=TransformWorldToObject(world);
                clip(.5-max(max(abs(p.x),abs(p.y)),abs(p.z)));
                float2 stone=p.xy*float2(576,256);
                float grain=Grain(stone*.32)*.62+Grain(stone*.87)*.38;
                float2 uv=(p.xy+.5+float2(grain-.5,Grain(stone*.46+17)-.5)/float2(520,240))*_Strip.xy+_Strip.zw;
                float3 ink=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                float fade=saturate(1.6-abs(p.z)*3)*saturate((13-distance(world,_WorldSpaceCameraPos))*.25);
                float wear=fade*lerp(.42,1,smoothstep(.12,.81,grain));
                float cut=saturate(ink.g-ink.r*.86)*.85;
                float3 chalk=float3(2.42,2.32,2.16)*ink.r;
                float stain=ink.b*(.78+.22*grain);
                return half4((chalk+float3(1.66,.035,.012)*stain)*wear,(cut+stain)*wear);
            }
            ENDHLSL
        }
    }
}
