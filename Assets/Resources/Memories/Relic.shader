Shader "Forgotten/Objects in memory"
{
    Properties { _Color("Pigment",Color)=(1,1,1,1) _Metal("Metal",float)=0 _Glow("Incandescence",float)=0 _Age("Age",float)=0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct v { float4 p:SV_POSITION; float3 n:TEXCOORD0; float3 at:TEXCOORD1; float2 uv:TEXCOORD2; };
            float4 _Color;
            float _Metal,_Glow,_Age;
            v Vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
                v o;o.p=TransformObjectToHClip(p.xyz);o.n=TransformObjectToWorldNormal(n);o.at=TransformObjectToWorld(p.xyz);o.uv=uv;return o;
            }
            float h(float2 p){p=frac(p*.11369);p+=dot(p,p.yx+19.19);return frac((p.x+p.y)*p.y);}
            float n(float2 p){
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(h(i),h(i+float2(1,0)),f.x),lerp(h(i+float2(0,1)),h(i+1),f.x),f.y);
            }
            half4 Frag(v i):SV_TARGET{
                float3 N=normalize(i.n),V=normalize(GetWorldSpaceViewDir(i.at)),L=normalize(float3(-.65,.61,-.32));
                float2 uv=i.uv;
                float grain=n(uv*45)*.12+n(uv*182)*.16+.14*n(uv*9);
                float2 rim=abs(uv*2-1);
                float edge=smoothstep(.72,1.07,max(rim.x,rim.y)+.1*n(uv*26));
                float diffuse=.28+.58*saturate(dot(N,L))+.12*abs(dot(N,V));
                float wet=pow(saturate(dot(N,normalize(L+V))),32)*.63+pow(1-saturate(abs(dot(N,V))),4)*.23;
                float3 c=_Color.rgb*(.76+grain)*diffuse*(1-edge*(.27+.38*_Age));
                c=c*(1-.57*_Age)+_Metal*(float3(1,.65,.27)*wet+.21*c);
                return half4(c+_Glow*_Color.rgb,1);
            }
            ENDHLSL
        }
    }
}
