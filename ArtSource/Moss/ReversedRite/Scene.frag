#version 330 compatibility
// The Reversed Rite. Authoring units are the native paint pixels, y down.
// The cells, focus tracks and valve are independent of the output resolution.
uniform sampler2D Edict,Rite,Living,Sluice,Roll,Call,Bell,Eaves,Conduit,Tapers,Vacant,Remains,Candles;
uniform vec2 res;
uniform float sec;
out vec4 Frag;
const vec2 size=vec2(1939.,811.);
const vec2 mid=size*.5;
const vec3 amber=vec3(1.,.505,.175),sky=vec3(.51,.745,1.);
vec2 p,drift;
float wind,light,zoom;
float sat(float x){return clamp(x,0.,1.);}
float spot(vec2 p,vec2 scale){vec2 v=p/scale;return exp(-dot(v,v));}
float bell(float x,float r){return exp(-x*x/(r*r));}
float hash(vec2 p){
    vec3 a=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    a+=dot(a,a.yzx+33.33);
    return fract((a.x+a.y)*a.z);
}
float noise(vec2 p){
    vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),
               mix(hash(i+vec2(0,1)),hash(i+1.),f.x),f.y);
}
float flit(float t){return .52*sin(t*6.32)+.28*sin(t*11.81+1.)+.2*sin(t*19.22+2.);}
float track(float a,float b){
    float t=sat((sec-a)/(b-a));
    return mix(t,t*t*(3.-2.*t),.58);
}
vec2 plane(float depth){
    float z=1.+(zoom-1.)/depth;
    return mid+(p-mid)/z+drift/depth;
}
vec3 plate(sampler2D img,vec2 q,float blur){
    return textureLod(img,q/size,max(0.,blur)).rgb;
}
// Three layers of particles. Dust in the air changes direction before the word below.
vec3 motes(float z,float pitch,float seed,vec3 color){
    vec2 q=plane(z)+vec2((5.+seed)*sec,9.*sec);
    q-=vec2(338.,-15.)*smoothstep(20.62,22.46,sec)/z;
    q+=vec2(16.*sin(.005*q.y+.68*sec+seed),11.*cos(.006*q.x-.43*sec));
    q=q/pitch+seed;
    vec2 i=floor(q);
    float a=hash(i), b=hash(i+19.16);
    vec2 loc=.5+.31*sin(vec2(a,b)*22.+vec2(.34,.41)*sec);
    vec2 d=(fract(q)-loc)*pitch;
    float rad=(.63+1.3*b)*(1.+abs(z-1.)*.65);
    d.x-=d.y*wind;
    float grain=spot(d,vec2(rad*(1.+wind*.79),rad*1.12))+.095*spot(d,vec2(rad*3.));
    return color*grain*(.34+.66*a)*(.52+.48*cos(15.*b+sec*(.42+.61*a)));
}
vec3 rays(vec2 q,float origin,float slope,float intensity){
    float x=q.x-origin-q.y*slope;
    float streak=.45*noise(vec2(x*.0118,sec*.063))+.35*noise(vec2(x*.047,.09*sec))+.2;
    float fog=noise(vec2((x-27.*sec)*.0036,q.y*.003+.07*sec));
    return intensity*sky*bell(x,317.)*streak*(.6+fog)*(.67+.33*cos(q.y*.004));
}
vec3 air(vec3 c,float beam,float m){
    float height=1.-smoothstep(180.,950.,p.y);
    c+=rays(plane(2.3),75.,.91,beam*.14);
    c+=m*(height+.32)*motes(1.32,101.,4.,vec3(.41,.48,.51));
    c+=m*motes(.75,161.,1.,vec3(.59,.45,.28));
    c+=m*motes(.29,260.,6.,vec3(.14,.18,.22));
    return c;
}
// Edge of the flame is a changing curved mantle around a dark wick.
// Local coordinates use a 90 px candle flame before projection.
vec3 taper(vec3 c,vec2 q,float seed,float blur,float draft){
    if(q.y>390.||abs(q.x)>550.)return c;
    float t=sec+seed;
    float h=91.+10.*flit(t)+draft*(10.*flit(t*1.7)-15.);
    float sway=6.7*flit(t*.86)-draft*(91.+11.*flit(t));
    float a=-q.y/h;
    float u=sat(a);
    float x=q.x-sway*pow(u,1.6)-3.*sin(t*6.+u*4.3)*u;
    float r=15.*pow(max(0.,sin(pow(u,.72)*3.14159)),.87);
    float edge=max(abs(x)-r,max(q.y,-q.y-h));
    float body=1.-smoothstep(-2.1-blur,2.1+blur,edge);
    float root=spot(q-vec2(0,-3),vec2(6.,13.));
    vec2 center=q-vec2(sway*.36,-h*.43);
    float glow=spot(center,vec2(33.,54.)+blur);
    float spill=spot(center,vec2(165.+blur));
    vec3 core=mix(vec3(1.4,.42,.075),vec3(1.88,1.59,.96),smoothstep(.02,.33,u));
    c+=(1.+.075*flit(t))*(amber*(.81*glow+.295*spill)+body*core*(1.-.76*root));
    return c;
}
// A foreground stand on an independent plane that slides past the aperture.
vec3 stand(vec3 c,vec2 pos,float scale,float blur,float heat){
    vec2 q=(p-pos)/scale+vec2(529.,48.);
    if(q.x< -130.||q.x>1200.)return c;
    vec4 a=textureLod(Candles,q/vec2(1064.,1478.),blur);
    float glow=.6+heat*(.34+.08*light);
    c=mix(c,a.rgb/max(.001,a.a)*vec3(.84,.69,.53)*glow,smoothstep(.01,.99,a.a));
    float b=exp2(blur)*.81;
    c=taper(c,q-vec2(529,53),.52,b,0.);
    c=taper(c,q-vec2(212,676),1.2,b,0.);
    c=taper(c,q-vec2(836,328),3.6,b,0.);
    return c;
}

vec3 glaze(vec3 c,float t){
    return c*(vec3(.86,.874,.92)+vec3(.064,.039,.017)*light*t);
}
vec3 seal(){
    float t=track(0.,3.875);
    zoom=mix(1.29,1.06,t);
    drift=mix(vec2(-168,-39),vec2(27,-6),t);
    vec2 q=plane(1.);
    float edge=length((q-vec2(756.,349.))/vec2(431.,287.));
    float focus=.26+1.1*smoothstep(.73,1.67,edge)+3.*(1.-smoothstep(.14,1.36,sec));
    vec3 c=plate(Edict,q,focus);
    float d=q.x+.53*q.y-490.-t*1020.;
    float beam=bell(d,309.);
    c*=.61+.08*light+.33*beam;
    c+=vec3(1.,.83,.48)*c.r*c.r*bell(d,61.)*.35;
    c*=mix(vec3(1.),vec3(.53,.62,.76),smoothstep(1.09,2.1,edge));
    return air(c,.31,.37);
}
// The same rose window holds its light as the altar empties, then fills again.
// The loss of light travels left to right, following the extinguished wick.
vec3 rite(){
    float t=track(3.875,8.8333333);
    zoom=1.175-.151*t; drift=mix(vec2(5,16),vec2(4,1),t);
    vec2 q=plane(1.);
    float across=(q.x-970.+.22*(q.y-380.))/1940.;
    float time=sec-.62*across;
    float die=smoothstep(5.52,6.52,time);
    float rise=smoothstep(6.41,7.67,time);
    float glass=spot(q-vec2(969.,42.),vec2(433.,136.));
    float shade=(1.-.83*glass)*(.88+.12*noise(q*.007));
    vec3 old=glaze(plate(Rite,q,0.),.52);
    old+=amber*spot(q-vec2(342.,418.),vec2(270.,330.))*(.095+.029*light);
    float gust=smoothstep(5.48,5.96,sec);
    old+=(1.-smoothstep(5.86,6.02,sec))*taper(vec3(0.),(q-vec2(307,456))/.388,7.,0.,gust);
    old+=rays(plane(2.),208.,.83,.11);
    vec3 now=plate(Living,q,0.)*vec3(.79,.836,.96);
    now*=1.-.19*smoothstep(297.,882.,abs(q.x-969.));
    vec3 empty=plate(Vacant,q,.36)*vec3(.6,.69,.8);
    // Let the book fall into darkness before Martha's face appears.
    float book=spot(q-vec2(970.,472.),vec2(343.,182.));
    empty*=1.-.96*smoothstep(.19,.59,book)*smoothstep(6.28,6.75,time);
    vec3 c=mix(old,empty,smoothstep(.18,1.,die));
    c=mix(c,now,1.-smoothstep(.18,1.,1.-rise));
    c*=1.-.66*shade*die*(1.-rise);
    c=air(c,.49-.32*die*(1.-rise),.92);
    if(sec<6.65)c=mix(c,stand(c,vec2(-246.*t-245.*smoothstep(4.8,6.7,sec),324.+50.*t),.968,4.,.62),1.-smoothstep(6.13,6.65,sec));
    return c;
}
// The glove, lever, vambrace and hanging sleeve share one continuous contour
// in the native Sluice coordinates. The right end extends beyond the camera.
float pullDistance(vec2 q){
    if(q.x<937. || q.y>353.)return 8.;
    float dist2=64.;
    bool inside=false;
    vec2 a=vec2(1946,-12);
    // Keep edges constant so the compiler can fold lengths and reciprocals.
    #define EDGE(X,Y) { vec2 b=vec2(X,Y), d=b-a, v=q-a; \
        vec2 h=v-d*sat(dot(v,d)/dot(d,d)); \
        dist2=min(dist2,dot(h,h)); \
        if((a.y>q.y)!=(b.y>q.y) && (v.x*d.y<v.y*d.x)==(d.y>0.)) inside=!inside; \
        a=b; }
    EDGE(1217,-12) EDGE(1203,8) EDGE(1183,12) EDGE(1163,26)
    EDGE(1139,25) EDGE(1130,26) EDGE(1119,25) EDGE(1093,30)
    EDGE(1075,31) EDGE(1064,35) EDGE(1055,45) EDGE(1044,58)
    EDGE(1033,71) EDGE(1030,74) EDGE(1013,86) EDGE(997,100)
    EDGE(985,115) EDGE(982,124) EDGE(983,138) EDGE(982,143)
    EDGE(984,157) EDGE(989,166) EDGE(977,166) EDGE(968,159)
    EDGE(958,158) EDGE(951,161) EDGE(945,169) EDGE(941,181)
    EDGE(941,195) EDGE(945,207) EDGE(951,215) EDGE(961,218)
    EDGE(970,216) EDGE(977,209) EDGE(995,209) EDGE(1002,220)
    EDGE(1012,232) EDGE(1024,238) EDGE(1037,237) EDGE(1046,231)
    EDGE(1052,223) EDGE(1063,230) EDGE(1074,233) EDGE(1087,233)
    EDGE(1082,243) EDGE(1081,255) EDGE(1084,262) EDGE(1091,267)
    EDGE(1090,325) EDGE(1084,330) EDGE(1082,338) EDGE(1086,346)
    EDGE(1096,350) EDGE(1123,350) EDGE(1133,347) EDGE(1138,342)
    EDGE(1139,333) EDGE(1134,325) EDGE(1133,267) EDGE(1140,262)
    EDGE(1142,254) EDGE(1140,243) EDGE(1136,236) EDGE(1149,231)
    EDGE(1159,224) EDGE(1171,232) EDGE(1185,233) EDGE(1195,230)
    EDGE(1206,222) EDGE(1213,209) EDGE(1256,209) EDGE(1264,216)
    EDGE(1273,217) EDGE(1281,213) EDGE(1287,206) EDGE(1291,190)
    EDGE(1305,189) EDGE(1310,193) EDGE(1333,188) EDGE(1359,185)
    EDGE(1370,181) EDGE(1427,180)
    // Cuff and the underside of the red robe, down to the loose fold.
    EDGE(1430,194) EDGE(1435,203) EDGE(1437,211) EDGE(1445,220)
    EDGE(1450,228) EDGE(1459,237) EDGE(1467,243) EDGE(1471,251)
    EDGE(1481,261) EDGE(1493,274) EDGE(1506,284) EDGE(1521,289)
    EDGE(1544,296) EDGE(1569,300) EDGE(1593,308) EDGE(1609,313)
    EDGE(1628,322) EDGE(1648,329) EDGE(1678,334) EDGE(1707,337)
    EDGE(1739,333) EDGE(1779,323) EDGE(1817,306) EDGE(1855,284)
    EDGE(1886,265) EDGE(1921,235) EDGE(1946,223) EDGE(1946,-12)
    #undef EDGE
    return (inside?-1.:1.)*sqrt(dist2);
}
// These samples stay on the set when the sleeve uncovers the wall.
vec3 behindPull(vec2 q){
    vec2 wall=vec2(1302.+87.*sin((q.x-1050.)*.009),275.+38.*cos(q.y*.015));
    vec3 back=plate(Sluice,wall,.6);
    if(q.x>1260.){
        vec3 recess=plate(Sluice,vec2(1037.+(q.x-1260.)*.66,539.+q.y*.41),.78);
        return mix(back,recess,smoothstep(1320.,1660.,q.x));
    }
    vec2 rail=vec2(1044.+.65*(q.x-1110.),q.y);
    return mix(back,plate(Sluice,rail,0.),smoothstep(293.,317.,q.y));
}
float handleAt(float t){
    return -77.+10.*smoothstep(9.62,9.79,t)+147.*smoothstep(9.96,10.71,t)
           -4.*bell(t-10.752,.047);
}
// The cuff is pinned to the arm. The deeper folds trail the pull and swing
// through as the stop catches. Measure slack in the resting sleeve.
vec2 sleeveAt(vec2 q,float slide){
    vec2 arm=q-vec2(slide,0.);
    if(arm.x<1416.)return arm;
    float lag=handleAt(sec-.078)-slide;
    float settle=bell(sec-10.843,.095)-.31*bell(sec-11.014,.097);
    vec2 hem=vec2(.81*lag-.26*slide+7.*settle,
                  4.*slide/80.+.18*lag+4.8*settle);
    vec2 rest=arm;
    for(int i=0;i<3;i++){
        vec2 d=(rest-vec2(1506.,70.))*vec2(.89,1.);
        float freeCloth=smoothstep(137.,379.,length(d));
        rest=arm-hem*freeCloth;
    }
    return rest;
}
// The fixed iron elbow and its brass collar are in front of the moving hem.
float abovePipe(vec2 q){
    float x=max(0.,q.x-1520.);
    float rim=320.+x*x*(.00115+.0000035*x);
    float top=mix(309.,rim,smoothstep(1515.,1523.,q.x));
    return 1.-smoothstep(top-4.,top-.75,q.y);
}
vec3 sluice(){
    float slide=handleAt(sec);
    zoom=1.12; drift=vec2(-28.,-35.);
    vec2 q=plane(1.);
    vec3 c=plate(Sluice,q,0.);
    if(q.y<363. && q.x>860.){
        vec2 moving=sleeveAt(q,slide);
        float feather=mix(1.,7.,smoothstep(1565.,1760.,moving.x));
        float alpha=1.-smoothstep(-1.15*feather,.65*feather,pullDistance(moving));
        // Join to the wall in shadow. Keep the front lip of the slot intact.
        float wall=smoothstep(904.,937.,q.x)*(1.-smoothstep(268.,310.,q.y));
        float rail=(1.-smoothstep(30.,44.,abs(q.x-1110.)))*(1.-smoothstep(350.,353.,q.y));
        float room=max(wall,rail);
        float open=abovePipe(q);
        float erase=mix(room,open*(1.-smoothstep(343.,362.,q.y)),smoothstep(1310.,1418.,q.x));
        vec3 set=mix(c,behindPull(q),erase);
        if(q.x>1320.)alpha*=open;
        c=mix(set,plate(Sluice,moving,0.),alpha);
    }
    c*=1.-.25*spot(q-vec2(1150.+slide,387.),vec2(107.,82.));
    c*=vec3(.89,.88,.89);
    c+=amber*.22*spot(q-vec2(1011.+151.*smoothstep(9.96,10.71,sec),378.),vec2(53.,5.))*bell(sec-10.29,.41);
    return c;
}
vec3 bread(bool lost){
    float t=lost?track(22.375,24.875):track(11.375,13.7083333);
    zoom=lost?1.183+.16*t:1.007+.154*t;
    drift=lost?mix(vec2(-69.,9.),vec2(-16.,27.),t):mix(vec2(-3.,-2.),vec2(-93.,6.),t);
    vec2 q=plane(1.);
    float edge=abs(q.y-431.);
    vec3 c=plate(Roll,q,(lost?2.:1.*t)*smoothstep(112.,265.,edge));
    c*=vec3(.9,.874,.83)*(.81+.031*light+.16*bell(q.x+.52*q.y-823.-700.*t,438.));
    if(lost){
        // Ink catches the light along the wet edge, wicking into the grain.
        float s=smoothstep(23.19,23.79,sec);
        float head=302.+s*1278.;
        float u=sat((q.x-302.)/1280.);
        float n=noise(q*.62);
        float v=q.y-(473.-68.*u-25.*sin(3.14*u)+4.*sin(18.*u)+2.7*noise(q*.081));
        float r=3.+11.*pow(max(0.,sin(u*3.141592)),.61)+8.*bell(u-.025,.038);
        float edgeInk=max(abs(v)-r,max(q.x-head,302.-q.x))+4.*n;
        float alpha=(1.-smoothstep(-2.,2.,edgeInk))*smoothstep(0.,.004,s);
        vec3 ink=vec3(.081,.025,.017)+vec3(.046,.024,.02)*(n-.32);
        ink+=vec3(.51,.37,.24)*bell(v+r-5.,1.81)*n*exp(-abs(q.x-head)*.003);
        c=mix(c,ink,.958*alpha);
        float occlude=bell(q.x-head-.49*(q.y-416.),114.)*.27*bell(sec-23.5,.33);
        c*=1.-occlude;
        c*=mix(vec3(1.),vec3(.62,.72,.83),smoothstep(23.83,24.875,sec));
    }
    return air(c,.17,.3);
}
vec3 captive(){
    float t=track(13.708333,17.416666);
    zoom=mix(1.47,2.025,t);drift=mix(vec2(54,-66),vec2(12,-98),t);
    vec2 q=plane(1.);
    float away=smoothstep(172.,424.,abs(q.x-988.));
    vec3 c=plate(Living,q,away*(.56+1.56*t));
    c*=mix(vec3(.91,.927,.972),vec3(.48,.57,.68),away);
    c+=spot(q-vec2(970.,266.),vec2(137.,60.))*vec3(.096,.067,.04)*smoothstep(14.,16.4,sec);
    c+=sky*.054*rays(plane(.78),182.,1.,1.);
    return air(c,.40,.64);
}
vec3 guard(){
    float t=track(17.4166667,19.1666667);
    zoom=1.121+.092*t;drift=mix(vec2(-47.,-5.),vec2(-145.,-36.),t);
    vec2 q=plane(1.);
    vec3 c=glaze(plate(Call,q,0.),.54);
    c+=amber*spot(q-vec2(720.,202.),vec2(303.,123.))*.055;
    c=air(c,.26,.46);
    return c;
}
// Two sharply different focus planes. Her breath condenses as it is taken.
vec3 answer(){
    float t=track(19.166667,22.375);
    float focus=smoothstep(20.98,22.01,sec);
    zoom=1.071+.129*t;
    drift=mix(vec2(-30.,-19.),vec2(126.,-22.),t);
    vec2 q=plane(1.);
    float side=smoothstep(1022.,1164.,q.x);
    vec2 h=plane(.817);
    vec3 c=mix(plate(Bell,q,focus*2.52),plate(Bell,h,(1.-focus)*2.36),side);
    c=glaze(c,.32);
    c+=sky*spot(q-vec2(779.,153.),vec2(5.,3.))*.43*bell(sec-19.91,.49);
    float k=sec-20.76;
    float u=(q.x-923.)/366.;
    if(u>0.&&u<1.06&&k>0.){
        float y=442.-22.*u+11.*sin(10.*u-5.2*k)*sin(u*3.14159);
        float dy=q.y-y;
        vec2 grid=vec2(q.x-k*392.,q.y)*.021;
        float f=noise(grid+3.4*noise(grid*.6));
        float fine=noise(grid*3.7+f);
        float tail=bell(u-.98*k,.36)*smoothstep(0.,.15,u)*(1.-smoothstep(.86,1.,u));
        float w=4.+33.*sin(3.14*sat(u));
        float plume=bell(dy+9.*(f-.5),w)*(.25+1.3*f+.42*fine);
        float core=bell(dy+23.*(f-.47)+7.*(fine-.5),w*.21);
        c+=vec3(.47,.68,.76)*tail*(.27*plume+.15*core);
    }
    c+=vec3(.35,.61,.74)*bell(k-.975,.27)*spot(h-vec2(1286.,442.),vec2(52.,130.))*.29;
    c*=1.-.24*focus*(1.-side);
    return air(c,.25,.67);
}
vec3 listenIn(){
    float t=track(24.875,32.25);
    zoom=mix(1.075,1.53,t);
    drift=mix(vec2(-41.,-16.),vec2(-153.,-79.),t);
    vec2 q=plane(1.);
    float pipe=smoothstep(612.,891.,q.x);
    float soft=smoothstep(131.,694.,length((q-vec2(795.,322.))*vec2(.87,1.)));
    float heat=smoothstep(26.41,30.57,sec)*(1.-smoothstep(31.89,32.43,sec));
    vec3 c=plate(Eaves,q,soft*(.43+1.62*t)+1.31*(1.-smoothstep(24.88,25.78,sec))*pipe);
    c*=mix(vec3(.71,.772,.88),vec3(.965,.91,.856),heat);
    c*=1.-.21*soft;
    c+=amber*spot(q-vec2(705.,544.),vec2(230.,194.))*(.086+.105*heat+.027*light);
    c+=amber*spot(q-vec2(850.,254.),vec2(85.,43.))*.101*heat;
    c+=vec3(.87,.815,.66)*spot(q-vec2(848.,254.),vec2(3.,2.))*.53*bell(sec-31.41,.4);
    c+=vec3(.92,.70,.46)*spot(q-vec2(689.,380.),vec2(41.,191.))*.101*bell(sec-31.34,.46);
    return air(c,.20,.46);
}
vec3 passage(){
    float t=track(32.25,34.125);
    vec2 vp=vec2(1226.,538.);
    zoom=1.028+.65*t;
    drift=(vp-mid)*(1.-1./zoom);
    vec2 q=plane(1.);
    float depth=sat(length((q-vp)/vec2(1300.,500.)));
    vec3 c=plate(Conduit,q,depth*.36);
    float streak=bell(depth-(.69-.51*t),.12);
    c*=.83+.31*streak;
    c+=amber*spot(q-vp,vec2(147.,132.))*(.139+.052*light+.29*t*t);
    c+=sky*streak*c.g*.39;
    return air(c,.10,.73);
}
// A single draught moves from the speaking trumpet to the three altar lights.
// Flame, reflected light, ember and smoke each decay on their own clock.
vec3 snuff(vec2 q,vec2 wick,float scale,float at,float seed){
    vec2 v=(q-wick)/scale;
    float age=sec-at;
    float gust=smoothstep(-.35,.055,age);
    float burn=1.-smoothstep(-.05,.105,age);
    float embers=smoothstep(-.06,.05,age)*exp(-max(0.,age)*3.);
    vec3 c=amber*spot(v,vec2(264.,242.))*(.176+.022*flit(sec+seed))*(1.-smoothstep(-.095,.19,age));
    c+=burn*taper(vec3(0.),v,seed,0.,gust);
    vec2 root=v+vec2(-1.,12.);
    c+=vec3(1.,.245,.043)*embers*(spot(root,vec2(5.,7.))+.41*spot(root,vec2(16.)));
    if(age>0. && root.y<0.){
        float h=-root.y;
        float adv=h-age*188.;
        float x=root.x+min(1.,h*.019)*(.64*h+18.*sin(h*.047-4.*age+seed));
        float eddy=noise(vec2(h*.024-seed,adv*.014));
        x+=(eddy-.5)*min(84.,h*.47);
        float w=3.+.103*h;
        float whorl=bell(x,w)+.49*bell(x-.88*w*sin(.062*adv+seed),.39*w);
        float plume=smoothstep(0.,12.,h)*(1.-smoothstep(-39.,4.,adv))*exp(-h*.007);
        c+=vec3(.592,.787,.94)*whorl*plume*(.21+.17*eddy)*exp(-age*.85);
    }
    return c;
}
vec3 candlesOut(){
    float t=track(34.125,36.5833333);
    zoom=1.206-.105*t; drift=mix(vec2(112.,-48.),vec2(-54.,-17.),t);
    vec2 q=plane(1.);
    float draught=1337.-685.*(sec-34.56)-.36*(q.y-224.);
    float dark=smoothstep(-156.,233.,q.x-draught);
    vec3 c=plate(Tapers,q,.83*smoothstep(1358.,1793.,q.x));
    c*=mix(vec3(.827,.77,.726),vec3(.395,.514,.644),dark);
    c+=sky*bell(q.x-draught,185.)*.063*bell(q.y-350.,223.);
    c+=snuff(q,vec2(1151.,188.),1.23,34.85,2.);
    c+=snuff(q,vec2(844.,312.),1.07,35.26,4.);
    c+=snuff(q,vec2(575.,392.),.93,35.65,7.);
    return air(c,.26,.69);
}
vec3 stillHere(){
    float t=track(36.5833333,41.5);
    zoom=1.24-.207*t; drift=mix(vec2(0.,-51.),vec2(0.,-9.),t);
    vec2 q=plane(1.);
    // The lectern never moves relative to the window. The returning figures
    // catch light first at the central hood, then at each side of the book.
    float edge=smoothstep(72.,712.,abs(q.x-970.));
    float at=sec-.277*edge-.00024*(q.y-247.)-.117*noise(q*.011);
    float presence=smoothstep(37.14,38.27,at);
    float unveil=smoothstep(37.47,38.96,at);
    vec3 c=mix(plate(Vacant,q,0.),plate(Remains,q,.87*(1.-unveil)),presence);
    c*=mix(vec3(.41,.5,.63),vec3(.81,.89,.98),unveil);
    c*=1.-.22*edge*(1.-unveil);
    c+=rays(plane(1.63),-50.+t*311.,1.13,.115+.062*unveil);
    c+=sky*.071*spot(q-vec2(976.,211.),vec2(270.,249.))*unveil;
    return air(c,.38,.67);
}
void main(){
    p=gl_FragCoord.xy/res*size;
    light=flit(sec)+.27*flit(2.23*sec);
    wind=.93*bell(sec-21.56,.54);
    vec3 c;
    if(sec<3.875)c=seal();
    else if(sec<8.8333333)c=rite();
    else if(sec<11.375)c=sluice();
    else if(sec<13.7083333)c=bread(false);
    else if(sec<17.4166667)c=captive();
    else if(sec<19.1666667)c=guard();
    else if(sec<22.375)c=answer();
    else if(sec<24.875)c=bread(true);
    else if(sec<32.25)c=listenIn();
    else if(sec<34.125)c=passage();
    else if(sec<36.5833333)c=candlesOut();
    else c=stillHere();
    Frag=vec4(c,1.);
}
