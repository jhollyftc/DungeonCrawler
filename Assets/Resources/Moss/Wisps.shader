Shader "Forgotten/Moss Wisps"
{
    Properties
    {
        _Fade("Presence",Range(0,1))=1
        _Pulse("Knock",Range(0,1))=0
        _Front("In front of the cloak",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "VapourNoise.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Fade,_Pulse,_Front;
            CBUFFER_END
            struct V
            {
                float4 pos:SV_POSITION;
                float4 trail:TEXCOORD0;
                float2 densityFog:TEXCOORD1;
            };

            // A particle travels up a section of the silhouette, trailing
            // smoke. Each birth picks its own speed, reach and curl direction.
            V vert(float3 samplePoint:POSITION)
            {
                float id=samplePoint.z;
                float u=samplePoint.y;
                float clock=_Time.y*(.17+.15*hash(float2(id,11)))+id*.618034;
                float age=frac(clock);
                float seed=hash(float2(id+1,floor(clock)))*6.283;
                float r=hash(float2(seed,id+5));
                float side=frac(id*.5)>.1?1:-1;
                float t=_Time.y;
                bool hem=id<8;
                bool shoulder=id>=18;
                float start=hem?-.10:shoulder?.68+.36*r:.19+.48*r;
                float lengthM=hem?.96:shoulder?.62:.77;
                float h=start+age*(hem?.57:.55)+(u-.37)*lengthM*(.8+.41*r);
                float turn=h*(2.45+1.9*r)+seed-t*(.39+.41*r);
                float wave=sin((10+3*r)*h+seed-t*(1.33+.43*r)+.47*sin(6*h+t*.58));
                float spread=smoothstep(.07,.74,h);
                float radius=lerp(.037,.194+.105*r,spread);
                // The outer currents lift from the cloak. Some unwind toward
                // his hair, others detach earlier and break up in the air.
                float phase=shoulder?.88*sin(turn)+.28*wave:turn;
                if(shoulder)radius=.16+.16*r+.06*age-.08*smoothstep(1.3,1.8,h);
                float3 p=float3(side*radius*cos(phase),h,side*min(.19,radius)*sin(phase));
                // Use shallow depth changes so trails also read as rising
                // when looking steeply down at the wisps around his feet.
                p.x+=.047*wave;
                p.x+=.051*sin(h*7.6-t*1.08)*(1-spread);
                // Draw both halves around the translucent body. Thin the
                // portion that turns towards us, protecting the eyes and hand.
                float nearSide=1-smoothstep(-.18,-.055,p.z);
                float feature=smoothstep(1.05,1.33,h)*(1-smoothstep(.11,.29,abs(p.x-.04)));
                float density=lerp(1-nearSide,nearSide*.64,_Front);
                density*=1-feature*lerp(.69,1,_Front);
                density*=smoothstep(.02,.26,age)*(1-smoothstep(.68,1,age));
                density*=smoothstep(.11,.30+.12*r,h)*(1-smoothstep(1.23,1.72+.21*r,h));
                density*=hem?1.23:shoulder?.87:.86;
                float width=(.107+.067*r+.023*wave)*(.32+.68*smoothstep(.12,.57,h));
                p.x+=samplePoint.x*width;
                p.y+=.14*(1-_Fade);
                V o;
                o.pos=TransformObjectToHClip(p);
                o.trail=float4(samplePoint.x,u,seed,h);
                o.densityFog=float2(density*_Fade,ComputeFogFactor(o.pos.z));
                return o;
            }

            half4 frag(V i):SV_Target
            {
                float x=i.trail.x,u=i.trail.y,t=_Time.y;
                float endFade=smoothstep(0,.28,u)*(1-smoothstep(.54,1,u));
                float coverage=i.densityFog.x*endFade*(1-smoothstep(.62,1,abs(x)));
                clip(coverage-.0005);
                float2 p=float2(x*.94,i.trail.w*4.65-t*.78)+i.trail.z*9;
                float mist=curl(p+float2(.15*t,0));
                float fold=curl(p*1.86+float2(2.7*mist,.15*t));
                // The trail itself follows the particle's curl. Vary the
                // density along it without warping its contours a second time.
                float sheet=exp(-4.75*x*x);
                float filaments=exp(-13*abs(x))+.61*exp(-21*abs(x-.25));
                float a=coverage*(.147*sheet+.174*filaments+.044*exp(-2*x*x));
                a*=.37+.93*smoothstep(.19,.78,fold);
                half3 tint=lerp(half3(.08,.35,.61),half3(.32,.74,1),.55*sheet+.3*filaments);
                half4 smoke=half4(MixFog(tint+_Pulse*half3(.07,.14,.18),i.densityFog.y)*a,a*.34);
                // Only refract the dungeon behind a trail. Keep iron bars
                // in front crisp and leave the portrait itself undisturbed.
                if(_Front<.5 && _CameraOpaqueTexture_TexelSize.z>4)
                {
                    float2 bend=float2(fold-.5,mist-.5)*float2(.044,.024);
                    bend*=float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11)*(.5*i.pos.w);
                    float2 uv=GetNormalizedScreenSpaceUV(i.pos)+bend;
                    float2 margin=min(uv,1-uv);
                    float z=LinearEyeDepth(SampleSceneDepth(saturate(uv)),_ZBufferParams);
                    float amount=smoothstep(0,.075,z-rcp(i.pos.w))*smoothstep(0,.016,min(margin.x,margin.y));
                    smoke+=half4(SampleSceneColor(saturate(uv)),1)*(amount*a*.57);
                }
                return smoke;
            }
            ENDHLSL
        }
    }
}
