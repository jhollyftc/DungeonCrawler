Shader "Forgotten/Veil Passage"
{
    Properties { _Mode("Surface",Float)=0
        _Beyond("Destination",2D)="black"{}
        _Window("Visibility",Float)=0
        _Orb("Sphere",Vector)=(0,0,0,1) }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            struct Out { float3 ws:TEXCOORD1; float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float _Mode,_Window,_Facing; float4 _Orb,_RayX,_RayY,_Axis;
            CBUFFER_END
            TEXTURE2D(_Beyond); SAMPLER(sampler_Beyond);
            Out Vert(float4 vertex:POSITION,float2 uv:TEXCOORD0,float4 tint:COLOR)
            {
                Out o;
                o.pos=TransformObjectToHClip(vertex.xyz); o.ws=TransformObjectToWorld(vertex.xyz);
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
                float3 ray=normalize(i.ws-_WorldSpaceCameraPos);
                float3 toOrb=_Orb.xyz-_WorldSpaceCameraPos;
                float distanceToEye=max(.001,length(toOrb));
                float radius=max(.001,_Orb.w);
                // Keep the outer skin from double blending. Inside the throat, use the far wall.
                float side=dot(ray,i.ws-_Orb.xyz);
                clip(distanceToEye<radius+.09 ? side : -side);
                float3 axis=toOrb/distanceToEye;
                float r=saturate(length(cross(ray,toOrb))/radius);
                float outside=smoothstep(1.02,1.95,distanceToEye/radius);
                float rim=outside*pow(r,5);
                float3 normal=normalize(i.ws-_Orb.xyz);
                float wave=sin(17*normal.y+9*normal.x+_Time.y*1.9)*sin(11*normal.z-1.4*_Time.y);
                float fres=1-saturate(abs(dot(ray,normal)));
                float corona=outside*pow(fres,5);
                // Expand the destination towards the edge. Straight rays take over at eye contact.
                float3 bent=normalize(ray+(ray-axis)*rim*(.72+.11*wave));
                float2 uv=.5+float2(dot(bent,_RayX.xyz),dot(bent,_RayY.xyz))/max(.03,dot(bent,_Axis.xyz));
                float3 room=SAMPLE_TEXTURE2D(_Beyond,sampler_Beyond,saturate(uv)).rgb;
                float2 screen=GetNormalizedScreenSpaceUV(i.pos);
                float2 shift=TransformWorldToViewDir(normal).xy*rim*(.083+.008*wave);
                float3 lens=SampleSceneColor(saturate(screen-shift));
                float3 ice=float3(.31,.83,1.15);
                float3 color=lerp(ice*.07,room*1.47,_Window);
                color=lerp(color,lens,saturate(.74*rim+corona*.21));
                color+=ice*(.032*rim+corona*(1.95+.38*wave)+.10*outside*exp(-abs(fres-.62)*36));
                float veil=smoothstep(-.18,.22,dot(ray,_Axis.xyz));
                return half4(color,veil*_Facing);
            }
            ENDHLSL
        }
    }
}
