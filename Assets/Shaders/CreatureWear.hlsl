// _Wear = material family, missing health, three packed element IDs, mark count.
// Derive fractures in the original UVs so they follow the skin through a pose.
void ApplyWear(float3 world,float2 uv,inout half3 paint)
{
    float family=_Wear.x;
    float loss=_Wear.y;
    if(family==5 && dot(_CrustU.xyz,_CrustU.xyz)>.01)
        uv=float2(dot(_CrustU,float4(world,1)),dot(_CrustV,float4(world,1)));
    float rough=BladeNoise(uv*47);
    float fine=BladeNoise(uv*169);
    float grain=.68*rough+.32*fine;
    float weather=smoothstep(.13,.91,loss);
    bool bone=family==2 || family==3 || family==9;
    bool hard=bone || family==5 || family==6 || family==8;
    if(family==7)
    {
        half ash=dot(paint,half3(.42,.44,.14));
        paint=lerp(paint,ash*half3(.42,.31,.18),smoothstep(.12,.92,loss+.18*(grain-.5)));
        return;
    }
    // A dark seam with a lighter worn lip. The second contour only forks
    // close to the main split, so cracks don't turn into all-over speckles.
    float scale=family==5 ? 24 : 16;
    float contour=BladeNoise(uv*scale+.17*rough);
    float crack=abs(contour-.51);
    float branch=abs(rough-.48)+.22*crack;
    float ridge=min(crack,branch);
    float split=(1-smoothstep(.013,.045,ridge))*smoothstep(.17,.51,grain+.54*loss-.35);
    float lip=(1-smoothstep(.008,.039,abs(contour-.565)))*smoothstep(.42,.71,grain);
    if(hard)
    {
        float damage=weather*(bone?.8:.76);
        paint*=1-damage*(.13+.8*split);
        paint+=half3(.23,.16,.076)*(lip*damage);
        if(family==5)
            paint=lerp(paint,paint.bgr*half3(.55,.69,.45),smoothstep(.45,.89,rough)*weather*.38);
        if(family==8 || family==6)
            paint=lerp(paint,half3(.41,.213,.082),weather*smoothstep(.59,.79,grain)*.77);
    }
    else if(family==1)paint*=1-.26*weather*rough;
    else if(family==4)paint*=1-.15*weather*grain;
    [unroll] for(int i=0;i<3;i++)
    {
        if(i>=_Wear.w)break;
        float4 mark=i==0?_ScarA:i==1?_ScarB:_ScarC;
        float3 delta=world-mark.xyz;
        float d2=dot(delta,delta)/max(.0001,mark.w*mark.w);
        if(d2>1.45)continue;
        float dist=sqrt(d2)+.62*(grain-.5);
        half mask=1-smoothstep(.3,1,dist);
        float element=floor(frac(floor(_Wear.z/(i==0?1:i==1?8:64))*.125)*8);
        if(element>0)
        {
            half3 hue=element==1?half3(.065,.032,.017):element==2?half3(.36,.61,.77):
                element==3?half3(.136,.073,.19):half3(.132,.235,.041);
            half coverage=mask*saturate(.49+1.4*split+.28*rough);
            if(element==3)coverage=mask*(.29+.71*split);
            if(element==2)hue+=half3(.22,.27,.32)*(lip+split);
            if(element==1)hue*=.54+.54*rough;
            paint=lerp(paint,hue*(.15+grain),coverage);
        }
        else if(hard)
        {
            paint*=1-mask*(.36+.51*split+.22*(1-rough));
            paint+=half3(.29,.205,.125)*mask*(lip+smoothstep(.63,.78,grain));
            if(family==5)paint=lerp(paint,half3(.049,.028,.009),mask*split);
        }
        else if(family==1)
        {
            half edge=smoothstep(.39,.68,grain);
            half3 stain=lerp(half3(.044,.004,.003),half3(.27,.012,.006),edge);
            paint=lerp(paint,stain*(.42+paint.r),mask*(.59+.29*weather)*(.75+.25*edge));
        }
    }
}
