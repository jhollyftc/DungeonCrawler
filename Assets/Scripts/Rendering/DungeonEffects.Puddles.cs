using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        struct Puddle
        {
            public Matrix4x4 pose;
            public Color tint;
            public float born, seed;
        }

        readonly Puddle[] puddles = new Puddle[16];
        int puddleCount;
        Material puddleMaterial;
        Mesh puddleMesh;
        MaterialPropertyBlock puddleBlock;
        static readonly int PoolPhase = Shader.PropertyToID("_PoolPhase");
        static readonly int PoolColor = Shader.PropertyToID("_PoolColor");

        void Spill(Vector3 feet,Color tint,float heightScale)
        {
            if (!Physics.Raycast(feet+Vector3.up*.3f,Vector3.down,out var floor,1.15f,1,
                QueryTriggerInteraction.Ignore) || floor.normal.y < .72f) return;
            float seed = Mathf.Repeat(feet.x*.739f + feet.z*.413f + Time.time*.173f,1);
            var turn = Quaternion.FromToRotation(Vector3.up,floor.normal)*Quaternion.Euler(90,seed*360,0);
            var size = new Vector3(2.48f,2.08f,1)*(heightScale/2.2f);
            int slot = puddleCount;
            if (slot == puddles.Length)
            {
                slot = 0;
                for (int i=1;i<puddleCount;i++)
                    if (puddles[i].born < puddles[slot].born) slot=i;
            }
            else puddleCount++;
            puddles[slot] = new Puddle {
                // The relief on the rendered flagstones rises above the physics plane.
                pose = Matrix4x4.TRS(floor.point+floor.normal*.066f,turn,size),
                tint = tint.a>0 ? tint : new Color(.77f,1.06f,.055f),
                born = Time.time, seed = seed
            };
        }

        void DrawPuddles(Camera cam,float now)
        {
            if (puddleCount==0) return;
            if (!puddleMaterial)
            {
                var shader = Resources.Load<Shader>("SlimePuddle");
                if (!shader || !shader.isSupported) { puddleCount=0; return; }
                puddleMaterial = new Material(shader);
                puddleMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                puddleBlock = new MaterialPropertyBlock();
            }
            var draw = new RenderParams(puddleMaterial) {
                camera=cam, matProps=puddleBlock, shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false, lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            for (int i=puddleCount-1;i>=0;i--)
            {
                var pool=puddles[i];
                float age=now-pool.born;
                if (age>=9) { puddles[i]=puddles[--puddleCount]; continue; }
                Vector3 center=pool.pose.GetColumn(3);
                if (age<.22f || (center-eye).sqrMagnitude>625) continue;
                puddleBlock.SetVector(PoolPhase,new Vector4(age,pool.seed,0,0));
                puddleBlock.SetVector(PoolColor,pool.tint);
                Graphics.RenderMesh(draw,puddleMesh,0,pool.pose);
            }
        }
    }
}
