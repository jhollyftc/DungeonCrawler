using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        struct Drop
        {
            public Vector3 start, velocity;
            public float born, life, radius, tail, shade;
        }
        struct Stain
        {
            public Vector3 center, along;
            public bool goblin;
            public float born, size, seed;
        }
        // Airborne drops and long-lived spatters have separate budgets. A new
        // burst can replace old drops without clearing the floor mid-fight.
        readonly Drop[] blood = new Drop[512];
        readonly Stain[] stains = new Stain[128];
        int nextDrop, nextStain;

        void Bleed(Vector3 point, Vector3 feet, Vector3 cut, float force, bool lethal, DamageType type,bool goblin)
        {
            bool pierce = type == DamageType.Projectile;
            var outward = (point-feet).normalized;
            outward.y=0;
            if (outward.sqrMagnitude<.01f) outward = -cut;
            outward.Normalize();
            var across = Vector3.Cross(Y,outward).normalized;
            bool finishingCut = lethal && type == DamageType.Melee;
            bool thrust = finishingCut && Vector3.Dot(cut,outward)<-.84f;
            int jets = lethal ? 9 : pierce ? 4 : force>.9f ? 7 : 5;
            float size = force*(lethal ? 1.22f : pierce ? .76f : 1);
            for (int j=0;j<jets;j++)
            {
                // Coherent streams sheared by the blade, then fine satellite
                // droplets. The second pulse on a lethal cut is shorter.
                bool late = lethal && j>=6;
                float delay = late ? .105f+Sample()*.08f : Sample()*.028f;
                float fan = (j%2==0 ? 1 : -1)*(.38f+Sample());
                var axis = cut*(pierce ? -.55f : j%4==0 ? -.51f : .93f)
                    + across*fan*(pierce ? .35f : .75f) + outward*(.34f+Sample()*.52f)
                    + Y*(Sample()*1.62f-.46f);
                var v = axis.normalized*((late ? 1.12f : 1.78f)+Sample()*2.12f)*Min(1.2f,size);
                var start = point+across*((Sample()-.5f)*.13f)+Y*((Sample()-.5f)*.13f);
                // The second pulse follows the blade out. A thrust releases
                // back through the entry point as the weapon pulls free.
                if (late && finishingCut)
                {
                    float phase = (j-6)*.5f;
                    var exit = thrust ? outward : cut;
                    delay = (thrust ? .19f : .066f) + phase*.075f;
                    start += exit*(thrust ? .045f : .08f+.18f*phase);
                    start.y = Max(feet.y+.04f,start.y);
                    v = (exit + across*(fan*.27f) + Y*(phase-.26f)).normalized
                        * (thrust ? 1.85f : 3.1f+phase);
                }
                int count = lethal ? 12 : 9;
                for (int k=0;k<count;k++)
                {
                    bool stream=k<3;
                    float spread=stream ? .13f : .84f;
                    var scatter = (Radial(Sample()*2*PI)+Y*(2*Sample()-1))*spread;
                    var velocity = v*(stream ? 1-.21f*k : .32f+Sample()*.85f) + scatter;
                    var born = Time.time+delay+(k==0 ? 0 : Sample()*.049f);
                    float height = Max(.02f,start.y-feet.y);
                    float flight = (velocity.y+Sqrt(velocity.y*velocity.y+19.62f*height))/9.81f;
                    float radius = size*(stream ? .013f+Sample()*.019f : .003f+.008f*Sample());
                    blood[nextDrop] = new Drop {
                        start=start, velocity=velocity, born=born,
                        radius=radius, life=Min(flight,stream ? .83f : .28f+Sample()*.31f),
                        tail=stream ? .033f+Sample()*.056f : .009f+Sample()*.021f,
                        shade=.084f+Sample()*.184f
                    };
                    nextDrop=(nextDrop+1)%blood.Length;
                    if(k==0 && flight<.83f)
                        Spatter(start,velocity,flight,feet.y,born+flight,radius*3.3f,goblin);
                }
            }
            if (lethal) Spatter(point,cut*.3f,.55f,feet.y,Time.time+.56f,.182f*size,goblin);
        }

        void Spatter(Vector3 start, Vector3 v, float flight, float floor, float born, float radius,bool goblin=false)
        {
            var p=start+v*flight;
            p.y=floor;
            // Only mark real floor tiles. Reject gaps, stairs and paths through
            // the dungeon shell. Sample the baked stone height once per stain.
            if (!Floor(ref p) || Abs(p.y-floor)>.19f ||
                Physics.Linecast(start,p+Y*.11f,1,QueryTriggerInteraction.Ignore)) return;
            var along = Vector3.ProjectOnPlane(v,Y).normalized;
            if (along.sqrMagnitude<.1f) along=Radial(Sample()*PI);
            stains[nextStain]=new Stain { center=p+Y*.006f, along=along, born=born,
                size=radius, goblin=goblin, seed=Sample()*6.28f };
            nextStain=(nextStain+1)%stains.Length;
        }

        void DrawBlood(float now)
        {
            DrawWounds(now);
            foreach (var mark in stains)
            {
                float t=now-mark.born;
                if (mark.size<=0 || t<0 || t>16 || (eye-mark.center).sqrMagnitude>81) continue;
                float s=mark.size*(.32f+.68f*SmoothStep(0,1,Min(1,t*(mark.size>.19f ? 1.15f : 7))));
                var tint=new Color(mark.goblin?.026f:.059f,.0012f,.0024f,.77f*(1-InverseLerp(11,16,t)));
                var x=mark.along*s;
                var z=Vector3.Cross(Y,x)*.63f;
                var a=x*(1+.23f*Sin(mark.seed));
                for(int i=1;i<=14;i++)
                {
                    float angle=i*(2*PI/14);
                    var b=(x*Cos(angle)+z*Sin(angle))*(1+.19f*Sin(mark.seed+angle*5)+.085f*Sin(angle*3));
                    Quad(mark.center,mark.center+a,mark.center+b,mark.center,tint);
                    if(i%3==0)
                    {
                        var dot=mark.center+b*(1.27f+.51f*Abs(Cos(i+mark.seed)));
                        Quad(dot-x*.17f,dot+z*.12f,dot+x*.17f,dot-z*.12f,tint);
                    }
                    a=b;
                }
            }
            foreach (var d in blood)
            {
                float t=now-d.born;
                if (t<0 || t>=d.life) continue;
                var p=d.start+t*(d.velocity-Y*(4.905f*t));
                float near=InverseLerp(.12f,.72f,(eye-p).sqrMagnitude);
                if (near<=0 || (eye-p).sqrMagnitude>196) continue;
                float age=t/d.life;
                float fade=near*(1-InverseLerp(.84f,1,age));
                float r=d.radius*(1-.68f*age)*(.5f+.5f*near);
                var c=new Color(d.shade,.002f,.004f,fade);
                float back=Max(0,t-d.tail*(1-age));
                var q=d.start+back*(d.velocity-Y*(4.905f*back));
                var middle=(q+p)*.5f+Y*(1.226f*(t-back)*(t-back));
                var axis=Vector3.ProjectOnPlane(d.velocity-Y*(9.81f*t),eye-p).normalized;
                var side=Vector3.Cross(axis,(eye-p).normalized)*r;
                var cap=axis*r;
                // Rounded heads, narrowing necks and a small wet highlight.
                var neck=middle+side*(.44f*Sin(d.shade*81+t*14));
                Quad(q-side*.08f,q+side*.08f,neck+side*.28f,neck-side*.28f,c);
                var shoulder=p-cap*.55f;
                Quad(neck-side*.28f,neck+side*.28f,shoulder+side*.74f,shoulder-side*.74f,c);
                // Overlap the stream with a rounded head.
                if(d.tail<.032f)
                    Glow(p,r*1.74f,c);
                else
                {
                    Quad(shoulder-side*.74f,shoulder+side*.74f,p+side,p-side,c);
                    Quad(p-side,p+side,p+side*.86f+cap*.48f,p-side*.86f+cap*.48f,c);
                    Quad(p-side*.86f+cap*.48f,p+side*.86f+cap*.48f,p+side*.52f+cap*.87f,p-side*.52f+cap*.87f,c);
                    Quad(p-side*.52f+cap*.87f,p+side*.52f+cap*.87f,p+cap,p+cap,c);
                }
                if (d.tail>.032f)
                {
                    Line(p-side*.6f,neck-side*.22f,r*.21f,new Color(.042f,.001f,.003f,fade*.65f),.31f);
                    Glow(p+up*r*.28f-right*r*.27f,r*.41f,new Color(.72f,.096f,.066f,.78f*fade));
                    if(t<.085f) Glow(middle,r*3.6f,new Color(.13f,.001f,.003f,.21f*near*(1-t/.085f)));
                }
            }
        }
    }
}
