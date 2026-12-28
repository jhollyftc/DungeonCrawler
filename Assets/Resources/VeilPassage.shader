Shader "Forgotten/Veil Passage"
{
    Properties { _Mode("Surface",Float)=0
        _Beyond("Destination",2D)="black"{}
        _Window("Visibility",Float)=0
        _Side("Viewing side",Float)=1 }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+38" "RenderType"="Transparent"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float _Mode,_Window,_Side;
            CBUFFER_END
            TEXTURE2D(_Beyond); SAMPLER(sampler_Beyond);
            Out Vert(float4 vertex:POSITION,float2 uv:TEXCOORD0,float4 tint:COLOR)
            {
                Out o;
                o.pos=TransformObjectToHClip(vertex.xyz);
                o.uv=uv*2-1;
                o.tint=tint;
                return o;
            }
            float hash(float2 p)
            {
                float3 u=frac(float3(p.xyx)*float3(.1031,.103,.0973));
                u+=dot(u,u.yzx+33.33);
                return frac((u.x+u.y)*u.z);
            }
            float fog(float2 p)
            {
                float2 u=frac(p),i=floor(p);
                u=u*u*(3-2*u);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
            }
            float RuneLine(float x,float w){return 1-smoothstep(w*.25,w,abs(x));}
            half4 Frag(Out i):SV_Target
            {
                float2 p=i.uv;
                if(_Mode>1.5)
                {
                    float d=dot(p,p);
                    return half4(i.tint.rgb*(.41+2.8*exp(-d*30)),i.tint.a*saturate(1-d)*exp(-d*4));
                }
                float r=length(p);
                clip(.995-r);
                float t=_Time.y;
                float a=atan2(p.y,p.x+.00001);
                float3 sea=float3(.18,1.21,1.03), pearl=float3(1.74,2.7,2.23);
                float3 brass=float3(1.82,1.18,.43);
                // Rotating strands advect through the rim. Keep refraction outside the sightline.
                float2 dir=float2(cos(a),sin(a));
                float2 flow=float2(cos(a+r*3-t*.54),sin(a+r*3-t*.54));
                float f=fog(p*5.5+flow*1.8-float2(.1,t*.58));
                float g=fog(16*p-2*flow+float2(t*.39,f));
                float h=fog(32*p+flow*4+t*.68);
                float edge=r-.752+.055*(f-.5)+.019*(g-.5)+.009*(h-.5);
                float haze=exp(-abs(edge)*16);
                float core=RuneLine(edge,.018+.006*h);
                float current=.5+.5*cos(a*3-t*1.45+f*4);
                float thread=RuneLine(edge-.033-.021*sin(5*a+2*t+2*g),.006);
                float glint=RuneLine(r-.853-.019*cos(4*a-t+f),.0045);
                float filaments=pow(saturate(1-abs(g-.55)*2.45),4)*f;
                float mist=(.21+filaments*1.85)*exp(-abs(edge)*8.8);
                float2 uv=p*.5+.5 + (dir*(f-.5)+float2(dir.y,-dir.x)*(g-.5))*.051*haze;
                uv.x=.5+(uv.x-.5)*_Side;
                float3 room=SAMPLE_TEXTURE2D(_Beyond,sampler_Beyond,uv).rgb;
                float3 color=lerp(float3(.01,.04,.055)+sea*.25*f*g,room*1.28,_Window);
                color+=sea*(mist*.31+haze*.39)+pearl*(core*(.58+current*.48)+thread*.32);
                color+=brass*(glint*(.24+current)+thread*current*.69);
                float opacity=saturate(1-smoothstep(.002,.054,edge)+mist*.54+glint*.94+thread);
                return half4(color,opacity*(1-smoothstep(.92,.991,r)));
            }
            ENDHLSL
        }
    }
}
