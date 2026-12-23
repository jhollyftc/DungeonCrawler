using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        struct Splash
        {
            public Vector3 p,vel;
            public float start,radius,floor;
            public bool venom;
        }
        struct Thread
        {
            public Vector3 a,b;
            public float start;
            public bool impact;
        }
        readonly List<Splash> splashes=new();
        readonly List<Thread> silk=new();
        readonly List<(Vector3 top,Vector3 end)> strands=new();
        internal void Dragline(Vector3 top,Vector3 end)=>strands.Add((top,end));
        internal void SilkTrail(Vector3 a,Vector3 b,bool impact)=>
            silk.Add(new Thread{a=a,b=b,start=Time.time,impact=impact});
        internal void EggSplash(Vector3 p,float radius,Vector3 dir)=>
            splashes.Add(new Splash{p=p,vel=dir.normalized*.64f,start=Time.time,radius=Clamp(radius,.13f,.52f),floor=p.y-radius+.016f});
        internal void VenomSpray(Vector3 p,Vector3 dir)=>
            splashes.Add(new Splash{p=p,vel=dir*1.25f,start=Time.time,radius=.095f,floor=p.y-.17f,venom=true});

        void DrawSpiderEffects(float now)
        {
            foreach(var strand in strands){
                Line(strand.top,strand.end,.009f,new Color(.79f,.84f,.88f,.85f));
            }
            strands.Clear();
            for(int i=silk.Count-1;i>=0;i--){
                var s=silk[i];
                float age=now-s.start;
                if(!s.impact || age>.33f)silk.RemoveAt(i);
                if(age>.33f)continue;
                float fade=s.impact?1-age/.33f:1;
                Vector3 axis=(s.b-s.a).normalized;
                Vector3 across=Vector3.Cross(axis,Y).normalized;
                if(across.sqrMagnitude<.01f)across=right;
                var vertical=Vector3.Cross(across,axis);
                Color silkColor=new(.55f,.63f,.65f,.67f*fade);
                // A taut leader with two slack filaments. Let the broken tether sag.
                for(int k=0;k<3;k++){
                    var p=s.a;
                    for(int j=1;j<=16;j++){
                        float u=j/16f, bow=Sin(PI*u);
                        float a=u*13+k*2.1f-now*16;
                        var q=Vector3.Lerp(s.a,s.b,u)+bow*((.01f+k*.015f)*
                            (across*Cos(a)+vertical*Sin(a*1.4f))-Y*(.045f+age*age*4));
                        Line(p,q,(k==0?.009f:.004f)*fade,silkColor);
                        p=q;
                    }
                }
                // Unaligned coils, each looping along a different axis, form the bolus.
                for(int k=0;k<9;k++){
                    float seed=k*2.39996f, radius=.071f+.035f*Sin(7*seed);
                    float shade=.69f+.26f*Sin(seed*3.7f);
                    Color fibre=new(.55f*shade,.63f*shade,.65f*shade,fade*(.57f+.21f*Cos(seed)));
                    var radial=across*Cos(seed)+vertical*Sin(seed);
                    var tangent=vertical*Cos(seed)-across*Sin(seed);
                    var prev=s.b;
                    for(int j=1;j<=18;j++){
                        float u=j/18f,a=u*PI*2+seed+now*11;
                        float depth=.115f+.11f*Cos(a)+.035f*Sin(3*a+seed);
                        var q=s.impact
                            ?s.b+(radial*(u*(.2f+age*.38f+.055f*Sin(seed*5)))+tangent*(.028f*Sin(u*11+seed)*u))
                            :s.b+(radial*(radius*Sin(a))+tangent*(.048f*Cos(2*a+seed)))*(1-1.75f*depth)
                                -axis*depth*(1.35f+.37f*Sin(seed));
                        Line(prev,q,(.007f+.003f*Cos(seed+a))*fade,fibre);
                        prev=q;
                    }
                }
            }
            for(int i=splashes.Count-1;i>=0;i--){
                var s=splashes[i];
                float t=now-s.start;
                if(t>(s.venom?.62f:3.4f)){splashes.RemoveAt(i);continue;}
                if((eye-s.p).sqrMagnitude>100 || vertices.Count>32000)continue;
                float size=s.radius;
                for(int j=0;j<(s.venom?16:57);j++){
                    Vector3 dir=Radial(j*2.4f);
                    float r=size*(.073f+.046f*Sin(47*j));
                    var v=s.vel+dir*(.44f+.88f*(1+Sin(j*51)))*Sqrt(size*2)+Y*(.6f+1.36f*Cos(j*21));
                    var p=s.p+dir*size*.39f+v*t-Y*(5.8f*t*t);
                    var tint=s.venom?new Color(.38f,.64f,.033f):j%4==0?new Color(.56f,.44f,.26f):new Color(.27f,.32f,.067f);
                    if(p.y<s.floor){
                        if(s.venom)continue;
                        float land=(v.y+Sqrt(v.y*v.y+23.2f*(s.p.y-s.floor)))/11.6f;
                        p=s.p+dir*size*.39f+v*land;p.y=s.floor;
                        var side=Vector3.Cross(Y,dir);
                        r*=SmoothStep(1,0,(t-2)/1.4f);
                        tint.a=.71f;
                        Vector3 Rim(float a)=>p+dir*(r*1.68f*Cos(a))+side*(r*Sin(a));
                        for(int n=0;n<10;n+=2){
                            float angle=n*PI/5;
                            Quad(p,Rim(angle),Rim(angle+PI/5),Rim(angle+2*PI/5),tint);
                        }
                        continue;
                    }
                    var tail=(v-Y*11.6f*t).normalized*r;
                    if(j%4==0 && !s.venom){
                        var edge=dir*Cos(t*19)+Y*Sin(t*19);
                        Quad(p-edge*r*2,p+right*r,p+edge*r*2,p-up*r,tint);
                    } else {
                        // Round beads with a darker underside and a small wet highlight.
                        Vector3 axis=Vector3.ProjectOnPlane(tail,(p-eye).normalized).normalized;
                        Vector3 cross=Vector3.Cross(axis,(p-eye).normalized);
                        Vector3 Edge(float a)=>p+r*(axis*(Cos(a)*1.37f)+cross*Sin(a));
                        for(int n=0;n<8;n+=2){
                            float a=n*PI/4;
                            var wet=tint*(.76f+.25f*Vector3.Dot((Edge(a+PI/4)-p).normalized,up));
                            wet.a=1;
                            Quad(p,Edge(a),Edge(a+PI/4),Edge(a+PI/2),wet);
                        }
                        Glow(p+up*r*.37f-right*r*.16f,r*.45f,new Color(.94f,1,.68f,.85f));
                    }
                    if(t<.14f && j%4==1)Line(s.p,p,r*.45f*(1-t/.14f),tint,.12f);
                }
            }
        }
    }
}
