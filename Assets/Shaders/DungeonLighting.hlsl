#ifndef DUNGEON_LIGHTING_INCLUDED
#define DUNGEON_LIGHTING_INCLUDED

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

void DungeonLighting(float3 positionWS, float4 positionCS, half3 normalWS, half3 viewDir,
                     half smoothness, half3 specTint, out half3 diffuse, out half3 specular)
{
    diffuse = _ShadowTint.rgb * (0.5h + 0.5h * SampleSH(normalWS));
    specular = 0;

    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light mainLight = GetMainLight(shadowCoord);
    ShadeLight(mainLight, normalWS, viewDir, smoothness, specTint, diffuse, specular);

    // Portable additional-light loop: LIGHT_LOOP_BEGIN iterates the
    // per-object list in Forward and the screen-space clusters in
    // Forward+ (which is what removes the per-object light cap that
    // starves a giant instanced batch). The macros read `inputData`
    // by name, so it must exist with these fields.
    #if defined(_ADDITIONAL_LIGHTS) || defined(_FORWARD_PLUS) || defined(_CLUSTER_LIGHT_LOOP)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = viewDir;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);

    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
        ShadeLight(light, normalWS, viewDir, smoothness, specTint, diffuse, specular);
    LIGHT_LOOP_END
    #endif

    // Local, low-frequency light returned from a surface near the torch.
    // Keep it diffuse, so this cannot produce a second flame highlight.
    float3 toward = _DungeonFireReturn.xyz - positionWS;
    float r2 = dot(toward,toward);
    half reach = saturate(1-r2*.094h);
    half facing = saturate(.42h+.58h*dot(normalWS,toward)*rsqrt(r2+.16));
    diffuse += half3(1,.46,.185)*(_DungeonFireReturn.w*reach*reach*facing);
}
#endif
