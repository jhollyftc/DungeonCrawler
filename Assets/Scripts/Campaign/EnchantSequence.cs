using UnityEngine;

namespace DungeonGen
{
    // Only a visual performance. The ledger has committed before this starts.
    [DefaultExecutionOrder(9500)]
    internal sealed class EnchantSequence:MonoBehaviour
    {
        CampaignInventory owner;
        GearPanel panel;
        EnchantingAltar altar;
        WorkshopCamera workshop;
        Camera view;
        Transform work,weapon,crystal;
        Material glow,gem;
        ParticleSystem threads;
        Light lamp;
        AudioSource fx;
        AudioClip release;
        Vector3 center,tip;
        Color tint;
        string result;
        bool finished,struck,attune,lifting;
        float elapsed;

        internal void Begin(CampaignInventory bag,GearPanel display,EnchantingAltar site,Possession item,SmithJob job,Smithwork prior)
        {
            owner=bag;panel=display;altar=site;
            view=Camera.main;
            var w=item.Weapon;
            var original=w.worldPrefab?w.worldPrefab.GetComponentInChildren<MeshFilter>():null;
            if(!view || !original || !original.sharedMesh){Finish(false);return;}
            try
            {
                workshop=new WorkshopCamera(view);
                altar.Present(false);
                work=new GameObject("Inscription").transform;
                work.SetPositionAndRotation(site.Anchor,Quaternion.LookRotation(site.transform.right,site.transform.up));
                attune=job==SmithJob.Attune;
                lifting=job==SmithJob.Erase;
                result=attune?prior.rank==0?"Crystal bound":"Core attuned":lifting?"Rune lifted":job+" inscribed";
                var element=lifting?(SmithJob)prior.rune:job;
                tint=element switch {
                    SmithJob.Cinder=>new Color(1,.26f,.036f), SmithJob.Rime=>new Color(.16f,.72f,1),
                    SmithJob.Reprisal=>new Color(.26f,1,.73f), SmithJob.Bloodbond=>new Color(1,.048f,.11f),
                    _=>w.power switch {
                        WeaponDefinition.Power.Bloom=>new Color(.36f,1,.28f),
                        WeaponDefinition.Power.Flame=>new Color(1,.32f,.042f),
                        WeaponDefinition.Power.Frost=>new Color(.16f,.78f,1), _=>EnchantingAltar.Violet }
                };
                Mount(original,item);
                crystal=Instantiate(Resources.Load<GameObject>("Trade/Opal"),work,false).transform;
                foreach(var c in crystal.GetComponentsInChildren<Collider>())c.enabled=false;
                gem=crystal.gameObject.AddComponent<AltarStone>().Tint(crystal.gameObject,tint);
                lamp=work.gameObject.AddComponent<Light>();
                lamp.range=2.6f;lamp.color=tint;
                threads=BindingShrine.Sparks(work,.44f);
                var main=threads.main;
                main.useUnscaledTime=true;
                fx=work.gameObject.AddComponent<AudioSource>();
                fx.ignoreListenerPause=true;
                fx.playOnAwake=false;
                var audio=GetComponent<PlayerMeleeAudio>();
                if(audio)AudioBus.Route(fx,audio.CombatGroup);
                fx.pitch=lifting?.73f:attune && prior.rank==1?1.03f:.89f;
                string voice=attune?w.name:element switch {
                    SmithJob.Cinder=>"Sunspire",SmithJob.Rime=>"Winterbell",
                    SmithJob.Bloodbond=>"Briarheart",_=>"Stormcall"};
                fx.PlayOneShot(Resources.Load<AudioClip>("Feedback/Spells/"+voice+"Charge"),.29f);
                release=Resources.Load<AudioClip>(job switch {
                    SmithJob.Cinder=>"Feedback/Edges/EmberHit",SmithJob.Rime=>"Feedback/Edges/RimeHit",
                    SmithJob.Bloodbond=>"Feedback/Edges/TitheHit",SmithJob.Reprisal=>"Feedback/Brace",
                    SmithJob.Erase=>"CombatProps/PickPin",_=>"Feedback/Spells/"+voice+"Cast"});
                Pose(0);
            }
            catch(System.Exception e){Debug.LogException(e);Finish(false);}
        }

        void Mount(MeshFilter original,Possession item)
        {
            // Borrow the existing pickup mesh in isolation. Keep scripts and physics off the altar.
            var mesh=original.sharedMesh;
            var bounds=mesh.bounds;
            float scale=1.52f/bounds.size.z;
            weapon=new GameObject(item.Label,typeof(MeshRenderer),typeof(MeshFilter)).transform;
            weapon.SetParent(work,false);
            weapon.localScale=Vector3.one*scale;
            center=bounds.center;
            tip=center-Vector3.forward*(bounds.size.z*.38f);
            weapon.GetComponent<MeshFilter>().sharedMesh=mesh;
            var surface=weapon.GetComponent<MeshRenderer>();
            surface.sharedMaterials=original.GetComponent<MeshRenderer>().sharedMaterials;
            Craftsmanship.Finish(surface,item.make,item.Restored);
            var runes=new GameObject("Inlay",typeof(MeshRenderer),typeof(MeshFilter));
            runes.transform.SetParent(weapon,false);
            runes.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=runes.GetComponent<MeshRenderer>();
            glow=new Material(Resources.Load<Shader>("Undercroft/Inscribe"));
            glow.SetColor("_Tint",tint);
            glow.SetVector("_Section",new Vector4(bounds.min.z,0,1/bounds.size.z,scale/.087f));
            var passes=new Material[mesh.subMeshCount];
            System.Array.Fill(passes,glow);
            r.sharedMaterials=passes;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        void Pose(float t)
        {
            float rise=Ease(.05f,1,t),bind=Ease(.87f,2.12f,t),wave=Ease(1.82f,3.06f,t);
            float pulse=Mathf.Exp(-Mathf.Pow((t-2.05f)*6,2));
            float aspect=Mathf.Min(1,view.aspect/1.58f);
            Vector3 eye=new(0,.61f,-1.99f/aspect+.24f*rise);
            Vector3 aim=new(0,.267f,-.22f);
            view.transform.SetPositionAndRotation(work.TransformPoint(eye),Quaternion.LookRotation(work.TransformDirection(aim-eye),work.up));
            view.fieldOfView=39;
            weapon.localRotation=Quaternion.Euler(0,0,4+7*rise+2*pulse)*Quaternion.LookRotation(Vector3.left,Vector3.up)
                *Quaternion.AngleAxis(-24+33*rise+11*wave,Vector3.forward);
            weapon.localPosition=new Vector3(0,.196f*rise+.02f*Mathf.Sin(4*t),-.34f)
                -weapon.localRotation*Vector3.Scale(center,weapon.localScale);
            var head=weapon.TransformPoint(tip);
            var source=work.TransformPoint(new Vector3(-.22f*rise,.49f*rise,-.15f-.35f*rise));
            float arc=Mathf.Sin(bind*Mathf.PI);
            crystal.position=Vector3.Lerp(source,head,bind)+work.up*(.072f*arc)
                +work.TransformDirection(0,Mathf.Cos(bind*7),Mathf.Sin(bind*7))*(.069f*arc);
            crystal.localRotation=Quaternion.Euler(24,99*t+240*bind,14);
            crystal.localScale=Vector3.one*(.85f+.25f*rise-.36f*bind);
            gem.SetFloat("_Dissolve",Ease(1.16f,2.05f,t));
            gem.SetFloat("_Pulse",.16f+.67f*bind);
            float lit=lifting?Ease(0,.6f,t):Ease(1.52f,1.91f,t);
            glow.SetVector("_Transfer",new Vector4((lifting?1-wave:wave)*1.24f-.12f,
                (.94f+pulse)*lit*(1-Ease(3,3.74f,t)),0,0));
            lamp.intensity=2.3f+2.4f*rise+4*pulse;
            if(!struck && t>=1.91f)
            {
                struck=true;
                fx.PlayOneShot(release,.32f);
            }
            if(t<.42f || t>3.11f)return;
            // Sample at a fixed rate so long frames still leave continuous spirals.
            int end=(int)(t*252);
            while(sample<end)
            {
                float u=sample++/252f;
                float flight=Mathf.Repeat((u-.42f)*1.39f,1);
                float distance=Ease(1.86f,3.07f,u);
                var axis=distance>0?weapon.forward:(head-crystal.position).normalized;
                var point=distance>0?head+axis*(1.32f*(lifting?1-distance:distance)):
                    Vector3.Lerp(crystal.position,head,flight);
                float radius=distance>0?.052f+.063f*(1-distance):.014f+.086f*Mathf.Sin(flight*Mathf.PI);
                radius*=1+.18f*Mathf.Sin(19*u);
                for(int k=0;k<2;k++)
                {
                    float turn=u*(k==0?22:-17)+k*Mathf.PI+.74f*Mathf.Sin(9*u);
                    var radial=(work.up*Mathf.Cos(turn)+work.forward*Mathf.Sin(turn));
                    threads.Emit(new ParticleSystem.EmitParams{position=point+radial*radius*(k==0?1:.76f),
                        velocity=radial*.067f+axis*.04f,startSize=(k==0?.055f:.037f)+.023f*pulse,startColor=k==0?tint:Color.Lerp(tint,Color.white,.38f)},1);
                    if(sample%7==0)threads.Emit(new ParticleSystem.EmitParams{position=point+radial*radius,
                        velocity=radial*.53f+work.up*.24f,startSize=.047f,startColor=tint},1);
                }
            }
        }
        int sample=106;
        void LateUpdate()
        {
            if(finished)return;
            if(!view || !owner || !altar || Input.GetKeyDown(KeyCode.Space)){Finish(true);return;}
            elapsed+=Mathf.Min(Time.unscaledDeltaTime,.065f);
            Pose(elapsed);
            int stage=elapsed<.89f?0:elapsed<1.91f?1:elapsed<3?2:3;
            panel.ShowStroke(stage switch {
                0=>"Focus the crystal",1=>attune?"Bind the crystal":lifting?"Unweave the rune":"Trace the rune",
                2=>attune?"Resonance":lifting?"Release the binding":"Seal the inscription",_=>result
            },stage,Mathf.Max(1-Ease(0,.32f,elapsed),Ease(3.39f,3.83f,elapsed)));
            if(elapsed>=3.84f)Finish(true);
        }

        internal void Finish(bool resume)
        {
            if(finished)return;
            finished=true;
            workshop?.Restore();
            if(work){work.gameObject.SetActive(false);Destroy(work.gameObject);}
            if(glow)Destroy(glow);
            if(altar)altar.Present(true);
            if(owner)owner.EndRitual();
            if(resume)panel?.ResumeForge();
            Destroy(this);
        }
        void OnDisable()=>Finish(true);
    }
}
