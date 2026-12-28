using UnityEngine;

namespace DungeonGen
{
    // A committed recipe is presented on the player's own table. No gameplay
    // state changes on animation events, including skip and interrupted playback.
    [DefaultExecutionOrder(9500)]
    internal sealed class BrewSequence:MonoBehaviour
    {
        CampaignInventory owner;
        GearPanel panel;
        Formula recipe;
        WorkshopCamera workshop;
        Camera view;
        Transform work,bowl,handle,flask,cork;
        Pose bowlRest,grip;
        ParticleSystem drops;
        LineRenderer stream;
        Material flow;
        Transform[] herbs;
        int emitted;
        MaterialPropertyBlock liquid;
        MeshRenderer bottle;
        Light lamp;
        float elapsed,scale;
        bool finished;

        internal void Begin(CampaignInventory bag,GearPanel display,Transform mortar,Formula f)
        {
            owner=bag;panel=display;recipe=f;
            view=Camera.main;
            var kit=Resources.Load<GameObject>("CombatProps/Drink")?.GetComponent<PotionDrinkPose>();
            if(!view || !kit || !mortar.Find("Pestle")){Finish(false);return;}
            try
            {
                workshop=new WorkshopCamera(view);
                bowl=mortar;
                handle=bowl.Find("Pestle");
                bowlRest=new Pose(bowl.localPosition,bowl.localRotation);
                grip=new Pose(handle.localPosition,handle.localRotation);
                scale=bowl.lossyScale.y;
                work=new GameObject("Apothecary").transform;
                work.SetPositionAndRotation(bowl.position,bowl.rotation);
                work.localScale=Vector3.one*scale;
                flask=Instantiate(kit.flask,work,false);
                cork=Instantiate(kit.stopper,work,false);
                flask.localScale=cork.localScale=Vector3.one*1.34f;
                bottle=flask.GetComponent<MeshRenderer>();
                liquid=new MaterialPropertyBlock();
                liquid.SetFloat("_Mana",f.mix.belt==1?1:0);
                if(f.tonic!=Tonic.None)liquid.SetColor("_Infusion",f.tint);
                var caps=Resources.Load<GrottoCollection>("GrottoCollection").caps;
                var stem=Resources.Load<Mesh>("Harvest/Stem");
                herbs=new Transform[f.mix.cost[0].count];
                for(int i=0;i<herbs.Length;i++)
                {
                    var herb=new GameObject("Glowcap").transform;
                    herbs[i]=herb;
                    herb.SetParent(work,false);
                    herb.gameObject.AddComponent<MeshFilter>().sharedMesh=stem;
                    var cap=herb.gameObject.AddComponent<MeshRenderer>();
                    cap.sharedMaterial=caps.GetComponent<MeshRenderer>().sharedMaterial;
                    var pigment=new MaterialPropertyBlock();
                    pigment.SetColor("_EmissionColor",new Color(.18f,1.1f,.86f));
                    cap.SetPropertyBlock(pigment);
                }
                flow=new Material(Resources.Load<Shader>("Undercroft/Filament"));
                flow.SetColor("_Elixir",f.tint);
                stream=work.gameObject.AddComponent<LineRenderer>();
                stream.sharedMaterial=flow;
                stream.positionCount=20;
                stream.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                stream.useWorldSpace=true;
                drops=BindingShrine.Sparks(work,.26f);
                var main=drops.main;
                main.useUnscaledTime=true;
                lamp=work.gameObject.AddComponent<Light>();
                lamp.range=1.12f*scale;
                lamp.color=f.tint;
                var fx=work.gameObject.AddComponent<AudioSource>();
                fx.ignoreListenerPause=true;
                fx.playOnAwake=false;
                var audio=GetComponent<PlayerMeleeAudio>();
                if(audio)AudioBus.Route(fx,audio.CombatGroup);
                fx.clip=Resources.Load<AudioClip>("Undercroft/Brewing");
                fx.volume=.57f;
                fx.Play();
                PoseAt(0);
            }
            catch(System.Exception e){Debug.LogException(e);Finish(false);}
        }

        Vector3 Point(Vector3 p)=>work.TransformPoint(p);
        void Spark(Vector3 pos,Vector3 velocity,float radius,float lifetime)
        {
            drops.Emit(new ParticleSystem.EmitParams{position=pos,velocity=velocity*scale,
                startSize=radius*scale,startColor=recipe.tint,startLifetime=lifetime},1);
        }

        void PoseAt(float t)
        {
            float S(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float grind=S(.14f,.49f)-S(1.78f,2.07f);
            float raise=S(1.99f,2.39f)-S(3.08f,3.53f);
            float tilt=S(2.04f,2.52f)-S(2.94f,3.33f);
            float clear=S(1.79f,2.09f)-S(3.53f,3.89f);
            for(int i=0;i<herbs.Length;i++)
            {
                var herb=herbs[i];
                float crush=.38f*S(.36f,.51f)+.62f*S(.72f+i*.23f,1.47f+i*.16f);
                var side=i==0?1:-1;
                herb.localPosition=new Vector3(.049f*side,.133f-.055f*crush,.012f);
                herb.localRotation=Quaternion.Euler(12,0,-12*side);
                herb.localScale=Vector3.one*(.189f-.16f*crush);
                if(crush>=1)herb.gameObject.SetActive(false);
            }
            float fill=S(2.35f,3.25f);
            float seal=S(3.36f,3.71f);
            float a=13.6f*t;
            var circle=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var up=Vector3.up;
            var vial=new Vector3(-.22f,.073f,.165f);
            var lip=vial+up*.101f;
            flask.localPosition=vial;
            flask.localRotation=Quaternion.identity;
            cork.localPosition=lip+up*(.013f+.094f*(1-seal)+.014f*(S(3.7f,3.77f)-S(3.77f,3.88f)))
                +new Vector3(-.126f,-.248f,.007f)*(1-S(3.11f,3.51f));
            cork.localRotation=Quaternion.Euler(0,90*seal,73*(1-S(3.11f,3.53f)));
            liquid.SetFloat("_Drink",1-fill);
            bottle.SetPropertyBlock(liquid);

            // Rotate around the pouring lip so its stream stays over the bottle.
            var turn=Quaternion.AngleAxis(59*tilt,Vector3.forward);
            var rim=new Vector3(-.145f,.186f,0);
            var start=Vector3.Lerp(rim,lip+new Vector3(.06f,.117f,0),raise);
            bowl.SetPositionAndRotation(Point(start-turn*rim),work.rotation*turn);
            var ball=Vector3.Lerp(grip.position,up*(.118f+.002f*Mathf.Cos(2*a))+.034f*circle,grind)
                +up*.059f*(S(.06f,.29f)-S(.29f,.44f));
            var angle=Quaternion.Slerp(grip.rotation,Quaternion.FromToRotation(up,up+.34f*circle),grind);
            float lift=S(1.63f,1.87f)-S(2.06f,2.36f)+S(3.26f,3.56f)-S(3.83f,4.10f);
            handle.SetPositionAndRotation(Point(Vector3.Lerp(ball,new Vector3(.19f,.058f,.213f),clear)+up*.187f*lift),
                work.rotation*Quaternion.Slerp(angle,Quaternion.AngleAxis(-76,Vector3.forward),clear));
            if(t*32>emitted)
            {
                emitted=Mathf.CeilToInt(t*32);
                if(grind>.65f || (seal>0 && seal<1))
                    Spark(Point(grind>.65f?up*.166f+.063f*circle:lip),up*.19f+work.right*.041f*Mathf.Sin(a),.023f,.39f);
                if(t>2.53f && t<3.12f)
                    Spark(Point(lip),up*.155f+work.right*.09f*Mathf.Sin(a*5),.019f,.18f);
            }
            stream.enabled=t>2.31f && t<3.2f;
            if(stream.enabled)
            {
                flow.SetFloat("_PourTime",t);
                float strength=S(2.31f,2.51f)-S(3.03f,3.2f);
                stream.startWidth=.018f*strength*scale;
                stream.endWidth=.011f*strength*scale;
                for(int i=0;i<stream.positionCount;i++)
                {
                    float u=Mathf.Lerp(S(3.06f,3.2f),S(2.31f,2.48f),i/(float)(stream.positionCount-1));
                    stream.SetPosition(i,Point(Vector3.Lerp(start,lip,u)+up*(u*(1-u)*.155f)));
                }
            }
            lamp.intensity=.26f+.62f*grind+1.4f*tilt+.7f*(S(3.55f,3.74f)-S(3.74f,4));
            var eye=Point(new Vector3(-.09f-.07f*raise,.68f,.936f+.138f*raise));
            var look=Point(new Vector3(-.082f-.05f*fill,.144f+.052f*raise,.075f));
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye,work.up));
            view.fieldOfView=42;
        }

        void LateUpdate()
        {
            if(finished)return;
            if(!view || !owner || !bowl || !handle || Input.GetKeyDown(KeyCode.Space)){Finish(true);return;}
            elapsed+=Time.unscaledDeltaTime;
            PoseAt(elapsed);
            int stage=elapsed<.47f?0:elapsed<2.07f?1:elapsed<3.54f?2:3;
            panel.ShowStroke(stage switch {0=>"Prepare the mortar",1=>"Grind",2=>"Pour",_=>recipe.name},
                stage,Mathf.Max(1-Mathf.Clamp01(elapsed/.24f),Mathf.InverseLerp(3.94f,4.2f,elapsed)));
            if(elapsed>=4.2f)Finish(true);
        }

        internal void Finish(bool resume)
        {
            if(finished)return;
            finished=true;
            if(bowl)bowl.SetLocalPositionAndRotation(bowlRest.position,bowlRest.rotation);
            if(handle)handle.SetLocalPositionAndRotation(grip.position,grip.rotation);
            workshop?.Restore();
            if(work){work.gameObject.SetActive(false);Destroy(work.gameObject);}
            if(flow)Destroy(flow);
            if(owner)owner.EndBrew();
            if(resume)panel?.ResumeForge();
            Destroy(this);
        }
        void OnDisable()=>Finish(true);
    }
}
