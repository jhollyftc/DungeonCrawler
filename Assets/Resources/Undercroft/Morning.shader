Shader "Forgotten/First light"
{
 SubShader
 {
  Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 position:SV_POSITION;float3 world:TEXCOORD0;};
   V Vert(float4 pos:POSITION)
   {
    V o;
    o.position=TransformObjectToHClip(pos.xyz);
    o.world=TransformObjectToWorld(pos.xyz);
    return o;
   }
   float hill(float x)
   {
    float2 cell=floor(x)+float2(0,1);
    float2 n=frac(sin(cell*38.17)*827.783);
    return lerp(n.x,n.y,smoothstep(0,1,frac(x)));
   }
   half4 Frag(V i):SV_Target
   {
    float3 ray=mul((float3x3)unity_WorldToObject,normalize(i.world-_WorldSpaceCameraPos));
    float2 uv=normalize(ray).xy;
    float d=length(uv-float2(-.16,.23));
    float3 col=lerp(float3(1.94,1.22,.58),float3(.114,.41,.65),smoothstep(.01,.39,uv.y));
    col+=float3(1,.72,.3)*(.033/(d+.015)+7*(1-smoothstep(.031,.032,d)));
    [unroll] for(int k=0;k<4;k++)
    {
     float u=uv.x*6+13*k;
     float h=hill(u)*.11+hill(u*3)*.052+hill(u*9)*.022+hill(u*33)*.01;
     h+=.19*abs(uv.x)+.013-.08*k;
     // A line of ragged conifers catches the mist on nearer ridges.
     float x=uv.x*(153-29*k)+.5;
     float r=hill(floor(x)*.67+2*k);
     float top=saturate(1-abs(frac(x)-(.33+.34*r))*2.87);
     h+=top*top*(.005+k*.007)*(.19+.81*r);
     float3 ridge=lerp(float3(.08,.19,.18),float3(1.91,1.28,.65),saturate(.59-.18*k+(h-uv.y)*4));
     col=lerp(col,ridge,smoothstep(-.0018,.0018,h-uv.y));
    }
    return half4(lerp(col,float3(2.03,1.56,.94),1-smoothstep(-.42,-.12,uv.y)),1);
   }
   ENDHLSL
  }
 }
}
