using UnityEngine;

namespace DungeonGen
{
    [DefaultExecutionOrder(9500)]
    internal sealed class BowSequence : MonoBehaviour
    {
        CampaignInventory owner;
        GearPanel panel;
        WorkshopCamera workshop;
        Camera view;
        Transform table,work,model;
        AnimationClip pull;
        MoonstringRig moon;
        SkinnedMeshRenderer prod;
        AudioClip draw,loose,click;
        Light glint;
        float time,stroke,clock;
        float height;
        int beats,rank;
        bool pulling,finished,queued,released;
        const float Start=.81f,Stroke=.48f;

        internal void Begin(CampaignInventory bag,GearPanel display,Camera camera,Transform bench,
            WeaponDefinition weapon,int level)
        {
            owner=bag;
            panel=display;
            table=bench;
            view=camera;
            rank=level;
            try
            {
                workshop=new WorkshopCamera(view);
                work=new GameObject("Bowcraft test draw").transform;
                Mount(weapon);
                var source=GetComponent<PlayerBowAudio>();
                click=Resources.Load<AudioClip>(prod?"WorldFoley/LooseBolt2":"CombatProps/PickPin");
                draw=source?source.BenchDraw:null;
                loose=source?source.BenchLoose:null;
                glint=new GameObject("Bench light").AddComponent<Light>();
                glint.transform.SetParent(work,false);
                glint.transform.localPosition=new Vector3(-.34f,.63f,.23f);
                glint.color=moon?new Color(.48f,.86f,1):new Color(1,.77f,.49f);
                glint.range=1.9f;
                glint.shadows=LightShadows.None;
                Sound(prod?click:source?source.BenchNock:null,.84f,.39f);
                if(moon)Sound(Resources.Load<AudioClip>("Feedback/Spells/MoonstringCharge"),.78f,.18f);
            }
            catch(System.Exception error)
            {
                Finish(false);
                Debug.LogException(error);
            }
        }

        void Mount(WeaponDefinition weapon)
        {
            // Use only the authored player rigs. Isolate the preview from the live
            // animator, arrow, input, weapon camera and combat colliders.
            var original=weapon?weapon.viewmodelPrefab:GetComponent<PlayerBow>().bowRoot.gameObject;
            model=Instantiate(original,work,false).transform;
            model.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            model.localScale=Vector3.one;
            foreach(var child in model.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer=0;
                if(child.name is "Quarrel" or "Arrow_Knocked")child.gameObject.SetActive(false);
            }
            foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            foreach(var behaviour in model.GetComponentsInChildren<Behaviour>(true))behaviour.enabled=false;
            model.gameObject.SetActive(true);
            if(!weapon)
            {
                var anim=model.GetComponent<Animator>();
                foreach(var clip in anim.runtimeAnimatorController.animationClips)
                    if(clip.name.Contains("pullback"))pull=clip;
                model.localRotation=Quaternion.LookRotation(Vector3.up,Vector3.right);
                model.localPosition=new Vector3(-.323f,0,-.117f);
                model.localScale=Vector3.one*1.04f;
                height=.068f;
            }
            else if(weapon.Casts)
            {
                model.localRotation=Quaternion.LookRotation(Vector3.right,Vector3.forward)*
                    Quaternion.Inverse(Quaternion.LookRotation(Vector3.forward,new Vector3(1,-1,0)));
                model.localScale=Vector3.one*1.16f;
                moon=model.gameObject.AddComponent<MoonstringRig>();
                moon.Bind(null,null);
                moon.enabled=false;
                height=.093f;
            }
            else
            {
                prod=model.GetComponent<SkinnedMeshRenderer>();
                model.localRotation=Quaternion.Euler(0,64,0);
                model.localScale=Vector3.one*1.03f;
                model.localPosition=model.localRotation*new Vector3(0,0,-.18f);
                height=.154f;
            }
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                renderer.updateWhenOffscreen=true;
        }

        void Sound(AudioClip clip,float pitch,float volume)
        {
            if(!clip)return;
            var fx=work.gameObject.AddComponent<AudioSource>();
            fx.ignoreListenerPause=true;
            fx.playOnAwake=false;
            fx.spatialBlend=0;
            var audio=GetComponent<PlayerMeleeAudio>();
            if(audio)AudioBus.Route(fx,audio.CombatGroup);
            fx.pitch=pitch;
            fx.PlayOneShot(clip,volume);
        }

        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        void LateUpdate()
        {
            if(finished)return;
            if(!view || !table || !owner || Input.GetKeyDown(KeyCode.Space)){Finish(true);return;}
            float dt=Mathf.Min(Time.unscaledDeltaTime,.065f);
            clock+=dt;
            time+=dt;
            if(time>.23f && Input.GetMouseButtonDown(0))queued=true;
            if(beats<3 && time>=Start && !pulling && (queued || Input.GetMouseButton(0)))
            {
                pulling=true;
                queued=false;
                if(!prod)Sound(draw,.78f+.14f*beats,.26f);
            }
            if(pulling)
            {
                stroke+=dt;
                if(stroke>=Stroke)
                {
                    stroke=0;
                    pulling=false;
                    Sound(click,.78f+.13f*beats,prod?.46f:.25f);
                    if(++beats==3)time=0;
                }
            }
            bool test=beats==3;
            float set=(beats+Ease(0,.39f,stroke))/3;
            float snap=test?time-.97f:-1;
            if(!released && snap>=0)
            {
                released=true;
                Sound(loose,prod?.72f:moon?1.14f:.96f,prod?.45f:.59f);
                if(prod)Sound(Resources.Load<AudioClip>("WorldFoley/Unlock1"),.95f,.39f);
            }
            float ring=snap<0?0:Mathf.Sin(snap*81)*Mathf.Exp(-snap*11);
            float lift=test?Ease(.05f,.63f,time)*(1-Ease(1.2f,1.85f,time)):0;
            float pullTo=prod?set:Mathf.Lerp(.54f*set,1,lift);
            float flex=pullTo*(1-Ease(0,.086f,snap));
            if(moon)moon.Pose(flex,ring);
            if(prod)prod.SetBlendShapeWeight(0,Mathf.Clamp01(flex-.12f*ring)*100);
            // The authored pull stores most of its travel in the final third.
            if(pull)pull.SampleAnimation(model.gameObject,pull.length*Mathf.Pow(Mathf.Clamp01(flex-.1f*ring),.345f));

            float travel=Ease(0,Start,clock);
            float rock=Mathf.Sin(clock*1.7f);
            var axis=table.rotation;
            // Stay above the hammer heads on the worktop. Respect layout edits
            // to the bench scale, rotation and position, even during a test draw.
            var centre=table.TransformPoint(new Vector3(0,.765f,.05f));
            float check=rank==2?Mathf.Sin(set*2*Mathf.PI):0;
            float impulse=Mathf.Sin(stroke/Stroke*Mathf.PI);
            var pos=centre+axis*new Vector3(.012f*rock+.039f*check,height+.149f*lift+.11f*(1-travel)+.014f*impulse,
                .055f*lift+(prod?.027f:-.056f)*flex+.024f*ring);
            var roll=Quaternion.Euler(-4-(prod?8:18)*lift+3*ring-3*impulse,7-12*lift+1.5f*rock,3*(1-travel)+2*lift+5*check);
            work.SetPositionAndRotation(pos,axis*roll);
            glint.intensity=.62f+(moon?1.36f:.27f)*flex;
            var eye=centre+axis*new Vector3(.145f-.20f*travel,1.064f+.12f*lift,.54f+.068f*lift);
            var aim=centre+axis*new Vector3(0,height+.12f*lift,prod?.102f:.083f+.08f*flex);
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye,axis*Vector3.up));
            // Maintain horizontal clearance for the tips on narrower screens.
            float framing=Mathf.Max(1,1.7f/view.aspect);
            float field=(prod?51:47)+4*lift+7*(1-travel);
            view.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(framing*Mathf.Tan(field*.5f*Mathf.Deg2Rad));
            string action=prod?(rank==1?"Set the ratchet":"Tension the prod"):
                rank==2?"Flex the limbs":"Tension the string";
            panel.ShowStroke(test?(released?"Tension set":"Test draw"):
                clock<Start?(rank==2?"Setting the reinforcement":prod?"Seating the mechanism":"Fitting the string"):action+"   ·   Tap or hold LMB",
                beats,1-Ease(0,.24f,clock)+(test?Ease(1.75f,2.05f,time):0));
            if(test && time>=2.05f)Finish(true);
        }

        internal void Finish(bool resume)
        {
            if(finished)return;
            finished=true;
            workshop?.Restore();
            if(work){work.gameObject.SetActive(false);Destroy(work.gameObject);}
            if(owner)owner.ReleaseBow();
            if(resume)panel?.ResumeForge();
            Destroy(this);
        }

        void OnDisable()=>Finish(true);
    }
}
