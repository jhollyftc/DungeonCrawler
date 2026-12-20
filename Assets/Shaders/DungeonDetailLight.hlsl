#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half3 DetailBand(Light light, half3 n)
{
    half d = saturate(dot(n,light.direction)) * light.distanceAttenuation;
    half band = .52h*smoothstep(.025h,.11h,d)+.48h*smoothstep(.18h,.38h,d);
    return light.color * band * light.shadowAttenuation;
}

half3 LightDetail(half3 albedo, float3 world, half3 n, float4 positionCS, half fog)
{
    InputData inputData = (InputData)0;
    inputData.positionWS=world;
    inputData.normalWS=n;
    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(positionCS);
    half3 lit=.13h+.24h*SampleSH(n);
    lit+=DetailBand(GetMainLight(TransformWorldToShadowCoord(world)),n);
    #if defined(_ADDITIONAL_LIGHTS) || defined(_FORWARD_PLUS) || defined(_CLUSTER_LIGHT_LOOP)
        uint count=GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(count)
            lit+=DetailBand(GetAdditionalLight(lightIndex,world,half4(1,1,1,1)),n);
        LIGHT_LOOP_END
    #endif
    return MixFog(albedo*min(lit,1.65h),fog);
}