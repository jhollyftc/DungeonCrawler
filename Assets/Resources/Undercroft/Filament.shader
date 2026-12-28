Shader "Forgotten/Threads of the vow"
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
   float4 _Elixir;
   float _PourTime;
   struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   V Vert(float4 pos:POSITION,float2 uv:TEXCOORD0)
   {
    V o;o.p=TransformObjectToHClip(pos.xyz);o.uv=uv;return o;
   }
   half4 Frag(V i):SV_Target
   {
    float d=abs(i.uv.y*2-1);
    if(_Elixir.a>.5)
    {
     float wave=sin(i.uv.x*22-_PourTime*19);
     float edge=smoothstep(.49+.07*wave,.04,d);
     float3 liquid=_Elixir.rgb*(.22+.63*edge)+float3(.53,.46,.34)*exp(-110*d*d)*(.52+.39*wave);
     return half4(liquid*saturate(1-d*d),1);
    }
    float light=.88+.12*cos(i.uv.x*29-_Time.y*8);
    float tail=smoothstep(0,.4,i.uv.x)*smoothstep(0,.075,1-i.uv.x);
    float3 glow=float3(.053,1.42,1.18)*pow(saturate(1-d),2)+float3(.95,1.7,1.25)*exp(-65*d*d);
    return half4(glow*tail*light*smoothstep(.35,.81,i.p.w),1);
   }
   ENDHLSL
  }
 }
}
