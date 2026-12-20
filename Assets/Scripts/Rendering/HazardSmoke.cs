using UnityEngine;

namespace DungeonGen
{
    internal static class HazardSmoke
    {
        static Material cloud;
        internal static void Burst(Transform root)
        {
            if (!cloud) cloud=new Material(Resources.Load<Shader>("CombatProps/BlastSmoke"));
            var child=new GameObject("Soot and cinders");
            child.transform.SetParent(root,false);
            var ps=child.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false;
            main.loop=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=88;
            var emission=ps.emission;
            emission.enabled=false;
            var shape=ps.shape;
            shape.enabled=false;
            var color=ps.colorOverLifetime;
            color.enabled=true;
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.76f,.45f),new GradientAlphaKey(0,1)});
            color.color=g;
            var size=ps.sizeOverLifetime;
            size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.35f,1,1));
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=cloud;
            var rng=new System.Random(root.position.GetHashCode());
            float Sample()=>(float)rng.NextDouble();
            ps.Play();
            for(int i=0;i<88;i++)
            {
                bool ember=i<65;
                float a=Sample()*Mathf.PI*2;
                var dir=new Vector3(Mathf.Cos(a),Sample()*1.8f-.24f,Mathf.Sin(a)).normalized;
                var p=new ParticleSystem.EmitParams {
                    position=root.position+dir*.18f,velocity=dir*(ember ? 2+Sample()*6 : .37f+Sample()*.97f)+Vector3.up*.38f,
                    startSize=ember ? .025f+.061f*Sample() : .9f+Sample()*1.34f,
                    startLifetime=ember ? .15f+Sample()*.44f : 1+Sample()*1.33f,
                    startColor=ember ? new Color(1,.31f+Sample()*.45f,.04f) : new Color(.13f,.105f,.093f,.62f),
                    rotation=Sample()*360
                };
                ps.Emit(p,1);
            }
        }
    }
}
