Shader "Forgotten/Threshold"
{
    Properties
    {
        [PerRendererData] _MainTex("Memory",2D)="black"{}
        _Ruins("Last view before the ink",2D)="black"{}
        _Phase("Reveal",Float)=0
        _Clock("Time",Float)=0
        _Flare("Daylight",Float)=0
        _Black("End",Float)=0
        _Centre("Source",Vector)=(.5,.5,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v vert(appdata_base i){v o;o.pos=UnityObjectToClipPos(i.vertex);o.uv=i.texcoord;return o;}
            sampler2D _MainTex,_Ruins;
            float4 _MainTex_TexelSize;
            float _Phase,_Clock,_Flare,_Black,_Present,_Approach,_Bleed,_Live,_RoomBlend,_Cold;
            float2 _Centre;
            float hash(float2 p){p=frac(p*float2(.1031,.11369));p+=dot(p,p.yx+19.19);return frac((p.x+p.y)*p.y);}
            float noise(float2 p){
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float mist(float2 p){return .55*noise(p)+.28*noise(p*2.06)+.12*noise(p*4.29)+.05*noise(p*8.82);}
            float3 oldPaper(float3 c){
                return lerp(c,dot(c,float3(.21,.72,.07)).xxx,.35)*float3(.82,.96,1.19);
            }
            // An irregular capillary front travels out of Ada's blot. Keep the
            // fibres fixed to the paper as the warmth spreads into the room.
            float4 soak(float2 uv,float3 past){
                float2 scale=float2(_MainTex_TexelSize.z/_MainTex_TexelSize.w,1);
                float2 p=(uv-_Centre)*scale;
                float r=length(p)/length(max(_Centre,1-_Centre)*scale);
                float2 f=p*float2(5,8);
                float m=mist(f+mist(f*.64)*3.7)-.5;
                float veins=mist(f*float2(3,7)+m*4)-.5;
                float arrival=r+(.49*m+.22*veins)*smoothstep(0,.24,r);
                float d=lerp(-.13,1.38,_Bleed)-arrival;
                float amount=smoothstep(-.046,.026,d);
                float3 c=past*amount;
                if(_Live<.5){
                    float3 prior=tex2D(_Ruins,uv).rgb;
                    c+=lerp(oldPaper(prior),prior,_RoomBlend)*(1-amount);
                }
                float wet=1-smoothstep(0,.085,abs(d+.015));
                c*=1-wet*float3(.8,.77,.68);
                float rim=1-smoothstep(.001,.018,abs(d-.019));
                c+=rim*lerp(float3(.34,.163,.045),float3(.08,.26,.36),_Cold)*(.56+veins);
                // Leave the dry area transparent over the real camera stack.
                // The dark wet edge also absorbs light from that background.
                float coverage=_Live>.5?lerp(amount,1,wet*.77):1;
                return float4(c/max(coverage,.0001),coverage);
            }
            fixed4 frag(v i):SV_Target{
                if(_Live>.5 && (_Present>.5 || (_Bleed>0 && _Bleed<=.0001)))return 0;
                float2 uv=i.uv,xy=uv-.5;
                float phase=saturate(_Phase);
                float a=smoothstep(0,.39,phase);
                float2 d=(uv-_Centre)*float2(1.62,1);
                float r=length(d);
                float3 c=tex2D(_MainTex,uv).rgb;
                c=lerp(c,oldPaper(c),_Present);
                UNITY_BRANCH if(_Bleed>0){
                    float4 ink=soak(uv,c);
                    c=ink.rgb;
                    a*=ink.a;
                }
                c*=1-.44*smoothstep(.17,.75,length(xy));
                c*=.49+.51*smoothstep(.025,.19,uv.y);
                if(_Approach>0)a=smoothstep(0,.18,phase);
                else if(phase<1){
                    float2 field=d*float2(8,3)-float2(.06,.52)*_Clock;
                    float angle=mist(field+_Clock*.13);
                    float w=mist(field+angle*3.2);
                    float reveal=smoothstep(.37,.84,phase-.19*r+.14*(w-.5));
                    float curl=1-abs(2*w-1);
                    float strands=pow(curl,6)*.36+.81*pow(curl,32);
                    float fog=(.23+strands)*exp(-r*3)*sin(phase*3.14159);
                    c=c*reveal+float3(.20,.59,.66)*fog;
                }
                c=lerp(c,float3(1,.89,.67),_Flare);
                return float4(c*(1-_Black),a);
            }
            ENDCG
        }
    }
}
