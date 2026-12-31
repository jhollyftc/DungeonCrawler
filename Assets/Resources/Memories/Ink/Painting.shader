Shader "Forgotten/Wet Ink/History"
{
    Properties { [PerRendererData] _MainTex("Painting",2D)="black"{} _Doorway("Arrival",2D)="black"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Doorway;
            float _Shot,_Travel,_Seconds,_Aspect,_Opacity;
            static const float2 ratio=float2(1939./811.,1);
            struct v { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v vert(appdata_base a){ v o;o.pos=UnityObjectToClipPos(a.vertex);o.uv=a.texcoord;return o; }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float pool(float2 p,float x,float y,float width,float height)
            {
                float2 d=(p-float2(x,y))/float2(width,height);
                return exp(-dot(d,d));
            }
            // A few dust specks catch the moving shafts of light.
            float dust(float2 p,float speed)
            {
                float2 q=p*ratio*12*speed;
                q+=float2(.08*_Seconds*speed,.24*_Seconds/speed);
                float2 id=floor(q);
                float seed=hash(id);
                float2 off=.5+.41*sin(float2(78,61)*seed+float2(.61,.27)*_Seconds);
                float2 d=frac(q)-off;
                return exp(-dot(d,d)*640)*smoothstep(.71,.98,seed);
            }
            // The plate is linear and has a mip chain. Sample along a small
            // circular aperture when attention shifts between the depth planes.
            half3 focus(sampler2D plate,float2 p,float blur)
            {
                float lod=max(0,log2(max(1,blur)));
                float2 r=blur/float2(1939,811);
                float4 uv=float4(p.x,1-p.y,0,lod);
                half3 c=tex2Dlod(plate,uv).rgb*.2;
                [unroll]for(int i=0;i<5;i++){
                    float a=6.283185*i/5;
                    c+=.16*tex2Dlod(plate,uv+float4(r*float2(cos(a),sin(a)),0,0)).rgb;
                }
                return c;
            }
            half3 lastLight(float2 p,half3 c,float t,float blur)
            {
                // Wick tip in the foreground. The draft leans and snuffs the flame.
                float gust=smoothstep(6.62,7.09,t);
                float burn=1-smoothstep(6.92,7.12,t);
                float2 d=(p-float2(.233,.256))*ratio;
                float h=-d.y;
                float rise=saturate(h/.205);
                float sway=sin(t*9.5)+.44*cos(18*t);
                d.x-=rise*(.011*sway+.092*gust);
                float u=h/(.204+.013*sway-.068*gust);
                // A translucent blue foot, amber rim and hot core. The flame
                // is narrowest at the wick and tapers into the cold draft.
                float flicker=.0028*sin(19*u+9*t)+.002*sin(4*t+9*u);
                float radius=.048*pow(saturate(1-u),1.54)*sqrt(saturate(8*u))*(1+.068*sway)+flicker;
                float edge=.004+.0026*blur;
                float r=abs(d.x+.005*sin(u*6+t*8)*rise);
                float shape=1-smoothstep(-edge,edge,r-radius);
                shape*=smoothstep(-.044,.082,u)*(1-smoothstep(.89,1.02,u));
                float3 orange=float3(1,.32,.026);
                float halo=pool(d,0,-.068,.081,.139);
                float aura=pool(d,0,-.06,.149,.19)+.103*pool(d,0,-.09,.44,.76);
                c*=lerp(float3(.12,.21,.4),float3(1.18,1.07,.96),burn);
                c+=burn*orange*(.37+.055*sway)*(aura+1.53*halo);
                float core=exp(-r*47)*smoothstep(.03,.28,u);
                float3 fire=lerp(float3(.28,.32,.75),float3(1,.47,.048),smoothstep(.02,.19,u));
                fire+=float3(.64,.7,.76)*core;
                c=lerp(c,fire,burn*shape);
                float mistX=d.x-.06*sin(23*h-3*t)*rise-.072*rise;
                float mist=exp(-abs(mistX)*74)*smoothstep(0,.045,h)*(1-rise);
                c+=float3(.13,.16,.19)*mist*(1-burn)*smoothstep(0,.44,t-7.04);
                return c*(1-smoothstep(7.62,8.9,t));
            }
            half4 frag(v i):SV_Target
            {
                float t=_Seconds;
                int shot=(int)_Shot;
                float2 uv=float2(i.uv.x,1-i.uv.y)-.5;
                uv*=max(float2(_Aspect/ratio.x,ratio.x/_Aspect),1.);
                if(shot==10){
                    float2 matte=lerp(max(float2(_Aspect/ratio.x,ratio.x/_Aspect),1.),1.,_Travel);
                    float2 frame=abs(i.uv-.5)*matte;
                    return half4(0,0,0,smoothstep(.499,.501,max(frame.x,frame.y)));
                }
                if(max(abs(uv.x),abs(uv.y))>.5)return half4(0,0,0,_Opacity);
                float u=_Travel;
                float ease=smoothstep(0,1,u);
                float pulse=.036*sin(t*11.3)+.025*cos(t*17.1)+.021*sin(6*t);
                float2 p=uv+.5;
                float blur=0, amber=0, beam=0;
                float3 glow=0;
                float light=1;
                if(shot==0){
                    // Reveal the occupied cells. Change only the doorway as the boots approach.
                    p=uv*lerp(.96,.773,u)+float2(.49+.093*u,.514-.065*u);
                    float rack=smoothstep(.15,.61,u);
                    float nearDesk=smoothstep(.56,.79,p.y)+smoothstep(.744,.84,p.x);
                    blur=lerp(4.9*(1-saturate(nearDesk)),2.8*saturate(nearDesk),rack);
                    beam=pool(p,.229,.30,.20,.39);
                    float wick=pool(p,.255,.746,.043,.106);
                    glow=wick*(.19+.92*pulse)*float3(1,.39,.05);
                    amber=2*wick+smoothstep(.53,.77,p.y);
                } else if(shot==1 || shot==5 || shot==7){
                    float2 aim;
                    if(shot==1)aim=float2(.553-.031*u,.455+.032*u);
                    else if(shot==5)aim=float2(.32+.026*u,.595-.04*u);
                    else aim=float2(.576+.019*u,.403-.05*u);
                    float zoom=shot==1?.86+.081*u:shot==5?.631-.081*u:.72-.089*u;
                    p=uv*zoom+aim;
                    float clerk=1-smoothstep(.30,.433,p.x);
                    blur=lerp(.21,4.6,shot==5?1-clerk:clerk);
                    beam=pool(p,.204,.117,.21,.184);
                    amber=p.y*1.53;
                    glow=float3(.052,.025,.004)*pool(p,.725,.875,.055,.115)*(1+sin(t*4));
                } else if(shot==2){
                    p=uv*(.765-.184*u)+float2(.609+.09*u,.418-.038*u);
                    float shadow=smoothstep(.54,.81,p.x+(.61-.73*p.y)*.27+.296*ease);
                    light=1-.42*shadow;
                    amber=1.63*(1-p.x);
                    blur=2.7*(1-smoothstep(.20,.51,p.x));
                } else if(shot==3){
                    p=uv*(.968-.185*u)+float2(.487+.091*u,.51-.075*u);
                    float bars=pool(p,.27,.5,.076,1.8)+pool(p,.90,.5,.082,1.8);
                    blur=3.8*bars+2.75*(1-smoothstep(.03,.36,u))*smoothstep(.35,.6,p.x);
                    beam=pool(p,.168,.30,.312,.41);
                    amber=pool(p,.12,.86,.23,.29)*1.56;
                } else if(shot==4 || shot==8){
                    p=uv*(shot==4?.968-.087*u:.768+.101*u)+
                        (shot==4?float2(.513+.03*u,.485-.039*u):float2(.558-.029*u,.433+.017*u));
                    beam=pool(p,.215,.314,.296,.49);
                    amber=1.53*smoothstep(.56,.91,p.x);
                    blur=2.47*(1-smoothstep(.29,.46,p.x));
                    if(shot==8)light=.92-.33*u;
                } else if(shot==6){
                    p=uv*(.958-.146*u)+float2(.512+.016*u,.481-.071*u);
                    blur=3.8*(1-smoothstep(.26,.49,p.x));
                    beam=pool(p,.146,.16,.24,.29);
                    amber=.62+p.y;
                } else {
                    p=uv*(.94-.07*u)+float2(.523-.075*u,.486-.044*u);
                    float pull=smoothstep(5.61,6.69,t);
                    blur=lerp(3.24,0,pull)*(1-smoothstep(.32,.37,p.x))+
                        5.8*pull*smoothstep(.34,.62,p.x);
                    beam=pool(p,.18,.074,.33,.29);
                }
                half3 c=focus(_MainTex,p,blur);
                if(shot==0){
                    float m=smoothstep(.64,.686,p.x)*(1-smoothstep(.758,.8,p.x))*smoothstep(.14,.24,p.y)*(1-smoothstep(.68,.745,p.y));
                    float open=smoothstep(4.92,5.94,t)*m;
                    c=lerp(c,focus(_Doorway,p,blur),open);
                }
                c=c*light*(1+amber*pulse*float3(1.36,.89,.38))+glow;
                c+=float3(.19,.32,.48)*beam*(dust(p,1.)+.47*dust(p,1.52));
                if(shot==9)c=lastLight(p,c,t,blur);
                float2 vignette=uv*float2(1,.75);
                c*=1-.55*smoothstep(.19,.69,length(vignette));
                float grain=hash(i.pos.xy+floor(t*24))-.5;
                c+=sqrt(max(c,0))*.023*grain;
                return half4(c,_Opacity);
            }
            ENDCG
        }
    }
}
