using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        internal readonly List<AshElemental> elementals=new();

        internal void EmberBurst(Vector3 point,bool large=false) =>
            RecordSpell(WeaponDefinition.Power.Flame,point,point,large?1:0,WeaponDefinition.Edge.None);

        void DrawElementals(float now)
        {
            foreach(var ash in elementals)
            {
                if(!ash || !ash.isActiveAndEnabled || (ash.transform.position-eye).sqrMagnitude>24*24)continue;
                arcane=true;
                if(ash.Flying || ash.Charge>0)
                {
                    var center=ash.Flying?ash.Ball:ash.Palm;
                    float r=(ash.Flying?1:ash.Charge)*(.21f+.011f*Sin(now*41));
                    Glow(center,r*2.21f,new Color(1.9f,.34f,.035f,.19f));
                    for(int i=0;i<10;i++)
                    {
                        float t=i*.1f;
                        Vector3 edge=right*Cos(now*11+i*2.4f)+up*Sin(now*11+i*2.4f);
                        Vector3 q=center+edge*r*(.5f+t*.41f);
                        if(ash.Flying)q-=ash.Bearing*(ash.Trail*t);
                        FlameCloud(q,r*(.78f-.34f*t),r*1.21f,.94f*(1-t),i);
                        Glow(q,r*.41f,new Color(3,.83f,.093f,.78f*(1-t)));
                    }
                    Glow(center,r*1.24f,new Color(4.3f,2.22f,.46f,1));
                    FlameCloud(center,r,r*1.3f,.91f,7);
                }
                if(ash.Arc>=0 && ash.Arc<1.5f)
                {
                    // Stretch two tapered trails from the palm out to the edge of the sweep.
                    float progress=SmoothStep(0,1,ash.Arc);
                    float fade=1-SmoothStep(0,1,(ash.Arc-.93f)/.51f);
                    for(int k=0;k<2;k++)
                    {
                        Vector3 last=default;
                        for(int i=0;i<=22;i++)
                        {
                            float u=i/22f;
                            float f=progress*(1-.78f*u);
                            float a=ash.HandSign*Lerp(105,-85,f)*Deg2Rad;
                            float spread=SmoothStep(0,1,u*3.2f)*SmoothStep(0,1,ash.Arc*4);
                            float reach=1.46f-k*.17f+.14f*Sin(PI*f);
                            var point=ash.transform.TransformPoint(new Vector3(Sin(a),0,Cos(a))*reach+
                                Y*(2.01f-.68f*f-k*.09f));
                            var p=Vector3.Lerp(ash.Palm,point,spread);
                            float gain=fade*Sin(PI*Pow(u,.65f));
                            if(i>0 && (last-p).sqrMagnitude>.000001f)
                            {
                                Line(last,p,.075f*gain,new Color(2.4f,.28f,.018f,.44f*gain),.91f);
                                Line(last,p,.019f*gain,new Color(3.8f,1.77f,.29f,.98f*gain),.9f);
                                Glow(p,.17f,new Color(2.1f,.31f,.035f,.11f*gain));
                                if(k==0 && i%3==0)
                                    FlameCloud(p,.13f,.15f*gain*(1+.48f*Sin(i*23)),.46f*gain,i);
                            }
                            last=p;
                        }
                    }
                }
                arcane=false;
            }
        }
    }
}
