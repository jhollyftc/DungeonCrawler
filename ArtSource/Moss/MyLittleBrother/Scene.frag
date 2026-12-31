#version 330 compatibility
// My Little Brother. Authoring units are the native paint pixels, y down.
// The cells, focus tracks and shutter are independent of the output resolution.
uniform sampler2D Names,Reading,Held,Demand,Records,Defence,Accusation,Silence,Tender,After,Leave,Passage,Stair,Escape,Taken,Beg,Coins,Offer,Table;
uniform vec2 res;
uniform float sec;
float shotTime;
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
    float t=sat((shotTime-a)/(b-a));
    return mix(t,t*t*(3.-2.*t),.58);
}
vec2 plane(float depth){
    float z=1.+(zoom-1.)/depth;
    return mid+(p-mid)/z+drift/depth;
}
vec3 plate(sampler2D img,vec2 q,float blur){
    return textureLod(img,q/size,max(0.,blur)).rgb;
}
// Three layers of particles. Dust in the air changes direction when the door opens.
vec3 motes(float z,float pitch,float seed,vec3 color){
    vec2 q=plane(z)+vec2((5.+seed)*shotTime,9.*shotTime);
    q-=vec2(338.,-15.)*smoothstep(51.92,53.16,shotTime)/z;
    q+=vec2(16.*sin(.005*q.y+.68*shotTime+seed),11.*cos(.006*q.x-.43*shotTime));
    q=q/pitch+seed;
    vec2 i=floor(q);
    float a=hash(i), b=hash(i+19.16);
    vec2 loc=.5+.31*sin(vec2(a,b)*22.+vec2(.34,.41)*shotTime);
    vec2 d=(fract(q)-loc)*pitch;
    float rad=(.63+1.3*b)*(1.+abs(z-1.)*.65);
    d.x-=d.y*wind;
    float grain=spot(d,vec2(rad*(1.+wind*.79),rad*1.12))+.095*spot(d,vec2(rad*3.));
    return color*grain*(.34+.66*a)*(.52+.48*cos(15.*b+shotTime*(.42+.61*a)));
}
vec3 rays(vec2 q,float origin,float slope,float intensity){
    float x=q.x-origin-q.y*slope;
    float streak=.45*noise(vec2(x*.0118,shotTime*.063))+.35*noise(vec2(x*.047,.09*shotTime))+.2;
    float fog=noise(vec2((x-27.*shotTime)*.0036,q.y*.003+.07*shotTime));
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
    float t=shotTime+seed;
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

// All edits are keyed to 24 fps. Dolly tracks specify a point to keep in frame.
vec2 camera(float z,vec2 anchor){
    zoom=z;
    drift=(anchor-mid)*(1.-1./zoom);
    return plane(1.);
}
float flash(vec2 q,vec2 origin,float radius){
    vec2 g=q-origin;
    return spot(g,vec2(radius))+.27*spot(g,vec2(5.*radius,.32*radius));
}
vec3 lamp(vec3 c,vec2 q,vec2 w,float radius,float draft){
    float d=spot(q-w,vec2(650.,455.));
    c*=1.+(.071*light-.18*draft)*d;
    c+=amber*(.083+.021*light)*d;
    return taper(c,(q-w)/radius,.86,.17,draft);
}
vec3 shade(vec3 c,vec2 q,vec2 a){
    return c*(.974+(.077*light+.025*sin(1.55*shotTime))*spot(q-a,vec2(667.,515.)));
}
vec3 registerPage(bool insert){
    float t=insert?track(9.,12.28):track(.43,5.29);
    vec2 q=insert?camera(1.86+.35*t,vec2(1780.,799.)):camera(1.016+.097*t,vec2(800.+145.*t,186.));
    float focus=insert?abs(q.y-659.):abs(q.y-mix(203.,501.,t));
    vec3 c=plate(Names,q,.0044*max(focus-210.,0.));
    float stripe=q.x+.42*q.y-mix(820.,2290.,t);
    c*=.87+.04*light+.146*bell(stripe,511.);
    c+=vec3(1.,.55,.24)*.17*flash(q,vec2(1624.,598.),11.)*bell(shotTime-10.9,.27);
    // The underside of the leaf and its cast shadow pass over the names.
    if(!insert&&shotTime<1.){
        float fold=1610.*pow(max(1.-shotTime/.94,0.),2.)-58.-.092*q.y;
        float d=q.x-fold;
        float penumbra=36.+102.*(1.-track(0.,.78));
        c*=1.-.53*bell(d,penumbra);
        vec3 leaf=plate(Names,vec2(600.-d*.61,134.+q.y*.07),1.01)*vec3(.85,.73,.66);
        leaf*=.46+.81*bell(d+52.,74.)+.44*bell(d,3.);
        c=mix(leaf,c,smoothstep(-.77,.77,d));
    }
    return air(c,0.,.19);
}
vec3 reading(){
    float t=track(4.7,9.17);
    vec2 q=camera(1.038+.14*t,vec2(732.,265.));
    float rack=smoothstep(4.76,6.00,shotTime);
    float desk=smoothstep(520.,674.,q.y);
    vec3 c=plate(Reading,q,1.61*mix(1.-desk,desk,rack));
    c+=rays(q,1348.,-.47,.095);
    c=lamp(c,q,vec2(1696.,473.),1.03,.02);
    c+=.21*flash(q,vec2(739.,269.),4.)*bell(shotTime-7.55,.38);
    return air(c,.04,.58);
}
vec3 office(int visit){
    vec2 q;
    float draft=0.;
    float blur=0.;
    bool empty=visit==2;
    if(visit==0){
        float t=track(12.17,18.96);
        q=camera(mix(1.675,1.04,t),vec2(1830.,238.));
        float shoulder=1.-smoothstep(570.,1040.,q.x);
        blur=2.2*(1.-smoothstep(14.6,16.8,shotTime))*shoulder;
    }else if(!empty){
        q=camera(1.351+.068*track(23.3,25.19),vec2(218.,151.));
    }else{
        float t=track(51.85,54.75);
        q=camera(1.19-.175*t,vec2(321.,520.));
        draft=bell(shotTime-52.42,.33)*.94+.38*bell(shotTime-53.,.35);
        wind=draft*.75;
    }
    vec3 c=empty?plate(After,q,blur):plate(Held,q,blur);
    float moon=.095+.027*sin(shotTime*.84);
    c+=rays(q,1055.,-.51,moon);
    if(empty)c+=rays(q,129.,.33,.078*draft);
    c=lamp(c,q,vec2(881.,550.),.83,draft);
    return air(c,.08,.65+draft*.42);
}
vec3 sister(int shot){
    bool soft=shot>=3;
    vec2 q;
    if(shot==1)q=camera(1.048+.077*track(27.1,30.),vec2(680.,288.));
    if(shot==2)q=camera(1.106+.087*track(32.31,34.05),vec2(864.,242.));
    if(shot==3)q=camera(1.013+.074*track(38.,43.),vec2(965.,195.));
    if(shot==4)q=camera(1.156+.125*track(45.65,49.86),vec2(1150.,163.));
    vec3 c=soft?plate(Tender,q,0.):(shot==2?plate(Demand,q,0.):plate(Accusation,q,0.));
    if(!soft)c+=rays(q,1525.,-.34,.12);
    c=shade(c,q,vec2(1080.,362.));
    if(soft){
        // A wet lower lid catches the moving wick. Keep the eyes and features still.
        c+=vec3(1.,.88,.68)*flash(q,vec2(929.,262.),4.4)*(.14+.18*light+.32*bell(shotTime-47.63,.45));
        c+=.113*sky*spot(q-vec2(258.,209.),vec2(249.,283.));
    }
    return air(c,.035,.32);
}
vec3 brother(int shot){
    vec2 q;
    if(shot==4){
        q=camera(1.128-.10*track(25.,27.4),vec2(1193.,153.));
        vec3 c=plate(Records,q,0.);
        c=shade(c,q,vec2(1204.,515.));
        return air(c+rays(q,429.,.54,.065),0.,.46);
    }
    if(shot==0)q=camera(1.027+.066*track(21.4,23.57),vec2(987.,195.));
    if(shot==1)q=camera(1.175+.083*track(29.8,32.47),vec2(1147.,175.));
    if(shot==2)q=camera(1.015+.076*track(34.,36.),vec2(995.,464.));
    if(shot==3)q=camera(1.407-.081*track(42.98,45.87),vec2(1407.,300.));
    vec3 c=shot<2?plate(Defence,q,0.):plate(Silence,q,0.);
    c=shade(c,q,vec2(930.,475.));
    if(shot>=2)c*=.96-.088*bell(shotTime-35.1,.48);
    c+=rays(q,shot<2?45.:403.,.58,.099);
    return air(c,0.,.43);
}

// Three independently lit depths in the office doorway. The camera is in
// the office. The veil passes BEHIND the iron straps on the near face.
float profile(float y){
    // Left silhouette, from the back of her head down to the green velvet.
    if(y<222.)return 468.-76.*sqrt(sat(1.-pow(clamp(abs(y-225.)/66.,0.,1.),2.)));
    if(y<306.)return 392.+.005*(y-222.)*(y-222.);
    if(y<416.)return 374.+.0051*pow(max(0.,405.-y),2.)+3.3*cos(y*.097);
    if(y<610.)return 337.+.297*max(0.,551.-y)-5.*bell(y-551.,46.);
    return 339.-.303*(y-610.);
}
vec3 departure(){
    float t=track(49.72,51.96);
    float walk=6.28318*(shotTime-50.22)/.63;
    vec2 q=camera(1.32+.048*t,vec2(344.+14.*t,328.));
    vec2 d=q-vec2(80.*t,0.);
    float jamb=205.+4.*bell(d.y-165.,29.)+3.*bell(d.y-465.,25.);
    float front=1.-smoothstep(jamb-2.5,jamb+2.5,d.x);
    vec3 hall=plate(Passage,vec2(max(q.x,221.),q.y),.87);
    vec2 pos=vec2(475.-363.*t+5.*sin(walk*.5),413.+25.*t+4.2*cos(walk));
    vec2 v=(q-pos)/(1.-.153*t)+vec2(475.,413.);
    float left=profile(v.y);
    float right=471.+5.81*sqrt(max(0.,v.y-158.))+.275*(v.y-158.);
    right+=7.*smoothstep(303.,337.,v.y);
    right=min(right,623.-.00022*pow(max(0.,v.y-524.),2.));
    float s=smoothstep(427.,794.,v.y);
    v.x-=s*10.*sin(.5*walk+v.y*.006);
    float edge=max(left-v.x,v.x-right);
    float matte=(1.-smoothstep(-3.,4.,edge))*smoothstep(156.,164.,v.y);
    vec3 figure=plate(Leave,clamp(v,vec2(245.,110.),vec2(627.,808.)),.38+t*.61);
    figure*=mix(vec3(1.),vec3(.34,.5,.65),t);
    vec3 c=mix(hall,figure,matte);
    c+=sky*(.064+.063*t)*spot(q-vec2(346.,454.),vec2(177.,392.));
    vec3 door=plate(Passage,clamp(d,vec2(1.),size-1.),1.);
    c=mix(c,door,front);
    float pillar=633.-.00175*pow(max(0.,210.-q.y),2.)+2.5*sin(q.y*.043);
    c=mix(c,plate(Leave,q,1.05+.77*t),smoothstep(pillar-3.,pillar+3.,q.x));
    c*=1.-.25*t;
    return air(c,.04,.53);
}
vec3 upstairs(){
    float t=track(54.12,60.32);
    vec2 q=camera(1.033+.213*t,vec2(1604.,124.));
    float draft=.22+.24*bell(shotTime-55.6,.27)+.49*bell(shotTime-59.63,.53);
    wind=draft*.8;
    float shift=smoothstep(54.29,55.8,shotTime);
    float focus=mix(454.,1387.,shift);
    vec3 c=plate(Stair,q,smoothstep(426.,1160.,abs(q.x-focus))*1.37);
    c=lamp(c,q,vec2(1551.,216.),.829,draft);
    c*=.93+.11*light*spot(q-vec2(882.,501.),vec2(521.,320.));
    c+=rays(q,1889.,-.83,.094+.097*t);
    return air(c,.16,.64);
}
vec3 freedom(){
    float t=track(60.,63.19);
    vec2 q=camera(1.015+.125*t,vec2(1301.,289.));
    wind=1.22;
    vec3 c=plate(Escape,q,0.);
    vec2 v=q-vec2(1333.,70.);
    c+=vec3(.72,.89,1.)*spot(v,vec2(197.,141.))*(.12+.039*light);
    float field=smoothstep(504.,677.,q.y)*smoothstep(943.,978.,q.x)*(1.-smoothstep(1533.,1607.,q.x));
    float wave=noise(vec2(q.x*.009+.535*shotTime,q.y*.031-.41*shotTime));
    c+=c*field*.22*(wave-.5);
    // Candle lights in the valley, faint light moving through the mist.
    c+=amber*flash(q,vec2(1438.,416.),4.8)*(.16+.28*flit(shotTime*1.31));
    c+=.13*sky*bell(q.y-421.,100.)*smoothstep(945.,1007.,q.x)*(1.-smoothstep(1567.,1618.,q.x))*wave;
    return air(c,.08,.37);
}
vec3 arrest(){
    float t=track(63.,66.81);
    vec2 q=camera(1.015+.175*t+.022*bell(shotTime-63.27,.19),vec2(1012.,109.));
    float gate=smoothstep(65.58,65.88,shotTime);
    vec3 c=plate(Taken,q,0.);
    c+=rays(q,648.,.95,.24)*spot(q-vec2(964.,222.),vec2(446.,338.));
    c=shade(c,q,vec2(1682.,590.));
    float shadow=smoothstep(380.,1030.,q.x+2404.*gate-1080.);
    c*=mix(vec3(1.),vec3(.49,.57,.67),shadow);
    return air(c,.26,.56);
}
vec3 appeal(){
    float t=track(66.72,71.72);
    vec2 q=camera(1.022+.134*t,vec2(574.,236.));
    vec3 c=plate(Beg,q,0.);
    c=shade(c,q,vec2(965.,346.));
    c+=rays(q,77.,.76,.112);
    c+=flash(q,vec2(658.,448.),5.)*.29*bell(shotTime-69.83,.32);
    return air(c,.043,.49);
}
vec3 warden(bool both){
    float t=both?track(76.,83.56):track(71.57,73.75);
    vec2 q=both?camera(1.050-.041*t,vec2(1331.,544.)):camera(1.909+.083*t,vec2(1855.,13.));
    float sun=bell(shotTime-80.56,1.66);
    vec3 c=plate(Offer,q,0.);
    c=shade(c,q,vec2(1831.,246.));
    c+=rays(q,57.,1.43,.114);
    c+=sky*(.079*sun)*spot(q-vec2(917.,764.),vec2(222.,94.));
    c+=.234*flash(q,vec2(966.,747.),3.6)*sun;
    return air(c,.094,.59);
}
// Project the painted face and milled rim onto a solid coin. The lowest
// point of the tilted cylinder stays on the desk after the short bounce.
vec3 looseCoin(vec3 bg,vec2 q,float a,float blur){
    const float r=137.,h=26.;
    const vec3 eye=vec3(0.,.96,.28);
    float age=sat(a/.88);
    float roll=pow(1.-age,1.68);
    float tilt=.218*roll;
    float wobble=-.73+18.*age+17.*age*age;
    float hop=32.*max(0.,1.-pow(abs((a-.08)/.098),2.));
    vec3 n=vec3(sin(tilt)*vec2(cos(wobble),sin(wobble)),cos(tilt));
    float dx=115.*pow(1.-age,3.);
    vec3 center=vec3(1482.-dx,0.,r*sin(tilt)+h*cos(tilt)+hop);
    vec3 origin=vec3(q.x,.28*(q.y-650.),-.96*(q.y-650.))-center;
    vec2 s=q-vec2(center.x+19.+hop*.51,650.);
    float shadow=1.-smoothstep(.91,1.2,length(s/vec2(161.+hop*.22,47.+hop*.18)));
    bg*=1.-shadow*(.68-.011*hop);
    float ca=dot(n,eye);
    vec3 rim=normalize(cross(eye,n));
    vec3 front=cross(n,rim);
    float x=dot(rim,origin);
    float y=dot(front,origin);
    float depth=dot(n,origin);
    float chord=sqrt(max(0.,r*r-x*x));
    float level=depth+(chord-y)*ca/dot(eye,front);
    float sideAlpha=(1.-smoothstep(r-1.1,r+.6,abs(x)))*smoothstep(-h-.2,-h+1.,level)*(1.-smoothstep(0.,1.,level));
    float edge=x/r;
    vec2 uv=vec2(1482.+133.*edge,624.+38.4*sqrt(max(0.,1.-edge*edge))+clamp(-level,1.,24.));
    vec3 metal=plate(Coins,uv,blur);
    metal*=1.+roll*.29*cos(wobble-.6);
    bg=mix(bg,metal,sideAlpha);
    vec3 hit=origin-eye*(depth/ca);
    vec3 across=normalize(cross(vec3(0.,1.,0.),n));
    vec2 disk=vec2(dot(hit,across),dot(hit,cross(n,across)));
    float angle=.73*roll;
    disk=mat2(cos(angle),-sin(angle),sin(angle),cos(angle))*disk;
    vec3 face=plate(Coins,vec2(1482.,624.)+disk*vec2(.994,.274),blur);
    face*=1.+.32*roll*sin(wobble+.6);
    face+=vec3(1.,.92,.77)*.31*roll*bell(disk.x-123.*cos(wobble),35.);
    return mix(bg,face,1.-smoothstep(r-1.9,r+.5,length(disk)));
}
vec3 silver(){
    float t=track(73.58,76.22);
    vec2 q=camera(1.137-.104*t,vec2(1188.,558.));
    float focus=1.-smoothstep(73.58,73.91,shotTime);
    vec3 c=plate(Coins,q,1.56*focus);
    float edge=smoothstep(406.,620.,q.y);
    float a=shotTime-73.58;
    if(a<1.07 && q.x>1144. && q.y>420.){
        vec3 bare=mix(c,plate(Table,q,1.56*focus),smoothstep(1328.,1344.,q.x)*smoothstep(507.,553.,q.y)*(1.-smoothstep(1700.,1740.,q.x))*(1.-smoothstep(713.,759.,q.y)));
        c=mix(looseCoin(bare,q,a,focus),c,smoothstep(.84,1.07,a));
    }
    float sweep=q.x-826.-980.*a-.12*(q.y-530.);
    c+=vec3(.54,.57,.61)*c*c*edge*bell(sweep,146.);
    c+=vec3(.53,.62,.79)*flash(q,vec2(1041.,567.),9.)*bell(a-.21,.12);
    c+=vec3(.65,.70,.85)*flash(q,vec2(1457.,594.),6.)*bell(a-.68,.17);
    c*=.945+.048*light;
    return air(c,.06,.23);
}
// Return to the two entries from Eleanor's point of view.
vec3 children(){
    float move=track(35.84,39.68);
    vec2 q=camera(1.314+.071*move,vec2(1008.,310.));
    float edge=1.-smoothstep(112.,197.,q.y)+smoothstep(553.,682.,q.y);
    vec3 c=plate(Names,q,edge*3.95);
    float shade=q.x+.7*q.y-mix(2410.,-250.,track(38.04,39.42));
    c*=vec3(.95,.934,.928)*(.96+.052*light-.34*bell(shade,357.));
    c*=1.-.78*edge;
    return air(c,0.,.19);
}
void main(){
    float f=floor(sec*24.);
    // Resume the original motion and lighting cues after the 36-frame extension.
    shotTime=sec-(f>=952. ? 1.5 : 0.);
    p=gl_FragCoord.xy/res*size;
    light=flit(shotTime)+.27*flit(2.23*shotTime);
    wind=0.;
    vec3 c;
    if(f<116.)c=registerPage(false);
    else if(f<220.)c=reading();
    else if(f<293.)c=registerPage(true);
    else if(f<514.)c=office(0);
    else if(f<562.)c=brother(0);
    else if(f<602.)c=office(1);
    else if(f<654.)c=brother(4);
    else if(f<718.)c=sister(1);
    else if(f<777.)c=brother(1);
    else if(f<816.)c=sister(2);
    else if(f<861.)c=brother(2);
    else if(f<952.)c=children();
    else if(f<1066.)c=sister(3);
    else if(f<1132.)c=brother(3);
    else if(f<1232.)c=sister(4);
    else if(f<1285.)c=departure();
    else if(f<1340.)c=office(2);
    else if(f<1482.)c=upstairs();
    else if(f<1551.)c=freedom();
    else if(f<1637.)c=arrest();
    else if(f<1756.)c=appeal();
    else if(f<1802.)c=warden(false);
    else if(f<1863.)c=silver();
    else c=warden(true);
    Frag=vec4(c,1.);
}
