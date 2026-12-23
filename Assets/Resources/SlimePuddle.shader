Shader "Forgotten/Slime Puddle"
{
    Properties
    {
        _PoolPhase ("Age and seed", Vector) = (0,0,0,0)
        _PoolColor ("Gel", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-47" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _PoolPhase, _PoolColor;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float2 p:TEXCOORD0; float fog:TEXCOORD1; };
            Varyings Vert(float3 pos:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(pos);
                o.p=uv*2-1;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }

            float Hash(float2 p)
            {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float Noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }

            half4 Frag(Varyings i):SV_Target
            {
                float age=_PoolPhase.x;
                float2 p=i.p;
                float2 q=p+_PoolPhase.y*47;
                float radius=length(p);
                float rush=smoothstep(.22,.64,age);
                float dry=smoothstep(5.7,9,age);
                float wave=sin(radius*22-age*13)*exp(-3*max(0,age-.45));
                float grain=Noise(q*12);
                float tide=Noise(q*3.1+.035*sin(age*2+q.yx*8));
                float broad=Noise(q*1.85);
                float edge=.675+.37*(tide-.5)+.27*(broad-.5)+.072*(grain-.5);
                float d=edge*lerp(.21,1,rush)-radius+.028*wave-.23*dry;
                // Separate flecks collect just outside the main meniscus.
                float2 grid=q*8.5;
                float2 cell=floor(grid);
                float h=Hash(cell);
                float2 local=frac(grid)-.5+.47*(float2(Hash(cell+7),Hash(cell+23))-.5);
                float r=length(local);
                float bead=(.24*h*h-r)/8.5;
                if (h>.57 && radius<.89*rush && age<7.9) d=max(d,bead-.06*dry);
                d=min(d,.966-radius);
                d-=smoothstep(.32,1,dry)*(.78*(1-broad)+.4*(1-grain));
                float aa=max(.002,fwidth(d));
                float alpha=smoothstep(-aa,aa,d);
                clip(alpha-.005);

                float shore=1-smoothstep(.0,.055,d);
                float lip=1-smoothstep(.003,.014,abs(d-.023));
                float2 slope=float2(ddx(d),ddy(d));
                float glint=saturate(dot(slope,float2(-.6,.8))*rsqrt(.000001+dot(slope,slope)));
                float ring=1-smoothstep(.018,.063,abs(radius-(age-.29)*1.9));
                float silk=Noise(q*5+float2(wave*.03,age*.044));
                float sheen=smoothstep(.64,.82,silk)*smoothstep(.42,.76,grain);
                half3 tint=_PoolColor.rgb;
                half3 lightTint=lerp(tint,half3(1,1,1),.48);
                half3 col=tint*(.037+.062*tide+.03*grain+.028*wave+.09*ring+.034*broad);
                col*=1-.75*shore;
                col+=lightTint*(lip*(.028+.38*pow(glint,5))+.13*sheen);

                // Trapped air rises, breaks, and sends out a small fading ring.
                float cycle=frac(age*(.37+.22*h)+Hash(cell+63));
                float bubble=(.11+.22*h)*smoothstep(.05,.51,cycle);
                float live=(1-smoothstep(.57,.62,cycle))*smoothstep(.05,.18,cycle);
                float inset=smoothstep(.04,.13,d)*step(.4,h);
                float inner=(1-smoothstep(bubble-.025,bubble+.012,r))*live*inset;
                float rim=1-smoothstep(.009,.036,abs(r-bubble));
                float spot=1-smoothstep(.014,.066,length(local-float2(-.37,.48)*bubble));
                float pop=(1-smoothstep(.008,.034,abs(r-bubble-(cycle-.6)*.94)))*
                    smoothstep(.57,.63,cycle)*(1-smoothstep(.63,.81,cycle));
                col*=1-inner*.57;
                col+=lightTint*inset*(live*(.14*rim+.62*spot)+pop*.14);
                alpha*=smoothstep(.22,.4,age)*(1-smoothstep(.66,1,dry));
                return half4(MixFog(col,i.fog),alpha*(.72+.18*shore+.09*inner));
            }
            ENDHLSL
        }
    }
}
