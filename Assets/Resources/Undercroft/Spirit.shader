Shader "Forgotten/Binding wisps"
{
 SubShader
 {
  Tags {"Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Blend One One
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 c:COLOR;};
   V Vert(float4 pos:POSITION,half4 c:COLOR,float2 uv:TEXCOORD0)
   {
    V o;o.p=TransformObjectToHClip(pos.xyz);o.uv=uv*2-1;
    o.c=c; o.c.a*=smoothstep(.2,.8,o.p.w)*(1-smoothstep(15,24,o.p.w));return o;
   }
   half4 Frag(V i):SV_Target
   {
    float r=dot(i.uv,i.uv);
    float halo=exp(-5.8*r)*.67 + exp(-15*r)*.74;
    float dew=1-smoothstep(.012,.07,r);
    float edge=1-smoothstep(.54,.98,r);
    return half4((i.c.rgb*(halo+1.68*dew)+.52*dew)*edge*i.c.a,1);
   }
   ENDHLSL
  }
 }
}
