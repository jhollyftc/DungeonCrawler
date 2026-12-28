Shader "Dungeon/FlaskHands"
{
    Properties
    {
        _Drink("Amount consumed",Range(0,1))=0
        _Mana("Mana potion",Float)=0
        _Infusion("Brew colour",Color)=(0,0,0,0)
        _Splinter("Broken glass",Float)=0
        _Bands("Light bands",Range(1,6))=2
        _BandSoftness("Band softness",Range(0.01,1))=.9
        _ShadowSoftness("Cast shadow softness",Range(0,1))=.7
        _ShadowTint("Shadow / ambient tint",Color)=(.44,.43,.48,1)
        _SpecPower("Glass highlight tightness",Range(8,128))=86
        _SpecSoftness("Highlight softness",Range(.01,.5))=.36
        _OutlineColor("Ink",Color)=(.023,.014,.032,1)
        _OutlineWidth("Outline width (meters)",Range(0,.003))=.0016
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Infusion;
            float _Drink, _Mana, _Splinter;
            half _Bands, _BandSoftness, _ShadowSoftness;
            half4 _ShadowTint;
            half _SpecPower, _SpecSoftness;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _DungeonFireReturn;
            #include "DungeonLighting.hlsl"

            struct Input {float4 pos:POSITION; float3 normal:NORMAL; float4 color:COLOR;};
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                float3 os:TEXCOORD2;
                half4 color:COLOR;
                float height:TEXCOORD3;
                float fog:TEXCOORD4;
            };
            Varyings Vert(Input v)
            {
                Varyings o;
                o.positionWS=TransformObjectToWorld(v.pos.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(v.normal);
                o.os=v.pos.xyz;
                // Keep the meniscus horizontal as the bottle tips to the player's mouth.
                o.height=mul((float3x3)unity_ObjectToWorld,v.pos.xyz).y;
                o.color=v.color;
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float hash(float3 p){
                p=frac(p*.1031); p+=dot(p,p.zyx+33.33);return frac((p.x+p.y)*p.z);
            }
            float noise(float3 p){
                float3 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float3 d=float3(1,0,0);
                return lerp(lerp(lerp(hash(cell),hash(cell+d),f.x),lerp(hash(cell+d.yxz),hash(cell+d.xxy),f.x),f.y),
                         lerp(lerp(hash(cell+d.zyx),hash(cell+d.xyx),f.x),lerp(hash(cell+d.yxx),hash(cell+1),f.x),f.y),f.z);
            }

            half4 Frag(Varyings i):SV_Target
            {
                half3 n=normalize(i.normalWS), v=GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing=saturate(dot(n,v));
                half edge=1-facing;
                // The authored vertex alpha identifies cork, brass and glass.
                bool shard=_Splinter>.5;
                bool glass=shard || i.color.a>.9h;
                half metal=step(.45h,i.color.a);
                half smoothness=glass?.94h:lerp(.1h,.59h,metal);
                half3 specTint=glass?half3(.75,.83,.92):lerp(half3(.13,.07,.04),half3(.72,.43,.17),metal);
                half3 diffuse,specular;
                DungeonLighting(i.positionWS,i.positionCS,n,v,smoothness,specTint,diffuse,specular);

                // The work lamp sits a few centimetres from the flask. Roll off
                // overlapping lights before they wash out the brass and pigment.
                diffuse=diffuse/(1.0h+.82h*diffuse);
                specular=specular/(1.0h+2.8h*specular);
                half3 col;
                if(shard)
                {
                    col=lerp(half3(.22,.09,.032),half3(.88,.63,.34),abs(dot(n,v)))*diffuse+specular;
                }
                else if(glass)
                {
                    float h=i.height+.0018*sin(110*i.os.x+_Drink*11);
                    float level=lerp(.042,-.06,_Drink)-.024*smoothstep(.94,1,_Drink);
                    float aa=max(.0008,.55*fwidth(h));
                    half fill=1-smoothstep(level-aa,level+aa,h);
                    half rim=1-smoothstep(.0003,.0019+aa,abs(h-level));
                    half3 hue=lerp(half3(.73,.009,.014),half3(.009,.18,1),_Mana);
                    hue=lerp(hue,_Infusion.rgb,_Infusion.a);
                    half3 empty=lerp(half3(.075,.022,.012),half3(.012,.032,.08),_Mana);
                    empty=lerp(empty,.018h+.065h*hue,_Infusion.a);
                    // Low transmission in the centre, stronger at the curved lower edge.
                    // Keep the infusion's colour legible under strongly coloured firelight.
                    half lower=saturate(-n.y);
                    half3 elixir=hue*(.23h+.36h*lower*lower+.55h*diffuse);
                    half3 shell=empty*(diffuse+.11h);
                    col=lerp(shell,elixir,fill)+hue*rim*1.13h;
                    col+=specular+diffuse*(.012h+.14h*edge*edge*edge);
                }
                else
                {
                    half grain=noise(i.os*650)*.36+noise(i.os*205)*.34+.15;
                    col=i.color.rgb*i.color.rgb*(.5h+.97h*grain)*diffuse+specular*grain;
                }
                col=lerp(col,_OutlineColor.rgb,.89h*smoothstep(.63h,.88h,edge));
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            struct Ink {float4 positionCS:SV_POSITION;float fog:TEXCOORD0;};
            Ink OutlineVert(float3 pos:POSITION,float3 normal:NORMAL)
            {
                Ink o=(Ink)0;
                if(_Splinter>.5 || _OutlineWidth<=0)return o;
                float3 world=TransformObjectToWorld(pos);
                // Limit expansion at sip distance, where a normal world outline
                // would cover the cork or the inside of the neck.
                float depth=max(0,-TransformWorldToView(world).z);
                float width=min(_OutlineWidth,.0056*depth/abs(UNITY_MATRIX_P._m11));
                o.positionCS=TransformWorldToHClip(world+TransformObjectToWorldNormal(normal)*width);
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 OutlineFrag(Ink i):SV_Target {return half4(MixFog(_OutlineColor.rgb,i.fog),1);}
            ENDHLSL
        }
        UsePass "Dungeon/ToonLit/ShadowCaster"
        UsePass "Dungeon/ToonLit/DepthOnly"
        UsePass "Dungeon/ToonLit/DepthNormals"
    }
}
