Shader "Forgotten/Wet Ink/Prison Roll"
{
    Properties { _MainTex("Plate",2D)="white"{} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Seconds;
            struct v {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
            v vert(appdata_base a){v o;o.pos=UnityObjectToClipPos(a.vertex);o.uv=a.texcoord;return o;}
            half4 frag(v i):SV_Target
            {
                float f=.037*sin(_Seconds*8)+.021*sin(_Seconds*19);
                float2 p=i.uv;
                float shade=1-.42*smoothstep(.32,1.13,p.x+.17*p.y+f);
                float gleam=exp(-45*dot(p-float2(.26,.26),p-float2(.26,.26)));
                return half4(tex2D(_MainTex,p).rgb * (shade+f+.34*gleam),1);
            }
            ENDCG
        }
    }
}
