using UnityEngine;
using UnityEngine.Rendering;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        // Values correspond to ImpactRefraction's wave profiles.
        enum WaveKind { Blast, Heat, Ice, Thunder, Roots, Pressure }
        struct Wave
        {
            public Vector3 center;
            public WaveKind kind;
            public float start, duration, radius, strength;
        }

        readonly Wave[] waves = new Wave[8];
        int waveCount;
        Mesh waveQuad;
        Material waveMaterial;
        MaterialPropertyBlock waveBlock;
        static readonly int WaveParams = Shader.PropertyToID("_Wave");

        void RefractBlast(Vector3 center) =>
            AddWave(center,WaveKind.Blast,.49f,3.45f,.035f);

        void RefractSpell(Power power,Vector3 center)
        {
            if((center-eye).sqrMagnitude<225 && (power==Power.Flame || power==Power.Frost || power==Power.Storm || power==Power.Bloom))
                SpellWake(power,center);
            switch(power)
            {
                case Power.Flame: AddWave(center,WaveKind.Heat,.59f,2.66f,.024f); break;
                case Power.Frost: AddWave(center,WaveKind.Ice,.42f,3.05f,.022f); break;
                case Power.Storm: AddWave(center,WaveKind.Thunder,.39f,2.3f,.029f); break;
                case Power.Bloom: AddWave(center,WaveKind.Roots,.56f,2.48f,.021f); break;
            }
        }

        void AddWave(Vector3 center,WaveKind kind,float duration,float radius,float strength)
        {
            if(waveCount==waves.Length)return;
            waves[waveCount++]=new Wave {center=center,kind=kind,start=Time.time,
                duration=duration,radius=radius,strength=strength};
        }

        void DrawWaves(Camera cam,float now)
        {
            if(waveCount==0)return;
            if(!waveMaterial)
            {
                var shader=Resources.Load<Shader>("ImpactRefraction");
                if(!shader || !shader.isSupported){waveCount=0;return;}
                waveMaterial=new Material(shader);
                waveQuad=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                waveBlock=new MaterialPropertyBlock();
            }
            var draw=new RenderParams(waveMaterial) {
                camera=cam, matProps=waveBlock, shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false, lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            var forward=cam.transform.forward;
            for(int i=waveCount-1;i>=0;i--)
            {
                var wave=waves[i];
                float t=(now-wave.start)/wave.duration;
                if(t>=1){waves[i]=waves[--waveCount];continue;}
                var delta=wave.center-eye;
                float depth=Vector3.Dot(forward,delta);
                if(depth<.32f || depth>32)continue;
                // Keep point-blank blasts local and ease out distant ripples.
                float radius=Mathf.Min(wave.radius,depth*.73f);
                float strength=wave.strength*Mathf.Clamp01((depth-.32f)/1.2f)*Mathf.Min(1,5/depth);
                var position=wave.center-delta.normalized*Mathf.Min(.24f,depth*.12f);
                waveBlock.SetVector(WaveParams,new Vector4(t,(float)wave.kind,strength,0));
                Graphics.RenderMesh(draw,waveQuad,0,Matrix4x4.TRS(position,cam.transform.rotation,Vector3.one*(2*radius)));
            }
        }
    }
}
