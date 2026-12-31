#version 330 compatibility
// Beyond the Gate of Dawn. Painting space is 1939 x 811, top left origin.
// The children's cutouts are 1024 x 1536, premultiplied by the shared renderer.
uniform sampler2D Cup,Rose,Empty,Folio,Vale,Siblings,Walking,Door;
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
// Three depths of dust and drifting seed.
vec3 motes(float z,float pitch,float seed,vec3 color){
    vec2 q=plane(z)+vec2((5.+seed)*sec,9.*sec);
    q-=vec2(43.,-8.)*wind*sec;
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

const vec3 sun=vec3(1.,.782,.436);
vec2 camera(float z,vec2 center){
    zoom=z;
    drift=center-mid;
    return plane(1.);
}
float haze(vec2 q,vec2 origin,vec2 axis){
    vec2 v=q-origin;
    float x=dot(v,axis), y=dot(v,vec2(axis.y,-axis.x));
    float w=120.+max(x,0.)*.15;
    float curtain=noise(vec2(6.8*y/w,.067*sec))+.45*noise(vec2(23.*y/w,.19*sec));
    return bell(y,w)*(.42+.5*curtain)*(.75+.4*noise(q/209.+vec2(.07*sec,0.)));
}
vec3 dust(vec3 c,float power){
    return c+power*(motes(1.5,109.,1.,sun)+.7*motes(.7,165.,3.,sun)+.24*motes(.35,231.,7.,sky));
}
vec3 throne(){
    float pull=track(-.4,3.56);
    bool detail=sec>=80./24.;
    vec2 q=camera(1.18-.164*pull,mix(vec2(852.,451.),mid,pull));
    if(detail){
        // Match the flower on the bowl to the Chapel rose on the next cut.
        float z=2.14+.27*track(3.17,4.59);
        q=camera(z,vec2(520.,532.)+(mid-vec2(569.,396.))/z);
    }
    float far=smoothstep(850.,1160.,q.x);
    float focus=smoothstep(.79,2.36,sec);
    vec3 c=plate(Cup,q,detail?0.:mix(2.77*far,(1.-far)*2.24,focus));
    float shaft=haze(q,vec2(210.,0.),vec2(.755,.655));
    vec2 glint=q-vec2(679.,370.);
    c*=.94+(.23+.12*light)*shaft;
    c+=sun*(.091*shaft+(.65*spot(glint,vec2(18.,9.))+.19*spot(glint,vec2(182.,63.)))*bell(sec-1.,.54));
    c+=sun*spot(q-vec2(1388.,199.),vec2(58.,91.))*.096*bell(sec-2.62,.5);
    c+=sun*spot(q-vec2(519.,530.),vec2(16.))*bell(sec-4.42,.23)*.52;
    return dust(c,.21+.66*shaft);
}
vec3 glass(){
    float t=track(4.36,7.36);
    vec2 q=camera(1.133-.12*t,vec2(932.+37.*t,363.+42.*t));
    float radiance=smoothstep(4.53,6.7,sec);
    float r=length(q-vec2(576.,354.));
    vec3 c=plate(Rose,q,0.);
    float shafts=haze(q,vec2(906.,355.),vec2(.855,.52))*smoothstep(761.,1047.,q.x);
    float panes=(1.-smoothstep(256.,315.,r))*smoothstep(.24,.81,c.r);
    c*=.78+.22*radiance;
    c+=sun*(.53*panes*panes+.16*bell(r,320.)+.23*shafts)*(.09+.91*radiance);
    return dust(c,.27+.56*shafts);
}
vec3 chapel(){
    float t=track(6.7,9.61);
    vec2 q=camera(1.11-.063*t,vec2(1014.-50.*t,438.-34.*t));
    float shaft=haze(q,vec2(165.,18.),vec2(.868,.496));
    vec3 c=plate(Empty,q,.0023*max(0.,q.y-548.));
    // Dawn reaches the place occupied by the witness in the first film.
    float sweep=q.x-.92*q.y-mix(147.,747.,t);
    float wood=smoothstep(330.,511.,q.y);
    float pool=bell(sweep,457.)*(.6+.4*wood);
    c*=vec3(1.17,1.035,.93)+vec3(.94,.72,.36)*pool;
    c+=sun*(.13*shaft+pool*(.103+.10*shaft))+.052*sky*shaft;
    return dust(c,.22+.6*shaft+.49*pool);
}
vec3 names(){
    float t=track(9.08,12.4);
    vec2 q=camera(1.133-.104*t,vec2(911.+36.*t,386.+17.*t));
    float y=q.y-mix(202.,429.,t);
    vec3 c=plate(Folio,q,max(0.,abs(y)-mix(65.,330.,smoothstep(0.,.48,t)))*.006);
    float opening=smoothstep(9.15,11.51,sec);
    float edge=smoothstep(-190.,340.,q.x-.62*q.y-733.+1340.*opening);
    c*=mix(vec3(.43,.51,.61),vec3(.98,.99,1.),edge);
    c+=sun*.135*spot(q-vec2(777.,280.),vec2(620.,264.))*bell(sec-11.47,.68);
    c+=sun*.055*smoothstep(11.75,12.26,sec);
    return dust(c,.18);
}

// A breeze moves over the hill in successive rows, with still water glinting beyond.
vec3 landscape(vec2 q,float blur){
    float meadow=smoothstep(414.,656.,q.y)*smoothstep(62.,373.,abs(q.x-998.));
    float river=spot(q-vec2(1404.,379.),vec2(111.,47.));
    vec3 c=plate(Vale,q,blur);
    float stir=noise(vec2(.012*q.x-.98*sec,.065*q.y+.25*sec));
    c*=1.+meadow*.121*(stir-.48);
    float glint=smoothstep(.61,.94,noise(vec2(q.x*.067+sec*.36,q.y*.63+.78*sec)));
    c+=sun*river*glint*.47*smoothstep(.56,.94,c.g);
    float d=length(q-vec2(1272.,242.));
    c+=vec3(1.,.83,.54)*(.175*bell(d,242.)+.33*bell(d,35.));
    return c;
}
// Independent foreground stalks. Each stem has a fixed root and a flexible tip.
vec3 barley(vec3 c,float base,float span,float speed){
    vec2 v=p;
    float y=(base-v.y)/span;
    if(y<0.||y>1.32||abs(v.x-971.)<387.)return c;
    float x=v.x+drift.x*1.7;
    float w=sec*speed;
    float gust=sin(x*.007-.96*w)+.42*sin(x*.013-1.81*w);
    float curve=span*(.19+.087*gust);
    float u=x-y*y*curve-.29*y*span;
    float id=floor(u/23.);
    float seed=hash(vec2(id,base)), h=seed*.73+.38;
    float s=u-23.*(id+.5)-8.*sin(32.*seed);
    float t=y/h;
    float head=max(0.,1.-abs(t-.878)*8.2);
    float barb=abs(sin(56.*t+.4*abs(s)+seed*31.));
    float width=1.87*(1.-.51*t)+head*(2.3+3.8*barb);
    float b=(1.-smoothstep(width*.34,width+2.,abs(s)))*(1.-smoothstep(.97,1.04,t));
    vec3 stalk=mix(vec3(.195,.123,.035),vec3(1.,.78,.327),seed*.56+.47*head);
    return mix(c,stalk,.78*b*smoothstep(463.,798.,abs(v.x-970.)));
}
vec3 spirit(sampler2D film,vec3 c,vec2 uv,float lod,float presence,float release){
    vec4 body=textureLod(film,uv,lod);
    float halo=textureLod(film,uv,lod+3.6).a;
    float fine=textureLod(film,uv,lod+1.6).a;
    float n=noise(p*.014+vec2(-1.4,.43)*sec)*.7+noise(p*.038+vec2(-1.22,.72)*sec)*.3;
    float line=release*1.18-.81+.36*uv.y+(n-.5)*.51;
    float edge=bell(line,.219)*smoothstep(0.,.25,release)*(1.-smoothstep(.82,.99,release));
    float alpha=presence*(1.-smoothstep(-.285,.275,line));
    float rim=.45*max(0.,halo-body.a)+.76*max(0.,body.a-fine);
    vec3 shade=body.rgb*vec3(.88,.858,.91)+vec3(.057,.074,.091)*body.a;
    c=c*(1.-alpha*body.a)+shade*alpha;
    c+=sun*(rim*.7+.147*halo)*alpha;
    c+=vec3(1.,.891,.63)*(.193*edge*body.a+.108*edge*halo);
    return c;
}
vec3 waiting(){
    float t=track(12.12,15.54);
    vec2 q=camera(1.42-.162*t,vec2(1011.+77.*t,339.+11.*t));
    vec3 c=landscape(q,2.54-.51*t);
    // Stand just behind the children. Reveal Ada beside him, both edged by the same light.
    float s=1.329-.193*t;
    vec2 uv=((p-vec2(851.-178.*t,41.+16.*t))/s+vec2(512.,0.))/vec2(1024.,1536.);
    float ada=smoothstep(.50,.542,uv.x);
    float presence=mix(.824,.89,ada)*mix(1.,smoothstep(12.22,13.55,sec),ada);
    c=spirit(Siblings,c,uv,0.,presence,0.);
    c+=sun*spot(q-vec2(1272.,242.),vec2(258.,295.))*.139;
    return dust(c,.42);
}
vec3 clasp(){
    float t=track(15.1,17.72);
    // A single shared arc, not separate movement on the joined fingers.
    float phase=(sec-15.54)*6.83;
    vec2 q=camera(1.52,vec2(900.+64.*t,525.-20.*t));
    vec3 c=landscape(q,3.71);
    vec2 uv=((p-vec2(952.+72.*t+15.*sin(phase),396.-24.*t+11.*sin(phase*1.86)))/(2.16-.41*t)+vec2(480.,786.))/vec2(1024.,1536.);
    c=spirit(Walking,c,uv,0.,.925,0.);
    c+=sun*spot(uv-vec2(.499,.451),vec2(.056,.065))*(.085+.164*bell(t-.37,.23));
    return dust(c,.41);
}
vec3 hill(){
    float t=track(17.1,23.18);
    float free=smoothstep(17.49,22.53,sec);
    vec2 q=camera(1.215-.203*t,vec2(978.-6.*t,367.+38.*t));
    vec3 c=landscape(q,.08);
    // The crest remains fixed in the valley while the near grass passes the camera.
    vec2 uv=((q-vec2(968.,534.))/.276+vec2(512.,1475.))/vec2(1024.,1536.);
    c=spirit(Walking,c,uv,1.43,.865,free);
    float glow=bell(sec-20.36,1.01);
    c+=sun*spot(q-vec2(978.,308.),vec2(224.,281.))*.12*glow;
    float trail=spot(q-vec2(966.+146.*free,423.-259.*free),vec2(180.+90.*free,167.))*glow;
    c+=trail*1.12*motes(.92,33.,4.8,vec3(1.,.884,.59));
    c=barley(c,826.,155.,1.89);
    c=barley(c,913.,333.,1.51);
    return dust(c,.34);
}

// Projection of Elias onto the sunlit paving. Compress the silhouette with depth.
// Only the shadow crosses this shot. The column, door and paving never deform.
float oval(vec2 d,vec2 r,float width){return 1.-smoothstep(1.-width,1.+width,length(d/r));}
vec3 threshold(bool wide){
    float t=track(22.82,26.88),open=track(26.46,29.82);
    vec2 q=wide?camera(1.071-.066*open,vec2(969.,424.-18.8*open)):camera(2.47-.52*t,vec2(924.+19.*t,635.-42.*t));
    float breeze=noise(vec2(q.x*.008-.21*sec,.014*q.y+.09*sec));
    float stone=smoothstep(624.,693.,q.y);
    vec3 c=plate(Door,q,wide?0.:.49+1.43*(1.-smoothstep(475.,677.,q.y)));
    float sunlit=max(stone,smoothstep(340.,573.,abs(q.x-967.)));
    c*=1.+sunlit*(.12*breeze-.064);
    c+=sun*spot(q-vec2(978.,505.),vec2(28.,20.))*(.146+.054*light);
    if(!wide){
        float stepAhead=smoothstep(22.8,24.42,sec);
        float y=(q.y-704.+18.*stepAhead);
        float tilt=.56+.69*smoothstep(8.,151.,y);
        float x=(q.x-903.-50.*stepAhead+y*tilt)/(1.+.0019*max(-69.,y));
        vec2 v=vec2(x,y)+vec2(7.1,4.8)*(noise(q*.041)-.5);
        float head=oval(v,vec2(66.,36.),.193);
        head=max(head,oval(v-vec2(54.,8.),vec2(15.,11.),.43));
        float neck=oval(v-vec2(0.,37.),vec2(42.,27.),.16);
        float coat=oval(v-vec2(-3.,113.),vec2(185.,72.),.125);
        float back=oval(v-vec2(0.,178.),vec2(169.,112.),.08);
        float silhouette=1.-(1.-head)*(1.-neck)*(1.-coat)*(1.-back);
        float wisp=.67*noise(q*.029+vec2(-1.3,.73)*sec)+.33*noise(q*.091+vec2(-.9,1.2)*sec);
        float gone=smoothstep(24.3,26.44,sec);
        float dissolve=smoothstep(.06,.86,1.27*gone+.36*(wisp-.5)-.0031*y);
        c*=mix(vec3(1.),vec3(.308,.413,.579),silhouette*(1.-dissolve));
        c+=motes(1.,26.,.73,sun)*silhouette*bell(dissolve-.51,.4)*.78;
        c+=sun*.107*stone*gone;
    }else{
        c+=sun*(.086+.047*breeze)*haze(q,vec2(338.,37.),vec2(.689,.725))*sunlit;
    }
    return dust(c,.19+.31*sunlit);
}
void main(){
    p=gl_FragCoord.xy/res*size;
    light=flit(sec);
    wind=.26;
    float f=floor(sec*24.);
    vec3 c;
    if(f<108.)c=throne();
    else if(f<167.)c=glass();
    else if(f<222.)c=chapel();
    else if(f<292.)c=names();
    else {
        wind=.84;
        if(f<371.)c=waiting();
        else if(f<418.)c=clasp();
        else if(f<552.)c=hill();
        else c=threshold(f>=636.);
    }
    Frag=vec4(c,1.);
}
