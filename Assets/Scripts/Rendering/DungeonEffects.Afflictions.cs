using UnityEngine;
using static UnityEngine.Mathf;
using Edge = DungeonGen.WeaponDefinition.Edge;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        void DrawAfflictions(float now)
        {
            arcane=true;
            foreach(var effect in CreatureElements.Active)
            {
                if(vertices.Count>28500)break;
                var center=effect.Site(4);
                float size=effect.Size;
                float dist=(eye-center).magnitude;
                if(dist>18 || dist<.12f || !GeometryUtility.TestPlanesAABB(planes,
                    new Bounds(center,Vector3.one*(2*size)))) continue;
                float scale=Clamp(size,.6f,2.45f);
                float time=now+(effect.GetEntityId().GetHashCode()&63)*.31f;
                var coat=effect.Coating;
                float visibility=Clamp01((dist-.13f)*1.6f)*Clamp01((18-dist)*.25f);
                // Bias towards the exposed surface rather than drawing inside the bones.
                Vector3 Skin(int index)
                {
                    var joint=effect.Site(index);
                    return joint+(eye-joint).normalized*(effect.Gel?.32f:.075f)*scale;
                }
                int count=dist<8?18:9;
                for(int j=0;j<count;j++)
                {
                    float t=Repeat(time*(1.21f+.06f*(j%4))+j*.618f,1);
                    float f=Sin(PI*t)*visibility;
                    var p=Skin(j%9);
                    var drift=right*Sin(j*12+t*5)*scale*.046f;
                    if(coat.x>0)
                    {
                        var q=p+drift+Y*scale*t*.19f;
                        float s=scale*(.6f+.4f*coat.x);
                        FlameCloud(q,.089f*s,.15f*s,f*coat.x*.78f,j);
                        Glow(q,s*.19f,Hue(Power.Flame,f*coat.x*.069f));
                        var ember=q+Y*s*t*.21f;
                        Line(ember,ember+Y*.027f,.0035f*s,Hue(Power.Flame,f*coat.x),0);
                    }
                    if(coat.y>0)
                    {
                        var q=p+drift-Y*t*t*scale*.145f;
                        float a=f*coat.y;
                        Glow(q,.042f*scale,Hue(Power.Frost,a*.19f));
                        Line(q,q+Y*.032f*scale,.007f*scale,Hue(Power.Frost,a*.66f),0);
                        if(j%3==0)Glow(p+drift,.19f*scale,Hue(Power.Frost,a*.038f));
                    }
                    if(coat.z>0 && j<5)
                    {
                        int pulse=Mathf.FloorToInt(time*13);
                        int id=(pulse+j*2)%9;
                        var a=Skin(id);
                        var b=Skin((id+4)%9);
                        var last=a;
                        for(int n=1;n<=7;n++)
                        {
                            float k=n/7f;
                            float seed=n*17+j*11+pulse*13;
                            var q=Vector3.Lerp(a,b,k)+scale*.049f*Sin(PI*k)*
                                (right*Cos(seed)+up*Sin(seed*3.2f));
                            RayStroke(last,q,.0043f*scale,Power.Storm,visibility*coat.z*(.57f+.3f*Sin(time*44+j)));
                            last=q;
                        }
                        Glow(a,.079f*scale,Hue(Power.Storm,coat.z*.39f*visibility));
                    }
                    if(coat.w>0)
                    {
                        var q=p+drift+Y*t*.11f*scale;
                        var type=effect.PoisonKind;
                        Glow(q,.065f*scale,EdgeColor(type,f*coat.w*.07f));
                        Glow(q,.012f*scale,EdgeColor(type,f*coat.w*.66f));
                    }
                    if(effect.Roots>0 && j<3)
                    {
                        var foot=effect.transform.position;
                        var last=foot;
                        for(int n=0;n<17;n++)
                        {
                            float a=j*2.094f+n*.48f+time*.82f;
                            var q=foot+scale*(Radial(a)*.19f+Y*(n*.023f+.035f));
                            Line(last,q,.009f*scale,EdgeColor(Edge.Thorn,.58f*visibility*effect.Roots));
                            if(n%3==1)Line(q,q+scale*(Radial(a)*.056f+Y*.05f),.019f*scale,
                                EdgeColor(Edge.Thorn,.63f*visibility*effect.Roots),0);
                            last=q;
                        }
                    }
                    if(effect.Drain>0 && j<9)
                    {
                        float u=Clamp01((1-effect.Drain)*1.5f-j*.052f);
                        var q=Vector3.Lerp(p,eye+Vector3.Cross(right,up)*.6f-up*.23f,u)
                            +Sin(PI*u)*(right*Sin(j+u*7)+up*Cos(j+u*7))*.14f;
                        Glow(q,.071f,EdgeColor(effect.Roots>0?Edge.Thorn:Edge.Tithe,Sin(PI*u)*.65f));
                    }
                }
            }
            arcane=false;
        }
    }
}
