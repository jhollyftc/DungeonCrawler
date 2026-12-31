#version 330 compatibility
// Paintings are in premultiplied sRGB. Coordinates are measured from top left.
// z = 1 at the chair. Use a separate focus and lighting cue for each camera move.
uniform sampler2D Chapel,Chair,Horse,Father,Winters,Candles,Thorn;
uniform vec2 res;
uniform float sec;
uniform bool narrated;
out vec4 Frag;
const vec2 frame=vec2(1920,804), centre=frame*.5;
const vec3 amber=vec3(1,.492,.149), blue=vec3(.50,.73,1.);
vec3 camera;
float winter,wind,fire,flicker;
float sq(vec2 v){return dot(v,v);}
float spot(vec2 d,vec2 radius){return exp(-sq(d/radius));}
float pulse(float t,float w){return exp(-t*t/(w*w));}
float hash(vec2 p){
    vec3 n=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    n+=dot(n,n.yzx+33.33);
    return fract((n.x+n.y)*n.z);
}
float noise(vec2 p){
    vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),
               mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float cloud(vec2 p){
    mat2 r=mat2(1.74,-1.21,1.21,1.74);
    return .55*noise(p)+.26*noise(r*p)+.13*noise(r*r*p)+.06*noise(r*r*r*p);
}
vec2 plane(vec2 p,float z){return p+(camera.xy-(p-centre)*camera.z)/z;}
vec4 plate(sampler2D image,vec2 uv,float blur){
    vec4 c=textureLod(image,uv,max(blur,0.));
    c.rgb/=max(c.a,.001);
    c.a=smoothstep(.008,.98,c.a);
    return c;
}
vec3 over(vec3 c,vec4 a){return mix(c,a.rgb,a.a);}
vec3 grade(vec3 c,float chroma){return mix(vec3(dot(c,vec3(.262,.65,.088))),c,chroma);}
float flit(float t){return .56*sin(t*6.32)+.24*sin(t*11.81+1.)+.2*sin(t*19.22+2.);}
float snuff(float when){return 1.-smoothstep(when-.18,when+.06,sec);}

// The draft is integrated so particles accelerate continuously, even through a cut.
float travel(){
    float t=clamp((sec-7.)/5.75,0.,1.);
    return t*t*(3.-2.*t);
}
vec3 dust(vec2 p, float z,float spacing,float size,float seed){
    vec2 q=plane(p,z);
    q+=vec2(9.*sec+travel()*(470.+seed*51.),sec*10.+travel()*120.);
    q+=vec2(13.*sin(q.y*.008+sec*.66+seed),8.*cos(q.x*.011+sec*.7));
    q=q/spacing+seed;
    vec2 i=floor(q);
    float a=hash(i+seed),b=hash(i+26.);
    vec2 w=.5+.29*sin(vec2(a,b)*27.+sec*vec2(.35,.55));
    vec2 d=(fract(q)-w)*spacing;
    d.x-=d.y*wind*1.2;
    float r=size*(.4+.7*b);
    float m=spot(d,r*vec2(1.+wind*1.6,1.1))+.14*spot(d,vec2(r*2.9));
    float energy=.6+.4*cos(a*59.+sec*(.4+b));
    return m*energy*mix(blue,amber,fire*a)*(.16+.64*b);
}
// Luminous core, tapered mantle, and a separate strand of smoke when the wick dies.
vec3 flame(vec3 c, vec2 p, float when,float seed,float blur){
    if(p.y>470. || abs(p.x)>520.)return c;
    float s=sec+seed;
    float on=snuff(when);
    float chaos=flit(s)+1.7*wind*flit(s*1.48);
    float bend=6.*flit(s*.83)+wind*(-57.+8.*flit(s));
    float height=max(6.,90.+11.*chaos)*(.2+.8*on);
    float y=-p.y/height;
    float x=p.x-bend*y*y-3.3*sin(y*5.+s*6.)*y;
    float hw=16.*pow(max(0.,sin(pow(clamp(y,0.,1.),.66)*3.14159)),.88);
    float dist=max(abs(x)-hw,max(p.y,-height-p.y));
    float e=2.5+blur;
    float hot=1.-smoothstep(-e,e,dist);
    float aura=spot(p-vec2(bend*.30,-height*.44),vec2(40.+blur,65.+blur));
    float fall=spot(p-vec2(0,-height*.27),vec2(178.+blur));
    c+=on*(1.+.07*chaos)*(amber*(.66*aura+.24*fall)+hot*vec3(1.28,1.04,.60));
    c+=amber*1.3*spot(p,vec2(7.+blur,4.+blur))*pulse(sec-when,.45);
    float age=sec-when;
    if(age>0. && age<4. && p.y<0.){
        float t=-p.y;
        float x0=p.x+.46*t*wind+sin(t*.032+age*3.+seed)*min(.155*t,32.);
        float width=6.+t*.086+blur;
        float v=cloud(vec2(x0,t-age*130.)*.021);
        float plume=pulse(x0+(v-.5)*width*2.,width)*smoothstep(0.,.15,age)
                  *smoothstep(t,t+75.,age*285.)*exp(-age*.65-t*.003);
        c+=vec3(.56,.59,.66)*plume*v;
    }
    return c;
}
vec3 stand(vec3 c,vec2 p,vec2 base,float height, float when,float blur){
    float scale=height/1478.;
    vec2 q=(p-base)/scale+vec2(529,1478);
    vec4 a=plate(Candles,q/vec2(1064,1478),blur);
    float b=max(0.,exp2(blur)-2.)*.65;
    vec2 left=q-vec2(212,676),top=q-vec2(529,52),right=q-vec2(836,328);
    // Let the last flames on each stand die on the original wick cues.
    float last=when>12.?13.17:when+.23;
    float first=when>12.?11.67:when-.48;
    float wax=spot(left,vec2(178,236))*snuff(first)+spot(top,vec2(180,246))*snuff(last)
             +spot(right,vec2(180,240))*snuff(when);
    a.rgb*=vec3(.33,.36,.42)+fire*vec3(.34,.25,.14)+wax*vec3(.79,.58,.29);
    c*=1.-.78*spot(q-vec2(529,1467),vec2(356,46));
    c=over(c,a);
    c=flame(c,left,first,base.x*.02,b);
    c=flame(c,right,when,base.y*.031,b);
    return flame(c,top,last,base.x*.043,b);
}
vec3 haze(vec3 c,vec2 p,float strength){
    vec2 v=plane(p,1.86);
    float x=v.x+v.y*1.03-1610.;
    float veil=cloud(vec2((x-38.*sec-travel()*610.)*.0037,v.y*.004+.07*sec));
    float shafts=noise(vec2(x*.018,sec*.1))*.58+.42*noise(vec2(x*.077,sec*.094));
    float beam=pulse(x,389.)*veil*(.42+shafts);
    return c+strength*(beam*vec3(.16,.22,.265)+veil*vec3(.018,.026,.041));
}
vec3 thorns(vec3 c,vec2 p,vec2 offset,float w,float blur,bool reverse){
    vec2 q=(p-offset)/vec2(w,w/3.);
    if(reverse)q.x=1.-q.x;
    vec4 a=plate(Thorn,q,blur);
    a.rgb*=vec3(.35,.37,.46)+fire*vec3(.29,.17,.095);
    return over(c,a);
}


// The empty seat. The lens starts at the height of the wheels, ends high and wide.
// Project the floor on the ground plane, then pin the slate reflections at each foot.
vec3 chapel(vec2 p,float focus){
    float delta=p.y-510.;
    float floorZ=delta<=0.?3.8:(151.-camera.y+(p.y-centre.y)*camera.z)/delta;
    vec2 b=plane(p,clamp(floorZ,.61,3.8));
    // Ease out the last few tile widths beyond the lens so a pan never clamps the stone.
    vec2 r=b-centre;
    vec2 margin=vec2(820,360);
    vec2 excess=max(vec2(0.),abs(r)-margin);
    r=sign(r)*(min(abs(r),margin)+vec2(215,74)*(1.-exp(-excess/vec2(215,74))));
    vec2 uv=r/vec2(2075,868)+.5;
    vec3 c=textureLod(Chapel,uv,focus+.67*(1.-smoothstep(100.,700.,b.y))).rgb;
    c*=mix(vec3(.93,.95,1.025),vec3(.64,.80,.98),winter);
    c*=.91+.13*flicker*fire+.22*pulse(sec-10.15,.49);
    return c;
}
vec3 objects(vec3 c,vec2 p,float focus){
    vec2 q=(plane(p,1.)-vec2(709,82))*(1333./650.);
    vec2 h=(plane(p,.895)-vec2(473,486))*(1086./216.);
    const vec2 cs=vec2(1180,1333),hs=vec2(1448,1086);
    // Shadow under legs, under the curled ribbon, and under the little wheels.
    float chairShadow=.48*spot(q-vec2(408,1134),vec2(484,119))
                  +.61*spot(q-vec2(515,1058),vec2(120,28))
                  +.8*spot(q-vec2(370,1179),vec2(114,20))
                  +.9*spot(q-vec2(834,1075),vec2(105,26))
                  +.81*spot(q-vec2(167,1093),vec2(94,24))
                  +.48*spot(q-vec2(838,1254),vec2(250,53))
                  +.44*spot(q-vec2(1064,1282),vec2(117,36))
                  +.46*spot(q-vec2(730,1180),vec2(162,31))
                  +.28*spot(q-vec2(304,1222),vec2(378,124));
    float toyShadow=.64*spot(h-vec2(655,1015),vec2(590,120))
                  +.46*spot(h-vec2(518,943),vec2(104,38))
                  +.83*spot(h-vec2(1063,973),vec2(125,34))
                  +.70*spot(h-vec2(310,1032),vec2(129,41))
                  +.72*spot(h-vec2(950,1068),vec2(162,42));
    c*=max(.079,(1.-min(.94,chairShadow))*(1.-min(.95,toyShadow)));
    float irregular=4.*sin(q.y*.13)+2.*sin(q.x*.044+q.y);
    vec4 r=plate(Chair,vec2(q.x+irregular,1182.-(q.y-1182.)*1.44)/cs,4.7);
    c=mix(c,r.rgb*vec3(.51,.46,.45),.33*r.a*smoothstep(1170.,1270.,q.y)*pulse(q.y-1180.,223.));
    r=plate(Horse,vec2(h.x+irregular,1044.-(h.y-1044.)*1.19)/hs,4.3);
    c=mix(c,r.rgb*.41,.31*r.a*smoothstep(1044.,1098.,h.y)*pulse(h.y-1062.,260.));
    float silkShadow=plate(Chair,(q-vec2(-5,11))/cs,3.8).a;
    c*=1.-.64*silkShadow*smoothstep(1070.,1218.,q.y)*smoothstep(580.,760.,q.x);
    c*=1.-.43*spot(q-vec2(671,1008),vec2(330,91));
    // Only the loose silk responds to the draught. The part on the seat is fixed.
    float loose=smoothstep(522.,715.,q.x)*smoothstep(1083.,1300.,q.y);
    q.y+=loose*(2.+wind*37.)*(.62+.46*sin(q.x*.027+sec*8.2));
    q.x+=loose*wind*14.;
    vec4 a=plate(Chair,q/cs,focus);
    float gild=spot(q-vec2(803,453),vec2(415,803));
    a.rgb=grade(a.rgb,mix(.81,.39,winter))*(vec3(.42,.57,.78)+.31*gild
          +fire*(.92+.08*flicker)*vec3(.39,.24,.13));
    a.rgb+=amber*fire*.048*spot(q-vec2(680,693),vec2(187,192));
    float occlusion=smoothstep(828.,1203.,q.y);
    a.rgb*=1.-occlusion*mix(.53,.26,smoothstep(541.,660.,q.x));
    a.rgb*=1.-.46*smoothstep(1010.,1085.,q.y)*(1.-smoothstep(560.,678.,q.x))*smoothstep(380.,489.,q.x);
    c=over(c,a);
    vec4 toy=plate(Horse,h/hs,1.56+.74*(1.-focus));
    toy.rgb=grade(toy.rgb,mix(.76,.33,winter))*(vec3(.35,.47,.66)+fire*vec3(.4,.28,.14)
             +.24*(1.-smoothstep(137.,924.,h.y)));
    toy.rgb*=1.-.39*smoothstep(823.,1058.,h.y);
    return over(c,toy);
}
// The last dry leaves. A turning plane foreshortens about its midrib as it falls.
vec3 leaves(vec3 c,vec2 p,float z,float offset){
    if(sec<8.25 || sec>13.25) return c;
    vec2 v=plane(p,z);
    for(int i=0;i<5;i++){
        float n=float(i)+offset;
        float a=hash(vec2(n,23.)),b=hash(vec2(n,84.)),w=hash(vec2(n,52.));
        float t=(sec-8.35-b*1.62)/(1.98+a*1.09);
        if(t<0. || t>1.)continue;
        float phase=8.*t+n*4.;
        vec2 centreLeaf=vec2(2390.-2880.*t+72.*sin(phase),91.+w*333.+t*210.+sin(phase*1.29)*81.);
        vec2 d=v-centreLeaf;
        float len=(14.+a*15.)*(z<1.?1.:.66);
        if(abs(d.x)>len*2. || abs(d.y)>len*2.)continue;
        float angle=.67*sin(phase)+2.6*t+.58*n;
        float roll=sin(phase*1.57);
        vec2 q=mat2(cos(angle),-sin(angle),sin(angle),cos(angle))*d/len;
        q.y+=.13*q.x*q.x;
        float breadth=.37*(.18+.82*abs(roll));
        float edge=abs(q.y)-breadth*(1.-abs(q.x)*abs(q.x))*(1.-.22*q.x);
        float signedDist=max(abs(q.x)-1.,edge);
        float aa=2.8/len;
        float opacity=1.-smoothstep(-aa,aa,signedDist);
        float spec=pulse(q.y,.039)+.42*pulse(edge,.087);
        vec3 colour=mix(vec3(.19,.052,.018),vec3(.59,.22,.046),a);
        colour*=.86+.33*roll+.2*noise(q*10.)-.33*step(0.,q.y);
        colour+=vec3(.48,.27,.086)*spec;
        colour*=.68+.5*pulse(v.x+v.y-1540.,288.);
        c=mix(c,colour,opacity*.88);
    }
    return c;
}
// Sunlight tracks from the far wall across the empty seat and dwindles to blue.
vec3 panes(vec3 c,vec2 p){
    if(sec<8.25 || sec>13.25)return c;
    vec2 q=plane(p,1.21);
    float moving=1.87*travel()-.11;
    float u=q.x+q.y*(.61+moving*.44)-2240.+moving*1390.;
    float streak=pulse(u,132.)+.56*pulse(u-233.,71.)+.39*pulse(u+244.,63.);
    float tint=pulse(sec-9.78,.77);
    float dusk=pulse(sec-10.87,.63);
    float ray=streak*pulse(sec-9.63,1.15);
    c*=vec3(1.)+vec3(.57,.335,.12)*ray+vec3(.11,.02,-.075)*tint-vec3(.53,.44,.34)*dusk;
    c+=vec3(.125,.077,.03)*ray;
    float winterRay=pulse(u-1500.,246.)*pulse(sec-11.87,.77);
    c+=winterRay*(.15+.38*c)*blue;
    return c;
}
// An optional opening for the narrator. Follow the amber flame into the rose window.
vec3 nave(vec2 p){
    float t=(sec+7.)/5.;
    float dolly=t*(1.3-.3*t);
    float focus=smoothstep(.085,.76,t);
    camera=mix(vec3(-46,-23,-.024),vec3(156,-41,.126),dolly);
    vec2 q=plane(p,2.3);
    vec2 uv=(q-centre)/vec2(2890,1209)+vec2(.621,.358);
    vec3 c=textureLod(Chapel,uv,3.84*(1.-focus)+.18).rgb;
    c*=vec3(.67,.76,.91)+.11*focus;
    c+=.42*dust(p,1.41,84.,1.44,5.);
    c=haze(c,p,1.14);
    c=thorns(c,plane(p,.88),vec2(1346,-72),1146.,3.64,true);
    c=stand(c,plane(p,.62),vec2(404,1682),1452.,10.,.85+3.58*focus);
    c+=.54*dust(p,.73,165.,1.92,4.);
    c=thorns(c,plane(p,.49),vec2(-281,-113),1180.,4.7,false);
    return c;
}
vec3 emptySeat(vec2 p){
    bool late=sec>8.;
    float t=late?clamp((sec-8.25)/5.,0.,1.):(narrated?(sec+2.)/5.875:sec/3.875);
    float slide=late?smoothstep(-.2,1.,t):1.-pow(1.-t,1.51);
    camera=late?mix(vec3(-30,45,.202),vec3(67,-35,-.134),slide)
               :mix(vec3(-171,147,.535),vec3(-29,12,.062),slide);
    float focus=late?1.18:1.-smoothstep(.1,.74,t);
    vec3 c=chapel(p,late?.62:mix(2.24,.64,slide));
    c=stand(c,plane(p,1.28),vec2(1648,633),385.,9.90,2.7);
    c=leaves(c,p,1.48,8.);
    c=haze(c,p,1.02);
    c+=.51*dust(p,1.30,93.,1.7,3.);
    c=objects(c,p,.68+focus*.76);
    c=panes(c,p);
    c=leaves(c,p,.82,1.);
    c+=.66*dust(p,.825,142.,2.,4.);
    c=stand(c,plane(p,.713),vec2(150,953),825.,12.34,3.45);
    c+=amber*(.053*snuff(12.34)+.049*snuff(13.17))*spot(p-vec2(265,352),vec2(450,592));
    c=thorns(c,plane(p,.629),vec2(1633,652),992.,4.8,true);
    c=thorns(c,plane(p,.641),vec2(-240,-4),911.,4.03,false);
    c+=.17*dust(p,.59,307.,4.7,1.);
    return c;
}

// The two sittings share the same eye line and pipe. No facial deformation.
vec3 watch(vec2 p,bool old){
    float t=old?(sec-13.25)/4.54:(sec-3.875)/4.375;
    float creep=old?smoothstep(-.12,1.09,t):t*(1.25-.25*t);
    camera=old?mix(vec3(71,22,.211),vec3(1,6,.032),creep)
              :mix(vec3(-23,5,.007),vec3(71,22,.211),creep);
    vec2 bg=plane(p,2.9);
    vec2 backUV=vec2(.963-bg.x*.000418,.03+bg.y*.00071);
    vec3 c=textureLod(Chapel,backUV,3.45).rgb*vec3(.72,.81,.97);
    c+=.45*dust(p,1.84,81.,1.86,4.);
    c+=blue*.17*spot(bg-vec2(768,310),vec2(606,585));
    vec2 q=(plane(p,1.)-vec2(-61,0))*(1536./2006.);
    vec4 a=old?plate(Winters,q/vec2(1536,1024),.04):plate(Father,q/vec2(1536,1024),.04);
    float breath=pulse(sec-5.29,.375);
    float warmth=old?0.:.92+.115*flicker+.1*breath-.32*smoothstep(7.55,8.8,sec);
    float through=smoothstep(13.21,14.7,sec);
    float lit=old?.42+.58*through:1.;
    float face=spot(q-vec2(967,383),vec2(218,302));
    float edge=spot(q-vec2(728,110),vec2(310,258));
    float bronze=spot(q-vec2(1193,365),vec2(366,180));
    float ray=spot(q-vec2(1080,338),vec2(325,215));
    vec3 exposure=mix(vec3(.48,.58,.75),vec3(.78,.78,.80),warmth);
    exposure+=.2*edge*blue+vec3(.09,.09,.09)*face;
    exposure+=warmth*(.14*face+.245*bronze)*amber;
    exposure+=old?through*ray*vec3(.26,.34,.39):vec3(0);
    float echo=pulse(sec-(old?16.21:4.07),.77);
    exposure+=bronze*echo*vec3(.17,.20,.22);
    a.rgb=grade(a.rgb,old?.71:.94)*exposure*lit;
    c=over(c,a);
    c*=1.-.25*smoothstep(482.,730.,q.y);
    // Very small reflections on the fillet of the horn and the wet lower lid.
    if(!old){
        vec2 d=q-vec2(981,375);
        c+=vec3(1.,.88,.62)*(pulse(sec-4.41,.36)+.38*breath)
            *(.56*spot(d,vec2(1.64,2.38))+.16*spot(d,vec2(5,6)));
    }
    float air=cloud(plane(p,.77)*.0026+vec2(sec*.058+1.95*travel(),sec*.028));
    c+=blue*air*(.102+.195*wind)*smoothstep(353.,860.,p.y);
    c+=.68*dust(p,.79,162.,1.78,6.)*(.21+.79*smoothstep(0.,225.,abs(q.x-974.)));
    c=stand(c,plane(p,.57),vec2(45,1251),1101.,9.56,4.11);
    c+=.19*dust(p,.52,302.,5.36,3.);
    return c;
}
void main(){
    vec2 p=gl_FragCoord.xy/res*frame;
    winter=smoothstep(8.1,12.94,sec);
    wind=smoothstep(6.87,9.94,sec)*(1.-smoothstep(10.18,12.97,sec));
    fire=1.-smoothstep(8.57,11.1,sec);
    flicker=flit(sec)+.52*wind*flit(1.9*sec);
    vec3 c;
    if(sec< -2.) c=nave(p);
    else if(sec<3.875 || (sec>=8.25 && sec<13.25)) c=emptySeat(p);
    else c=watch(p,sec>=13.25);
    Frag=vec4(c,1.);
}
