#version 330 compatibility
// The white of the playable crossing resolves to the gold on the cup.
uniform sampler2D scan;
uniform vec2 res;
uniform float sec;
out vec4 Frag;
float grain(vec2 p) {
    vec3 v=fract(vec3(p.xyx+floor(sec*24.+.5)*11.)*vec3(.1031,.1030,.0973));
    v+=dot(v,v.yzx+33.33);
    return fract((v.x+v.y)*v.z)-.5;
}
vec3 glow(vec2 p,float mip){
    vec3 c=textureLod(scan,p,mip+log2(res.x/1920.)).rgb;
    return c*c;
}
void main(){
    vec2 uv=gl_FragCoord.xy/res;
    vec2 n=(uv-.5)*2.;
    vec3 c=textureLod(scan,uv,0.).rgb;
    c+=.056*glow(uv,2.)+.082*glow(uv,4.)+.108*glow(uv,6.);
    c*=1.-.312*smoothstep(.24,1.96,dot(n,n));
    c=max(vec3(0.),c-.014);
    c=min(c,vec3(.69))+.315*(1.-exp(-max(c-.69,0.)/.315));
    c+=vec3(.014,.020,.033)+.019*grain(gl_FragCoord.xy);
    float flare=1.-smoothstep(.12,1.26,sec);
    c=mix(c,vec3(1.,.99,.95),flare);
    c*=1.-smoothstep(28.42,29.75,sec);
    Frag=vec4(c,1.);
}
