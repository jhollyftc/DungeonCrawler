// Dungeon toon-lit shader for URP — v2.
// Banded (cel) diffuse for main + additional lights (torches band into
// stepped pools), banded specular glints, tinted ambient floor, and an
// inverted-hull black outline pass. Textures pass through untouched.
// GPU-instancing ready (works with the InstancedKit renderer); casts and
// receives shadows.
Shader "Dungeon/ToonLit"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Toggle(_SLIME_GEL)] _Gel ("Slime transmission (queue 2960)", Float) = 0
        [HideInInspector] _GelDst ("Gel destination blend", Float) = 0
        [HideInInspector] _GelLoot ("Suspended item", Vector) = (0,0,0,0)
        [HideInInspector] _GelTint ("Absorbed element", Vector) = (0,0,0,0)
        [HideInInspector] _BasinFlow ("Fountain patina", Vector) = (0,0,0,0)
        [Toggle(_STONE_FINISH)] _UseFinish ("Painted stone", Float) = 0
        [Toggle(_AGED_STONE)] _AgedStone ("Weather plain stone", Float) = 0
        [NoScaleOffset] _StoneGrain ("Stone grain and deposits", 2D) = "gray" {}
        [Toggle(_BLADE_BLOOD)] _UseBladeBlood ("Sword coating", Float) = 0
        [Toggle(_TUNNEL_COAT)] _TunnelCoat ("Tunnel coat", Float) = 0
        [Toggle(_CREATURE_EYES)] _UseCreatureEyes ("Textured creature eyes", Float) = 0
        [HideInInspector] _BladeBlood ("Edges, point, freshness", Vector) = (0,0,0,0)
        [HideInInspector] _EdgeMagic ("Enchantment", Vector) = (0,0,0,0)
        [HideInInspector] _Affliction ("Burn, frost, shock, poison", Vector) = (0,0,0,0)
        [HideInInspector] _BladeSection ("Half width, shoulder, length", Vector) = (.00036,.00190,.00674,0)
        [NoScaleOffset] _FinishMap ("Stone finish", 2D) = "black" {}
        _FinishAxes ("Object projection (X, Y, Z)", Vector) = (0,0,0,0)
        _FinishScatter ("Wear variation", Range(0,1)) = 0
        _FinishGrade ("Finish RGB gain and opacity", Vector) = (1,1,1,1)
        // Packed PBR mask: G = roughness, B = metallic. Modulates the toon
        // glint per pixel (rough = matte, metal glints tinted by albedo).
        // Default black = uniform glint, identical to having no mask.
        _MaskMap ("Mask (G=Roughness, B=Metallic)", 2D) = "black" {}
        // Default "bump" = flat normal: identical to having no map assigned.
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1

        [Header(Toon Bands)]
        _Bands ("Light Bands", Range(1, 6)) = 2
        _BandSoftness ("Band Softness", Range(0.01, 1)) = 1.0

        [Header(Darkness)]
        _ShadowTint ("Shadow / Ambient Tint", Color) = (0.50, 0.5, 0.5, 1)
        // HOW WIDE A BAND OF SHADOWMAP ATTENUATION BECOMES A GRADIENT instead of an edge.
        // NOT the same thing as _BandSoftness, which softens the DIFFUSE terminator on a lit
        // surface; this one governs the edge of a CAST shadow.
        // A DEFAULT RATHER THAN A PER-MATERIAL VALUE, because it is a decision about how the
        // whole dungeon reads, and 132 materials carrying the same number by hand is 132 chances
        // to disagree. Override it per material only for a deliberate exception.
        // 0.2 is the old hardcoded smoothstep(0.25, 0.45); 0.7 is the authored look.
        _ShadowSoftness ("Cast Shadow Softness", Range(0, 1)) = 0.7

        [Header(Specular Glint)]
        _SpecColor ("Specular Color (black = off)", Color) = (0.75, 0.75, 0.75, 1)
        _SpecPower ("Specular Tightness", Range(4, 128)) = 24
        _SpecSoftness ("Specular Edge Softness", Range(0.005, 0.3)) = 0.25

        [Header(Outline)]
        [ToggleUI] _OutlineEnabled ("Outline", Float) = 1
        [HideInInspector] _GrottoAir ("Cavern fog", Float) = 0
        [HideInInspector] _LanternBand ("Lantern glass", Vector) = (0,0,0,0)
        _OutlineColor ("Outline Color", Color) = (0.02, 0.02, 0.03, 1)
        _OutlineWidth ("Outline Width (meters)", Range(0, 0.06)) = 0.015

        [Header(Rim (off by default))]
        _RimColor ("Rim Color", Color) = (1.0, 0.93, 0.80, 1)
        _RimAmount ("Rim Amount", Range(0, 1)) = 0.0
        _RimThreshold ("Rim Threshold", Range(0, 1)) = 0.72

        // Emission is OFF by default (_EmissionColor black), so every existing material
        // is untouched. Property NAMES match URP/Lit deliberately — a material can be
        // switched from URP/Lit to this shader and keeps its authored emission.
        // _EmissionMap defaults to WHITE, not black, for the same reason: URP/Lit treats
        // colour-only emission (no map) as emitting everywhere, and a black default would
        // silently kill emission on any material that never assigned a map.
        [Header(Emission (off by default))]
        [HDR] _EmissionColor ("Emission Color (black = off)", Color) = (0, 0, 0, 1)
        _EmissionMap ("Emission Mask", 2D) = "white" {}

        // Per-instance temporal flicker on the emission. 0 = off, and off costs one
        // uniform branch in the vertex stage.
        [Header(Emission Flicker)]
        _FlickerAmount ("Flicker Amount", Range(0, 1)) = 0.0
        _FlickerSpeed ("Flicker Speed", Float) = 1.5
        _FlickerCellSize ("Flicker Cell Size (0 = whole mesh)", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        TEXTURE2D(_FinishMap);
        SAMPLER(sampler_FinishMap);
        TEXTURE2D(_MaskMap);
        TEXTURE2D(_BumpMap);
        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_BaseMap);
        float4 _DungeonFireReturn;

        #include "Assets/Shaders/GrottoAir.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _CaveAxis;
            float _CaveStart;
            float4 _BaseMap_ST;
            float4 _FinishAxes;
            float4 _BladeBlood;
            float4 _EdgeMagic;
            float4 _Affliction;
            float4 _GelLoot;
            float4 _GelTint;
            float4 _BasinFlow;
            float4 _BladeSection;
            float4 _FinishGrade;
            float _FinishScatter;
            half4  _BaseColor;
            half   _BumpScale;
            half   _Bands;
            half   _BandSoftness;
            half   _ShadowSoftness;
            half4  _ShadowTint;
            half4  _SpecColor;
            half   _SpecPower;
            half   _SpecSoftness;
            half4  _OutlineColor;
            half   _GrottoAir;
            float4 _LanternBand;
            half   _OutlineWidth;
            half   _OutlineEnabled;
            half4  _RimColor;
            half   _RimAmount;
            half   _RimThreshold;
            half4  _EmissionColor;
            half   _FlickerAmount;
            half   _FlickerSpeed;
            float  _FlickerCellSize;
        CBUFFER_END

        // ---------------- Emission flicker ----------------
        // A candle placed by the kit is usually PropTier.StaticDecor: mesh instanced, NO
        // GameObject, therefore no Light and no TorchFlicker to animate it — and a
        // MaterialPropertyBlock cannot reach the instanced path at all. So for those
        // pieces the shader is the ONLY place a flicker can live.
        //
        // The phase comes from the instance's WORLD ORIGIN, hashed. That is what makes
        // each candle burn independently instead of a whole room pulsing in lockstep, and
        // it survives batching because it is DERIVED rather than supplied — there is no
        // per-instance channel to put a value in. Requires UNITY_SETUP_INSTANCE_ID to have
        // run, which is why this is called from Vert and not from the struct initialiser.
        float ToonHash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        // THREE SINES AT INCOMMENSURATE RATIOS, the same fBm-style layering NpcFace uses
        // for jaw and brow and TextureEmission uses for stained glass. A single sine reads
        // as a mechanical pulse within seconds. The phase offset is scaled PER OCTAVE
        // (h, 2.3h, 4.7h) rather than shared — with one offset every candle shows the
        // IDENTICAL waveform merely time-shifted, obvious the moment two are on screen.
        // Weights sum to 1 so the result stays in [-1,1] and _FlickerAmount keeps meaning
        // "peak deviation".
        // `positionOS` and `vertexColor` differentiate elements WITHIN one mesh — a
        // candelabra whose flames are all part of a single instance, where the instance
        // origin is identical for every flame and they would otherwise pulse in unison.
        //
        // TWO SOURCES, because neither alone is both precise and free:
        //
        //  - VERTEX COLOUR (red channel) is the exact one. Author each flame a distinct
        //    value in Blender and every vertex of that flame agrees, whatever its shape or
        //    spacing. A mesh with no vertex colours reads as white, i.e. a constant, so
        //    this term costs nothing and changes nothing until it is authored.
        //
        //  - QUANTIZED OBJECT POSITION is the zero-authoring approximation. Raw positionOS
        //    cannot be used: it varies per VERTEX, so each vertex of one flame would pick
        //    its own phase and the flame would shear rather than pulse. Flooring to a cell
        //    collapses a whole flame onto one value. Set _FlickerCellSize LARGER than a
        //    single flame and SMALLER than the gap between flames; a flame straddling a
        //    cell boundary is the failure mode, and it looks like a torn flame.
        //    0 disables it and the whole mesh flickers as one, which is the old behaviour.
        half EmissionFlicker(float3 positionOS, half4 vertexColor)
        {
            if (_FlickerAmount <= 0.0001h) return 1.0h;   // uniform branch — free when off

            float3 originWS = TransformObjectToWorld(float3(0, 0, 0));
            float2 id = originWS.xz;
            if (_FlickerCellSize > 0.0001f)
            {
                float3 cell = floor(positionOS / _FlickerCellSize);
                id += cell.xz * 7.13f + cell.y * 3.71f;
            }
            id += vertexColor.r * 137.0h;
            float h = ToonHash21(id);
            float t = _Time.y * _FlickerSpeed;
            float phase = h * 6.2831853;
            float wave = sin(t        + phase      ) * 0.60
                       + sin(t * 1.7  + phase * 2.3) * 0.30
                       + sin(t * 3.1  + phase * 4.7) * 0.10;
            return 1.0h + wave * _FlickerAmount;
        }
        ENDHLSL

        // ---------------- Lit pass ----------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend One [_GelDst], One Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ _STONE_FINISH _AGED_STONE _BLADE_BLOOD _CREATURE_EYES _TUNNEL_COAT _SLIME_GEL _FOUNTAIN_STONE
            #if defined(_AGED_STONE) || defined(_STONE_FINISH)
            #include "WeatherStone.hlsl"
            #endif
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            // Forward+ / clustered lighting (keyword name varies by URP version)
            #pragma multi_compile_fragment _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                // Per-element flicker id (see EmissionFlicker). A mesh without vertex
                // colours supplies white, so declaring this is free and inert.
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD4; // xyz = tangent, w = bitangent sign
                float3 positionWS : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                // Constant across the piece (it is per-INSTANCE, not per-vertex), so it is
                // resolved once in the vertex stage rather than three sines per pixel.
                half   emissionFlicker : TEXCOORD5;
                #if defined(_TUNNEL_COAT)
                half3 coat : TEXCOORD8;
                #endif
                #if defined(_STONE_FINISH)
                float2 finishUV : TEXCOORD6;
                #elif defined(_BLADE_BLOOD)
                float2 blade : TEXCOORD6;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            half Ramp(half x)
            {
                x = saturate(x);
                half q = x * _Bands;
                half f = floor(q);
                half r = q - f;
                half soft = max(_BandSoftness, 0.01);
                half edge = smoothstep(1.0 - soft, 1.0, r);
                return saturate((f + edge) / _Bands);
            }

            void ShadeLight(Light light, half3 normalWS, half3 viewDir,
                            half smoothness, half3 specTint,
                            inout half3 diffuse, inout half3 specular)
            {
                half ndl = saturate(dot(normalWS, light.direction));
                half banded = Ramp(ndl * light.distanceAttenuation);

                // THE SHADER, NOT THE URP SETTING, IS WHAT DECIDES HOW SOFT A CAST SHADOW LOOKS
                // HERE. URP's "Soft Shadows" widens the PCF filter, which arrives as
                // shadowAttenuation varying smoothly across the penumbra — and this remap is
                // what decides how much of that gradient survives. The old hardcoded
                // smoothstep(0.25, 0.45) crushed it through a 0.2-wide window, so extra filter
                // taps were computed and then thrown away: raising Soft Shadow Quality from High
                // to Low measured a 3% frametime difference and NO visible change, which is the
                // signature of paying for something the shader discards.
                //
                // NOTE URP HAS NO SOURCE RADIUS AND NO CONTACT HARDENING (the Unreal mental
                // model does not port): the penumbra is a fixed width in shadowmap TEXELS, so it
                // widens with lower shadowmap resolution, not with distance from the caster.
                //
                // shadowMid is where "in shadow" sits. Below it the surface is dark, above it
                // lit, and the softness slider opens a symmetric window around it. Worth exposing
                // too if a shadow ever reads as too heavy or too weak rather than too hard.
                // NOT named with a leading underscore: that prefix means "material property" by
                // convention across this project's shaders, and a local that looks like a uniform
                // is exactly the kind of thing that gets searched for in the inspector.
                half shadowMid = 0.35h;
                // Half-width, so 0.2 gives exactly the old 0.25..0.45 and existing materials are
                // bit-identical until the slider is touched. Floored, because a zero-width
                // smoothstep is a divide by zero rather than the hard edge you would expect.
                half w = max(_ShadowSoftness * 0.5h, 1e-4h);
                half shadowStep = smoothstep(shadowMid - w, shadowMid + w, light.shadowAttenuation);
                half lit = banded * shadowStep;
                diffuse += light.color * lit;

                // Toon glint: banded Blinn-Phong, only where the light lands.
                // Per-pixel smoothness (from the mask) tightens the highlight
                // and gates its strength — rough pixels go fully matte.
                half power = lerp(8.0h, _SpecPower, smoothness);
                half3 h = SafeNormalize(light.direction + viewDir);
                half spec = pow(saturate(dot(normalWS, h)), power);
                half glint = smoothstep(0.5 - _SpecSoftness, 0.5 + _SpecSoftness, spec);
                specular += light.color * specTint * (glint * lit * smoothness);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                // After UNITY_SETUP_INSTANCE_ID — it reads unity_ObjectToWorld.
                o.emissionFlicker = EmissionFlicker(input.positionOS.xyz, input.color);
                #if defined(_TUNNEL_COAT)
                o.coat = input.color.rgb;
                #endif
                #if defined(_STONE_FINISH)
                // FBX local XY on the flags, YZ on masonry. Both LODs use the same pivot.
                float3 p = input.positionOS.xyz * _FinishAxes.xyz;
                float2 uv = _FinishAxes.x == 0 ? p.yz : p.xy;
                // Stable per instance. Shrink towards a point inside the tile so
                // clamped, transparent borders always stay inside the stone.
                float3 origin = GetObjectToWorldMatrix()._m03_m13_m23;
                float3 pick = frac(origin.yzx * 0.38197 + origin.zxy * 0.75488 + origin.xyz * 0.193);
                float shrink = _FinishScatter * (0.24 + 0.76 * pick.z);
                if (_FinishScatter > 0 && pick.x < 0.5) uv.x = -uv.x;
                o.finishUV = uv * (1.0 + shrink) + (pick.xy - 0.5) * shrink + 0.5;
                #elif defined(_BLADE_BLOOD)
                // Sword.fbx runs down -Z from the guard to the point. Project
                // through both faces so stains meet around the cutting edges.
                o.blade = float2(input.positionOS.y / _BladeSection.x, (-input.positionOS.z - _BladeSection.y) / _BladeSection.z);
                #endif
                return o;
            }

            float BladeHash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h,h.yzx + 33.33);
                return frac((h.x + h.y)*h.z);
            }

            float BladeNoise(float2 p)
            {
                float2 i = floor(p), f = smoothstep(0,1,frac(p));
                return lerp(lerp(BladeHash(i),BladeHash(i+float2(1,0)),f.x),
                            lerp(BladeHash(i+float2(0,1)),BladeHash(i+1),f.x),f.y);
            }

            #if defined(_BLADE_BLOOD)
            half BloodFilm(float2 p)
            {
                if (p.y <= 0 || !any(_BladeBlood.xyz)) return 0;
                float2 xy = p * float2(1,19);
                float grain = BladeNoise(xy * float2(16,1.8));
                float pool = BladeNoise(xy * float2(3,.7));
                float edge = lerp(_BladeBlood.x,_BladeBlood.y,smoothstep(-.8,.8,p.x));
                float load = max(.8*sqrt(edge) + .21*abs(p.x), sqrt(_BladeBlood.z) + 1.85*(p.y-.87));
                float limit = 1.04 - .61*p.y + .57*(pool-.5) + .36*(grain-.5);
                float film = smoothstep(-.052,.052,load-limit);
                // Small flecks beyond the leading edge of the smear.
                float2 cell = xy*4.7;
                float radius = BladeHash(floor(cell))*.48 - .18;
                float bead = 1-smoothstep(radius-.08,radius+.08,length(frac(cell)-.5));
                film = max(film,bead*smoothstep(-.42,-.08,load-limit));
                return film * smoothstep(0,.07,p.y) * smoothstep(0,.24,edge+_BladeBlood.z)
                    * (.69 + .31*grain);
            }
            #endif

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = paint.rgb * _BaseColor.rgb;
                #if defined(_SLIME_GEL)
                // Preserve painted shading, bubbles and dark eye sockets across hues.
                half3 imbued = dot(paint.rgb,half3(.28,.65,.07))*_GelTint.rgb;
                albedo = lerp(albedo,imbued,_GelTint.a);
                #endif
                #if defined(_TUNNEL_COAT)
                // Grime follows the rigged coat and thickens toward paws and belly.
                half value = dot(albedo,half3(.24,.66,.10));
                albedo = lerp(albedo, value*half3(1.05,.91,.78),.31)*input.coat;
                #endif
                #if defined(_CREATURE_EYES)
                // The iris mask travels with the eye. NpcFace drives dilation
                // and the wounded tint independently for each goblin.
                float radius = length(input.uv * 2 - 1);
                float edge = max(fwidth(radius) * .62, .009);
                float dilation = .155 + .48 * _RimThreshold;
                half pupil = 1 - smoothstep(dilation-edge, dilation+edge, radius);
                half red = saturate(_BaseColor.r - _BaseColor.g);
                half3 white = paint.rgb * (.45h + _RimColor.rgb) * (.58h + _RimAmount);
                half grain = saturate(paint.r * .64h + paint.g * .72h);
                half3 iris = lerp(paint.rgb, half3(.85h,.035h,.009h) * grain, red);
                albedo = lerp(lerp(white, iris, paint.a), half3(.006h,.003h,.002h), pupil);
                #endif
                #if defined(_STONE_FINISH)
                half4 finish = SAMPLE_TEXTURE2D(_FinishMap, sampler_FinishMap, input.finishUV);
                finish *= _FinishGrade;
                // Keep the baked crevices and the original stone grain under the paint.
                albedo = lerp(albedo, finish.rgb * saturate(0.18h + 3.2h * albedo), finish.a);
                #endif
                // Per-pixel normal: tangent-space map applied over the
                // geometric normal. Flat default map = geometric normal.
                half3 normalTS = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv), _BumpScale);
                half3 bitangentWS = input.tangentWS.w
                    * cross(normalize(input.normalWS), normalize(input.tangentWS.xyz));
                half3 normalWS = normalize(TransformTangentToWorld(normalTS,
                    half3x3(normalize(input.tangentWS.xyz), bitangentWS, normalize(input.normalWS))));
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));

                // Packed mask: G = roughness, B = metallic. Black default
                // (no mask assigned) = smoothness 1, metal 0 -> uniform glint,
                // same as before the mask existed.
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, input.uv);
                half smoothness = 1.0h - mask.g;
                half metal = mask.b;
                #if defined(_BLADE_BLOOD)
                half film = BloodFilm(input.blade);
                half3 stain = lerp(half3(.082,.007,.003),half3(.28,.004,.002),_BladeBlood.w);
                albedo = lerp(albedo,stain * (.58h + .82h * albedo.r),film);
                smoothness = lerp(smoothness, .25h + .66h*_BladeBlood.w,film);
                metal *= 1-film;
                #endif
                // Metals glint in their own color (gold glints gold) and a
                // touch stronger; dielectrics use the material's spec color.
                half3 specTint = lerp(_SpecColor.rgb, albedo, metal) * (1.0h + metal);
                #if defined(_FOUNTAIN_STONE)
                // Match the imported fountain's axes and water level. Mineral
                // traces remain when a spring dries up, specular wetness does not.
                float3 raw=TransformWorldToObject(input.positionWS)*200;
                float3 basin=float3(-raw.y,raw.z,-raw.x);
                float grit=sin(41*basin.x+sin(18*basin.z))+sin(98*basin.x+basin.y*5);
                float course=basin.y-.509+grit*.011;
                float lip=1-smoothstep(.018,.123,abs(course));
                float run=(1-smoothstep(.04,.185,abs(basin.x)+grit*.024))*
                    (1-smoothstep(.97,1.04,basin.y))*(1-smoothstep(.5,.61,basin.z));
                float wet=saturate(lip+run+(.64-smoothstep(-.14,.052,course))*.66)*saturate(_BasinFlow.x*2);
                float salt=1-smoothstep(.002,.022,abs(course-.02));
                albedo=lerp(albedo,albedo*half3(.5,.63,.62),wet);
                albedo+=salt*half3(.045,.039,.023);
                albedo*=1-_BasinFlow.z*lip*half3(.43,.23,.49);
                smoothness=lerp(smoothness,.9,wet);
                specTint+=wet*half3(.29,.37,.37);
                #endif
                #if defined(_AGED_STONE) || defined(_STONE_FINISH)
                WeatherStone(input.positionWS,normalize(input.normalWS),normalTS,normalWS,albedo,smoothness,specTint);
                #endif
                #if defined(_BLADE_BLOOD)
                specTint *= 1-film*(.92h-.32h*_BladeBlood.w);
                #endif

                half3 diffuse = _ShadowTint.rgb * (0.5h + 0.5h * SampleSH(normalWS));
                half3 specular = 0;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                ShadeLight(mainLight, normalWS, viewDir, smoothness, specTint, diffuse, specular);

                // Portable additional-light loop: LIGHT_LOOP_BEGIN iterates the
                // per-object list in Forward and the screen-space clusters in
                // Forward+ (which is what removes the per-object light cap that
                // starves a giant instanced batch). The macros read `inputData`
                // by name, so it must exist with these fields.
                #if defined(_ADDITIONAL_LIGHTS) || defined(_FORWARD_PLUS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDir;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    ShadeLight(light, normalWS, viewDir, smoothness, specTint, diffuse, specular);
                LIGHT_LOOP_END
                #endif

                // Local, low-frequency light returned from a surface near the torch.
                // Keep it diffuse, so this cannot produce a second flame highlight.
                float3 toward = _DungeonFireReturn.xyz - input.positionWS;
                float r2 = dot(toward,toward);
                half reach = saturate(1-r2*.094h);
                half facing = saturate(.42h+.58h*dot(normalWS,toward)*rsqrt(r2+.16));
                diffuse += half3(1,.46,.185)*(_DungeonFireReturn.w*reach*reach*facing);
                half3 color = albedo * diffuse + specular;

                #if defined(_CREATURE_EYES)
                color += red * paint.a * half3(.68h,.01h,.002h) * grain * (1-.94h*pupil);
                #else
                if (_RimAmount > 0.001h)
                {
                    half rimDot = 1.0h - saturate(dot(viewDir, normalWS));
                    half rim = smoothstep(_RimThreshold - 0.04h, _RimThreshold + 0.04h, rimDot);
                    color += _RimColor.rgb * (rim * _RimAmount);
                }
                #endif

                #if defined(_BLADE_BLOOD)
                if (_EdgeMagic.a>0 && input.blade.y>0)
                {
                    float2 p=input.blade;
                    float flow=BladeNoise(p*float2(4,12)-float2(0,_Time.y*2.5));
                    float rim=pow(saturate(1-dot(normalWS,viewDir)),3);
                    float edgeBand=smoothstep(.58,.87,abs(p.x)+.26*(flow-.5));
                    float heat=.055+rim*.48+.63*edgeBand+.43*smoothstep(.68,.82,flow);
                    color+=_EdgeMagic.rgb*(_EdgeMagic.a*heat*smoothstep(.07,.36,p.y)*(1-.68*film));
                }
                #endif

                // Texture-space crystals and scorch patterns stay on moving skin.
                UNITY_BRANCH
                if(any(_Affliction>0))
                {
                    float2 tile=input.uv*56;
                    half grain=BladeNoise(tile)*.68+BladeNoise(tile*3.9)*.32;
                    half rim=pow(saturate(1-dot(normalWS,viewDir)),2);
                    half ice=_Affliction.y*saturate(.28+grain+rim);
                    half crust=smoothstep(.42,.69,grain);
                    color=lerp(color, color*.55+half3(.08,.29,.45)*(.4+crust)
                        +half3(.28,.78,1)*rim*(.5+crust),ice);
                    half coal=smoothstep(.47,.77,grain+.09*sin(_Time.y*13+tile.y));
                    color+=half3(1.65,.18,.009)*_Affliction.x*(coal+rim*.27);
                    color+=half3(.48,.16,1.3)*_Affliction.z*rim*(.43+.27*sin(_Time.y*31));
                    color+=half3(.12,.63,.055)*_Affliction.w*(.45*rim+crust);
                }
                // EMISSION LAST, before fog. It is unaffected by the light bands on purpose
                // — a candle flame is a source, not a lit surface, so banding it would make
                // it darken in shadow. Fogged with everything else so a glowing piece still
                // recedes with distance rather than reading as a decal (the mistake
                // TextureEmission shipped with).
                // Uniform per draw. Runtime tints and property blocks can enable emission
                // without a keyword or a separate shader variant.
                UNITY_BRANCH
                if (any(_EmissionColor.rgb != 0.0h))
                {
                    #if defined(_SLIME_GEL)
                    half rimLight = pow(1-saturate(dot(normalWS,viewDir)),2);
                    color += lerp(paint.rgb*_EmissionColor.rgb,imbued*(.36h+.42h*rimLight),_GelTint.a);
                    #else
                    color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, input.uv).rgb
                             * _EmissionColor.rgb * input.emissionFlicker;
                    #endif
                }

                color = MixFog(color, input.fogFactor);
                UNITY_BRANCH if (_GrottoAir > 0)
                {
                    if (_GrottoAir > 1.5h)
                    {
                        float h = (TransformWorldToObject(input.positionWS).z-_LanternBand.x)*_LanternBand.y;
                        half pane = 1-smoothstep(.095,.17,abs(h-.34));
                        color += half3(4,1.46h,.22h)*pane*smoothstep(.01h,.1h,paint.r)*(.94h+.06h*sin(6*_Time.y));
                    }
                    color = GrottoMist(color,input.positionWS,_CaveAxis,_CaveStart);
                }
                #if defined(_SLIME_GEL)
                // Project a soft pocket around the actual bottle. Preserve surface
                // glints and ink, and keep the rim dense away from the pickup.
                float3 toItem = _GelLoot.xyz - input.positionWS;
                float along = -dot(toItem,viewDir);
                float3 radial = toItem + along*viewDir;
                half pocket = _GelLoot.w * (1-smoothstep(.008,.042,dot(radial,radial)))
                    * smoothstep(0,.09,along) * (1-smoothstep(.62,.95,along));
                half window = smoothstep(.12, .83, saturate(dot(viewDir,normalize(input.normalWS))));
                half transmission = lerp(.23h*window,.74h,pocket);
                return half4(lerp(color, specular, transmission), 1-transmission);
                #else
                return half4(color, 1);
                #endif
            }
            ENDHLSL
        }

        // ---------------- Inverted-hull outline ----------------
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float  fogFactor  : TEXCOORD0;
            };

            Varyings OutlineVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);

                // OFF COLLAPSES THE HULL TO A POINT — it does NOT draw it at width zero, and the
                // difference is the whole reason this toggle exists. A zero-width hull is not
                // "no outline": it is a shell exactly COINCIDENT with the mesh, and with
                // Cull Front + ZWrite On the two surfaces z-fight, so the outline colour wins a
                // speckle of fragments across the entire surface. That reads as the mesh
                // changing colour rather than as an outline, and it is worst on thin,
                // doubly-curved geometry — chain links, wire, foliage — where nearly every
                // fragment is close to the silhouette. Setting the width to 0 was therefore the
                // WORST case, not the off switch it looks like, which is why it gets folded in
                // here as well.
                //
                // Collapsing all three vertices onto one clip-space point makes a zero-area
                // triangle, which rasterizes nothing at all.
                //
                // A UNIFORM BRANCH, DELIBERATELY NOT A shader_feature. The condition is constant
                // across every fragment of a draw, so it costs essentially nothing — while a
                // keyword would add a variant, and this project preloads its variant collections
                // by GUID and has already lost multiple sessions to variants arriving late (§5's
                // invisible NPCs). The emission feature was added under the same constraint and
                // for the same reason.
                if (_OutlineEnabled < 0.5h || _OutlineWidth <= 0)
                {
                    o.positionCS = float4(0, 0, 0, 1);
                    o.fogFactor = 0;
                    return o;
                }

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                positionWS += normalWS * _OutlineWidth;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 OutlineFrag(Varyings input) : SV_Target
            {
                half3 color = MixFog(_OutlineColor.rgb, input.fogFactor);
                if (_GrottoAir > 0)
                    color = GrottoMist(color,ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(input.positionCS),input.positionCS.z,UNITY_MATRIX_I_VP),_CaveAxis,_CaveStart);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // ---------------- Shadow casting ----------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(
                    ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 ShadowFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------- Depth prepass ----------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 DepthFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // DepthNormals — REQUIRED, and its absence is invisible until something
        // reads the depth texture.
        //
        // URP does not always build _CameraDepthTexture from the DepthOnly pass. With
        // SSAO enabled and its Source set to DepthNormals (and AfterOpaque off), the
        // renderer runs a DEPTH-NORMALS PREPASS instead, drawing only shaders that have
        // THIS pass — and populates the depth texture from it. A shader with a perfect
        // DepthOnly pass and no DepthNormals pass therefore vanishes from the depth
        // texture entirely.
        //
        // Nothing complains. The surfaces still render, still cast shadows, still look
        // correct. What silently stops working is everything DOWNSTREAM of scene depth:
        // ToonWater's foam and shallow/deep blend found nothing behind them, and SSAO was
        // not being applied to a single toon-shaded surface in the dungeon — which is to
        // say, to almost the whole game.
        //
        // Diagnosed by a controlled test worth copying: two identical cubes with vertical
        // sides intersecting the water, one ToonLit and one URP/Lit. Same geometry, same
        // intersection; only the URP/Lit one produced foam. Holding the geometry constant
        // is what ruled out an earlier (wrong) explanation about surface slope.
        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            // Instancing, for the same reason every other pass here declares it: the kit
            // draws through Graphics.RenderMeshInstanced, and a pass without it collapses
            // every instance onto one transform — silently (§5).
            #pragma multi_compile_instancing

            struct AttributesDN
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDN
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            VaryingsDN DepthNormalsVert(AttributesDN input)
            {
                VaryingsDN o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DepthNormalsFrag(VaryingsDN input) : SV_Target
            {
                // Geometric normal, not the normal MAP. SSAO and the water read this for
                // occlusion and surface orientation, where per-vertex is plenty; feeding
                // the bump map in would also make the crawling-band tradeoff (§6) show up
                // in ambient occlusion, which is not a trade worth making here.
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
