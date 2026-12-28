#ifndef GROTTO_AIR_INCLUDED
#define GROTTO_AIR_INCLUDED
// Keep the room's extinction across distant openings. Hand over to the
// grotto's own atmosphere as the camera walks through the entry tunnel.
float GrottoImmersion(float4 axis, float entry)
{
    return smoothstep(-6.0, 1.5, dot(_WorldSpaceCameraPos,axis.xyz)-entry);
}

// axis.xyz points down the cavern. The fourth component is the mouth elevation.
// Project using the same smooth descent as LimestoneGrotto.Level.
float3 GrottoMist(float3 color, float3 world, float4 axis, float entry)
{
    float3 ray = world - _WorldSpaceCameraPos;
    float d = length(ray);
    float3 p = world - ray*.37;
    float z = dot(p,axis.xyz)-entry;
    float height = p.y-axis.w-3.04+3.52*smoothstep(4,24,z);
    float basin = smoothstep(1,10,z);
    float drift = sin(dot(p.xz,float2(.61,.38))+_Time.y*.16)
                + sin(dot(p.xz,float2(-.33,.84))-_Time.y*.11);
    float veil = basin*(1-smoothstep(.25,2.65,height+.27*drift));
    float3 haze = lerp(float3(.014,.022,.045),float3(.027,.125,.133),veil);
    float depth = max(0,d-1.35);
    float opacity = 1-exp2(-depth*(.025+.0023*depth+.073*veil));
    return lerp(color,haze,opacity);
}
#endif
