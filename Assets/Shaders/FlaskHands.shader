Shader "Dungeon/FlaskHands"
{
    Properties {
        _Drink("Amount consumed",Range(0,1))=0
        _Mana("Mana potion",Float)=0
        _Splinter("Broken glass",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Drink;
            float _Mana;
            float _Splinter;
            CBUFFER_END
            struct Input {float4 pos:POSITION; float3 normal:NORMAL; float4 color:COLOR;};
            struct Out {float4 pos:SV_POSITION; float3 os:TEXCOORD0; float3 n:TEXCOORD1;
                float3 eye:TEXCOORD2; float4 color:COLOR; float height:TEXCOORD3;};
            Out vert(Input v)
            {
                Out o;
                float3 w=TransformObjectToWorld(v.pos.xyz);
                o.pos=TransformWorldToHClip(w);
                o.n=TransformWorldToViewDir(TransformObjectToWorldNormal(v.normal));
                o.eye=-TransformWorldToView(w);
                o.os=v.pos.xyz;
                o.height=mul((float3x3)unity_ObjectToWorld,v.pos.xyz).y;
                o.color=v.color;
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
            half4 frag(Out i):SV_Target
            {
                float3 N=normalize(i.n),V=normalize(i.eye);
                float3 L=normalize(float3(-.62,.86,.54));
                if (_Splinter > .5)
                {
                    float glint=pow(abs(dot(N,normalize(L+V))),12);
                    float facing=abs(dot(N,V));
                    return half4(lerp(float3(.22,.09,.032),float3(.88,.63,.34),facing)
                        +float3(2.4,2.15,1.8)*glint,1);
                }
                float light=saturate(dot(N,L)*.53+.47);
                float edge=1-saturate(dot(N,V));
                float spec=saturate(dot(N,normalize(L+V)));
                float metal=step(.45,i.color.a);
                float grain=noise(i.os*650)*.36+noise(i.os*205)*.34+.15;
                float3 base=i.color.rgb*i.color.rgb;
                float3 col=base*(.14+light*light*1.23)*(.5+.97*grain);
                col+=lerp(float3(.16,.118,.09),float3(.82,.63,.26),metal)*pow(spec,lerp(19,36,metal))*grain;
                col+=float3(.22,.12,.052)*pow(edge,3)*light;
                if(i.color.a>.9)
                {
                    float h=i.height+.0018*sin(110*i.os.x+_Drink*11);
                    float level=lerp(.042,-.06,_Drink);
                    level-=.024*smoothstep(.94,1,_Drink);
                    float liquid=1-smoothstep(level-.001,level+.001,h);
                    float rim=saturate(1-abs(h-level)*520);
                    float3 glass=float3(.029,.009,.005)+float3(.18,.054,.031)*(light*.47+edge*edge);
                    float3 red=float3(.39,.004,.008)*(.45+light)+float3(.5,.026,.008)*pow(saturate(-N.y),3);
                    float3 azure=float3(.006,.12,.78)*(.45+light)+float3(.012,.54,1.4)*pow(saturate(-N.y),3);
                    glass=lerp(glass,glass.bgr,_Mana);
                    col=lerp(glass,lerp(red,azure,_Mana),liquid)+lerp(float3(.51,.115,.032),float3(.06,.74,1.5),_Mana)*rim;
                    col+=float3(1,.79,.46)*(pow(spec,93)*1.45+pow(spec,16)*.14+pow(edge,4)*.32);
                }
                col*=1-.81*smoothstep(.76,.96,edge);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
