Shader "Forgotten/Wet Ink/Stroke"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v {float4 p:SV_POSITION;float2 pen:TEXCOORD0;float2 page:TEXCOORD1;};
            float _Written;
            v vert(appdata_base a){
                v o;o.p=UnityObjectToClipPos(a.vertex);o.pen=a.texcoord;o.page=a.vertex.xz;return o;
            }
            half4 frag(v i):SV_Target{
                float d=_Written-i.pen.x;
                clip(d);
                float glint=exp(-2.8*d)*pow(saturate(1-abs(i.pen.y-.32)),8);
                float sheen=exp(-abs(i.page.x+.27*i.page.y-.091-.052*_Written)*92)*smoothstep(3.8,4.7,_Written);
                return half4(float3(.022,.004,.002)+float3(.69,.35,.12)*
                    (.36*glint+.23*sheen*(1-abs(i.pen.y))),1);
            }
            ENDCG
        }
    }
}
