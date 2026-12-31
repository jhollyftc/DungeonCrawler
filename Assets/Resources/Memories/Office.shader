Shader "Forgotten/Office/Antiquities"
{
    Properties {
        _Color("Colour",Color)=(1,1,1,1)
        _Metal("Metal",Float)=0
        _Mode("Surface",Float)=0
        _Folio("Folio",Float)=0
        _MainTex("Parchment",2D)="white"{}
    }
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct v { float4 p:SV_POSITION; float3 n:TEXCOORD0; float3 at:TEXCOORD1; float2 uv:TEXCOORD2; float3 loc:TEXCOORD3; };
            sampler2D _MainTex;
            float4 _Color; float _Metal,_Mode,_Folio;
            v vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0) {
                v o; o.p=TransformObjectToHClip(p.xyz);o.n=TransformObjectToWorldNormal(n);
                o.at=TransformObjectToWorld(p.xyz);o.uv=uv;o.loc=p.xyz;return o;
            }
            float h(float2 p){p=frac(p*.11369);p+=dot(p,p.yx+19.19);return frac((p.x+p.y)*p.y);}
            float n(float2 p){
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(h(i),h(i+float2(1,0)),f.x),lerp(h(i+float2(0,1)),h(i+1),f.x),f.y);
            }
            half4 frag(v i):SV_Target{
                float2 q=i.uv;
                float grain=n(q*236), wear=n(q*39)*.38+n(q*11)*.34+n(q*4.5)*.28;
                if(_Mode==3)discard;
                if(_Mode==1 || _Mode==2){
                    // Keep the actual painted leather, gilded edges, gutter and bindings.
                    // Fold the blank lower margin over the historical lettering in the
                    // volume. The current rows and moving stain are typeset in the scene.
                    bool loose=_Mode==2;
                    float2 src=loose ? float2(.523+.425*q.x,.034+.932*q.y) : q;
                    float3 plate=tex2D(_MainTex,src).rgb;
                    float k=loose?_Folio:0.;
                    float2 f=1-abs(frac(float2(src.x*1.41+k*.217,src.y*1.84+k*.131))*2-1);
                    float3 hide=tex2D(_MainTex,float2(.545+.373*f.x,.094+.307*f.y)).rgb;
                    float side=src.x<.5?1:0;
                    float inner=side!=0 ? min(src.x-.071,.473-src.x) : min(src.x-.531,.932-src.x);
                    float inset=min(inner,min(src.y-.079,.927-src.y));
                    float field=smoothstep(.001,.016,inset);
                    float3 c=lerp(plate,hide*(.76+.45*wear+.13*grain),field);
                    float spill=smoothstep(.31,.85,wear+.085*grain);
                    c*=lerp(float3(.96,.84,.68),float3(.45,.28,.17),spill*.61);
                    if(loose){
                        float2 p=q+float2(.0,.004*n(q*55+k));
                        float row=floor(p.y*23);
                        float length=.45+.38*h(float2(row,k));
                        float word=h(float2(floor(q.x*12),row+k));
                        float writing=step(.12,p.x)*step(p.x,length)*step(.13,p.y)*step(p.y,.86)*
                            step(.35,word)*step(.46,frac(p.y*23))*step(.38,n(q*float2(140,67)));
                        c*=1-.57*writing;
                        c*=lerp(.3,.66,wear);
                    }else{
                        // Cool the shadowed edge while retaining the candle bounce.
                        float t=saturate(1-q.x-.17*q.y);
                        c*=lerp(float3(.59,.60,.63),float3(1.28,1.02,.8),t);
                    }
                    return half4(c,1);
                }
                float3 N=normalize(i.n),V=normalize(GetWorldSpaceViewDir(i.at));
                float3 L=normalize(mul((float3x3)unity_ObjectToWorld,float3(-.67,.68,-.35)));
                float rim=pow(1-saturate(abs(dot(N,V))),3);
                float gloss=pow(saturate(dot(N,normalize(L+V))),32);
                float relief=.31+.72*saturate(dot(N,L))+.12*abs(dot(N,V));
                float3 c=_Color.rgb*(.53+.63*wear+.29*grain)*relief;
                c+=_Metal*(gloss+.34*rim)*float3(1,.58,.22)*(.33+wear);
                c+=_Metal*saturate(dot(N,normalize(float3(.21,.7,.52))))*float3(.02,.054,.076)*rim;
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
