Shader "Dungeon/Veilwalker"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "RenderType"="Transparent" }
  Pass
  {
   Cull Off ZWrite On Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V{ float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1;float4 c:COLOR; float3 p:TEXCOORD2;float fog:TEXCOORD3;};
   float hash(float2 p){
    float3 q=frac(float3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p){
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   V Vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR){
    V o;float t=_Time.y;
    p.xz+=c.g*float2(.041*sin(8*p.y+3*t+7*p.z)+.021*sin(14*p.y-4*t),.055*sin(7*p.y-2*t+5*p.x));
    o.p=p;o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);
    o.fog=ComputeFogFactor(o.pos.z);o.normal=TransformObjectToWorldNormal(n);o.c=c;return o;
   }
   half4 Frag(V i):SV_Target{
    float3 n=normalize(i.normal),v=GetWorldSpaceNormalizeViewDir(i.world);
    float rim=pow(1-saturate(abs(dot(n,v))),3.8);
    float2 q=float2(i.p.x+i.p.z*.79,i.p.y-_Time.y*.23)*float2(11,4);
    float fog=noise(q+noise(q*.57)*2)*.68+.32*noise(q*2.4);
    float a=saturate(i.c.a-i.c.g*(1.08-fog*1.58));
    clip(a-.035);
    float l=saturate(dot(n,normalize(float3(-.48,.79,.55))));
    float3 col=float3(.001,.0018,.004)+float3(.017,.028,.05)*(.1+.48*l+.87*fog*fog)*i.c.r;
    col+=float3(.064,.185,.26)*rim*i.c.r*(.55+.65*fog);
    col+=float3(.06,.13,.22)*i.c.g*pow(fog,3);
    col*=.59+.6*smoothstep(.26,.63,fog);
    col+=float3(.12,.7,1.4)*i.c.b;
    return half4(MixFog(col,i.fog),a);
   }
   ENDHLSL
  }
 }
}
