using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        // Keep the wraparound path clear, including the approach to the rear lobe.
        static readonly Vector2[] PathSpine={
            new(0,5),new(-.6f,10),new(-2,16),new(-2,22),new(3,28),
            new(6.5f,22),new(6.5f,15),new(1,10),new(0,5)
        };
        float Clearance(Vector3 point)
        {
            var p=new Vector2(point.x*Hand,point.z);
            float gap=RouteDistance(p)-1.16f;
            if(!trollDen)return gap;
            var neck=new Vector2(Clamp(p.x,-12.7f,0),28+1.35f*InverseLerp(0,-10,p.x));
            return Min(gap,Vector2.Distance(p,neck)-1.85f);
        }
        float RouteDistance(Vector2 p)
        {
            float d=1000;
            for(int i=1;i<path.Length;i++){
                var v=path[i]-path[i-1];
                var a=p-path[i-1];
                d=Min(d,(a-v*Clamp01(Vector2.Dot(a,v)/v.sqrMagnitude)).sqrMagnitude);
            }
            return Sqrt(d);
        }

        // Mineral content and local occlusion go into the second UV set so
        // the deposits, broken stone and masonry share the same material.
        void Deposits(MeshCollider shellCollider,List<Vector3> verts,List<int> tris,
                      List<int> solid,List<Vector2> finish)
        {
            var random=new System.Random(8171+(int)(seed*101)+variant);
            float R(float min,float max)=>Lerp(min,max,(float)random.NextDouble());
            bool Cast(Vector3 from,Vector3 dir,float distance,out Vector3 point){
                var ray=new Ray(transform.TransformPoint(from),transform.TransformDirection(dir));
                bool found=shellCollider.Raycast(ray,out var hit,distance);
                point=transform.InverseTransformPoint(hit.point);
                return found;
            }
            void Join(int start,int count,int bands,bool collide){
                for(int j=0;j<bands;j++)
                for(int k=0;k<count;k++){
                    int a=start+j*count+k,b=start+j*count+(k+1)%count;
                    void Face(int l,int m,int n){
                        tris.Add(l);tris.Add(m);tris.Add(n);
                        if(collide){solid.Add(l);solid.Add(m);solid.Add(n);}
                    }
                    Face(a,a+count,b);Face(b,a+count,b+count);
                }
            }
            // Split, nearly horizontal beds. Shared angular offsets preserve
            // the fracture planes from the underside to the broken top lip.
            void Slab(Vector3 center,float radius,float depth,float height,float yaw,bool ledge){
                float side=center.x*Hand;
                float reach=Max(radius,depth);
                bool lip=Abs(center.z-SpringZ)<.65f+reach && Abs(side-Course(SpringZ)+1.5f)<reach+1.25f;
                bool crossing=Abs(center.z-16)<reach+1.5f && Abs(side)<reach+1.2f;
                // Retain the same fracture noise sequence for neighbouring beds.
                bool omit=lip || crossing || (Generated && Clearance(center)<reach*.72f);
                if(Layout==CavernType.Ravine && side>3 && side<8 && Abs(center.z-19)<3)omit=true;
                const int sides=10;
                int start=verts.Count;
                float lean=R(-.34f,.34f);
                var rotation=Quaternion.Euler(0,yaw,0);
                float salt=R(0,24);
                for(int j=0;j<6;j++){
                    float width=j switch {0 or 5=>.001f,1=>.4f,2=>.83f,3=>1,_=>.91f};
                    float rise=j switch {0=>-.62f,1=>-.49f,2=>-.18f,3=>.29f,4=>.46f,_=>.49f};
                    for(int k=0;k<sides;k++){
                        float a=2*PI*k/sides;
                        float w=width*(1+.21f*Sin(a*3+salt)+.13f*Sin(a*4+salt*.3f));
                        float x=Clamp(Cos(a)*w,-.89f,.72f),z=Sin(a)*w;
                        float fracture=R(-.075f,.075f)*w;
                        if(omit)continue;
                        verts.Add(center+rotation*new Vector3(x*radius,height*(rise+x*lean+fracture),z*depth));
                        finish.Add(new Vector2(ledge && j>=3?.31f:.06f,2+(j<3?.54f:.08f)));
                    }
                }
                if(!omit)Join(start,sides,5,true);
            }

            // Trace the shell from the walkable interior. Group fractured
            // blocks below the horizontal shelves instead of scattering uniformly.
            for(int i=0;i<55;i++){
                float z=R(9,30),x=z>24?3*Hand:-1*Hand;
                var origin=new Vector3(x,Ground(x,z)+R(1.35f,3.1f),z);
                var dir=new Vector3(i%2==0?1:-1,0,R(-.35f,.35f)).normalized;
                if(!Cast(origin,dir,17,out var hit))continue;
                float gap=Clearance(hit);
                if(gap<.76f)continue;
                float radius=Min(gap*.82f,R(.88f,2.45f));
                float yaw=-Atan2(dir.z,dir.x)*Rad2Deg;
                int beds=random.Next(2,5);
                for(int j=0;j<beds;j++){
                    var p=hit+Vector3.up*(j*.35f-.28f);
                    if(!Cast(p-dir*1.5f,dir,2.45f,out p))continue;
                    float r=Min(radius,Clearance(p)*.72f);
                    if(r>.38f && (Abs(p.x)>7.4f || p.z>26 || p.z<12))
                        Slab(p+dir*.09f,r*R(.47f,.78f),r,R(.44f,.92f),yaw+R(-25,25),true);
                }
                for(int j=0;j<5;j++){
                    var probe=hit-dir*R(.55f,2.25f)+Vector3.forward*R(-1.2f,1.2f);
                    if(!Cast(probe,Vector3.down,6,out var p)||p.y>Ground(p.x,p.z)+.4f)continue;
                    float r=Min(Clearance(p)*.84f,R(.23f,1.1f));
                    if(r>.2f)Slab(p,r,r*R(.58f,.93f),r*R(.69f,1.68f),R(0,180),false);
                }
            }

            // Broken shoulders around the springs, grading down to drowned stones.
            var springRng=new System.Random(587+variant);
            void Apron(float z,bool upper){
                var back=upper?Vector3.left*Hand:Vector3.forward;
                var tangent=Vector3.Cross(back,Vector3.up);
                var center=new Vector3(Hand*Course(z),Level(z),z);
                foreach(int side in new[]{-1,1}){
                    for(int j=0;j<5;j++){
                        float off=(upper?1.35f:1.93f)+.28f*(float)springRng.NextDouble();
                        Vector3 p=center+tangent*(side*off)+back*((upper?2.4f:3.28f)+.09f*j);
                        p.y+=.23f+.67f*j;
                        Slab(p,.71f,.84f,.94f,side*22+j*17,true);
                    }
                    for(int j=0;j<18;j++){
                        float a=(float)springRng.NextDouble()*PI;
                        Vector3 p=center+tangent*(side*Sin(a)*Width(z)*.72f)+back*(Cos(a)*(upper?1.65f:2.8f));
                        if(Abs(Vector3.Dot(p-center,tangent))<.92f)continue;
                        p.y=Level(p.z)-.36f;
                        float r=.13f+.4f*(float)springRng.NextDouble();
                        Slab(p,r,r*.73f,r*1.1f,a*Rad2Deg,false);
                    }
                }
            }

            // A floor and a ceiling drip column meet at a pinched waist.
            // The vertical ribs are continuous along the entire formation.
            void Column(Vector3 foot,Vector3 top,float radius){
                const int sides=28,bands=18;
                int start=verts.Count;
                float salt=R(0,10),height=top.y-foot.y;
                for(int j=0;j<=bands;j++){
                    float t=j/(float)bands;
                    float neck=.61f+.53f*Pow(Abs(2*t-1),3)+.14f*Sin(11*t+salt);
                    for(int k=0;k<sides;k++){
                        float a=k*PI*2/sides;
                        float flute=Cos(a*9+salt+.65f*Sin(t*7))+Sin(a*4+salt);
                        float r=radius*neck*(1+.15f*flute+.05f*Cos(a*3+t*27));
                        var v=new Vector3(r*Cos(a),height*t,r*Sin(a));
                        v.x+=radius*.28f*Sin(t*4+salt);
                        verts.Add(foot+v);
                        finish.Add(new Vector2(.7f+.14f*flute,.16f-.08f*flute));
                    }
                }
                Join(start,sides,bands,true);
            }
            int pillars=0;
            for(int i=0;i<190 && pillars<6;i++){
                float x=Hand*R(-11,11),z=R(10,29);
                var p=new Vector3(x,Ground(x,z)+1.6f,z);
                if(Layout==CavernType.Ravine && x*Hand>3 && x*Hand<8 && Abs(z-19)<3)continue;
                float r=Min(Clearance(p)*.69f,R(.56f,1.28f));
                if(r<.69f || Bank(x*Hand,z)>-r-.32f || !Cast(p,Vector3.down,3,out var foot) ||
                   !Cast(p,Vector3.up,12,out var top)||top.y-foot.y<4.3f)continue;
                Column(foot-Vector3.up*r*.9f,top+Vector3.up*r*1.36f,r);
                for(int j=0;j<4;j++){
                    float a=R(0,6.28f);
                    Slab(foot+new Vector3(Cos(a),0,Sin(a))*r*.57f,r*.59f,r*.48f,r*R(.4f,1),R(0,180),true);
                }
                pillars++;
            }

            // Thin folded sheets along a seep line. Sample the roof at every
            // fold so curtains remain embedded even on steeply sloping rock.
            for(int i=0;i<34;i++){
                float z=R(9,30),x=Hand*R(-10,10),angle=R(0,PI),salt=R(0,12);
                Vector3 along=new(Cos(angle),0,Sin(angle));
                var across=Vector3.Cross(Vector3.up,along);
                float span=R(1.2f,3.7f),drop=R(1.25f,4.85f);
                int previous=-1;
                float previousTop=0;
                void Seal(int edge,bool end){
                    if(edge<0)return;
                    for(int k=0;k<4;k++){
                        int a=edge+k,b=a+5;
                        if(end)(a,b)=(b,a);
                        tris.Add(a);tris.Add(b);tris.Add(b+1);
                        tris.Add(a);tris.Add(b+1);tris.Add(a+1);
                    }
                }
                const int segments=40;
                for(int j=0;j<=segments;j++){
                    float t=j/(float)segments;
                    float ridge=Sin(t*42+salt)+.42f*Sin(t*83);
                    var p=new Vector3(x,0,z)+along*((t-.5f)*span)+across*(.105f*ridge+.24f*Sin(t*5));
                    p.y=Ground(p.x,p.z)+2.72f;
                    if(!Cast(p,Vector3.up,13,out var roof)||roof.y-p.y<.86f){
                        Seal(previous,true);previous=-1;continue;
                    }
                    float height=Min(roof.y-p.y,drop*(.25f+.57f*Sin(t*PI)+.11f*ridge+.056f*Sin(22*t+salt)));
                    int start=verts.Count;
                    for(int side=-1;side<=1;side+=2)
                    for(int k=0;k<=4;k++){
                        float u=k*.25f;
                        float w=Lerp(.065f,.009f,u);
                        verts.Add(roof+Vector3.up*Lerp(.45f,-height,u)+across*(side*w+ridge*.037f*u*u));
                        finish.Add(new Vector2(.73f+.2f*u,.37f*(1-u)+.08f*ridge*side));
                    }
                    if(previous>=0 && Abs(previousTop-roof.y)<.79f){
                        void Strip(int a,int b){
                            tris.Add(previous+a);tris.Add(start+a);tris.Add(start+b);
                            tris.Add(previous+a);tris.Add(start+b);tris.Add(previous+b);
                        }
                        for(int k=0;k<4;k++){Strip(k+1,k);Strip(k+5,k+6);}
                        Strip(9,4);
                    }else{
                        Seal(previous,true);
                        Seal(start,false);
                    }
                    previous=start;previousTop=roof.y;
                }
                Seal(previous,true);
            }
            Apron(SpringZ,true);
            Apron(PoolZ,false);
        }
    }
}
