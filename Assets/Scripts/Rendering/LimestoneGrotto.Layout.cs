using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        // Canonical coordinates before mirroring. Both the carved corridors and
        // the exclusion zone for boulders come from the same connected walk.
        public enum CavernType { Cathedral, WeepingGrotto, Flooded, Gallery, Ravine, Chambers }
        public CavernType Layout {get; private set;}=CavernType.WeepingGrotto;
        bool Generated=>Layout!=CavernType.WeepingGrotto;
        Vector2[] path;
        readonly List<(Vector2 center,Vector2 radii,float height)> halls=new();
        float bend,passage,ceiling;
        bool trollDen;
        internal bool UnderWater(Vector3 point)=>Wet(transform.InverseTransformPoint(point));

        void PlanLayout(int salt)
        {
            path=PathSpine;
            if(!Generated)return;
            var rng=new System.Random(salt);
            float R(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            bool wet=Layout==CavernType.Flooded, tall=Layout==CavernType.Cathedral;
            bool rift=Layout==CavernType.Ravine, gallery=Layout==CavernType.Gallery;
            bend=R(-1.35f,1.65f);
            passage=gallery?1.88f:rift?2.25f:2.04f;
            ceiling=rift?10.8f:gallery?4.6f:4.15f;
            var walk=new List<Vector2>{new(0,4.6f)};
            void Hall(Vector2 p,float w,float d,float h)=>halls.Add((p,new Vector2(w,d),h));
            void Stop(float x,float z,float radius,float height){
                Vector2 node=new(x,z);
                walk.Add(node);
                Hall(node,radius*R(.88f,1.17f),radius*R(.81f,1.18f),height);
            }

            // The river descends one side of the circuit. The second route is
            // drawn independently so it can split off into a remote gallery.
            Stop(R(-1.6f,.2f),R(8.1f,9.6f),3.05f,R(5,7));
            Stop(Course(13)+R(.55f,1.65f),13,3.2f,R(5,8));
            Stop(Course(17)+R(-.85f,.85f),17,wet?5:2.7f,R(5,9));
            Stop(Course(21)+R(-1,1),21,3.05f,R(4,8));
            Stop(Course(25),25,3.2f,R(6,9));
            Stop(Course(PoolZ),PoolZ,5.8f,R(7,10));
            float ridge=rift?8.6f:R(6.9f,9.35f);
            Stop(ridge,R(23.6f,25),3.22f,R(5,8));
            if(Layout==CavernType.Chambers || gallery){
                // The gallery is a blind spur. Chambers loop back to the
                // river through a different neck, leaving a central rock island.
                var join=walk[3];
                float z=gallery?R(16,20):R(19.3f,20.6f);
                var end=new Vector2(R(-11,-9.8f),z);
                var elbow=new Vector2(-6,gallery?z+R(-2.5f,2.5f):R(15.7f,17));
                if(gallery)walk.InsertRange(4,new[]{elbow,end,elbow,join});
                else walk.InsertRange(4,new[]{elbow,end,new Vector2(-6.2f,R(23.4f,25.2f))});
                Hall(end,3.85f,3.65f,R(6,9));
            }
            Stop(ridge+R(-.3f,1.7f),R(17.5f,19.8f),rift?2.65f:4.05f,R(6,10));
            if(gallery || rng.Next(2)==0)
                Stop(R(5.7f,7.15f),R(14,15.6f),2.55f,R(4,5.5f));
            Stop(R(4.15f,7.4f),R(10.4f,12.2f),3.6f,R(5,8));
            walk.Add(new Vector2(R(1.45f,2.3f),7.4f));
            walk.Add(walk[0]);
            path=walk.ToArray();

            // A short neck opens from the lower basin into a dry, blind chamber.
            // Keep it off the main circuit so patrols never route through the hoard.
            if(trollDen){
                Hall(new Vector2(-2.9f,28),5.25f,2.52f,5.85f);
                Hall(new Vector2(-6.9f,28.6f),4.1f,2.67f,6.2f);
                Hall(new Vector2(-10.65f,29.45f),4.52f,4.29f,7.45f);
            }
            // Spring alcoves include room for the upper pools.
            Hall(new Vector2(Course(SpringZ)-2.1f,SpringZ),4.7f,3.55f,7.8f);
            Hall(new Vector2(Course(PoolZ),PoolZ+3),4,4.92f,7.6f);
            if(tall)Hall(new Vector2(R(0,2),18),12.8f,12.45f,15.2f);
            if(wet)Hall(new Vector2(.5f,18.6f),11.6f,11.85f,6.8f);
            if(rift){
                Hall(new Vector2(1,18),5.3f,9.2f,13.6f);
                Hall(new Vector2(5.8f,18.8f),5.68f,6.8f,11.5f);
            }
        }

        float ChannelShift(float z)=>bend*Bell((z-18)/4.4f);
        float ExtraWater(float z)=>Layout==CavernType.Flooded?
            3.25f*Bell((z-17.4f)/3.45f)+1.5f*Bell((z-22)/2.65f):0;
        float Terrace(float x,float z){
            float shoulder=SmoothStep(0,1,InverseLerp(3.5f,6.45f,x));
            return shoulder*SmoothStep(0,1,InverseLerp(9,16,z))*SmoothStep(0,1,InverseLerp(27,21,z))*2.72f;
        }

        // Evaluate the footprint once per XZ sample, not once per voxel.
        Vector2 Section(float x,float z)
        {
            Vector2 p=new(x,z);
            float wall=RouteDistance(p)-passage;
            float height=ceiling;
            if(z>7 && z<34){
                float channel=Max(Abs(x-Course(z))-Width(z)-1.48f,Max(8-z,z-33));
                wall=Merge(wall,channel,.65f);
            }
            foreach(var hall in halls){
                Vector2 delta=p-hall.center;
                delta.x/=hall.radii.x;
                delta.y/=hall.radii.y;
                float r=delta.magnitude;
                float edge=(r-1)*Min(hall.radii.x,hall.radii.y);
                wall=Merge(wall,edge,.73f);
                height=Max(height,hall.height*(1-.53f*r*r));
            }
            return new Vector2(wall,height);
        }
        float GalleryField(float x,float z,float y,float floor,float a,float b,float c,Vector2 section)
        {
            float above=y-floor;
            float arc=Max(0,(above-1.5f)/section.y);
            float wall=section.x+.58f*(a-x)+.51f*(b-z)+arc*arc*1.9f;
            float roof=Max(y-16.1f,above-section.y+.74f*(c-y)+.36f*Sin(x*1.7f+z));
            float chamber=-Merge(-wall,-roof,.95f);
            if(Layout==CavernType.Cathedral || Layout==CavernType.Flooded){
                float radius=Layout==CavernType.Cathedral?1.92f:1.22f;
                float pillar=Vault(a-3.8f+.1f*y,c-5,b-18,radius,42,2.54f)-.041f*(above-4)*(above-4);
                chamber=-Merge(-chamber,pillar,.64f);
            }
            // Keep a continuous collar of solid rock inside the mesh boundary.
            return Max(chamber,Max(Abs(x)-15.55f,z-36.65f));
        }
    }
}
