using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        readonly List<Vector3> resonators=new();
        static readonly string[] echoes={"Mineral","Cistern","Undercurrent","Chimney","Rift","Talus"};
        int playedEchoes;

        internal static bool Echo(AmbientDirector owner, Vector3 ear, System.Random random, out float seconds)
        {
            seconds=0;
            foreach (var cave in rivers)
            {
                if (!cave || cave.director!=owner || !cave.shown) continue;
                var local=cave.transform.InverseTransformPoint(ear);
                if (local.z<1 || local.z>41) continue;
                int first=random.Next(echoes.Length);
                // Exhaust nearby possibilities before starting a new shuffle.
                for(int cycle=0;cycle<2;cycle++)
                {
                    for (int i=0;i<echoes.Length;i++)
                    {
                        int id=(first+i)%echoes.Length;
                        if ((cave.playedEchoes & (1<<id))!=0 ||
                            !cave.Anchor(id,local,out var point)) continue;
                        if (!owner.CaveSound(echoes[id],cave.transform.TransformPoint(point),out seconds)) return false;
                        cave.playedEchoes|=1<<id;
                        return true;
                    }
                    cave.playedEchoes=0;
                }
            }
            return false;
        }

        bool Anchor(int id,Vector3 ear,out Vector3 point)
        {
            point=default;
            if (id<=1)
            {
                float best=110;
                int count=id==0 ? resonators.Count : drops.Count;
                for (int i=0;i<count;i++)
                {
                    Vector3 p=id==0 ? resonators[i]+Vector3.up*.8f : (Vector3)drops[i];
                    if (id==1) p.y=Level(p.z)+.25f;
                    float d=(p-ear).sqrMagnitude;
                    if (d<best) { point=p; best=d; }
                }
                return best<110;
            }
            if (id==2)
            {
                float z=Mathf.Clamp(ear.z+2,9,32);
                point=new Vector3(Course(z)*Hand,Level(z)+.27f,z);
                return (ear-point).sqrMagnitude<100;
            }
            if (id==3)
            {
                point=new Vector3(0,4,0);
                return (ear-point).sqrMagnitude<169;
            }
            // Sample the actual shell, with the settling sound on its near face.
            var direction=new Vector3(ear.x>0 ? -1:1,id==4 ? 1.6f:.72f,ear.z<19 ? 1:-1);
            if (!Physics.Raycast(transform.TransformPoint(ear),transform.TransformDirection(direction),
                out var hit,14,1,QueryTriggerInteraction.Ignore) || hit.distance<2) return false;
            point=transform.InverseTransformPoint(hit.point+hit.normal*.16f);
            return true;
        }
    }
}
