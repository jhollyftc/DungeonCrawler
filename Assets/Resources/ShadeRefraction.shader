Shader "Forgotten/Shade Refraction"
{
 Properties { _Phase ("Collapse", Range(0,1)) = 0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-25" "RenderType"="Transparent" }
  Pass
  {
   ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Phase;
   CBUFFER_END
   struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
   V Vert(float3 pos:POSITION,float2 uv:TEXCOORD0)
   {
    V o;
    o.positionCS=TransformObjectToHClip(pos);
    o.uv=uv*2-1;
    return o;
   }
   half4 Frag(V i):SV_Target
   {
    float r=length(i.uv);
    float pulse=sin(_Phase*3.14159);
    float shear=sin(i.uv.x*14+_Phase*8)*cos(i.uv.y*11-_Phase*12);
    float ring=1-smoothstep(.018,.24,abs(r+.059*shear-(.82-.69*_Phase)));
    float2 dir=i.uv/max(.04,r);
    float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
    float2 offset=(dir+.38*float2(-dir.y,dir.x))*float2(_ScreenParams.y/_ScreenParams.x,-1);
    half3 scene=SampleSceneColor(saturate(uv+offset*(.024*ring*pulse)));
    float core=(1-smoothstep(.02,.53,r))*pulse;
    float seam=1-smoothstep(.0,.043,abs(r+.026*shear-.24*pulse));
    return half4(scene*(1-.98*core)+half3(.045,.067,.115)*seam*pulse,saturate((ring+core)*pulse)*(1-smoothstep(.8,1,r)));
   }
   ENDHLSL
  }
 }
}
