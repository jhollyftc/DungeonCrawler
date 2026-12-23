using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // One dynamic mesh for the entire mouth. Simulate in world space so free
    // droplets don't ride the jaw during a hop or a change of direction.
    internal sealed class MimicSaliva
    {
        const int Sides=8;
        readonly Transform jaw, lid;
        readonly bool toad;
        readonly Mesh mesh;
        readonly List<Vector3> points=new(2048), normals=new(2048);
        readonly List<int> faces=new(11000);
        readonly Vector3[] top=new Vector3[11], bottom=new Vector3[11];
        readonly Drop[] drops=new Drop[18];
        int next;
        float lastTime;
        bool lashing;
        struct Drop { public Vector3 p,v; public float radius,life; }
        sealed class Thread
        {
            public readonly int tooth;
            public readonly float limit, hold;
            public float tension;
            public bool joined=true;
            public float split=1;
            public Thread(int index,float length,float delay){tooth=index+5;limit=length;hold=delay;}
        }
        readonly Thread[] strings={new(-4,.23f,.07f),new(-2,.38f,.21f),new(3,.31f,.135f),new(5,.41f,.28f)};
        sealed class Bead
        {
            public readonly int index;
            public readonly float period;
            public float growth;
            public Vector3 previous;
            public Bead(int tooth,float interval,float initial)
            {
                index=tooth+5;period=interval;growth=initial;
            }
        }
        readonly Bead[] beads={new(-3,1.54f,.58f),new(1,2.09f,.09f),new(4,1.82f,.34f),new(0,1.17f,.62f)};

        internal MimicSaliva(Transform jaw, Transform lid, Mesh mesh, bool toad=false)
        {
            this.toad=toad;
            this.jaw=jaw;
            this.lid=lid;
            this.mesh=mesh;
            mesh.MarkDynamic();
        }

        internal void Anchor(bool upper,int tooth,Vector3 p)
        {
            (upper?top:bottom)[tooth+5]=p;
        }

        void Shed(Vector3 p,Vector3 velocity,float radius)
        {
            drops[next]=new Drop{p=p,v=velocity,radius=radius,life=.54f};
            next=(next+1)%drops.Length;
        }

        internal void Pose(float time,float angle,Vector3 tip,float reach,float lash,float ground)
        {
            float dt=Mathf.Min(.1f,time-lastTime);
            lastTime=time;
            if(dt<=0)return;
            points.Clear();normals.Clear();faces.Clear();
            foreach(var strand in strings)
            {
                if(angle<22){strand.joined=true;strand.split=1;strand.tension=0;continue;}
                var a=lid.TransformPoint(top[strand.tooth]);
                var b=jaw.TransformPoint(bottom[strand.tooth]);
                float length=Vector3.Distance(a,b);
                if(a.y<=b.y)continue;
                var belly=Vector3.down*(.012f+.11f*length)+jaw.forward*.016f;
                var mid=(a+b)*.5f+belly;
                // Thin under sustained tension, even when the second bite
                // opens less widely than the first reveal.
                strand.tension+=dt*Mathf.Clamp(length/strand.limit,.32f,1.25f);
                if(strand.joined && strand.tension>strand.hold)
                {
                    strand.joined=false;
                    strand.split=0;
                    Shed(mid,jaw.forward*.38f+Vector3.down*.18f,.009f);
                    Shed(mid+(a-b)*.11f,(a-b)*1.6f,.006f);
                }
                if(strand.joined)
                {
                    Cord(a,b,belly,Mathf.Lerp(toad?.005f:.009f,toad?.0019f:.003f,.5f*(Mathf.Min(1,length/strand.limit)+strand.tension/strand.hold)));
                }
                else if(strand.split<1)
                {
                    float u=strand.split;
                    var droop=Vector3.down*(.065f*u);
                    var end=Vector3.Lerp(mid,a,u)+droop;
                    Cord(a,end,Vector3.down*.013f,.0045f);
                    Pearl(end,Vector3.down,.009f,1.5f);
                    Cord(b,Vector3.Lerp(mid,b,u),Vector3.down*.012f,.004f*(1-u));
                    strand.split+=dt/.12f;
                    if(strand.split>=1)Shed(end,Vector3.down*.4f,.009f);
                }
            }
            foreach(var bead in beads)
            {
                bool tongue=bead.index==5;
                var p=tongue?jaw.TransformPoint(tip):lid.TransformPoint(top[bead.index]);
                var speed=Vector3.ClampMagnitude((p-bead.previous)/dt,3);
                bead.previous=p;
                if(angle<26 || (tongue && reach<.78f))continue;
                bead.growth+=dt/bead.period;
                float size=Mathf.SmoothStep(0,1,bead.growth);
                float radius=(tongue?.017f:.012f)*size;
                var end=p+(Vector3.down-speed*.12f)*((tongue?.141f:.097f)*size*size+.008f);
                bool fling=tongue && lash>.55f && !lashing;
                if(bead.growth>=1 || fling)
                {
                    Shed(end,speed*.38f+Vector3.down*.19f,Mathf.Max(.01f,radius));
                    if(fling)Shed(p,speed*.48f,.008f);
                    bead.growth=0;
                }
                else if(size>.08f)
                {
                    Cord(p,end,Vector3.down*.003f,Mathf.Min(radius*.6f,.0047f));
                    Pearl(end,Vector3.down,radius,1.32f);
                }
            }
            // Spread a few beads across the moving underside of the toad's
            // tongue. On launch they trail behind, then peel off on release.
            if(toad && lash>.55f){
                for(int j=0;j<3;j++){
                    var anchor=jaw.TransformPoint(bottom[j]);
                    float u=Mathf.Repeat(time*1.35f+j*.31f,1);
                    var end=anchor+Vector3.down*(.017f+.066f*u*u)-jaw.forward*(.025f*(1-u));
                    Cord(anchor,end,Vector3.down*.006f,.0032f);
                    Pearl(end,Vector3.down,.009f+.005f*u,1.48f);
                    if(u<dt*1.35f || !lashing)Shed(anchor,jaw.forward*(lashing?.24f:1.65f),.012f);
                }
            }
            lashing=lash>.55f;

            for(int i=0;i<drops.Length;i++)
            {
                ref var d=ref drops[i];
                if(d.life<=0)continue;
                d.v+=Physics.gravity*dt;
                d.p+=d.v*dt;
                d.life-=dt;
                if(d.p.y<ground){d.life=0;continue;}
                Pearl(d.p,d.v.normalized,d.radius*Mathf.Clamp01(d.life*10),1.3f+.36f*d.v.magnitude);
            }
            mesh.Clear();
            if(points.Count==0)return;
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetTriangles(faces,0);
        }

        void Cord(Vector3 a,Vector3 b,Vector3 sag,float radius)
        {
            if((b-a).sqrMagnitude<.000015f)return;
            Vector3 axis=(b-a).normalized;
            for(int j=0;j<=8;j++)
            {
                float u=j*.125f, bulge=4*u*(1-u);
                Ring(a+(b-a)*u+sag*bulge,axis,radius*(1+1.7f*Mathf.Pow(1-bulge,3)),0,j>0);
            }
        }

        void Pearl(Vector3 p,Vector3 axis,float r,float stretch)
        {
            for(int j=-3;j<=3;j++)
            {
                float t=j*Mathf.PI/6;
                Ring(p+axis*(Mathf.Sin(t)*r*stretch),axis,r*Mathf.Cos(t),t,j>-3);
            }
        }

        void Ring(Vector3 center,Vector3 axis,float radius,float tilt,bool connect)
        {
            int start=points.Count;
            var right=Vector3.Cross(axis,Mathf.Abs(axis.x)<.9f?Vector3.right:Vector3.up).normalized;
            var up=Vector3.Cross(axis,right);
            for(int k=0;k<Sides;k++)
            {
                float t=k*(2*Mathf.PI/Sides);
                var radial=right*Mathf.Cos(t)+up*Mathf.Sin(t);
                points.Add(jaw.InverseTransformPoint(center+radial*radius));
                normals.Add(jaw.InverseTransformDirection(radial*Mathf.Cos(tilt)+axis*Mathf.Sin(tilt)));
                if(!connect)continue;
                int a=start+k,b=start+(k+1)%Sides;
                faces.Add(a-Sides);faces.Add(b-Sides);faces.Add(a);
                faces.Add(b-Sides);faces.Add(b);faces.Add(a);
            }
        }
    }
}
