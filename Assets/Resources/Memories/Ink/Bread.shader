Shader "Forgotten/A Second Place/Provisioner's Roll"
{
    Properties {
        _MainTex("Painted register",2D)="white"{}
        _Ink("Clerk's stroke",Range(0,1))=0
        _Oak("Oak backing",Float)=0
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Ink,_Oak;
            struct v {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
            v vert(float4 p:POSITION,float2 uv:TEXCOORD0)
            {
                v o;
                o.p=TransformObjectToHClip(p.xyz);
                o.uv=uv;
                return o;
            }
            float hash(float2 p)
            {
                p=frac(p*float2(.1357,.1171));
                p+=dot(p,p.yx+42.69);
                return frac((p.x+p.y)*p.x);
            }
            float noise(float2 p)
            {
                float2 cell=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                            lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }
            float ruleInk(float d,float w)
            {
                return 1-smoothstep(w,w+max(.0003,fwidth(d)),abs(d));
            }
            // A left-to-right pen stroke. Taper the exit as
            // the pressure on the pen eases at the end of each name.
            float strike(float2 p,float width,float t,float grit)
            {
                float u=(p.x+.479)/width;
                float bend=p.y-.014*u+.006+.003*sin(u*5)+.001*(grit-.5);
                float weight=.0045+.0012*sin(8*u)+.0016*grit;
                float side=smoothstep(0,.025,u)*(1-smoothstep(.91,1.,u));
                return ruleInk(bend,weight*side)*step(0,u)*step(u,1)*smoothstep(0,.014,t-u);
            }
            half4 frag(v i):SV_Target
            {
                float2 q=i.uv;
                if(_Oak>.5)
                {
                    float warp=noise(q*float2(6,3));
                    float grain=noise(float2(q.x*10,q.y*160+warp*9));
                    return half4((.37+.64*grain+.35*warp).xxx,1);
                }
                // Use the blank margin of Wet Ink's Cell XVII painting. Fold
                // it across the sheet and retain the artist's original border.
                float grit=noise(q*249);
                float2 p=(q-.5)*float2(1.10,.752);
                float edge=min(.55-abs(p.x),.376-abs(p.y));
                float torn=smoothstep(0,.0015,edge-.0028*grit-.003*noise(q*49));
                float2 page=float2(.523,.034)+q*float2(.425,.932);
                float3 rim=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,page).rgb;
                float2 fold=1-abs(frac(q*float2(1.13,1.27))*2-1);
                float3 field=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(.548,.094)+fold*float2(.363,.303)).rgb;
                float3 c=lerp(rim,field,smoothstep(.008,.019,edge));
                float wear=noise(q*9)*.4+noise(q*27)*.3+grit*.3;
                c*=.90+.34*wear;
                c*=.64+.36*smoothstep(.005,.105,edge+.028*wear);
                float2 d=abs(p)-float2(.516,.344);
                float margin=max(d.x,d.y);
                float rule=ruleInk(margin,.0014)+ruleInk(margin+.006,.00045);
                rule+=ruleInk(p.y-.218,.0013)*step(abs(p.x),.476);
                rule+=ruleInk(p.y-.132,.001)*step(abs(p.x),.476);
                float rows=ruleInk(p.y-.03,.0004)+ruleInk(p.y+.087,.0004)+ruleInk(p.y+.205,.0004);
                rows+=ruleInk(p.x+.056,.0004)+ruleInk(p.x-.064,.0004);
                c=lerp(c,float3(.135,.035,.012),saturate(.71*rule+.32*rows*step(abs(p.x),.476)*step(abs(p.y+.055),.269)));
                float thomas=strike(p-float2(0,-.026),.408,2*_Ink/.76,grit);
                float ada=strike(p-float2(0,-.143),.315,(2*_Ink-1)/.76,grit);
                c=lerp(c,float3(.047,.007,.003),max(thomas,ada)*.97);
                return half4(lerp(float3(.11,.036,.016),c,torn),1);
            }
            ENDHLSL
        }
    }
}
