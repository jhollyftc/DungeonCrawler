using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        internal enum Feature { Falls, Crystal, Caps, Camp, Journal }
        internal readonly List<(Vector3 position,Feature kind)> surveySites=new();
        internal float PassageLength=>run;
        internal bool Matches(CavernBranch plan)=>branch==plan;

        // A slice through the same density field as the surface-net mesh.
        // Positive distances denote open gallery and water respectively.
        internal Vector2 SurveySection(float x,float z)
        {
            if(z< -run-.01f || z>38 || Abs(x)>17) return new Vector2(-1,-1);
            float warp=ShellWarp(x,z);
            float floor=z<0?3:Ground(x,z)+warp*.11f;
            var section=Generated && z>=0?Section(x*Hand,z):default;
            float air=-Field(x,floor+1.05f,z,floor,warp,section);
            float wet=river ? Bank(x*Hand,z) : -1;
            if(z>8 && river)
            {
                bool upper=z<20;
                float basin=upper?SpringZ:PoolZ;
                float offset=x*Hand-Course(basin);
                float side=upper?z-basin:offset;
                float back=(upper?-offset:z-basin)-Lip(upper);
                if(back>-.95f && back<4.7f && Abs(side)<2.7f)
                {
                    float pool=HeadBank(side,Max(0,back),upper);
                    float high=-Field(x,Level(basin)+Rise(upper)+.85f,z,floor,warp,section);
                    air=Max(air,Min(high,back+.2f));
                    // Connect the lip to its plunge pool, without exposing the dry recess below.
                    wet=Max(wet,Min(pool,back+1.12f));
                    air=Max(air,wet);
                }
            }
            return new Vector2(air,wet);
        }

        float ShellWarp(float x,float z)=>(PerlinNoise(48+x*.28f,seed+z*.22f)-.5f)*2.2f
                                       +(PerlinNoise(30+x*.89f,46+z*.89f)-.5f)*.53f;
    }
}
