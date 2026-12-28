using UnityEngine;
using static UnityEngine.Mathf;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        // All five effects use the dungeon's existing dynamic mesh. Positions
        // depend on cast age, so no particle objects or timers survive a cancel.
        void RiteBand(Vector3 center,float radius,float height,float phase,Power power,float f)
        {
            if(f<.01f)return;
            var h=Y*height;
            var a=Radial(phase);
            for(int i=1;i<=48;i++){
                float angle=phase+i*(PI/24);
                var b=Radial(angle);
                var p=center+a*radius;
                var q=center+b*radius;
                float glow=.6f+.4f*Sin(3*angle+phase*4);
                Quad(p,p+h,q+h,q,Hue(power,.095f*f*(1+glow)));
                Line(p,q,.012f,Hue(power,f));
                if(i%4!=0)Line(p+h,q+h,.007f,Hot(power,f*(.32f+.47f*glow)));
                if(i%4==0){
                    var tangent=Vector3.Cross(Y,b)*Min(.048f,radius*.064f);
                    var v=q+h*.56f;
                    var tip=h*.33f;
                    var c=Hot(power,f*.9f);
                    Line(v-tip,v+tangent,.007f,c);
                    Line(v+tangent,v+tip,.007f,c);
                    Line(v+tip,v-tangent,.007f,c);
                    Line(v-tangent,v-tip,.007f,c);
                    if(i%8==0)Line(v-tip,v+tip*1.65f,.009f,c);
                    Glow(v,.14f,Hue(power,glow*f*.51f));
                }
                a=b;
            }
        }

        void ReleaseRite(ShrineNecromancer caster,Vector3 p,Vector3 hand,Power power,float age)
        {
            float r=caster.Area, life=1-Clamp01(age/.8f);
            bool ice=power==Power.Frost, drain=power==Power.Siphon;
            var strike=p+Y*(ice?.34f:.92f);
            float surge=1-Pow(1-Clamp01(age/.38f),3);
            // The warning's outer edge is the largest ring, including on a miss.
            RiteBand(p,r*(drain?1-.92f*surge:.22f+.78f*surge),
                .045f+.28f*life,age*3,power,life);
            if(!caster.Raising)ImpactBloom(new Spell{end=strike,power=power,secondary=true},age);
            if(caster.Raising) GraveRite(p,hand,power,age,life,caster.Recalling);
            else if(ice) RimeRite(p,r,age,life);
            else if(drain) HungerRite(strike,hand,age,life,caster.Drained);
            else StormRite(hand,strike,age);
        }

        // Break up the bolt at two scales. Hold each set of forks briefly so
        // the secondary crack reads as a second stroke in the same channel.
        void StormRite(Vector3 source,Vector3 dest,float age)
        {
            const Power power=Power.Storm;
            var delta=dest-source;
            var axis=delta.normalized;
            var side=Vector3.Cross(axis,Y).normalized;
            var high=Vector3.Cross(side,axis);
            float f=Clamp01(1-age/.35f)+.58f*Exp(-Abs(age-.16f)*32);
            if(f<=0)return;
            float seed=FloorToInt(age*21)*3.37f;
            int n=Clamp(CeilToInt(delta.magnitude*5),12,42);
            var prev=source;
            for(int i=1;i<=n;i++){
                float u=i/(float)n;
                float k=seed+i*14.3f;
                var offset=side*(Sin(k*3.3f)*.095f+.21f*Sin(11*u+seed))+
                           high*(Sin(k*9.4f)*.13f+.15f*Cos(u*15-seed));
                var q=source+delta*u+offset*Sin(PI*u);
                float width=(.012f+.01f*(1-u))*f;
                RayStroke(prev,q,width,power,f);
                if(i%2==1 && i<n-1){
                    var dir=side*Cos(k)+high*Sin(k);
                    var fork=q;
                    for(int j=1;j<=6;j++){
                        var tip=fork+axis*(.13f+.1f*Cos(j*18+k))+dir*(.15f+.092f*Sin(k+j*7))+
                            Y*(.104f*Sin(k+j*23));
                        RayStroke(fork,tip,.009f*f*(1-j*.12f),power,.8f*f,.73f);
                        fork=tip;
                    }
                }
                if(i%2==0)Glow(q,.185f,Hue(power,.084f*f));
                prev=q;
            }
            Glow(source,.24f,Hot(power,f*.24f));
        }

        // A dark blue face and a white edge make the silhouette readable
        // against luminous mist. Each crystal develops an independent fault.
        void RimeRite(Vector3 p,float radius,float age,float life)
        {
            const Power ice=Power.Frost;
            for(int i=0;i<20;i++){
                float angle=i*2.4f;
                var d=Radial(angle);
                var side=Vector3.Cross(Y,d);
                float variation=Abs(Sin(i*27.14f));
                float distance=radius*(.33f+.58f*variation);
                var root=p+d*distance;
                float visible=Clamp01(((root-eye).magnitude-.62f)*1.9f);
                if(visible<=0)continue;
                float growth=1-Pow(1-Clamp01((age-.065f*variation)*6.8f),3);
                float h=(.73f+1.02f*Abs(Cos(i*8.7f)))*growth*Clamp01((life-.06f*variation)*2.1f);
                var tip=root+h*(Y+d*(.13f+.24f*variation)+side*(.15f*Sin(31*i)));
                var edge=Vector3.Lerp(root,tip,.55f+.18f*Sin(13*i));
                var left=edge-side*(.105f*h);
                var rightEdge=edge+side*(.124f*h);
                var ridge=edge+d*(.14f*h);
                var width=side*h*.095f;
                float opacity=visible*Clamp01(life*3.6f);
                float light=Exp(-Abs(age-.275f)*14);
                var foot=root+d*(h*.086f);
                var deep=new Color(.045f,.26f,.56f,opacity);
                var bright=new Color(.15f,.62f+light*.22f,1.07f,opacity);
                Quad(root-width,left,ridge,foot,deep,1,14.5f);
                Quad(foot,ridge,rightEdge,root+width,bright,1,14.5f);
                Quad(left,tip,tip,ridge,bright,1,14.5f);
                Quad(ridge,tip,tip,rightEdge,deep,1,14.5f);
                Line(left,tip,.013f,Hot(ice,opacity),.2f);
                Line(ridge,tip,.021f,Hot(ice,opacity),.18f);
                Line(ridge,foot,.006f,Hue(ice,opacity*.73f),.06f);
                Glow(edge,h*.18f,Hue(ice,opacity*(.05f+.095f*light)));
                // A rolling bank of frost below the sight line.
                var fog=p+d*distance*Min(1,age*5)+Y*(.1f+.59f*age*variation);
                var w=right*(.43f+.55f*age);
                var b=up*(.29f+.4f*age);
                Quad(fog-w-b,fog-w+b,fog+w+b,fog+w-b,new Color(.36f,.78f,1.29f,opacity*.66f*life),1,-8);
            }
            for(int i=0;i<82;i++){
                var d=Radial(i*2.4f);
                float u=age-.09f*Abs(Sin(i*17))-(i%3==0?.21f:0);
                if(u<=0)continue;
                // Most of the small pieces clear the shield. The second spray
                // fans out as the high crack in the recording breaks away.
                float y=u*(5.7f+3.72f*Abs(Sin(i*21))-10.2f*u);
                if(y<=0)continue;
                var q=p+d*(radius*(.24f+.32f*Abs(Cos(i*5)))+u*1.74f)+Y*y;
                float f=Clamp01(life*3)*Clamp01(((eye-q).magnitude-.55f)*1.4f);
                var edge=(Y*Sin(i+u*12)+d*Cos(i+u*12))*(.032f+.084f*Abs(Sin(i*6f)))*f;
                Line(q,q+edge,.022f*f,Hot(ice,f),0);
                Line(q,q-edge*.68f,.022f*f,Hue(ice,f),0);
                if(i%4==0){
                    Glow(q,.115f,Hue(ice,f*.38f));
                    Line(q-right*.075f,q+right*.075f,.004f,Hot(ice,f*.8f));
                }
                if(u<.25f){
                    var streak=(d*1.74f+Y*(y/u-u*10.2f))*.038f;
                    Line(q,q-streak,.007f*f,Hue(ice,f*(1-u*4)),0);
                }
            }
        }

        void HungerRite(Vector3 p,Vector3 hand,float age,float life,bool connected)
        {
            const Power power=Power.Siphon;
            // A missed curse implodes in place. Only stolen life makes
            // the journey back up the mage's arm.
            float collapse=Clamp01(age/.42f);
            for(int i=0;i<28;i++){
                float angle=i*2.4f+collapse*2.4f;
                var v=Radial(angle)*(.87f+.27f*Sin(i*12))+Y*Sin(i*37)*.86f;
                var q=p+v*(1-collapse);
                float f=(1-collapse)*Clamp01(((q-eye).magnitude-.4f)*2);
                Line(q,q+v*.21f,.019f*f,Hot(power,.72f*f),0);
                Glow(q,.071f,Hue(power,.26f*f));
            }
            if(!connected)return;
            Vector3 axis=(hand-p).normalized;
            var side=Vector3.Cross(axis,Y).normalized;
            var high=Vector3.Cross(side,axis);
            for(int i=0;i<4;i++){
                var prev=p;
                for(int j=1;j<=32;j++){
                    float u=j/32f,a=u*9.7f+i*PI*.5f-age*13;
                    float bulge=Sin(u*PI);
                    var q=Vector3.Lerp(p,hand,u)+bulge*(Y*.28f+
                        (side*Sin(a)+high*Cos(a))*(.14f+.09f*Sin(u*11+i)));
                    float wave=Exp(-Abs(u-(age-.05f*i)*1.89f)*15);
                    float f=Clamp01(life*3)*Clamp01(((q-eye).magnitude-.42f)*1.6f);
                    Line(prev,q,.029f+wave*.05f,Hue(power,(.26f+wave*.24f)*f));
                    Line(prev,q,.006f+wave*.013f,Hot(power,(.63f+wave*.37f)*f));
                    Glow(q,.071f+.053f*wave,Hue(power,(.041f+.21f*wave)*f));
                    prev=q;
                }
            }
            Glow(hand,.32f,Hot(power,Exp(-Abs(age-.59f)*21)*.36f));
        }

        void GraveRite(Vector3 p,Vector3 hand,Power power,float age,float life,bool recall)
        {
            float surge=1-Pow(1-Clamp01(age/.45f),2);
            // Raise splits the seal from below. Recall closes two rings over
            // the fallen bones in time with the click of the joints.
            if(recall){
                float close=Clamp01(age/.36f);
                for(int i=-1;i<=1;i+=2)
                    RiteBand(p+Y*(.78f+i*(1-close)*.7f),.86f-.5f*close,.14f,
                        i*age*4,power,life);
                Glow(p+Y*.8f,.42f,Hot(power,.29f*Exp(-Abs(age-.36f)*16)));
            }else{
                RiteBand(p+Y*.05f,.79f*surge,.55f*life,age*-3,power,life);
                for(int i=0;i<11;i++){
                    var prev=p;
                    for(int j=1;j<=4;j++){
                        var q=p+Radial(i*2.4f+.2f*Sin(i+j*7))*(.24f*j*surge);
                        RayStroke(prev,q,.02f*life,power,life,.74f);
                        prev=q;
                    }
                }
            }
            for(int i=0;i<32;i++){
                float a=i*2.4f;
                float u=Clamp01(age*(1.38f+.72f*Abs(Sin(i*11))));
                float y=recall?Lerp(.22f+1.43f*Abs(Sin(i*2)),.68f,u):u*(1+1.4f*Abs(Cos(i*47)));
                var q=p+Y*y+Radial(a+u*(recall?3.4f:-.83f))*(recall?.87f-.7f*u:.7f-.23f*u);
                float f=Sin(u*PI)*life*1.6f;
                var v=Y*(.1f+.48f*Abs(Sin(i*72)));
                Line(q,q+v,.012f*f,Hue(power,f*.47f),0);
                if(i%3==0){
                    var feather=Vector3.Cross(Y,Radial(a))*.072f;
                    Line(q-feather,q+feather,.004f,Hot(power,f));
                    Line(q-Y*.11f,q+Y*.11f,.004f,Hot(power,f));
                }
                Glow(q,.109f,Hue(power,.19f*f));
                Glow(q,.037f,Hot(power,f));
            }
            var prevPoint=hand;
            for(int i=1;i<=24;i++){
                float u=i/24f;
                var q=Vector3.Lerp(hand,p+Y*.67f,u)+Sin(PI*u)*(.42f*Y+.085f*Radial(u*16-age*19));
                RayStroke(prevPoint,q,.018f*life,power,life);
                prevPoint=q;
            }
        }
    }
}
