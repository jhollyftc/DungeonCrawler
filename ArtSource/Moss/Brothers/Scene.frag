#version 330 compatibility
// Funeral sequence. Authoring units are the native paint pixels, y down.
// The cells, focus tracks and shutter are independent of the output resolution.
uniform sampler2D Rite,Empty,Reader,Witness,Thread,Vigil,Heard,Hush,Candles;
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
    q+=vec2(207.,-49.)*smoothstep(23.74,26.35,sec)/z;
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
vec3 funeral(){
    float t=track(0.,8.5), clear=smoothstep(.38,2.76,sec);
    zoom=mix(1.035,1.16,t);
    drift=mix(vec2(-24.,-3.),vec2(41.,-8.),t);
    vec2 q=plane(1.);
    float f=(1.-clear)*3.64;
    vec3 c=plate(Rite,q,f);
    c*=vec3(.85,.875,.956)+vec3(.043,.024,.012)*light;
    c+=rays(plane(2.),220.,.83,.078);
    c+=amber*spot(q-vec2(973,120),vec2(450.,300.))*(.035+.05*t);
    c+=amber*spot(q-vec2(397,449),vec2(255,258))*(.085+.022*light);
    c=taper(c,(q-vec2(307,456))/.365,7.,f*5.,0.);
    c=air(c,.55,1.);
    c=stand(c,vec2(226.-t*602.,278.+65.*t),1.04+.22*t,.17+clear*4.24,1.);
    return c;
}
// Empty is the clean plate behind the front pew. This split lets the sitter,
// the wooden rail and the distant windows cross the lens at different speeds.
vec3 pew(bool seated){
    float t=seated?track(16.,19.875):track(8.5,12.625);
    zoom=seated?1.069+.182*t:1.137-.068*t;
    drift=seated?mix(vec2(36,-5),vec2(128,-47),t):mix(vec2(74,14),vec2(35,-6),t);
    vec2 q=plane(1.),b=plane(1.7);
    float fall=seated?1.2*t:.32;
    // Keep the pew behind the shoulders on the sitter's plane. Recede into
    // the distant plate only above that rail, at the nave's vanishing point.
    vec2 farUV=mix(b,q,smoothstep(260.,441.,q.y));
    vec3 c=plate(Empty,farUV,fall);
    if(seated){
        // Keep the hood intact as the camera tracks past the rows.
        float y=q.y;
        float x0=1307.-sqrt(max(0.,1.-pow(abs((y-285.)/217.),2.)))*183.;
        float l=y<340.?x0:mix(1140.,909.,smoothstep(360.,680.,y));
        float r=y<340.?2615.-x0:mix(1480.,1654.,smoothstep(360.,680.,y));
        float edge=min(min(q.x-l+43.,r-q.x+38.),q.y-47.);
        float matte=smoothstep(-14.,14.,edge);
        vec3 man=plate(Witness,q,0.);
        man+=spot(q-vec2(1298.,244.),vec2(162.,233.))*amber*(.014+.021*light+.021*t);
        man+=vec3(.49,.385,.255)*spot(q-vec2(1267.,195.),vec2(2.1,1.65))*bell(sec-16.87,.64);
        c=mix(c,man,matte);
    }
    c+=rays(plane(2.8),52.,1.64,.17);
    vec2 rail=plane(.57);
    rail.y=683.+(p.y-(seated?674.+35.*t:667.+6.*t))/(1.+(zoom-1.)/.57);
    float mask=smoothstep(677.,687.,rail.y);
    c=mix(c,plate(Empty,rail,1.+fall),mask);
    c*=mix(vec3(.73,.8,.89),vec3(.92,.934,.98),seated?1.:0.);
    return air(c,.22,.72);
}
vec3 ask(){
    float t=track(12.625,16.);
    zoom=1.05+.077*t;
    drift=vec2(-30.+50.*t,-12.-23.*t);
    vec2 q=plane(1.);
    vec3 c=plate(Reader,q,0.);
    c*=vec3(.94,.924,.96)+vec3(.048,.031,.013)*light;
    c+=amber*spot(q-vec2(776.,419.),vec2(377.,236.))*(.031+.023*light);
    c=air(c,.31,.45);
    return stand(c,vec2(1812.+211.*t,519.-74.*t),1.83,5.06,.71);
}
vec3 name(){
    float t=track(19.875,23.25);
    zoom=mix(1.102,1.32,t);
    drift=mix(vec2(58,-16),vec2(-194,91),t);
    vec2 q=plane(1.);
    float tag=smoothstep(.06,.68,t);
    float d=smoothstep(0.,1.,(q.x-q.y*.92+75.)*.00116);
    float focus=abs(d-(1.-tag));
    vec3 c=plate(Thread,q,focus*2.29);
    c*=vec3(.97,.95,.955)+light*vec3(.032,.018,.011);
    c+=amber*spot(q-vec2(613.,593.),vec2(239.,142.))*(.078+.034*light);
    c*=1.-.4*smoothstep(21.83,23.53,sec);
    return air(c,.32,.41);
}
vec3 crack(bool last){
    float t=last?track(36.,39.5):track(23.25,26.25);
    zoom=last?1.34-.19*t:1.03+.108*t;
    drift=last?mix(vec2(224.,-62.),vec2(109.,-32.),t):mix(vec2(13.,-6.),vec2(-84.,14.),t);
    vec2 q=plane(1.);
    float shadow=last?1.-smoothstep(36.25,37.5,sec):smoothstep(23.72,25.4,sec);
    float focus=smoothstep(820.,1330.,q.x);
    float blur=last?1.-focus:abs(focus-smoothstep(23.56,24.38,sec));
    vec3 c=plate(Vigil,q,1.84*blur);
    vec2 wick=q-vec2(1393.,268.);
    c*=vec3(.39,.49,.623)+vec3(.092,.047,.013)*light;
    c+=amber*spot(wick-vec2(-21.,185.),vec2(341.,384.))*(.38+.041*light-.102*shadow);
    c+=amber*spot(q-vec2(1121.-114.*wind,653.),vec2(417.,67.))*(.13+.04*light);
    c+=sky*spot(q-vec2(309.,637.),vec2(234.,146.))*.085*(1.-shadow);
    c=taper(c,wick/1.71,.23,2.6*blur,wind);
    return air(c,.055,.44);
}
vec3 reply(){
    float t=track(26.25,30.625);
    zoom=1.055+.16*t;
    drift=mix(vec2(28.,-8.),vec2(-80.,-45.),t);
    vec2 q=plane(1.);
    vec3 c=plate(Heard,q,.38*(1.-t));
    float shiver=bell(sec-26.53,.6);
    c*=vec3(.93,.933,1.)+vec3(.088,.054,.022)*light;
    c+=vec3(1.,.85,.6)*(.28+.62*shiver)*(spot(q-vec2(756.,195.),vec2(2.6,1.5))+spot(q-vec2(946.,258.),vec2(1.8,1.4)));
    c+=sky*spot(q-vec2(985.,193.),vec2(210.,258.))*(.02+.037*shiver);
    c*=mix(vec3(1),vec3(.70,.81,.98),smoothstep(.15,1.,t));
    return air(c,.12,.39);
}
vec3 quiet(){
    float t=track(30.625,36.);
    zoom=1.042+.192*t;
    drift=mix(vec2(30,4),vec2(174,-21),t);
    vec2 q=plane(1.);
    vec3 c=plate(Hush,q,0.);
    float still=smoothstep(31.67,34.27,sec);
    c*=vec3(.95,.934,1.)+vec3(.054,.031,.011)*light*(1.-still);
    c*=mix(vec3(1.),vec3(.565,.702,.83),smoothstep(.17,1.,t));
    c+=spot(q-vec2(1240.,347.),vec2(248.,320.))*amber*(.057+.048*still);
    c*=1.-.36*still*(1.-spot(q-vec2(1242.,349.),vec2(412.,367.)));
    return air(c,.11,.37*(1.-still));
}
void main(){
    p=gl_FragCoord.xy/res*size;
    light=flit(sec)+.27*flit(2.23*sec);
    wind=smoothstep(23.87,24.89,sec)*(1.-smoothstep(36.,36.96,sec));
    vec3 c;
    if(sec<8.5)c=funeral();
    else if(sec<12.625)c=pew(false);
    else if(sec<16.)c=ask();
    else if(sec<19.875)c=pew(true);
    else if(sec<23.25)c=name();
    else if(sec<26.25)c=crack(false);
    else if(sec<30.625)c=reply();
    else if(sec<36.)c=quiet();
    else c=crack(true);
    Frag=vec4(c,1.);
}
