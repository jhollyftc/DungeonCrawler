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
        [Toggle(_AGED_BRASS)] _AgedBrass ("Weathered speaking brass", Float) = 0
        [NoScaleOffset] _StoneGrain ("Stone grain and deposits", 2D) = "gray" {}
        [Toggle(_BLADE_BLOOD)] _UseBladeBlood ("Sword coating", Float) = 0
        [Toggle(_TUNNEL_COAT)] _TunnelCoat ("Tunnel coat", Float) = 0
        [Toggle(_CREATURE_EYES)] _UseCreatureEyes ("Textured creature eyes", Float) = 0
        _IrisTint ("Resting iris tint", Color) = (1,1,1,0)
        [HideInInspector] _BierWood ("Bier wood darkening", Range(0,1)) = 0
        [HideInInspector] _HabitDye ("Chapel wool", Color) = (1,1,1,0)
        [HideInInspector] _KoboldSkinTint ("Kobold scales", Color) = (1,1,1,0)
        [HideInInspector] _BoneTint ("Bone age", Color) = (1,1,1,0)
        [HideInInspector] _KitTint ("Skeleton equipment", Color) = (1,1,1,0)
        [HideInInspector] _GoblinSkinTint ("Goblin skin tint", Color) = (1,1,1,0)
        _IrisGlow ("Red iris glow", Range(0,16)) = 0
        [Toggle(_SPIDER_EYES)] _UseSpiderEyes ("Stone spider eyes", Float) = 0
        _SpiderGlint ("Living eye reflection", Range(0,1)) = 0
        [HideInInspector] _BladeBlood ("Edges, point, freshness", Vector) = (0,0,0,0)
        [HideInInspector] _Fittings ("Furniture tint and restoration", Vector) = (1,1,1,0)
        [HideInInspector] _EdgeMagic ("Enchantment", Vector) = (0,0,0,0)
        [HideInInspector] _Wear ("Creature condition", Vector) = (0,0,0,0)
        [HideInInspector] _CrustU ("Shell U", Vector) = (0,0,0,0)
        [HideInInspector] _CrustV ("Shell V", Vector) = (0,0,0,0)
        [HideInInspector] _ScarA ("First wound", Vector) = (0,0,0,0)
        [HideInInspector] _ScarB ("Second wound", Vector) = (0,0,0,0)
        [HideInInspector] _ScarC ("Third wound", Vector) = (0,0,0,0)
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
            float4 _Fittings;
            float4 _EdgeMagic;
            float4 _Affliction;
            float4 _Wear, _ScarA, _ScarB, _ScarC, _CrustU, _CrustV;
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
            half4  _IrisTint;
            half   _BierWood;
        half4  _HabitDye;
            half4  _GoblinSkinTint, _KoboldSkinTint, _BoneTint, _KitTint;
            half   _IrisGlow;
            half   _SpiderGlint;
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
            #pragma shader_feature_local _ _STONE_FINISH _AGED_STONE _BLADE_BLOOD _CREATURE_EYES _SPIDER_EYES _TUNNEL_COAT _SLIME_GEL _FOUNTAIN_STONE _AGED_BRASS
            #if defined(_AGED_STONE) || defined(_STONE_FINISH)
            #include "WeatherStone.hlsl"
            #elif defined(_AGED_BRASS)
            TEXTURE2D(_StoneGrain);
            SAMPLER(sampler_StoneGrain);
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
                #if defined(_BLADE_BLOOD)
                float2 bladeUV    : TEXCOORD1;
                #elif defined(_AGED_BRASS)
                float2 patinaUV   : TEXCOORD1;
                #endif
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
                half2  skinMask : TEXCOORD9;
                #if defined(_TUNNEL_COAT)
                half3 coat : TEXCOORD8;
                #endif
                #if defined(_STONE_FINISH)
                float2 finishUV : TEXCOORD6;
                #elif defined(_AGED_BRASS)
                float3 patina : TEXCOORD6;
                #elif defined(_BLADE_BLOOD)
                float2 blade : TEXCOORD6;
                half4 metalwork : TEXCOORD7;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            #include "DungeonLighting.hlsl"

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
                o.skinMask = input.color.rg;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                // After UNITY_SETUP_INSTANCE_ID — it reads unity_ObjectToWorld.
                o.emissionFlicker = EmissionFlicker(input.positionOS.xyz, input.color);
                #if defined(_TUNNEL_COAT)
                o.coat = input.color.rgb;
                #elif defined(_AGED_BRASS)
                o.patina = float3(input.patinaUV, input.color.r);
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
                if (_BladeSection.w == 1) o.blade.x = input.bladeUV.x;
                // The repaired parts carry Blender's painted metal colours.
                // Pack UV2 in the undeformed pose so stains follow articulated links.
                o.metalwork = 0;
                if (_BladeSection.w == 1.25)
                {
                    o.metalwork = input.color;
                    o.blade = (input.bladeUV - float2(0,_BladeSection.y)) / _BladeSection.xz;
                }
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

            #include "CreatureWear.hlsl"
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = paint.rgb * _BaseColor.rgb;
                UNITY_BRANCH if (_BierWood > 0)
                {
                    // Darken the reddish timber while leaving the ivory shroud on the same atlas alone.
                    half timber = smoothstep(.30h,.55h,1-paint.g/max(.002h,paint.r));
                    albedo *= 1 - timber*_BierWood;
                }
                UNITY_BRANCH if (_HabitDye.a > 0)
                {
                    // Madder cloth has more red AND blue than green. Ivory and
                    // bronze on the same atlas have green above blue.
                    half red = max(paint.r, .002h);
                    half wool = smoothstep(.06h,.26h,(red-paint.g)/red)
                              * smoothstep(-.14h,.035h,(paint.b-paint.g)/red);
                    albedo = lerp(albedo, red * _HabitDye.rgb, wool);
                }
                UNITY_BRANCH if (_KoboldSkinTint.a > 0)
                {
                    // The scales are lighter and pinker than the ochre straps.
                    // Reject dark hides and neutral teeth before lighting.
                    half coverage = smoothstep(.045h,.122h,paint.r)
                                  * smoothstep(.50h,.79h,paint.b/max(.003h,paint.g))
                                  * smoothstep(.08h,.24h,1-paint.b/max(.003h,paint.r));
                    albedo *= lerp(1.0h,_KoboldSkinTint.rgb,coverage);
                }
                UNITY_BRANCH if (_BoneTint.a > 0)
                {
                    // Pale warm ivory shares an atlas with dark iron and vestments.
                    half ivory = smoothstep(.075h,.27h,paint.g) * smoothstep(.0h,.14h,paint.r-paint.b);
                    albedo *= lerp(_KitTint.rgb,_BoneTint.rgb,ivory);
                }
                UNITY_BRANCH if (_GoblinSkinTint.a > 0)
                {
                    // Select the olive pigment in the unlit atlas. The shared leather
                    // is warmer, while the hardware and ivory are less saturated.
                    half span = max(paint.r - paint.b, .001h);
                    half olive = smoothstep(.68h, .79h, (paint.g - paint.b) / span);
                    half chroma = smoothstep(.41h, .58h, span / max(paint.r, .004h));
                    half coverage = max(input.skinMask.g, input.skinMask.r * olive * chroma);
                    albedo *= lerp(1.0h, _GoblinSkinTint.rgb, coverage);
                }
                #if defined(_BLADE_BLOOD)
                // Workmanship tints warm fittings. Quenching the oath blade
                // removes its oxide, exposing the original Tripo paint.
                albedo = lerp(albedo,input.metalwork.rgb,input.metalwork.a);
                if (_BladeSection.w > 0)
                    albedo *= lerp(1, _Fittings.rgb, smoothstep(.075,.25,albedo.r-albedo.b));
                float oxide = 0;
                UNITY_BRANCH if (_BladeSection.w > 1.5 && _Fittings.w < 1)
                {
                    float2 st = input.blade * float2(2.8,31);
                    float chips = BladeNoise(st * 4.8);
                    float grain = BladeNoise(st * float2(12,.68));
                    float mottling = BladeNoise(st + chips * .55);
                    oxide = smoothstep(-.035,.035,input.blade.y)*(1-_Fittings.w);
                    float scale = smoothstep(.29,.71,.62*mottling+.28*chips+.10*grain);
                    half3 rust = lerp(half3(.044,.024,.018),half3(.32,.099,.026),scale);
                    albedo = lerp(albedo,rust*(.52+.48*chips+.55*albedo.r),oxide*.95);
                }
                #endif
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
                // and expression tint independently for each goblin.
                float radius = length(input.uv * 2 - 1);
                float edge = max(fwidth(radius) * .62, .009);
                float dilation = .155 + .48 * _RimThreshold;
                half pupil = 1 - smoothstep(dilation-edge, dilation+edge, radius);
                half red = saturate(_BaseColor.r - _BaseColor.g);
                half3 white = paint.rgb * (.45h + _RimColor.rgb) * (.58h + _RimAmount);
                half grain = saturate(paint.r * .64h + paint.g * .72h);
                half3 resting = lerp(paint.rgb, grain * _IrisTint.rgb, .78h * _IrisTint.a);
                half3 iris = lerp(resting, half3(.85h,.035h,.009h) * grain, red);
                albedo = lerp(lerp(white, iris, paint.a), half3(.006h,.003h,.002h), pupil);
                #endif
                #if defined(_STONE_FINISH)
                half4 finish = SAMPLE_TEXTURE2D(_FinishMap, sampler_FinishMap, input.finishUV);
                finish *= _FinishGrade;
                // Keep the baked crevices and the original stone grain under the paint.
                albedo = lerp(albedo, finish.rgb * saturate(0.18h + 3.2h * albedo), finish.a);
                #endif
                #if !defined(_CREATURE_EYES)
                UNITY_BRANCH if(_Wear.y>0)ApplyWear(input.positionWS,input.uv,albedo);
                #endif
                // Per-pixel normal: tangent-space map applied over the
                // geometric normal. Flat default map = geometric normal.
                half3 normalTS = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv), _BumpScale);
                #if defined(_BLADE_BLOOD)
                normalTS = lerp(normalTS,half3(0,0,1),input.metalwork.a);
                #endif
                // A collapsed triangle or missing tangent must not send NaNs
                // into the HDR buffer, where bloom spreads them across the frame.
                half3 geometricWS = SafeNormalize(input.normalWS);
                half3 tangentWS = SafeNormalize(input.tangentWS.xyz);
                half3 bitangentWS = input.tangentWS.w * cross(geometricWS, tangentWS);
                half3 normalWS = SafeNormalize(TransformTangentToWorld(normalTS,
                    half3x3(tangentWS, bitangentWS, geometricWS)));
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));

                // Packed mask: G = roughness, B = metallic. Black default
                // (no mask assigned) = smoothness 1, metal 0 -> uniform glint,
                // same as before the mask existed.
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, input.uv);
                half smoothness = 1.0h - mask.g;
                half metal = mask.b;
                #if defined(_AGED_BRASS)
                // Both castings share a metre-scale pattern. The grain stays on
                // the swinging cover. Deposits collect in the artist-marked seams.
                float2 uv = input.patina.xy;
                half3 tarnish = SAMPLE_TEXTURE2D(_StoneGrain,sampler_StoneGrain,uv*.84).rgb;
                half3 pits = SAMPLE_TEXTURE2D(_StoneGrain,sampler_StoneGrain,uv.yx*3.3).rgb;
                half grain = dot(tarnish,half3(.45,.35,.2))*.63 + pits.r*.37;
                half deposit = smoothstep(.565,.73,grain + input.patina.z*.21 + (pits.g-.5)*.16);
                half lightness = dot(albedo,half3(.28,.61,.11));
                half3 bronze = lerp(albedo, lightness*half3(1.25,.95,.67),.38);
                bronze *= clamp(.94+(grain-.5)*1.65+(pits.b-.5)*.42,.48,1.27);
                half3 patina = half3(.28,.75,.64)*(.03+lightness*.78)*(.7+pits.g*.54);
                albedo = lerp(bronze,patina,deposit*.88);
                smoothness *= .68-.47*deposit;
                metal *= .76-.58*deposit;
                #endif
                #if defined(_BLADE_BLOOD)
                smoothness = lerp(smoothness,.55h,input.metalwork.a);
                metal = lerp(metal,.72h,input.metalwork.a);
                smoothness *= 1 - .78h * oxide;
                metal *= 1 - .84h * oxide;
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
                WeatherStone(input.positionWS,geometricWS,normalTS,normalWS,albedo,smoothness,specTint);
                #endif
                #if defined(_BLADE_BLOOD)
                specTint *= 1-film*(.92h-.32h*_BladeBlood.w);
                #endif

                half3 diffuse, specular;
                DungeonLighting(input.positionWS, input.positionCS, normalWS, viewDir,
                                smoothness, specTint, diffuse, specular);
                half3 color = albedo * diffuse + specular;

                #if defined(_SPIDER_EYES)
                // Shell.jpg packs the paired eyes into separate UV islands.
                // Work in original atlas pixels so mip selection can't light the shell.
                float2 p=float2(input.uv.x,1-input.uv.y)*1024;
                float d=min(length(p-float2(63,687))/12, length(p-float2(19,939))/11);
                half frontPair=1-smoothstep(.73,1.04,d);
                d=min(d,min(length(p-float2(846,197)),length(p-float2(865,204)))/7.4);
                d=min(d,min(length(p-float2(46,668)),length(p-float2(724,839)))/6.8);
                d=min(d,length(p-float2(737,852))/4.6);
                half glass=(1-smoothstep(.73,1.04,d))*_SpiderGlint;

                // A curved, polished dome. Project the normal relative to the eye
                // ray so the catchlight slides over the UVs as the viewer moves.
                float2 lens=mul((float3x3)UNITY_MATRIX_V,geometricWS-viewDir).xy;
                float2 footprint=fwidth(lens);
                UNITY_BRANCH if(glass>0)
                {
                    // Filter the reflections when the whole eye is only a few pixels.
                    float aa=clamp(max(footprint.x,footprint.y)*.65,.018,.28);
                    float x=lens.x-.035;
                    float y=lens.y+.29*x*x-.09*x;
                    float2 q=abs(float2(x,y-.292))-float2(.251,.078);
                    float pane=length(max(q,0))+min(max(q.x,q.y),0)-.132;
                    half glint=1-smoothstep(-.036-aa,.05+aa,pane);
                    half sky=1-smoothstep(-.12,.36,pane);
                    // A second, narrow reflection catches the outward-facing eyes.
                    float2 side=float2((abs(x)-.59)*1.48,y-.235);
                    half glimmer=1-smoothstep(.04,.20+aa,length(side));
                    half floorLight=(1-smoothstep(.018,.18+aa,abs(y+.278)))*
                                    (1-smoothstep(.13,.77,abs(x+.115)));
                    half facing=saturate(dot(geometricWS,viewDir));
                    half edge=4*facing*(1-facing);
                    half3 jade=half3(.002,.012,.007)+half3(.006,.042,.016)*edge;
                    // Let room lights tint the glass and leave the centre dark.
                    half3 wet=jade*(.55h+diffuse)+color*.11h+specular*.24h;
                    wet+=half3(.023,.174,.12)*floorLight+half3(.016,.095,.05)*sky;
                    wet+=half3(.104,.64,.309)*glimmer*(1-.78h*frontPair);
                    wet+=lerp(half3(.32,1.36,.82),half3(.043,.178,.151),
                              smoothstep(.125,.52,y))*glint;
                    color=lerp(color,wet,glass);
                }
                #endif

                #if defined(_CREATURE_EYES)
                color += red * paint.a * half3(.68h,.01h,.002h) * grain * (1-.94h*pupil);
                // Leave amber visible at low aggression. The strongest
                // emission comes late in the ramp, only inside the iris.
                half irisLight = _IrisGlow * red * red * paint.a * (1-pupil) * (.16h + .84h*grain);
                color += irisLight * half3(1,.006h,.002h);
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
                    half3 room = color;
                    if (_GrottoAir > 1.5h)
                    {
                        float h = (TransformWorldToObject(input.positionWS).z-_LanternBand.x)*_LanternBand.y;
                        half pane = 1-smoothstep(.095,.17,abs(h-.34));
                        color += half3(4,1.46h,.22h)*pane*smoothstep(.01h,.1h,paint.r)*(.94h+.06h*sin(6*_Time.y));
                    }
                    color = lerp(room,GrottoMist(color,input.positionWS,_CaveAxis,_CaveStart),GrottoImmersion(_CaveAxis,_CaveStart));
                }
                #if defined(_SLIME_GEL)
                // Project a soft pocket around the actual bottle. Preserve surface
                // glints and ink, and keep the rim dense away from the pickup.
                float3 toItem = _GelLoot.xyz - input.positionWS;
                float along = -dot(toItem,viewDir);
                float3 radial = toItem + along*viewDir;
                half pocket = _GelLoot.w * (1-smoothstep(.008,.042,dot(radial,radial)))
                    * smoothstep(0,.09,along) * (1-smoothstep(.62,.95,along));
                half window = smoothstep(.12, .83, saturate(dot(viewDir,geometricWS)));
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
                    color = lerp(color,GrottoMist(color,ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(input.positionCS),input.positionCS.z,UNITY_MATRIX_I_VP),_CaveAxis,_CaveStart),GrottoImmersion(_CaveAxis,_CaveStart));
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
                return half4(SafeNormalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
