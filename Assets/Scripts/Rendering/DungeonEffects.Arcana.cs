using UnityEngine;
using static UnityEngine.Mathf;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        struct Spell
        {
            public Vector3 start,end,ground;
            public bool grounded, secondary;
            public float time,radius;
            public Power power;
            public WeaponDefinition.Edge edge;
        }
        readonly Spell[] spells=new Spell[32];
        int spellIndex;
        MeshFilter focusMesh;
        Light sourceLight, spellLight;
        float litAt=-10, litIntensity, launchAt=-10, charge, residual;
        Power launchPower, chargePower;

        static Color LightHue(Power power) => power switch
        {
            Power.Flame => new Color(1,.49f,.17f),
            Power.Frost => new Color(.22f,.81f,1),
            Power.Bloom => new Color(.29f,1,.56f),
            Power.Storm => new Color(.56f,.39f,1),
            _ => new Color(1,.19f,.13f)
        };

        void Illuminate(ref Light light,string label,Vector3 point,Power power,float range,float intensity)
        {
            if (intensity<.015f)
            {
                if (light) light.enabled=false;
                return;
            }
            if (!light)
            {
                var go=new GameObject(label);
                go.transform.SetParent(transform,false);
                light=go.AddComponent<Light>();
                PlayerExposure.Register(light);
                light.type=LightType.Point;
                light.shadows=LightShadows.None;
            }
            light.transform.position=point;
            light.color=LightHue(power);
            light.range=range;
            light.intensity=intensity;
            light.enabled=true;
        }

        internal void SporeFlash(Vector3 point)
        {
            RecordSpell(Power.Flame,point+Y*.24f,point,3.35f,WeaponDefinition.Edge.None);
            RefractBlast(point);
        }

        internal void WaterArc(Vector3 center,Vector3 point)
        {
            RecordSpell(Power.Storm,center+Y*.09f,point,0,WeaponDefinition.Edge.None);
        }

        void RecordSpell(Power power,Vector3 start,Vector3 end,float radius,WeaponDefinition.Edge edge)
        {
            bool beam=(end-start).sqrMagnitude>.01f;
            var spell=new Spell { power=power,start=start,end=end,radius=radius,time=Time.time,edge=edge };
            spell.secondary=beam && Time.time-launchAt<.04f;
            if (beam && radius>0 && Physics.Raycast(end+Y*.08f,-Y,out var hit,3.6f,
                Physics.DefaultRaycastLayers & ~(1<<LayerMask.NameToLayer("NPC")),QueryTriggerInteraction.Ignore))
            {
                spell.grounded=hit.normal.y>.65f;
                spell.ground=hit.point+Y*.065f;
            }
            spells[spellIndex++ % spells.Length]=spell;
            if (!Luminous(power)) return;
            // Keep the primary impact in charge of lighting during a chain or volley.
            if (Time.time-litAt<.07f && litIntensity>=10) return;
            litAt=Time.time;
            litIntensity=beam ? 68 : 2;
            if (beam)
            {
                launchAt=litAt;
                launchPower=power;
            }
            Illuminate(ref spellLight,"Arcane impact",end+(eye-end).normalized*.65f+Y*.18f,
                power,beam?10:2.5f,litIntensity);
        }

        void SpellLighting(float now)
        {
            // Bridge the release animation between the last charge frame and contact.
            residual=Max(charge,residual-Time.deltaTime*4);
            float pulse=Clamp01(1-(now-launchAt)/.46f);
            var pos=eye+Vector3.Cross(right,up)*(1.08f+pulse*.68f)+right*.24f+up*.17f;
            Illuminate(ref sourceLight,"Casting light",pos,residual>0?chargePower:launchPower,9,
                residual*(16+Sin(now*11)) + 30*pulse*pulse);
            if (!spellLight || !spellLight.enabled) return;
            float age=now-litAt;
            float k=Clamp01(1-age/(litIntensity>10?1.05f:.4f));
            float echo=litIntensity>10 && launchPower==Power.Storm ? Clamp01(1-Abs(age-.18f)*19)*.62f : 0;
            spellLight.intensity=litIntensity*(k*k*(.64f+.36f*Exp(-age*13))+echo);
            if (k<=0) spellLight.enabled=false;
        }

        static bool Luminous(Power power) => power is Power.Storm or Power.Flame or Power.Bloom or Power.Frost or Power.Siphon;
        static Color Hue(Power power,float opacity) => power switch
        {
            Power.Storm => new Color(.79f,.37f,3.1f,opacity),
            Power.Flame => new Color(3,.47f,.045f,opacity),
            Power.Bloom => new Color(.24f,1.25f,.38f,opacity),
            Power.Frost => new Color(.25f,1.45f,2.4f,opacity),
            Power.Siphon => new Color(2.1f,.06f,.14f,opacity),
            _ => new Color(.87f,.38f,.16f,opacity)
        };

        static Color Hot(Power power,float f) => power==Power.Flame ?
            new Color(4,2.4f,.56f,f) : Color.Lerp(Hue(power,f),new Color(2.5f,2.6f,3,f),.74f);

        void RayStroke(Vector3 a,Vector3 b,float w,Power power,float f,float taper=1)
        {
            var side=Vector3.Cross((b-a).normalized,(eye-a).normalized).normalized*w*9;
            Quad(a-side,a+side,b+side*taper,b-side*taper,Hue(power,.24f*f),1,12);
            Line(a,b,w*1.65f,Hue(power,.85f*f),taper);
            Line(a,b,w*.63f,Hot(power,f),taper);
        }

        // Two counter-rotating bands with pointed tracery and orbiting sparks.
        void Seal(Vector3 center,Vector3 x,Vector3 y,float size,float phase,Power power,float f)
        {
            Vector3 Unit(float a)=>x*Cos(a)+y*Sin(a);
            for(int j=0;j<72;j++)
            {
                float a=j*PI/36+phase, b=a+PI/36;
                Vector3 u=Unit(a),v=Unit(b);
                var p=center+size*u;
                var q=center+size*v;
                if(j%12<11) RayStroke(p,q,size*.009f,power,f);
                Line(center+size*.76f*u,center+size*.76f*v,size*.009f,Hue(power,.86f*f));
                if(j%3==0)
                {
                    var mid=center+size*.88f*u;
                    var cross=Unit(a+PI*.5f)*size*.044f;
                    var h=u*size*.068f;
                    Line(mid-h,mid+cross,.011f*size,Hot(power,f));
                    Line(mid+cross,mid+h,.011f*size,Hue(power,f));
                    Line(mid+h,mid-cross,.012f*size,Hue(power,f));
                    if(j%6==0) Line(mid-cross,mid-h,.012f*size,Hot(power,f));
                }
                if (j%12==0)
                {
                    var point=center+size*1.18f*u;
                    RayStroke(center+size*.75f*u,point,size*.024f,power,f,0);
                    Glow(p,size*.19f,Hue(power,.68f*f));
                    var inner=center+Unit(a-2*phase)*size*.76f;
                    Line(inner,center+Unit(a-2*phase+2*PI/3)*size*.76f,size*.009f,Hue(power,.84f*f));
                }
            }
        }

        void Gathering(Vector3 tip,float size,float now,Power power,float f)
        {
            Seal(tip,right,up,size*1.34f,now*.84f,power,f);
            for(int i=0;i<36;i++)
            {
                float t=Repeat(i*.618f+now*(.85f+i%4*.17f),1);
                float a=i*2.4f+t*2.6f;
                Vector3 At(float u,float angle)=>tip+(right*Cos(angle)+up*Sin(angle))*size*(.18f+2.1f*(1-u));
                var p=At(t,a);
                var c=Sin(t*PI)*f;
                Glow(p,size*.079f,Hue(power,c*.53f));
                Line(p,At(t+.045f,a+.11f),size*.016f,Hot(power,c),0);
            }
            Glow(tip,size*1.23f,Hue(power,.34f*f));
            Glow(tip,size*.31f,Hot(power,f));
            Line(tip,tip+right*size*1.66f,size*.017f,Hot(power,f),0);
            Line(tip,tip-right*size*1.66f,size*.017f,Hot(power,f),0);
        }

        void Conduit(Spell s,float age)
        {
            bool storm=s.power==Power.Storm;
            float f=Clamp01(1-age/(storm?.34f:.24f));
            if(f<=0) return;
            var delta=s.end-s.start;
            float span=Min(1,delta.magnitude*.32f);
            int steps=Clamp(CeilToInt(delta.magnitude*8),18,48);
            for(int strand=0;strand<3;strand++)
            {
                Vector3 last=s.start;
                for(int j=1;j<=steps;j++)
                {
                    float t=j/(float)steps;
                    float a=strand*PI+t*PI*4-age*16;
                    float noise=j*31.87f+strand*13+Mathf.Floor(age*18)*7;
                    var offset=storm ?
                        (right*Sin(noise*5.7f)+up*Cos(noise*7.21f))*(strand==0?.165f:.255f) :
                        (right*Cos(a)+up*Sin(a))*(strand==0?0:.135f);
                    var q=s.start+delta*t+offset*(Sin(t*PI)*span);
                    if(strand==0)
                    {
                        RayStroke(last,q,.018f*f,s.power,f);
                        if(j%2==0) Glow(q,.18f,Hue(s.power,.32f*f));
                    }
                    else Line(last,q,.007f*f,Hue(s.power,.78f*f));
                    last=q;
                }
            }
        }

        void ImpactBloom(Spell s,float age)
        {
            var power=s.power;
            var p=s.end;
            float scale=Clamp((p-eye).magnitude*.31f,.18f,1);
            if (s.secondary) scale*=.58f;
            float flash=Clamp01(1-age*4.8f);
            if (flash>0)
            {
                Glow(p,scale*1.22f,Hue(power,.23f*flash));
                Glow(p,scale*.32f,Hot(power,flash));
                for(int i=0;i<15;i++)
                {
                    float a=i*2.4f;
                    var d=right*Cos(a)+up*Sin(a);
                    RayStroke(p,p+d*scale*(.5f+.75f*Abs(Sin(i*7)))*(1-flash*.44f),
                        scale*.028f*flash,power,flash,0);
                }
            }
            for(int i=0;i<(s.secondary?22:74);i++)
            {
                float t=age*(.92f+Abs(Sin(i*3.22f))*1.32f);
                if(t>=1) continue;
                float f=1-t;
                var d=Radial(i*2.4f)*(.49f+Abs(Sin(i*4)))+Y*(Sin(i*16)+.48f);
                var q=p+scale*(d*(1-f*f*f)-Y*t*t*(power==Power.Flame?.13f:1.45f));
                Glow(q,scale*.09f*f,Hue(power,.58f*f));
                Line(q,q+scale*(d*.155f*f-Y*t*.085f)*f,.014f*f*scale,Hot(power,f),.1f);
            }
            if(power!=Power.Storm || age>.44f) return;
            for(int i=0;i<(s.secondary?3:7);i++)
            {
                float f=1-age/.44f;
                Vector3 last=p;
                var d=Radial(i*2.4f)+Y*Sin(i*13.91f);
                for(int j=1;j<=8;j++)
                {
                    float a=i*17+j*37+(s.secondary?24:0)+Mathf.Floor(age*16)*9;
                    var q=p+scale*(d*(j*.192f)+right*Sin(a)*.17f+up*Cos(a*3)*.18f);
                    RayStroke(last,q,.019f*f*(1-j*.082f),power,f,.76f);
                    last=q;
                }
            }
        }

        void Eruption(Spell s,float age)
        {
            float t=Clamp01(age/1.18f),f=1-t;
            var power=s.power;
            bool fire=power==Power.Flame, frost=power==Power.Frost;
            Vector3 basePoint=s.grounded?s.ground:s.end;
            float growth=1-Pow(1-Clamp01(age*3.5f),3);
            float radius=s.radius*.69f;
            if(s.grounded)
                Seal(basePoint,Vector3.right,Vector3.forward,radius*(.36f+.64f*growth),
                    age*.93f,power,Min(1,f*1.8f)*growth);
            for(int i=0;i<26;i++)
            {
                float a=i*2.4f;
                float variant=Abs(Sin(i*31.72f));
                float u=Clamp01((t-.09f*variant)*1.14f);
                if(u<=0 || u>=1) continue;
                float life=1-u;
                var dir=Radial(a);
                var root=basePoint+dir*radius*(.4f+.58f*variant);
                float visible=Clamp01(((root-eye).magnitude-.78f)*1.45f);
                if(visible<=0) continue;
                float h=(.54f+Abs(Sin(i*19)))*(1-Pow(life,14));
                if(frost)
                {
                    h*=Clamp01(life*2.4f);
                    var top=root+(Y+dir*.34f)*h;
                    var shoulder=Vector3.Lerp(root,top,.56f);
                    var x=Radial(a+PI*.5f)*h*.115f;
                    var ridge=shoulder+dir*h*.097f;
                    float opacity=visible*Clamp01(life*2);
                    Glow(shoulder,h*.35f,Hue(power,.11f*opacity));
                    arcane=false;
                    Quad(root,shoulder-x,top,ridge,new Color(.035f,.34f,.71f,opacity));
                    Quad(root,ridge,top,shoulder+x,new Color(.18f,1.08f,1.73f,opacity));
                    arcane=true;
                    Line(shoulder-x,top,.009f,Hot(power,opacity),.15f);
                    Line(ridge,top,.013f,Hot(power,opacity),.36f);
                }
                else if(fire)
                {
                    var q=Vector3.Lerp(s.end,root,1-Pow(life,7))+Y*(u*.9f+.23f*h);
                    float size=(.41f+.23f*variant)*life;
                    q+=Y*u*Sin(i*9)*.52f;
                    FlameCloud(q,size,size*(1+h*.58f),visible*life*life,i);
                    Glow(q,size*1.75f,Hue(power,.15f*visible*life));
                }
                else if(i<14)
                {
                    var last=root;
                    for(int j=1;j<=14;j++)
                    {
                        float v=j/14f;
                        var q=root+Y*(h*v*1.35f)+Radial(a+v*5+u*2)*v*.38f-dir*(v*v*.51f);
                        float width=(1-.84f*v)*.072f;
                        Line(last,q,width,new Color(.023f,.19f,.07f,visible*life),.92f);
                        Line(last,q,width*.35f,Hue(power,visible*life));
                        if(j%3==0)
                        {
                            var peak=q+Radial(a+j)*.22f+Y*.19f;
                            Line(q,peak,.046f,Hue(power,visible*life),0);
                            Line(q,peak,.012f,Hot(power,visible*life),0);
                            Glow(peak,.063f,Hue(power,visible*life));
                        }
                        last=q;
                    }
                }
                var mote=root+Y*(.14f+u*1.95f)+Radial(a+u*4)*.25f;
                Glow(mote,.044f,Hue(power,life*visible));
                Line(mote,mote+Y*.069f,.012f,Hot(power,visible*life),0);
            }
        }

        // UV band -4 selects animated fire in the shared transient shader.
        void FlameCloud(Vector3 p,float w,float h,float opacity,int seed)
        {
            var x=right*w;
            var y=up*h;
            Quad(p-x-y,p-x+y,p+x+y,p+x-y,new Color(seed*.57f,0,0,opacity),1,-4);
        }

        void DrawFocus(float now)
        {
            var grip=melee.Grip;
            if (!focusMesh || focusMesh.transform!=grip) focusMesh=grip.GetComponent<MeshFilter>();
            if (!focusMesh) return;
            ribbon.gameObject.layer=grip.gameObject.layer;
            var b=focusMesh.sharedMesh.bounds;
            var w=melee.Equipped;
            var power=w.power;
            charge=w.Casts?melee.Focus:0;
            if(charge>0) chargePower=power;
            bool bow=w.form==WeaponDefinition.Form.SpiritBow;
            arcane=true;
            if (!w.Casts)
            {
                BladeAura(grip,-b.min.z,w.Element,now);
                arcane=false;
                return;
            }
            Vector3 tip=grip.TransformPoint(0,0,bow?0:b.min.z*.83f);
            if (w.Casts)
            {
                if (bow && melee.BowRig)
                {
                    var nock=melee.BowRig.Nock;
                    float draw=melee.StringDraw;
                    tip=Vector3.Lerp(grip.position,melee.BowRig.Rest,draw);
                    if(draw>0)
                    {
                        var edge=(eye-nock).normalized*.009f;
                        RayStroke(nock+edge,melee.BowRig.StringEnd(true)+edge,.0016f,power,draw*.62f);
                        RayStroke(nock+edge,melee.BowRig.StringEnd(false)+edge,.0016f,power,draw*.62f);
                        var forward=(tip-nock).normalized;
                        var head=nock+forward*.62f;
                        RayStroke(nock,head,.005f,power,draw);
                        RayStroke(head-forward*.09f,head,.016f,power,draw,0);
                        Glow(head,.09f,Hue(power,draw));
                    }
                }
                float size=.04f+charge*.095f+.008f*Sin(8*now);
                Glow(tip,size*1.6f,Hue(power,.12f+charge*.08f));
                Glow(tip,size*.42f,Hue(power,.9f));
                Glow(tip,size*.17f,new Color(2,2,2,.88f));
                float held=Max(charge,residual*.8f);
                if (held>0 && chargePower==power)
                    Gathering(tip,size+.09f*Max(0,held-charge),now,power,held);
            }
            for(int i=0;i<13;i++)
            {
                float t=Repeat(now*(.87f+.08f*(i%4))+i*.618f,1);
                float a=i*2.4f+t*3;
                float fade=Sin(PI*t);
                Vector3 offset=Radial(a)*(.018f+t*.04f);
                var q=tip+offset*(1+charge)+Y*((t-.4f)*.13f);
                Glow(q,.008f*fade,Hue(power,fade*.85f));
                if (power==Power.Flame) Line(q,q+Y*.027f,.003f,Hue(power,fade*.54f),0);
            }
            arcane=false;
        }

        // Telegraph exactly the footprint used by ReleaseAttack. The outside
        // edge stays still while light travels toward the point of release.
        void MageWarning(ShrineNecromancer caster,Vector3 p,Vector3 hand,float now,float f)
        {
            var power=caster.Element;
            float t=caster.Phase,r=caster.Area;
            if(power==Power.Storm){
                var origin=caster.LaneStart+Y*.055f;
                var side=Vector3.Cross(Y,p-origin).normalized*r;
                for(int j=-1;j<=1;j+=2){
                    var a=origin+side*j;
                    var b=p+side*j;
                    Line(a,b,.009f,Hue(power,f*.63f));
                    var prev=a;
                    int count=Clamp(CeilToInt((b-a).magnitude*5),12,48);
                    float pulse=Mathf.Floor(now*12f);
                    for(int k=1;k<=count;k++){
                        float u=k/(float)count;
                        float flicker=Sin(pulse*7+k*47*j);
                        var v=Vector3.Lerp(a,b,u)+(.072f*side*flicker+Y*(.06f+.05f*Sin(pulse*5-k*23)))*Sin(u*PI);
                        float wave=Pow(.5f+.5f*Cos((u*2.7f-t*4)*2*PI),4);
                        RayStroke(prev,v,.005f+.005f*wave,power,f*(.45f+.55f*wave));
                        if(wave>.62f){
                            Glow(v,.12f,Hue(power,f*.55f));
                            Line(v,v+(Y+side*flicker)*(.06f+.12f*t),.006f,Hot(power,f*.8f),0);
                        }
                        prev=v;
                    }
                }
                // Faint filaments above the lane stay visible on uneven steps.
                for(int k=0;k<12;k++){
                    float u=Repeat(t*1.45f+k*.618f,1);
                    var v=Vector3.Lerp(hand,p+Y*.87f,u)+Radial(k*7+now*2)*.21f*Sin(u*PI);
                    Glow(v,.049f,Hue(power,f*.45f));
                    Line(v,v+(hand-v).normalized*.13f,.006f,Hot(power,f*.74f),0);
                }
            }else if(power==Power.Frost){
                for(int k=0;k<6;k++){
                    var d=Radial(k*PI/3);
                    var tip=p+d*r*.71f;
                    RayStroke(p+Y*.01f,tip,.011f,power,f);
                    for(int j=-1;j<=1;j+=2)
                        RayStroke(p+d*r*.44f,tip+Vector3.Cross(Y,d)*j*r*.16f,.011f,power,f,0);
                    Glow(Vector3.Lerp(tip,p,t),.18f,Hue(power,.62f*f));
                }
            }
            Glow(hand,.11f+.24f*t,Hue(power,f*(.31f+.12f*Sin(now*14))));
        }

        void DrawDeathRites(float now)
        {
            foreach(var caster in ShrineNecromancer.Active)
            {
                if(!caster || !caster.Palm || vertices.Count>27000 || (caster.Site-eye).sqrMagnitude>625)continue;
                var power=caster.Recalling?Power.Storm:caster.Element;
                float t=caster.Phase, strength=caster.Pose;
                var p=caster.Site+Y*.055f;
                var hand=caster.Palm.position+Y*.09f;
                float radius=caster.Area;
                arcane=true;
                float age=caster.After;
                float charge=strength*(1-Clamp01(age*5));
                if(charge>0){
                    Seal(p,Vector3.right,Vector3.forward,radius,now*.58f,power,charge*.7f);
                    Gathering(hand,.086f+.08f*Min(t,1),now,power,charge);
                    RiteBand(p,radius,.05f+.17f*t,now*.72f,power,charge*(.32f+.42f*t));
                }
                if(age<0) MageWarning(caster,p,hand,now,strength);
                else ReleaseRite(caster,p,hand,power,age);
                // The player can see the rising warning at the edge of the
                // screen even when looking straight ahead inside the circle.
                for(int i=0;i<32;i++){
                    float u=Repeat(i*.382f+now*(.72f+i%5*.06f),1);
                    float a=i*2.4f+t*.83f;
                    float height=(caster.Raising?1.28f:1.84f)*Min(t*1.45f,1);
                    var strand=p+Radial(a+u*.46f)*radius*(1-u*.17f)+Y*(u*height);
                    float opacity=charge*Sin(u*PI)*Clamp01(((eye-strand).magnitude-.42f)*2);
                    if(power==Power.Frost){
                        // Floating splinters build into the ice spikes at release.
                        var axis=(Y+Radial(a)*.46f)*(.058f+.034f*Sin(i*13));
                        Glow(strand,.078f,Hue(power,.24f*opacity));
                        Line(strand,strand+axis,.017f,Hot(power,.89f*opacity),0);
                        Line(strand,strand-axis*.68f,.017f,Hue(power,.62f*opacity),0);
                        continue;
                    }
                    if(power==Power.Storm && !caster.Raising){
                        if(opacity<=.02f)continue;
                        var bend=strand-Radial(a)*.04f-Y*.074f;
                        Line(strand,bend,.004f,Hot(power,.75f*opacity));
                        Line(bend,bend+Radial(i*2.4f)*.05f-Y*.087f,.004f,Hue(power,.75f*opacity),0);
                        Glow(strand,.054f,Hue(power,.27f*opacity));
                        continue;
                    }
                    Glow(strand,.049f,Hue(power,.21f*opacity));
                    var drift=Radial(a-1.57f)*.084f;
                    var tail=strand-Y*.12f+drift;
                    Line(strand,tail,.001f,Hue(power,.65f*opacity),8);
                    Line(tail,tail-Y*.14f+drift*.36f,.008f,Hue(power,.65f*opacity),0);
                    Glow(tail,.012f,Hot(power,.85f*opacity));
                }
                arcane=false;
            }
        }

        void DrawSpells(float now)
        {
            DrawDeathRites(now);
            SpellLighting(now);
            foreach(var s in spells)
            {
                float age=now-s.time;
                if(s.power==Power.None || age<0 || age>1.18f || vertices.Count>30000) continue;
                var p=s.end;
                var power=s.power;
                if(s.edge!=WeaponDefinition.Edge.None)
                {
                    arcane=true;
                    EdgeSparks(p,s.edge,age);
                    arcane=false;
                    continue;
                }
                bool frost=power==Power.Frost, fire=power==Power.Flame;
                if((s.start-p).sqrMagnitude>.01f && Luminous(power))
                {
                    arcane=true;
                    Conduit(s,age);
                    ImpactBloom(s,age);
                    if(s.radius>0) Eruption(s,age);
                    arcane=false;
                    continue;
                }
                if(age>.68f) continue;
                float t=age/.68f, fade=(1-t)*(1-t), flash=Clamp01(1-age*5);
                var core=new Color(2.2f,2.2f,2.5f,flash);
                float r=s.radius>0?1:.28f;
                Glow(p,r*(.4f+age),Hue(power,.54f*fade));
                Glow(p,r*.29f*flash,core);
                if (s.radius>0 && power==Power.Rupture)
                {
                    for(int i=0;i<26;i++)
                    {
                        float a=i*PI/13;
                        var origin=p+Radial(a)*s.radius*(1-Pow(1-t,5));
                        Line(origin, origin+Y*(.11f+Abs(Sin(i*17))*.35f)*fade,
                            .054f*fade,new Color(.67f,.4f,.21f,fade),.01f);
                        Glow(origin,.23f*fade,new Color(1.8f,.72f,.19f,.62f*fade));
                    }
                }
                for(int j=0;j<12;j++)
                {
                    float a=j*2.4f, life=Clamp01(t*(1+.8f*Abs(Cos(j*7))));
                    if(life>=1) continue;
                    var velocity=Radial(a)*(.37f+.6f*Abs(Sin(a*8)))+Y*(Sin(a*5)+(fire?.78f:.22f));
                    var q=p+r*velocity*(1-Pow(1-life,3))-Y*(fire?.15f:1)*life*life*r;
                    float f=(1-life);
                    Line(q,q+velocity*(f*(frost?.16f:.075f)*r),r*f*(frost?.025f:.011f),Hue(power,f),.03f);
                    Glow(q,r*f*(fire?.095f:.038f),Hue(power,.55f*f));
                    if(fire) Glow(q,r*.024f*f,new Color(3,1.7f,.3f,f));
                }
            }
        }
    }
}
