using UnityEngine;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    internal sealed class ForgeEffects : System.IDisposable
    {
        readonly Transform root;
        readonly Light glow;
        readonly ParticleSystem sparks,scale,steam;
        readonly Material vapour,surface;
        readonly bool master;
        readonly System.Random random=new(127);
        readonly AudioClip clang,hiss;
        readonly AudioSource fire;
        float emberCredit,steamCredit;
        float plunged=-1,lifted=-1,contact;
        bool wet;
        Transform pool;
        float Random(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        internal ForgeEffects(Transform owner,bool rankTwo)
        {
            root=owner;
            master=rankTwo;
            glow=new GameObject("Radiant steel").AddComponent<Light>();
            glow.transform.SetParent(owner,false);
            glow.range=1.7f;
            glow.shadows=LightShadows.None;
            sparks=Particles(.46f,1.13f);
            var streak=sparks.GetComponent<ParticleSystemRenderer>();
            streak.renderMode=ParticleSystemRenderMode.Stretch;
            streak.velocityScale=.038f;
            streak.lengthScale=1.8f;
            scale=Particles(.62f,.41f);
            steam=Particles(1.09f,0);
            vapour=new Material(Resources.Load<Shader>("CombatProps/BlastSmoke"));
            steam.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapour;
            var size=steam.sizeOverLifetime;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.19f,1,1.45f));
            var spin=steam.rotationOverLifetime;
            spin.enabled=true;
            spin.z=new ParticleSystem.MinMaxCurve(-1.4f,1.4f);
            surface=new Material(Resources.Load<Shader>("Undercroft/QuenchSurface"));
            clang=Resources.Load<AudioClip>("Undercroft/SmithBlow");
            hiss=Resources.Load<AudioClip>("Undercroft/Quenching");
            fire=Sound(Resources.Load<AudioClip>("Playtest/Hearth"),.15f,.93f);
            fire.loop=true;
            Sound(Resources.Load<AudioClip>("Undercroft/Bellows"),.70f,1);
        }

        ParticleSystem Particles(float life,float gravity)
        {
            var p=BindingShrine.Sparks(root,life);
            var main=p.main;
            main.useUnscaledTime=true;
            main.gravityModifier=gravity;
            return p;
        }

        AudioSource Sound(AudioClip clip,float volume,float pitch)
        {
            var source=root.gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.ignoreListenerPause=true;
            source.pitch=pitch;
            source.volume=volume;
            AudioBus.Route(source,null);
            source.clip=clip;
            source.Play();
            return source;
        }

        internal void Glow(Vector3 p,float heat,float hit,float cool)
        {
            glow.transform.position=p+Vector3.up*.21f;
            glow.color=Color.Lerp(new Color(1,.24f,.033f),new Color(.42f,.82f,1),cool);
            glow.intensity=.065f+heat*.69f+hit*2.6f+cool*.38f;
        }

        static void Emit(ParticleSystem ps,Vector3 p,Vector3 v,float size,float life,Color color)
        {
            ps.Emit(new ParticleSystem.EmitParams {
                position=p,velocity=v,startSize=size,startLifetime=life,startColor=color
            },1);
        }

        internal void Stoke(Vector3 p,float temp,float dt)
        {
            emberCredit+=temp*62*dt;
            while(emberCredit>=1)
            {
                emberCredit--;
                var v=new Vector3(Random(-.55f,.55f),Random(.9f,2.2f),Random(-.42f,.42f));
                Emit(scale,p+v*.085f,v,Random(.012f,.044f),Random(.24f,.63f),new Color(1,.39f,.056f));
            }
        }

        internal void Blow(Vector3 p,int blow)
        {
            bool finish=blow==3;
            Sound(clang,finish?.71f:.62f,finish?(master?1.11f:.93f):blow==1?.98f:1.055f);
            int n=finish?(master?95:74):48;
            for(int i=0;i<n;i++)
            {
                float a=Random(0,Mathf.PI*2);
                var v=new Vector3(Mathf.Cos(a),Random(.24f,1.08f),Mathf.Sin(a))*Random(.83f,finish?3.3f:2.67f);
                Color c=Color.Lerp(new Color(1,.22f,.024f),new Color(1,.86f,.31f),Random(0,1));
                Emit(sparks,p+v*.024f,v,Random(.017f,.034f),Random(.13f,.43f),c);
                if(i%3==0)Emit(scale,p,v*.66f,Random(.024f,.064f),Random(.24f,.59f),c);
            }
        }

        void Spray(Vector3 p,int n)
        {
            for(int i=0;i<n;i++)
            {
                var v=new Vector3(Random(-1,1),Random(.74f,2.17f),Random(-.78f,.78f));
                Emit(sparks,p+v*.03f,v,Random(.006f,.018f),Random(.14f,.36f),new Color(.48f,.78f,.92f,.72f));
            }
        }

        internal void Quench(Transform vat,Vector3 water,Vector3 p,Vector3 aim,float tip,float t,float dt)
        {
            fire.volume=.15f*(1-Mathf.SmoothStep(0,1,t/.56f));
            if(!pool)
            {
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name="Quench ripples";
                var collider=quad.GetComponent<Collider>();
                collider.enabled=false;
                Object.Destroy(collider);
                pool=quad.transform;
                pool.SetParent(vat,false);
                pool.localPosition=Vector3.up*.376f;
                pool.localRotation=Quaternion.Euler(90,0,0);
                pool.localScale=new Vector3(.825f,.36f,1);
                quad.GetComponent<Renderer>().sharedMaterial=surface;
            }
            float reach=(water.y-p.y)/aim.y;
            var line=p+aim*Mathf.Min(tip,reach);
            if(reach<=tip && !wet)
            {
                wet=true;
                plunged=t;
                contact=vat.InverseTransformPoint(line).x*1.8f;
                Sound(hiss,.68f,.94f);
                Spray(line,39);
            }
            if(wet && lifted<0)
            {
                steamCredit+=dt*133*(1-Ease(t-plunged));
                while(steamCredit>=1)
                {
                    steamCredit--;
                    var drift=vat.right*Random(-.21f,.21f)+vat.forward*Random(-.13f,.13f);
                    var from=line+drift*.45f;
                    from.y=water.y+.024f;
                    Emit(steam,from,drift*1.76f+Vector3.up*Random(.29f,.76f),Random(.35f,.71f),
                        Random(.57f,1.2f),new Color(.62f,.69f,.73f,Random(.24f,.65f)));
                }
                if(reach>tip)
                {
                    lifted=t;
                    Spray(line,12);
                }
            }
            if(lifted>0 && t-lifted<.36f && Random(0,1)<dt*21)
                Emit(scale,p+aim*Random(.04f,tip),Vector3.down*.23f,.024f,.2f,new Color(.5f,.81f,.93f));
            surface.SetVector("_Disturbance",new Vector4(wet?t-plunged:-1,wet?contact:-.21f,lifted<0?-1:t-lifted,t));
        }

        static float Ease(float seconds)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.93f,seconds));

        public void Dispose()
        {
            if(pool){pool.gameObject.SetActive(false);Object.Destroy(pool.gameObject);}
            Object.Destroy(surface);
            Object.Destroy(vapour);
        }
    }
}
