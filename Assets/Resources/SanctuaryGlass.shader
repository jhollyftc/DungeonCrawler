Shader "Forgotten/Sanctuary Glass"
{
    Properties { _Seal("Floor",Float)=0 _Lit("Bound",Float)=0 _Mending("Glass",Float)=1 _Vow("Halo",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Seal, _Lit, _Mending, _Vow;
            CBUFFER_END
            struct Output {float4 pos:SV_POSITION; float2 p:TEXCOORD0; float clarity:TEXCOORD1;};
            Output Vert(float4 pos:POSITION)
            {
                Output o;
                o.pos=TransformObjectToHClip(pos.xyz);
                o.p=pos.xy*2;
                // Let the panes resolve out of the distant haze together. Using
                // the window centre keeps the upper petals in step with the sill.
                float d=distance(GetCameraPositionWS(),TransformObjectToWorld(float3(0,0,0)));
                // Read as stained glass through the approach arch, 23 m
                // from the nave wall. Vanish before the render distance cutoff.
                o.clarity=1-smoothstep(17,33,d);
                return o;
            }
            float stroke(float x,float width,float aa){return 1-smoothstep(width-aa,width+aa,abs(x));}
            float2 petal(float theta,float r,float count)
            {
                float a=(frac(theta*count/6.283185+.5)-.5)*(6.283185/count);
                return float2(cos(a),sin(a))*r;
            }
            float segment(float2 p, float2 a,float2 b)
            {
                float2 d=b-a;
                return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
            }
            half4 Frag(Output i):SV_Target
            {
                float r=length(i.p);
                float a=atan2(i.p.y,i.p.x+.000001);
                float aa=min(.009,.62*length(fwidth(i.p)));
                float2 u=petal(a,r,12);
                float2 v=petal(a+.261799,r,12);
                float2 q=petal(a,r,24);
                float grain=sin(i.p.x*187+sin(i.p.y*77))*sin(i.p.y*142+sin(i.p.x*52));
                float diamond=abs(i.p.x)*1.4+abs(i.p.y);
                clip(1-r);
                float circ=min(abs(r-.962),min(abs(r-.915),abs(r-.797)));
                float lens=length(float2((u.x-.536)*.47,u.y))-.126;
                float eye=length(v-float2(.691,0))-.084;
                float jewel=abs(q.x-.853)+abs(q.y)*.63;
                if(_Seal>.5)
                {
                    float2 g=petal(a,r,32);
                    float k=round(a*32/6.283185);
                    g.x-=.854;
                    g.y*=sin(k*23)>.1?1:-1;
                    float glyph=min(segment(g,float2(-.035,0),float2(.039,0)),
                        segment(g,float2(.012,0),float2(-.026,.035)));
                    glyph=min(glyph,segment(g,float2(.03,-.035),float2(-.017+.024*cos(11*k),.019)));
                    if(cos(k*2.356)>.8) glyph=abs(abs(g.x)+abs(g.y)-.038);
                    float mark=min(min(circ,min(abs(r-.58),abs(r-.53))),min(glyph,min(abs(lens),abs(diamond-.43))));
                    float ink=stroke(mark,.005,aa);
                    clip(ink-.17);
                    float wave=.66+.34*cos(5*a-_Time.y*1.37+7*r);
                    float3 color=lerp(float3(.63,.34,.085),float3(.14,1,.89),_Lit);
                    return half4(color*(.69+wave*(.42+_Lit*2.7))*ink,1);
                }
                float lead=min(min(circ,abs(r-.253)),min(abs(lens),abs(eye)));
                lead=min(lead,min(abs(jewel-.047),abs(diamond-.2)));
                lead=min(lead,r<.246?abs(v.y):abs(q.y));
                float pane=.82+.19*grain+.105*sin(47*r+sin(a*23))+.12*cos(a*48+r*23);
                float3 blue=float3(.031,.235,.32);
                float3 celadon=float3(.145,1.02,.88);
                float3 amber=float3(1.57,.768,.165);
                float3 color=blue;
                if(lens<0) color=lerp(celadon,blue,.44+.36*cos(32*r));
                if(eye<0 || jewel<.047 || diamond<.2) color=amber;
                if(r<.24 && diamond>.2) color=celadon;
                if(r>.96) color=float3(.1,.077,.04);
                if(r>.922 && r<.954) color=amber*.62;
                color*=pane*(1.47+.25*sin(a*12+_Time.y*.31));
                color=lerp(color,float3(.04,.025,.014),stroke(lead,.009,aa));
                color+=float3(.28,.157,.046)*stroke(circ-.015,.002,aa);
                // Keep the old lead skeleton in the empty sections. The centre is
                // a surviving light even on the first approach down the corridor.
                float sector=round(a*24/6.283185);
                float band=step(.253,r)+step(.797,r)+step(.915,r);
                float threshold=.09+.41*frac(sin(sector*42.7+band*83.2)*253.7)+.145*band;
                float score=abs(q.y*.92+q.x*.067-.045+.003*grain);
                float saved=max(1-step(.25,r),smoothstep(threshold-.055,threshold+.055,_Mending));
                float fracture=(1-smoothstep(.55,.96,_Mending))*stroke(score,.003,aa);
                color=lerp(float3(.009,.027,.033)+stroke(lead,.009,aa)*.048,
                           color*(.38+.62*_Mending),saved*(1-fracture));
                color+=amber*_Vow*(.88+.12*sin(_Time.y*1.6))*(stroke(circ,.0045,aa)+.5*stroke(lead,.003,aa));
                return half4(color,i.clarity);
            }
            ENDHLSL
        }
    }
}
