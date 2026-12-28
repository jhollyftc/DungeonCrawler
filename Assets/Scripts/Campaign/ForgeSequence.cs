using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    // The inventory owns the pause and the transaction. This component borrows the view
    // and the installed hammer only for the duration of the work at the three stations.
    [DefaultExecutionOrder(9500)]
    internal sealed class ForgeSequence : MonoBehaviour
    {
        enum Step { Heat, Strike, Quench }
        Step step;
        ForgeStation station;
        GearPanel panel;
        Camera view;
        WorkshopCamera workshop;
        Pose rest;
        Transform hearth,coals,iron,hammer,vat;
        Transform work;
        Material heat;
        Renderer relic;
        Workmanship make;
        ForgeEffects fx;
        bool master,struck,gripped,finished,queued;
        float time,clock,impact,thickness,length,span,anchor;
        int count;
        static readonly Vector3 Up=Vector3.up;
        const float Contact=.22f,Rebound=.53f;

        internal void Begin(ForgeStation source,GearPanel display,Camera camera,Transform kiln,
            Transform bed,Transform face,Transform tool,Transform basin,WeaponDefinition def,MeshFilter model,int rank,Workmanship quality)
        {
            station=source;
            panel=display;
            view=camera;
            hearth=kiln;
            coals=bed;
            iron=face;
            hammer=tool;
            vat=basin;
            master=rank==2;
            make=quality;
            rest=new Pose(hammer.localPosition,hammer.localRotation);
            try
            {
                workshop=new WorkshopCamera(view);
                work=new GameObject("Tempering").transform;
                work.SetParent(transform,true);
                Mount(def,model);
                fx=new ForgeEffects(work,master);
            }
            catch(System.Exception error)
            {
                Finish(false);
                Debug.LogException(error);
            }
        }

        // World drops are authored point-first down local -Z. Keep mesh coordinates
        // (including import scale) and the real materials, without a pickup or physics.
        void Mount(WeaponDefinition def,MeshFilter model)
        {
            var mesh=model.sharedMesh;
            var b=mesh.bounds;
            length=b.size.z*model.transform.lossyScale.z;
            var form=def.form;
            bool blunt=form==WeaponDefinition.Form.Maul || form==WeaponDefinition.Form.Axe;
            bool spear=form==WeaponDefinition.Form.Spear;
            float end=spear?.215f:blunt?.36f:form==WeaponDefinition.Form.Knife?.52f:.63f;
            anchor=spear?.114f:blunt?.185f:end*.49f;
            span=length*(blunt||spear?.032f:end*.178f);
            if(form==WeaponDefinition.Form.Halberd){end=.38f;anchor=.19f;span=.09f;}
            if(form==WeaponDefinition.Form.Greatsword)end=.59f;
            if(form==WeaponDefinition.Form.Flail){end=.153f;anchor=.075f;span=.019f;}
            if(form==WeaponDefinition.Form.BeardedAxe){end=.252f;anchor=.127f;span=.033f;}
            if(form==WeaponDefinition.Form.Rapier)end=.81f;
            // Half depth of the working face, in metres. Bounds include guards,
            // spikes and pommels which would leave the hammer floating in midair.
            thickness=def.name switch
            {
                "GoblinMace"=>.172f, "Headsman"=>.079f,
                "Chapel"=>.064f, "BeardedAxe"=>.028f, "Exile"=>.004f,
                "LongVigil"=>.019f,
                "Blackbriar"=>.028f,
                _ when spear=>.045f,
                _ when form==WeaponDefinition.Form.Greatsword=>.023f,
                _ when form==WeaponDefinition.Form.Halberd=>.036f,
                "Reed"=>.010f, "Gloamhook"=>.014f,
                Craftsmanship.LostBlade=>.015f,
                "GaolKnife"=>.012f, "GoblinSword" or "Gutthorn"=>.015f,
                "RedTithe" or "Pilgrim" or "Sawtooth"=>.020f,
                "Gatewarden" or "Starfracture" or "Nightglass"=>.038f,
                _ when blunt=>b.extents.x*model.transform.lossyScale.x*.95f,
                _ when form==WeaponDefinition.Form.Original=>.015f,
                _=>.029f
            };
            var weapon=new GameObject(def.Label,typeof(MeshFilter),typeof(MeshRenderer)).transform;
            weapon.SetParent(work,false);
            weapon.localScale=model.transform.lossyScale;
            weapon.GetComponent<MeshFilter>().sharedMesh=mesh;
            var surface=weapon.GetComponent<MeshRenderer>();
            surface.sharedMaterials=model.GetComponent<MeshRenderer>().sharedMaterials;
            Craftsmanship.Finish(surface,make,master);
            if(def.name==Craftsmanship.LostBlade && !master)relic=surface;
            heat=new Material(Resources.Load<Shader>("Undercroft/ForgeHeat"));
            heat.SetVector("_Blade",new Vector4(b.min.z,1/b.size.z,end,master?1.12f:1));
            var skin=new GameObject("Incandescence",typeof(MeshFilter),typeof(MeshRenderer));
            skin.transform.SetParent(weapon,false);
            skin.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=skin.GetComponent<MeshRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;
            var layers=new Material[mesh.subMeshCount];
            for(int i=0;i<layers.Length;i++)layers[i]=heat;
            r.sharedMaterials=layers;
            // Work around the head of a hafted weapon or the tip of a bow.
            var pivot=b.center;
            pivot.z=b.min.z+anchor*b.size.z;
            if(def.name=="BoneHarvester")
            {
                // Its sickle curves out of the usual blade plane.
                pivot.x-=.044f;
                weapon.localRotation=Quaternion.Euler(0,-21,0);
            }
            if(def.name=="Headsman")pivot.x-=.032f;
            // The midpoint of a curved edge is off the hilt axis.
            if(form==WeaponDefinition.Form.Sabre)
            {
                pivot.y=def.name=="Reed"?.066f:.04f;
                span=.05f;
            }
            if(form==WeaponDefinition.Form.Halberd)pivot.y=.246f;
            if(form==WeaponDefinition.Form.BeardedAxe)pivot.y=.082f;
            weapon.localPosition=weapon.localRotation * -Vector3.Scale(pivot,weapon.localScale);
        }

        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Look(Vector3 eye,Vector3 focus,float angle)
        {
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye,Up));
            view.fieldOfView=angle;
        }
        void Present(Vector3 point,Vector3 aim,float roll,float glow,float polish=0)
        {
            var cross=Vector3.Cross(-aim,Up);
            var q=Quaternion.LookRotation(-aim,cross)*Quaternion.AngleAxis(roll,Vector3.forward);
            work.SetPositionAndRotation(point,q);
            heat.SetVector("_Temper",new Vector4(glow,clock,polish,impact));
            fx.Glow(point,glow,impact,polish);
        }

        void LateUpdate()
        {
            if(finished)return;
            if(!view || !hammer || !coals || !iron || !hearth || !vat || !station ||
                !station.isActiveAndEnabled || Input.GetKeyDown(KeyCode.Space))
            {
                Finish(true);
                return;
            }
            float dt=Mathf.Min(Time.unscaledDeltaTime,.065f);
            clock+=dt;
            time+=dt;
            impact=Mathf.Max(0,impact-dt*6.6f);
            switch(step)
            {
                case Step.Heat:Heat(dt);break;
                case Step.Strike:Strike();break;
                case Step.Quench:Quench(dt);break;
            }
        }

        void Heat(float dt)
        {
            var outward=hearth.forward;
            var side=hearth.right;
            float push=Ease(0,.49f,time),lift=Ease(1.19f,1.67f,time);
            float temp=Ease(.16f,1.32f,time);
            var p=coals.position+(outward*.42f+Up*.18f)*(hearth.lossyScale.x/3.19f);
            var hot=p+(1-push+lift)*(outward*.42f+Up*.18f);
            var aim=-outward-side*.92f-Up*(.38f-.22f*lift);
            Present(hot,aim,23-19*push+26*lift,temp);
            Look(p+outward*(1.28f-.16f*push)+Up*.43f+side*(-.32f+.14f*time),p+Up*(.055f+.09f*lift),46);
            fx.Stoke(hot,temp,dt);
            panel.ShowStroke("Heating in the coals",0,1-Ease(0,.19f,time)+Ease(1.52f,1.7f,time));
            if(time>=1.7f){step=Step.Strike;time=0;}
        }

        void Strike()
        {
            var x=iron.right;
            var z=iron.forward;
            var table=iron.TransformPoint(0,.961f,0);
            var direction=(z*.88f+x*.47f).normalized;
            var center=table+Up*thickness;
            if(Input.GetMouseButtonDown(0))queued=true;
            if(!gripped && time>.22f && (queued || Input.GetMouseButton(0)))
            {
                gripped=true;
                struck=false;
                queued=false;
                time=0;
            }
            float swing=gripped?time:0;
            bool last=count==3;
            float move=last?0:Ease(Contact+.045f,Rebound,swing);
            float wind=1-Mathf.Pow(Mathf.Clamp01(swing/Contact),2.6f);
            float bounce=Ease(Contact+.02f,Rebound,swing);
            float lift=wind+bounce;
            float at=count;
            if(gripped && swing>=Contact)
            {
                // One contact per downswing, even when a frame crosses the contact time.
                if(!struck)
                {
                    struck=true;
                    count++;
                    impact=1;
                    fx.Blow(center+Up*thickness,count);
                }
                at=count-1+(count<3?move:0);
            }
            float start=gripped?0:1-Ease(0,.23f,time);
            var raise=last?Ease(.41f,.67f,swing):0;
            var p=center+direction*((at-1)*span)+Up*(.12f*start+.11f*raise+.004f*impact);
            Present(p,direction,-3*impact-20*raise,.95f-.061f*count+.026f*Mathf.Sin(clock*5));
            var handle=(x+z*.28f).normalized;
            var flat=Quaternion.LookRotation(Vector3.Cross(-handle,Up),Up);
            float arc=lift*43+Mathf.Sin(clock*4)*1.5f*wind;
            var rot=flat*Quaternion.Euler(0,0,arc);
            var face=Vector3.Scale(new Vector3(.211f,-.0945f,0),hammer.lossyScale);
            var grip=Vector3.Scale(new Vector3(-.23f,.064f,0),hammer.lossyScale);
            var hit=center+Up*thickness;
            hammer.SetPositionAndRotation(hit+flat*(grip-face)-rot*grip+Up*(lift*.057f+.18f*raise),rot);
            var drift=.026f*Mathf.Sin(clock*1.6f);
            float headroom=Mathf.Max(0,thickness-.025f);
            Look(center+x*(.57f+drift)-z*.53f+Up*(.54f-.024f*impact),
                center+Up*(.152f+.68f*headroom+.006f*impact),54+68*headroom);
            panel.ShowStroke(count==3?"Ready for the quench":"Tap LMB to strike   ·   Hold to repeat",count,
                (count==0&&!gripped?1-Ease(0,.16f,time):0)+Ease(.52f,.68f,last?swing:0));
            if(count==3 && swing>=.68f)
            {
                step=Step.Quench;time=0;
                hammer.SetLocalPositionAndRotation(rest.position,rest.rotation);
            }
            else if(count<3 && swing>=Rebound)
            {
                gripped=false;
                time=.24f;
            }
        }

        void Quench(float dt)
        {
            var water=vat.TransformPoint(0,.376f,0);
            var x=-vat.right;
            var z=-vat.forward;
            float dip=Ease(.08f,.55f,time),pull=Ease(1.02f,1.65f,time);
            float height=.31f-.40f*dip+.34f*pull;
            var p=water+x*(.065f+.13f*dip-.215f*pull)+Up*height;
            var aim=x-Up*(.52f+.22f*dip-.55f*pull);
            float temp=.79f*(1-Ease(.32f,.86f,time));
            if(relic && time>.61f)
            {
                Craftsmanship.Finish(relic,make,true);
                relic=null;
            }
            Present(p,aim,59-37*pull,temp,Ease(1.17f,1.91f,time));
            fx.Quench(vat,water,p,aim.normalized,anchor*length,time,dt);
            Look(water-z*.87f+x*(.11f-.21f*pull)+Up*.78f,water+Up*(.08f+.13f*pull),47);
            panel.ShowStroke(time<1.29f?"Quenching in water":master?"Masterwork":"Tempered",3,
                1-Ease(0,.14f,time)+Ease(1.96f,2.19f,time));
            if(time>=2.2f)Finish(true);
        }

        internal void Finish(bool resume)
        {
            if(finished)return;
            finished=true;
            workshop?.Restore();
            if(hammer)hammer.SetLocalPositionAndRotation(rest.position,rest.rotation);
            if(station)station.ReleaseTools();
            fx?.Dispose();
            if(heat)Destroy(heat);
            if(work){work.gameObject.SetActive(false);Destroy(work.gameObject);}
            if(resume)panel?.ResumeForge();
            Destroy(this);
        }

        void OnDisable()=>Finish(true);
    }
}
