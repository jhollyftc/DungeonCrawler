Shader "Forgotten/Veil"
{
    Properties {
        _MainTex("Portrait",2D)="white"{}
        _Fade("Presence",Range(0,1))=1
        _Pulse("Knock",Range(0,1))=0
        _Attention("Attention",Range(0,1))=0
        _Relief("Answer",Range(0,1))=0
        [HideInInspector] _Ada("Ada portrait",Float)=0
        [HideInInspector] _StreamRight("Across the cell",Vector)=(1,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest LEqual ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Fade,_Pulse,_Attention,_Relief,_Ada;
                float4 _StreamRight;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fog:TEXCOORD1; float3 n:TEXCOORD2; float3 view:TEXCOORD3; float2 edge:TEXCOORD4; };
            #include "VapourNoise.hlsl"
            // Portrait coordinates in metres. All of the animated pieces share
            // this space, so a ripple can travel from the cloak into the hair.
            float2 stream(float2 uv)
            {
                return (uv-.5)*lerp(float2(1.091,1.636),float2(.885,1.327),_Ada)-float2(0,.053)*_Time.y;
            }
            float features(float2 uv)
            {
                float2 p=(uv-lerp(float2(.556,.889),float2(.451,.887),_Ada))*float2(1024,1536);
                p.y-=lerp(.26,-.14,_Ada)*p.x;
                return 1-smoothstep(.59,1.16,length(p/lerp(float2(73,71),float2(83,87),_Ada)));
            }
            // Continuity from the jaw down into the hood. Keep the current
            // out of this narrow section even on the final dissolve.
            float throat(float2 uv)
            {
                float2 p=(uv-lerp(float2(.526,.838),float2(.48,.82),_Ada))*float2(1024,1536);
                p.x-=lerp(.3,-.22,_Ada)*p.y;
                return 1-smoothstep(.69,1.18,length(p/lerp(float2(99,78),float2(94,94),_Ada)));
            }
            float knuckles(float2 uv)
            {
                float2 p=(uv-lerp(float2(.629,.791),float2(.214,.811),_Ada))*float2(1024,1536);
                return 1-smoothstep(.66,1.21,length(p/float2(49,67)));
            }
            // Ada's raised elbow and the root of her braid each cross two
            // surfaces. Don't catch the rim light along their internal seams.
            float overlap(float2 uv)
            {
                float2 elbow=(uv-float2(.319,.686))*float2(9,15);
                float2 braid=(uv-float2(.566,.857))*float2(11,17);
                return _Ada*(1-smoothstep(.47,1.22,min(length(elbow),length(braid))));
            }
            V vert(float3 p:POSITION,float2 uv:TEXCOORD0,float3 n:NORMAL,float2 edge:TEXCOORD1)
            {
                V o;
                float3 w=TransformObjectToWorld(p);
                float2 s=stream(uv);
                float eddy=sin(s.x*23+s.y*12+_Time.y*.53);
                float sheet=.65*sin(s.y*27+eddy)+.35*sin(s.y*49-s.x*17+1.7*eddy);
                float loose=1-max(max(.94*features(uv),.97*throat(uv)),.8*knuckles(uv));
                loose*=1-.68*overlap(uv);
                float lift=saturate((uv.y-.76)*4.5);
                float slip=(.014+.002*lift+.006*(1-min(edge.x,edge.y)))*loose;
                slip*=1+.30*_Pulse+.53*(1-_Fade);
                w+=_StreamRight.xyz*(slip*sheet);
                w.y+=slip*(.31*eddy+.51*lift*sheet*sheet);
                w.xz+=pow(1-uv.y,2)*.065*sin(_Time.y*1.31+uv.y*13+float2(0,1.81));
                o.pos=TransformWorldToHClip(w);
                o.n=TransformObjectToWorldNormal(n);
                o.edge=edge;
                o.view=GetWorldSpaceViewDir(w);
                o.uv=uv;o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 uv=i.uv;
                float t=_Time.y;
                float2 q=uv*float2(5,6)-float2(.055,.28)*t;
                float swirl=curl(q+float2(.18*t,0));
                float f=curl(q*1.47+swirl*3.5+float2(-.17*t,0));
                half3 blue=half3(.16,.56,1);
                float core=features(uv);
                float neck=throat(uv);
                float gathering=core*(.58+.42*_Attention);
                float head=smoothstep(.755,.864,uv.y);
                // Thin rising filaments break up the painted silhouette.
                // Keep a small amount of movement even in the quiet centre.
                float2 s=stream(uv);
                float plume=noise(s*float2(17,8)+1.8*swirl);
                float silk=noise(s*float2(42,17)+float2(2.1*plume+.68*f,.13*t+.78*swirl));
                float lace=exp(-16*abs(silk-.54));
                float hand=knuckles(uv);
                float wash=(1-max(max(.96*core,.98*neck),.91*hand))*(.76+.24*head);
                wash*=1-.47*overlap(uv);
                float2 shift=float2(.56*plume+.44*silk-.5,.5-f);
                uv+=shift*float2(.025,.011)*wash;
                half4 portrait=SAMPLE_TEXTURE2D_BIAS(_MainTex,sampler_MainTex,uv,-.6*_Attention);
                float grazing=1-saturate(dot(normalize(i.n),normalize(i.view)));
                float rim=grazing*grazing;
                float vapor=smoothstep(.12,.59,uv.y+.37*(f-.5));
                float density=.89*vapor*lerp(.42,1,saturate(smoothstep(.17,.64,f)+head*.28));
                // Let the hem separate into rising threads rather than
                // exposing a solid edge above the disappearing legs.
                density*=smoothstep(.155,.505,uv.y+.23*(silk-.5)+.12*(plume-.5));
                float presence=smoothstep(.21,.65,_Fade+.43*(swirl-.5)+.08*uv.y);
                float a=saturate(density+head*.07)*presence*_Fade*portrait.a;
                a=lerp(a,portrait.a*presence*_Fade*.92,max(max(gathering*.86,neck*.85),hand*.65));
                a=lerp(a,portrait.a*presence*_Fade*.985,_Ada*gathering);
                float thinning=wash*smoothstep(.51,.91,.7*silk+.3*plume);
                a*=1-.76*thinning;
                float fringe=min(i.edge.x,i.edge.y);
                float feather=smoothstep(.05,.96,fringe*(.49+.52*f+.44*silk));
                a*=feather*lerp(1,1-smoothstep(.32,1,rim),.76*(1-max(gathering,neck)));
                // Use only portrait values. Even the answering light stays
                // in the same range of blue, with silver in the highlights.
                half light=dot(portrait.rgb,half3(.23,.65,.12));
                half3 ice=half3(.47,.86,1.18);
                half3 c=light*lerp(half3(.26,.88,1.54),half3(.74,1.13,1.42),smoothstep(.19,.75,light));
                c+=blue*(.06+.24*(1-vapor))*(1-.85*gathering)+ice*.14*_Pulse;
                c+=blue*wash*(.16*lace+.24*thinning+.058*(1-head));
                // Tight Fresnel catch on the curved surfaces, fading before
                // the transparent fringe. Keep expression detail in shadow.
                float fresnel=rim*(.72+.48*grazing);
                fresnel*=1-.92*overlap(uv);
                c+=ice*fresnel*(.84+.48*silk)*(1-.9*max(core,neck));
                float wave=smoothstep(.31,.98,uv.y+.21*(f-.5));
                c+=_Relief*wave*ice*(.24*light+.12*rim);
                return half4(MixFog(c,i.fog)*a,a*(.84+.14*gathering));
            }
            ENDHLSL
        }
    }
}
