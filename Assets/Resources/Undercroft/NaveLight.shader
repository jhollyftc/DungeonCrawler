Shader "Forgotten/Nave Light"
{
    Properties { _Story("Fresco",2D)="white" {} _Panel("Mural",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-45" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Story); SAMPLER(sampler_Story);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _ToHall;
                float4 _Life;
                float _Panel;
            CBUFFER_END
            struct Varyings {float4 clipPos:SV_POSITION; float3 hall:TEXCOORD0; float fade:TEXCOORD1;};
            Varyings Vert(float4 p:POSITION)
            {
                Varyings v;
                v.clipPos=TransformObjectToHClip(p.xyz);
                v.hall=mul(_ToHall,float4(p.xyz,1)).xyz;
                v.fade=1-smoothstep(9.,25.,distance(TransformObjectToWorld(p.xyz),_WorldSpaceCameraPos));
                return v;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 p=i.hall;
                float bound=_Life.x, work=_Life.y, glass=_Life.z, vow=_Life.w;
                if(_Panel>.5)
                {
                    float2 uv=float2((3-p.x)/8.57,(p.y-5.48)/4.28)+.5;
                    float2 edge=min(uv,1-uv);
                    float border=min(edge.x*2,edge.y);
                    float3 art=SAMPLE_TEXTURE2D(_Story,sampler_Story,uv).rgb;
                    float weather=sin(p.x*7+sin(p.y*6))*cos(p.y*8+sin(p.x*25))+.28*sin(p.y*79+p.x*101);
                    float lost=smoothstep(-.8,.75,weather+1.8*vow+.42*work);
                    float glint=pow(saturate(1-abs(uv.x-frac(.066*_Time.y)*3+1+.16*uv.y)),8);
                    float3 pigment=art*(.13+.12*work+.34*vow)+vow*glint*float3(.33,.21,.08)*art.r;
                    float mask=smoothstep(0,.008,border)*(.12+.28*bound+.25*work+.19*vow);
                    return half4(pigment,mask*lost*i.fade);
                }
                // Paired inlaid filaments with one lit stone per repair.
                float x=abs(p.x-3);
                float d=abs(x-1.64);
                float span=frac((p.z-48.45)/2.68+.5)-.5;
                float station=round((p.z-48.45)/2.68);
                float aa=clamp(fwidth(p.x)+fwidth(p.z)*.32,.006,.14);
                float lozenge=d+.6*abs(span);
                float filament=1-smoothstep(.006,.014+aa,min(abs(d-.041),d*1.5));
                filament*=smoothstep(.14,.2,lozenge);
                float lit=smoothstep(station+.1,station+.96,work*6);
                float jewel=1-smoothstep(.012,.015+aa,abs(lozenge-.134));
                float beat=.5+.5*sin(p.z*1.9-_Time.y*1.83);
                float shine=bound*smoothstep(47,48,p.z)*(1-smoothstep(62.5,64,p.z));
                float ward=(filament*.22+jewel*.52+lit*(1-smoothstep(.03,.1,lozenge))+.06*exp(-7*d))
                         *shine*(.47+.43*beat)*saturate(.04/aa);
                float3 inlay=lerp(float3(.08,.9,.83),float3(1.55,.81,.19),max(vow,lit*jewel));
                // Sharper pools near the aisles soften as they cross the centre.
                float2 q=float2(x-3.44,(frac((p.z-48+.27*x)/6)-.5)*3.85);
                q+=.044*float2(sin(p.z*9+p.x),cos(p.x*11-p.z));
                float rad=length(q);
                float a=atan2(q.y,q.x+.0001);
                float petal=cos(6*a);
                float sep=min(abs(rad-1.13),min(abs(rad-1.41),abs(rad-.67-.23*petal)));
                float gap=smoothstep(.006,.19,min(sep,abs(sin(3*a))*rad));
                float beam=glass*(1-smoothstep(1.17,1.79,rad))*(.16+.84*gap)*(.115+.049*vow);
                float3 pool=lerp(float3(.062,.51,.66),float3(.87,.275,.095),smoothstep(.78,1.09,rad+.36*petal));
                pool=lerp(pool,float3(1,.54,.08),smoothstep(1.26,1.4,rad));
                float alpha=ward+beam;
                return half4((pool*beam+inlay*ward)/max(.001,alpha),saturate(alpha)*i.fade);
            }
            ENDHLSL
        }
    }
}
