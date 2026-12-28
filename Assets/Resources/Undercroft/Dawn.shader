Shader "Forgotten/Beyond the gates"
{
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Blend One One
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _Opening,_Installed;
   struct V {float4 position:SV_POSITION;float2 uv:TEXCOORD0;float4 light:COLOR;};
   V Vert(float4 pos:POSITION,float2 uv:TEXCOORD0,float4 c:COLOR)
   {
    V o;
    if(c.g>0 && c.b>0)
    {
     float phase=c.a*19+_Time.y;
     float fall=frac(c.a+_Time.y*(.071+.027*c.a));
     float2 xy=float2((pos.x-.04*uv.x),pos.y-.06*uv.y);
     float2 spin=float2(cos(phase*1.4),sin(phase*1.4));
     float2 wh=uv*float2(.039*cos(phase*2.3),.063);
     pos.xy=xy+spin*wh.x+float2(-spin.y,spin.x)*wh.y;
     pos.y+=6*(1-fall);
     pos.x+=sin(phase*1.44)*.59-1.29*fall;
     pos.z+=sin(phase)*.29-fall*3;
     c.r*=smoothstep(0,.12,fall)*smoothstep(0,.12,1-fall);
    }
    else if(c.g>0)
    {
     pos.y+=sin(_Time.y*.73+pos.x*3.5+pos.z)*.21;
     pos.x+=cos(_Time.y*.43+pos.z*.9)*.23;
    }
    o.position=TransformObjectToHClip(pos.xyz);
    o.uv=uv; o.light=c;return o;
   }
   half4 Frag(V i):SV_Target
   {
    float v=1-abs(i.uv.x);
    float gain=i.light.r*(1+.65*_Installed);
    if(i.light.b>0 && i.light.g>0)
    {
      gain*=smoothstep(.52,1.45,i.position.w);
      float d=abs(i.uv.x-.14*sin(i.uv.y*4))+.82*abs(i.uv.y);
      return half4(half3(.82,.35,.043)*gain*(1-smoothstep(.71,.85,d))*(.56+.44*step(0,i.uv.x)),1);
    }
    if(i.light.b>0)
       gain*=lerp(1,smoothstep(.064,.086,abs(i.uv.y-.77)),step(.99,_Installed))*(.05+4.2*pow(saturate(v),3))*(1-smoothstep(0,.28,_Opening));
    else if(i.light.g>0)gain*=saturate(1-dot(i.uv,i.uv));
    else
    {
      float bands=.69+.17*sin(i.uv.x*17+_Time.y*.29)+.12*sin(i.uv.x*32-_Time.y*.43);
      gain*=(1-_Opening)*bands*v*v*pow(saturate(1-i.uv.y),2.2)*smoothstep(.17,.67,i.position.w);
    }
    return half4(half3(1,.63,.25)*gain,1);
   }
   ENDHLSL
  }
 }
}