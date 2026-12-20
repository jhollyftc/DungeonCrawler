// Only compiled for marked architectural materials. The same world position
// drives the near and distant mesh, regardless of UV seams or tile rotation.
TEXTURE3D(_StoneField);
SAMPLER(sampler_StoneField);
float4 _StoneOrigin;
float4 _StoneScale;
TEXTURE2D(_StoneGrain);
SAMPLER(sampler_StoneGrain);

void WeatherStone(float3 p, half3 normal, half3 detail, inout half3 shadeNormal, inout half3 stone,
                  inout half smoothness, inout half3 glint)
{
    if (_StoneScale.w < .5) return;
    float3 grid=((p-_StoneOrigin.xyz)*_StoneOrigin.w+.5)*_StoneScale.xyz;
    half4 exposure=SAMPLE_TEXTURE3D_LOD(_StoneField,sampler_StoneField,grid,0);
    // A skewed projection shared by horizontal and vertical faces prevents
    // seams around corners. The runs have their own gravity-aligned mapping.
    float2 plane=p.xz+p.y*float2(.73,-.86);
    half4 rock=SAMPLE_TEXTURE2D(_StoneGrain,sampler_StoneGrain,plane*.192);
    half4 chips=SAMPLE_TEXTURE2D(_StoneGrain,sampler_StoneGrain,plane.yx*.72);
    half4 runs=SAMPLE_TEXTURE2D(_StoneGrain,sampler_StoneGrain,
        float2((p.x+p.z)*.81+rock.g*.023,p.y*.068));
    half up=saturate(normal.y);
    half wall=1-saturate(abs(normal.y)*1.6);
    half ground=exposure.a;
    half cavity=1-smoothstep(.018,.17,dot(stone,half3(.28,.57,.15)));
    half rough=rock.g*.55+chips.r*.45;
    half fleck=chips.b-.5;
    half streak=smoothstep(.47,.68,runs.g+fleck*.15);
    half stain=smoothstep(.3,.74,rock.r+rough*.21-.1);
    half foot=smoothstep(.21,.93,exposure.r+.24*(rock.g-.5));
    half drip=wall*streak*smoothstep(.36,.74,rock.r+.14*ground);
    half water=rock.r*.66+rock.g*.22+chips.r*.12+.22*exposure.g+.12*foot;
    half wet=smoothstep(.535,.71,water)*saturate(.15+.77*ground+.44*up+.42*drip);
    half soot=smoothstep(.09,.65,exposure.b*(.77+.59*rough+.23*streak))*saturate(wall+max(0,-normal.y));
    half dirt=saturate(.48*foot+.37*stain+.22*cavity+.33*drip+.17*wet);
    half moss=foot*smoothstep(.46,.68,rock.g+.22*fleck+.14*exposure.g);
    // Pale runoff follows the border of a dark stain, with chips of
    // efflorescence on sheltered faces and at the base of the wall.
    half crust=(1-smoothstep(.025,.105,abs(rock.r+.13*rough-.57)))*wall;
    half mineral=smoothstep(.52,.71,chips.g+fleck*.17)*saturate(drip+.6*foot+.4*stain+.77*crust);
    half wear=smoothstep(.12,.56,length(detail.xy))*(1-cavity)*(.45+.55*chips.r);
    half3 base=stone;
    stone*=lerp(half3(1.06,1.025,.984),half3(.51,.445,.36),dirt);
    stone*=lerp(half3(1,1,1),half3(.52,.73,.45),moss);
    stone*=1+.64*(rough-.5)+.42*fleck+.28*wear;
    stone+=min(base,.3)*mineral*half3(.67,.64,.55);
    stone*=1-.27*wet;
    stone*=1-.88*soot;
    smoothness=lerp(smoothness*(.23+.33*rough),.94,wet)*(1-.65*soot);
    glint=lerp(glint*.52,half3(.18,.205,.215),wet)*(1-.65*cavity);
    // Break up the highlight on porous faces while preserving the toon bands.
    half3 grit=half3(chips.g-.5,rock.b-.5,fleck);
    shadeNormal=normalize(shadeNormal+.17*grit);
}