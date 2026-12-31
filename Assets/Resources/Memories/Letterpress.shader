Shader "Forgotten/Letterpress"
{
    Properties { _MainTex ("Typeface",2D)="white"{} _Nib("Draw to",Float)=10000 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZTest LEqual ZWrite Off Cull Back Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Nib;
            struct v { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR;float x:TEXCOORD1; };
            v vert(appdata_full i)
            {
                v o;o.p=UnityObjectToClipPos(i.vertex);o.uv=i.texcoord;o.c=i.color;o.x=i.vertex.x;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.c.rgb=GammaToLinearSpace(o.c.rgb);
                #endif
                return o;
            }
            fixed4 frag(v i):SV_Target{clip(_Nib-i.x);return fixed4(i.c.rgb,i.c.a*tex2D(_MainTex,i.uv).a);}
            ENDCG
        }
    }
}
