float hash(float2 p)
{
    float3 m=frac(p.xyx*float3(.1031,.11369,.13787));
    m+=dot(m,m.yzx+19.19);
    return frac((m.x+m.y)*m.z);
}
float noise(float2 p)
{
    float2 i=floor(p),u=frac(p);
    u=u*u*(3-2*u);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),
                lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
}
float curl(float2 p)
{
    float f=0;
    [unroll] for(int j=0;j<4;j++){
        f+=noise(p)*(.56/(1<<j));
        p=mul(float2x2(1.72,1.13,-1.13,1.72),p)+13.41;
    }
    return f;
}
