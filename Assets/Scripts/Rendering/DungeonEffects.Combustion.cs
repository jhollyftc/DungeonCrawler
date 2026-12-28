using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        // All tongues, motes and smoke use the existing batched world mesh.
        // Seeds stay fixed for each eruption, including during hit stop.
        struct Flare
        {
            public Vector3 origin;
            public float began,seed;
            public bool wick,live;
        }
        readonly Flare[] flares=new Flare[12];
        int nextFlare;

        void PowderBlast(Vector3 p)
        {
            RefractBlast(p);
            BurstAt(p,false);
        }
        void Snuff(Vector3 p)=>BurstAt(p,true);
        void BurstAt(Vector3 p,bool wick)
        {
            if((p-eye).sqrMagnitude>784)return;
            flares[nextFlare]=new Flare{origin=p,began=Time.time,seed=Sample()*37,wick=wick,live=true};
            nextFlare=(nextFlare+1)%flares.Length;
        }

        void DrawCombustion(float now)
        {
            for(int k=0;k<flares.Length;k++)
            {
                ref var f=ref flares[k];
                if(!f.live)continue;
                float t=now-f.began;
                if(t>1.65f){f.live=false;continue;}
                var p=f.origin;
                if(f.wick)
                {
                    // A short collapse to a red coal, then a curling thread of ash.
                    float coal=Clamp01(1-t*3);
                    Glow(p,.115f*coal,new Color(3,.49f,.07f,coal));
                    for(int i=0;i<19;i++)
                    {
                        float age=t-i*.031f;
                        if(age<0 || age>1)continue;
                        var q=p+Y*(age*.69f)+right*(age*.116f*Sin(age*10+f.seed+t*2));
                        Glow(q,.038f+.131f*age,new Color(.39f,.37f,.34f,(1-age)*.32f));
                    }
                }
                else if(t<.82f)
                {
                    float rush=1-Exp(-t*10);
                    float hot=Exp(-t*8);
                    Glow(p,.67f+1.42f*rush,new Color(6,2.8f,.44f,hot));
                    for(int j=0;j<16;j++)
                    {
                        float a=j*2.39996f+f.seed;
                        float life=.47f+.31f*Abs(Sin(a*3));
                        float u=t/life;
                        if(u>=1)continue;
                        float height=.48f+.48f*Sin(a*5);
                        var q=p+Radial(a)*((.29f+.9f*(1-height))*rush)+Y*(height*rush*1.35f+t*.59f-.14f);
                        float width=(.31f+.43f*rush)*(1-u*u);
                        FlameCloud(q,width,width*(1+.64f*u),(1-u)*.61f,j);
                        if(j%3==0)Glow(q,width,new Color(4.1f,.85f,.045f,hot*.75f));
                    }
                    // Dust runs low across the floor, behind the initial fire front.
                    for(int j=0;j<21;j++)
                    {
                        float a=j*2.39996f+f.seed;
                        var q=p+Radial(a)*((1-Exp(-t*6))*(1.68f+.35f*Sin(a*3)))+Y*(t*.46f-.29f);
                        Glow(q,.14f+.54f*t,new Color(.44f,.26f,.136f,.46f*(1-t/.82f)));
                    }
                }

                for(int j=0;j<(f.wick?9:64);j++)
                {
                    float a=j*2.39996f+f.seed;
                    float v=.5f+.5f*Sin(a*17);
                    float life=f.wick?.18f+.27f*v:.37f+v*.98f;
                    if(t>life)continue;
                    float fade=1-t/life;
                    var dir=Radial(a)*(.57f+.39f*Cos(a*11))+Y*(.36f+.71f*v);
                    float size=f.wick?.16f:1;
                    float speed=(1.13f+1.77f*Abs(Sin(a*7)))*size;
                    var q=p+dir*(speed*(1-Exp(-t*4)))-Y*(1.92f*t*t*size);
                    if(q.y<p.y-.45f)continue;
                    var d=dir*(speed*4*Exp(-t*4))-Y*(3.84f*t*size);
                    var color=new Color(4.2f,1.23f*fade+.12f,.042f,fade);
                    Line(q,q-d*.031f,f.wick?.003f:.012f,color,.12f);
                    Glow(q,f.wick?.017f:.05f,color);
                }
            }
        }
    }
}
