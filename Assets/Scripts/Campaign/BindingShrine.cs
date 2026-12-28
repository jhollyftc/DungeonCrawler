using UnityEngine;

namespace DungeonGen
{
    internal sealed class BindingShrine : MonoBehaviour
    {
        Material rock;
        Light crystal;
        ParticleSystem breath, threads;
        bool bound;
        float age=10;

        internal void Build(Material surface,bool lit)
        {
            rock=surface;
            var focus=new GameObject("Heart of the shrine");
            focus.transform.SetParent(transform,false);
            focus.transform.localPosition=new Vector3(0,.725f,-.025f);
            crystal=focus.AddComponent<Light>();
            crystal.color=new Color(.14f,1,.86f);
            crystal.range=4.1f;
            breath=Sparks(focus.transform,1.08f);
            threads=Sparks(focus.transform,.13f);
            if(lit)Restore();
        }

        internal void Restore(){bound=true;}
        internal void Awaken()
        {
            age=0;
            StartCoroutine(Gather());
            DawnSeals.Sound(transform.position,"Undercroft/Vow",.46f,.91f);
        }

        // Temporary ribbons wind up from the steps into the stone.
        // Their leading tips meet at the sound's impact and unfurl into a halo.
        System.Collections.IEnumerator Gather()
        {
            var filaments=new LineRenderer[4];
            var pulse=new Material(Resources.Load<Shader>("Undercroft/Filament"));
            try
            {
                for(int i=0;i<filaments.Length;i++)
                {
                    var strand=new GameObject("Thread of the vow").AddComponent<LineRenderer>();
                    strand.transform.SetParent(transform,false);
                    strand.sharedMaterial=pulse;
                    strand.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    strand.receiveShadows=false;
                    strand.positionCount=81;
                    strand.useWorldSpace=true;
                    strand.textureMode=LineTextureMode.Stretch;
                    filaments[i]=strand;
                }
                while(age<2.52f)
                {
                    float rise=Mathf.Clamp01(age/1.44f);
                    float echo=Mathf.Clamp01((age-1.44f)/1.08f);
                    for(int i=0;i<4;i++)
                    {
                        bool halo=i==3;
                        var strand=filaments[i];
                        float strength=halo?1-echo:Mathf.Clamp01(rise*4)*(1-Mathf.Clamp01(echo*5));
                        strand.enabled=strength>0 && (!halo||rise>=1);
                        if(!strand.enabled)continue;
                        strand.widthMultiplier=(halo?.152f:.079f)*strength;
                        for(int j=0;j<=80;j++)
                        {
                            float u=j/80f;
                            float t=Mathf.Clamp01(rise*1.54f-(1-u)*.54f);
                            float angle=i*2.0944f+t*5+rise*3;
                            Vector3 radial=transform.right*Mathf.Cos(angle)+transform.forward*Mathf.Sin(angle);
                            var p=crystal.transform.position+transform.forward*.38f;
                            if(halo)
                            {
                                float a=u*2*Mathf.PI;
                                p+=(transform.right*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a))*(.16f+1.87f*(2-echo)*echo);
                            }
                            else p+=radial*(1.48f-.99f*t-.49f*t*t)-Vector3.up*(1.88f*(1-t));
                            strand.SetPosition(j,p);
                        }
                    }
                    yield return null;
                }
            }
            finally
            {
                foreach(var strand in filaments)if(strand)Destroy(strand.gameObject);
                Destroy(pulse);
            }
        }

        // World-space particles keep their arcs independent of the model's import scale.
        internal static ParticleSystem Sparks(Transform owner,float life)
        {
            var root=new GameObject("Soul sparks");
            root.transform.SetParent(owner,false);
            var ps=root.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.startLifetime=life;main.startSpeed=0;main.startSize=.098f;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.scalingMode=ParticleSystemScalingMode.Shape;
            main.maxParticles=330;
            var shape=ps.shape;shape.enabled=false;
            var emission=ps.emission;emission.enabled=false;
            var tint=ps.colorOverLifetime;tint.enabled=true;
            Gradient ramp=new Gradient();
            ramp.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.36f,.36f),new GradientAlphaKey(0,1)});
            tint.color=ramp;
            var scale=ps.sizeOverLifetime;scale.enabled=true;
            scale.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,.045f));
            var renderer=root.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
            renderer.alignment=ParticleSystemRenderSpace.View;
            renderer.normalDirection=1;
            renderer.sharedMaterial=Spirit;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        internal static void Orbit(Transform room,Vector3 point)
        {
            var ps=Sparks(room,5);
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.localPosition=point;
            var main=ps.main;
            main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.startLifetime=new ParticleSystem.MinMaxCurve(3.6f,6.4f);
            main.startSize=new ParticleSystem.MinMaxCurve(.062f,.175f);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.09f,.67f,.77f,.64f),new Color(.47f,1,.89f,.8f));
            main.prewarm=true;
            var shape=ps.shape;
            shape.enabled=true;
            shape.shapeType=ParticleSystemShapeType.Circle;
            shape.rotation=new Vector3(90,0,0);
            shape.radius=3.15f;
            shape.radiusThickness=.52f;
            var drift=ps.velocityOverLifetime;
            drift.enabled=true;
            drift.space=ParticleSystemSimulationSpace.Local;
            drift.y=new ParticleSystem.MinMaxCurve(.16f,.45f);
            drift.x=drift.z=new ParticleSystem.MinMaxCurve(-.07f,.07f);
            var size=ps.sizeOverLifetime;
            size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(
                new Keyframe(0,0),new Keyframe(.26f,1),new Keyframe(.67f,.82f),new Keyframe(1,0)));
            var emission=ps.emission;
            emission.enabled=true;
            emission.rateOverTime=17;
            ps.Play();
        }
        static Material spirit;
        static Material Spirit=>spirit?spirit:spirit=new Material(Resources.Load<Shader>("Undercroft/Spirit")){hideFlags=HideFlags.HideAndDontSave};
        static readonly Color Pearl=new Color(.53f,1,.94f,.8f), Jade=new Color(.025f,.81f,.65f,.62f);
        internal static void Scatter(Transform parent,Vector3 point,Color hue,float speed=1)
        {
            var ps=Sparks(parent,.95f);
            for(int i=0;i<86;i++)
            {
                float t=(i+.5f)/86,theta=2.4f*i;
                float mag=Mathf.Sqrt(1-(2*t-1)*(2*t-1));
                Vector3 dir=new Vector3(mag*Mathf.Cos(theta),2*t-1,mag*Mathf.Sin(theta));
                ps.Emit(new ParticleSystem.EmitParams {position=point+dir*.16f,velocity=dir*(.31f+(i%13)*.13f)*speed,
                    startColor=hue,startSize=.091f+i%7*.032f},1);
            }
            Destroy(ps.gameObject,1.3f);
        }
        float tick;
        void Update()
        {
            float dt=Time.deltaTime;
            if(dt<=0 || !crystal)return;
            if(age<1.44f && age+dt>=1.44f)
            {
                Scatter(transform,crystal.transform.position+transform.forward*.43f,Pearl,2.1f);
                DawnSeals.Sound(crystal.transform.position,"DeathRites/Recall",.31f,.74f);
            }
            age+=dt;
            float flare=Mathf.Exp(-Mathf.Abs(age-1.44f)*3);
            float power=bound?Mathf.SmoothStep(.12f,.86f,age/1.45f):.12f;
            float time=Time.time;
            rock.SetFloat("_Soul",power*(.83f+.14f*Mathf.Sin(time*2))+flare*1.6f);
            crystal.intensity=.15f+power*2.8f+flare*12;
            if((tick-=dt)>0)return;
            tick=bound?.041f:.081f;
            var center=crystal.transform.position;
            for(int i=0;i<3;i++)
            {
                float t=Mathf.Repeat(time*.29f+i*.32f,1);
                float a=time*1.76f+i*2.094f+t*2.6f;
                float radius=(.42f+1.03f*(1-t))*(1-.79f*flare);
                Vector3 w=transform.right*Mathf.Cos(a)+transform.forward*Mathf.Sin(a);
                var p=center+w*radius+Vector3.up*(t*2.68f-1.65f);
                breath.Emit(new ParticleSystem.EmitParams{position=p,startColor=i==0?Pearl:Jade,
                    velocity=Vector3.up*(.56f+.14f*i)-w*.28f,
                    startSize=(bound?.228f:.145f)*(.88f+.21f*Mathf.Cos(3.8f*time+i))},1);
                if(!bound)continue;
                float angle=time*(1.15f+4.25f*(1-Mathf.SmoothStep(0,1,(age-1.6f)/.58f)))+i*2.094f;
                var rim=transform.right*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle);
                threads.Emit(new ParticleSystem.EmitParams{position=center+rim*(.878f-.57f*flare)+transform.forward*.41f,
                    startColor=Pearl,startSize=.112f+.24f*flare},1);
            }
        }
    }
}
