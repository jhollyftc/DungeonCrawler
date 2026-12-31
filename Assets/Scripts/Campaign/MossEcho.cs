using UnityEngine;
using UnityEngine.Rendering;
using Part=DungeonGen.AnsweringKnock.Part;

namespace DungeonGen
{
    // One impression per landing. Changing the source moves the whole impression.
    // It is fixed in the architecture and fades side-on, with no NPC or hitbox.
    internal sealed class MossEcho : MonoBehaviour
    {
        Transform figure,hand,head,braid;
        Vector3 elbow,nape,plait;
        bool ada;
        Material veil;
        Renderer[] body;
        SkinnedMeshRenderer face;
        int blink,search,concern,ease,smile,breathKey,lowerEyes;
        float listening,focus,relief,plea,lower,glance,jaw,tilt,elapsed,nextBlink,blinkTime;
        float reliefSpeed,turnSpeed,smileSpeed,softSmile;
        int answers,blinkCount;
        readonly float[] samples=new float[256];
        Mesh trails;
        MeshRenderer rear,front;
        AudioSource air,chime;
        AudioClip gather,depart;
        bool heard;
        float hush;
        MeshRenderer two,three;
        Light reflection;
        float fade,pulse,form;
        internal bool Revealed=>form>=1 && fade>=1;
        bool reply;
        int walls, sightMask;
        readonly RaycastHit[] hits=new RaycastHit[12];

        internal float rehearsalDelta;
        float Delta=>rehearsalDelta>0?rehearsalDelta:Time.deltaTime;
        internal void Prepare(UnityEngine.Audio.AudioMixerGroup effects,bool isAda=false)
        {
            ada=isAda;
            walls=LayerMask.GetMask("Default","Doors");
            sightMask=walls | LayerMask.GetMask("Props","Destructible");
            var shader=Resources.Load<Shader>("Moss/Remembrance");
            MeshRenderer Print(string title,int count,float width,float height)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name=title;
                go.transform.SetParent(transform,false);
                go.transform.localScale=new Vector3(width,height,1);
                var hit=go.GetComponent<Collider>();
                hit.enabled=false;
                Destroy(hit);
                var surface=go.GetComponent<MeshRenderer>();
                surface.shadowCastingMode=ShadowCastingMode.Off;
                surface.receiveShadows=false;
                surface.sharedMaterial=new Material(shader);
                if(ada)surface.sharedMaterial.renderQueue=2998;
                if(count>0)surface.sharedMaterial.SetFloat("_Marks",count);
                surface.enabled=false;
                return surface;
            }
            two=Print("Are you there?",2,.32f,.23f);
            three=Print("I’m here",3,.32f,.23f);
            shader=Resources.Load<Shader>("Moss/Veil");
            string portrait=ada?"Moss/Ada":"Moss/Thomas";
            veil=new Material(shader){mainTexture=Resources.Load<Texture2D>(portrait)};
            if(ada)veil.SetFloat("_Ada",1);
            figure=Instantiate(Resources.Load<GameObject>(portrait+"Echo"),transform,false).transform;
            figure.localRotation=Quaternion.Euler(0,180,0);
            body=figure.GetComponentsInChildren<Renderer>();
            foreach(var r in body)
            {
                r.sharedMaterial=veil;
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.receiveShadows=false;
                r.enabled=false;
                if(r.name=="Knuckle")hand=r.transform;
                if(r.name=="Braid")braid=r.transform;
                if(r.name=="Face")
                {
                    head=r.transform;
                    face=(SkinnedMeshRenderer)r;
                    var mesh=face.sharedMesh;
                    blink=mesh.GetBlendShapeIndex("Blink");
                    search=mesh.GetBlendShapeIndex("Search");
                    concern=mesh.GetBlendShapeIndex("Concern");
                    ease=mesh.GetBlendShapeIndex("Ease");
                    smile=mesh.GetBlendShapeIndex("Smile");
                    breathKey=mesh.GetBlendShapeIndex("Breath");
                    lowerEyes=mesh.GetBlendShapeIndex("LowerEyes");
                }
            }
            // Move the forearm around the elbow and the head around the nape.
            Transform Pivot(Transform part,Vector3 pos)
            {
                var pivot=new GameObject(part.name+" pivot").transform;
                pivot.SetParent(transform,false);
                pivot.localPosition=pos;
                part.SetParent(pivot,true);
                return pivot;
            }
            elbow=ada?new Vector3(-.148f,.895f,-.065f):new Vector3(0,1.015f,-.17f);
            hand=Pivot(hand,elbow);
            // The jaw and neck now share one surface down into the collar.
            // The pivot sits inside it, on the projected plane of the throat.
            nape=ada?new Vector3(0,1.057f,-.073f):new Vector3(.011f,1.34f,-.064f);
            head=Pivot(head,nape);
            if(ada)
            {
                plait=new Vector3(.075f,1.117f,-.042f);
                braid=Pivot(braid,plait);
            }
            trails=SmokeTrails();
            rear=Vapour("Behind the figure",false);
            front=Vapour("Across the cloak",true);
            air=Source("Spirit presence",effects);
            air.loop=true;
            air.clip=Resources.Load<AudioClip>("Moss/VeilDrift");
            chime=Source("Arrival and departure",effects);
            gather=Resources.Load<AudioClip>("Moss/VeilGather");
            depart=Resources.Load<AudioClip>("Moss/VeilDepart");
            reflection=new GameObject("Reflected candlelight").AddComponent<Light>();
            reflection.transform.SetParent(transform,false);
            reflection.color=new Color(1,.69f,.38f);
            reflection.range=1.62f;
            reflection.enabled=false;
        }

        // Each pair of vertices is a sample along one particle's trail. The
        // shader animates the samples without allocating or uploading per frame.
        static Mesh SmokeTrails()
        {
            const int count=26, steps=36;
            var samples=new Vector3[count*(steps+1)*2];
            var triangles=new int[count*steps*6];
            int v=0,k=0;
            for(int i=0;i<count;i++)
            for(int j=0;j<=steps;j++)
            {
                if(j>0)
                {
                    triangles[k++]=v-2; triangles[k++]=v-1; triangles[k++]=v;
                    triangles[k++]=v; triangles[k++]=v-1; triangles[k++]=v+1;
                }
                samples[v++]=new Vector3(-1,j/(float)steps,i);
                samples[v++]=new Vector3(1,j/(float)steps,i);
            }
            var mesh=new Mesh{name="Rising smoke trails",vertices=samples,triangles=triangles};
            mesh.bounds=new Bounds(Vector3.up,new Vector3(2,2.6f,1.6f));
            mesh.UploadMeshData(true);
            return mesh;
        }

        MeshRenderer Vapour(string title,bool near)
        {
            var go=new GameObject(title);
            go.transform.SetParent(transform,false);
            if(ada)go.transform.localScale=new Vector3(.89f,.805f,.85f);
            go.AddComponent<MeshFilter>().sharedMesh=trails;
            var r=go.AddComponent<MeshRenderer>();
            r.enabled=false;
            r.receiveShadows=false;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.sharedMaterial=new Material(Resources.Load<Shader>("Moss/Wisps")){renderQueue=near?3001:2999};
            r.sharedMaterial.SetFloat("_Front",near?1:0);
            return r;
        }

        AudioSource Source(string title,UnityEngine.Audio.AudioMixerGroup effects)
        {
            var src=new GameObject(title).AddComponent<AudioSource>();
            src.transform.SetParent(transform,false);
            src.transform.localPosition=Vector3.up*(ada?.98f:1.2f);
            src.playOnAwake=false;
            src.spatialBlend=.86f;
            src.minDistance=3;
            src.maxDistance=11;
            src.rolloffMode=AudioRolloffMode.Linear;
            src.dopplerLevel=0;
            src.priority=AudioPriority.PlayerAction;
            AudioBus.Route(src,effects);
            return src;
        }

        // The off-screen lure stays two dry taps and the call for Ada.
        void Manifest()
        {
            if(heard)return;
            heard=true;
            hush=1;
            air.volume=0;
            air.Play();
            chime.clip=gather;
            chime.volume=.87f;
            chime.Play();
        }

        void Sound(bool present,Part part,AudioSource voice)
        {
            if(!present && heard)
            {
                heard=false;
                if(part==Part.Rest)
                {
                    chime.clip=depart;
                    chime.volume=.83f;
                    chime.Play();
                }
            }
            float target=(voice && voice.isPlaying?.28f:1)*(1-.46f*pulse);
            hush=Mathf.Lerp(hush,target,1-Mathf.Exp(-Delta*(target<hush?26:5)));
            // Keep the unanswered pause quiet. Otherwise the end of the
            // count releases the voice ducking and the spirit swells on nine.
            float drift=ada && (part is Part.Counting or Part.Wait) ? .2f : ada ? .58f : 1;
            air.volume=fade*form*hush*drift;
            if(chime.clip==gather)chime.volume=.87f*hush*(present?1:fade);
            if(fade<=0)
            {
                air.Stop();
                if(chime.clip==gather)chime.Stop();
            }
        }

        internal void Show(Vector3 at,Vector3 call,Vector3 reply,Vector3 forward,int depth,bool plaques)
        {
            heard=false;
            air.Stop();
            chime.Stop();
            chime.clip=null;
            transform.SetPositionAndRotation(at,Quaternion.LookRotation(forward));
            // Keep the current anchored to the cell, including on the turning head.
            veil.SetVector("_StreamRight",transform.right);
            two.transform.position=call;
            three.transform.position=reply;
            // The register already has painted notches smaller than the stone cuts.
            // Restore full size when the player leaves the desk for Tom's cell.
            two.transform.localScale=three.transform.localScale=plaques?
                new Vector3(.075f,.098f,1):ada?new Vector3(.21f,.13f,1):new Vector3(.32f,.23f,1);
            reflection.transform.position=call-forward*.26f;
            three.gameObject.SetActive(depth==2);
            fade=pulse=form=0;
            this.reply=false;
            elapsed=blinkCount=answers=0;
            nextBlink=1.06f;
            blinkTime=1;
            focus=relief=lower=jaw=tilt=0;
            reliefSpeed=turnSpeed=smileSpeed=softSmile=0;
            listening=glance=1;
            plea=.48f;
        }

        internal void Knock(bool answering,int index)
        {
            pulse=1;
            reply=answering;
            if(answering)answers=index+1;
            var marks=answering?three:two;
            marks.sharedMaterial.SetFloat("_Strike",index);
            float x=(index-(answering?1f:.5f))*.25f;
            reflection.transform.position=marks.transform.TransformPoint(x,0,0)-transform.forward*.25f;
        }

        float Visibility(Vector3 eye)
        {
            var delta=transform.position+Vector3.up*.83f-eye;
            float toward=Vector3.Dot(transform.forward,delta.normalized);
            return Mathf.InverseLerp(.10f,.56f,toward)*Mathf.InverseLerp(.42f,1.26f,delta.magnitude);
        }

        internal bool InView(Camera camera)
        {
            // Test the place he will appear, even while only mist is visible.
            if(!camera || Visibility(camera.transform.position)<.3f)return false;
            var chest=transform.position+Vector3.up*(ada?.88f:1.08f);
            return VisiblePoint(camera,chest+Vector3.up*.28f+transform.right*(ada?-.04f:.06f)) ||
                VisiblePoint(camera,chest);
        }

        bool VisiblePoint(Camera camera,Vector3 point)
        {
            var p=camera.WorldToViewportPoint(point);
            if(p.z<=camera.nearClipPlane || p.x<.32f || p.x>.68f || p.y<.18f || p.y>.82f)return false;
            var from=camera.transform.position;
            var ray=point-from;
            return Vector3.Dot(camera.transform.forward,ray)>=.90f*ray.magnitude &&
                ClearLine(from,point,true);
        }

        internal bool ClearLine(Vector3 from,Vector3 point,bool includeProps)
        {
            // The dedicated DoorBarred layer is transparent. Some cell gates share
            // Doors with wooden doors, so test every hit, including behind the bars.
            var ray=point-from;
            int count=Physics.RaycastNonAlloc(from,ray,hits,ray.magnitude,includeProps?sightMask:walls,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            for(int i=0;i<count;i++)
            {
                var door=hits[i].collider.GetComponentInParent<PhysicsDoor>();
                if(!door || !door.Barred)return false;
            }
            return true;
        }

        // The eyes lead the turn. Hold still to hear Ada, lift on the first
        // reply and only release the shoulders when all three taps have landed.
        void Perform(Part part,float age,AudioSource voice,float strike,bool present)
        {
            float dt=Delta;
            elapsed+=dt;
            float Drift(float from,float to,float rate)=>Mathf.Lerp(from,to,1-Mathf.Exp(-dt*rate));
            float Rise(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,age));
            bool returned=part==Part.Thanks || part==Part.Counting || part==Part.Promise;
            bool waiting=part==Part.Beckon || part==Part.Wait || part==Part.Reply;
            float turnBack=part==Part.Transfer?Rise(.92f,1.52f)*(1-Rise(2.47f,3.15f)):0;
            float remembering=part==Part.Counting?Rise(1.1f,2.17f)*(1-Rise(3.03f,4.56f)):0;
            float recognition=part==Part.Reply?answers/3f:returned?1:0;
            float worry=part switch {
                Part.Transfer=>.4f+.58f*Rise(2.65f,3.85f),
                Part.Intro=>.88f-.52f*Rise(1.4f,3.65f),
                Part.Warden=>.76f,Part.Book=>.56f,Part.Request=>.58f+.36f*Rise(1.38f,2.45f),
                Part.Wait=>.64f,Part.Rest=>.61f,_=>.35f};
            // Let his eyes find the sound before he moves. Dampen the three
            // steps of the reply separately for the head, brows and cheeks.
            float look=part==Part.Beckon?1:waiting?.54f*(1-recognition):turnBack+.72f*remembering;
            float turn=waiting?1-recognition:turnBack;
            // Ada counts briskly until five. Her eyes search the wall first,
            // then she drops her gaze, waits, and offers Tom another turn.
            float counting=part==Part.Counting?Rise(.32f,.97f):0;
            if(ada)
            {
                recognition=part switch {
                    Part.Call=>.83f,Part.Counting=>.91f*(1-counting),
                    Part.Thanks=>.65f*Rise(.03f,.44f)*(1-.6f*Rise(.61f,1)),
                    Part.Intro=>.5f,_=>0};
                worry=part switch {
                    Part.Wait=>.93f,Part.Counting=>.12f+.78f*counting,
                    Part.Rest=>.7f,_=>.34f};
                look=part==Part.Counting?1-counting:part==Part.Wait?.33f:1;
                turn=part==Part.Call?.22f:part==Part.Counting?.25f+counting*.64f:1;
                remembering=counting;
            }
            if(present)
            {
                glance=Drift(glance,look,11);
                listening=Mathf.SmoothDamp(listening,turn,ref turnSpeed,.26f);
                focus=Drift(focus,part==Part.Beckon?.14f:1,2.9f);
                tilt=Drift(tilt,turnBack+.66f*remembering,4.8f);
                relief=Mathf.SmoothDamp(relief,recognition,ref reliefSpeed,.27f);
                plea=Drift(plea,worry*(1-recognition),3.6f);
                float grin=!ada && part==Part.Counting?.42f+.58f*Rise(1.83f,3f):.87f;
                softSmile=Mathf.SmoothDamp(softSmile,relief*relief*grin,ref smileSpeed,.29f);
            }
            float downward=part switch {
                Part.Thanks=>Rise(.5f,1.45f)*(1-Rise(2,3.4f)),
                Part.Counting=>.33f*remembering,
                Part.Rest=>Rise(.75f,2.7f)*.75f,
                Part.Intro=>Rise(2.64f,3.6f)*.55f,
                Part.Call=>1-Rise(.67f,1.52f),
                _=>0};
            if(ada)downward=part==Part.Wait?.91f:part==Part.Counting?.85f*counting:
                part==Part.Thanks?.82f*(1-Rise(.02f,.46f)):0;
            // Carry the last emotion through the dissolve, bowing slightly.
            lower=Drift(lower,present?downward:.58f,present?4.6f:1.9f);
            // Uneven intervals, quick lid closure, suspended reopening.
            blinkTime+=dt;
            if(present && elapsed>=nextBlink)
            {
                blinkTime=0;
                nextBlink=elapsed+3.57f+1.18f*Mathf.Sin(++blinkCount*2.47f);
            }
            float shut=Mathf.SmoothStep(0,1,blinkTime/.095f)*
                (1-Mathf.SmoothStep(0,1,(blinkTime-.13f)/.21f));
            if(!present)shut=Mathf.Max(shut,Mathf.SmoothStep(0,1,(.97f-fade)*1.48f));
            float inhale=.5f+.5f*Mathf.Sin(1.8f*elapsed+.38f*Mathf.Sin(elapsed));
            float open=ada?.03f+.05f*inhale:.075f+.22f*plea+.16f*inhale;
            if(voice && voice.isPlaying)
            {
                // The dry voice drives the jaw independently of reverb.
                voice.GetOutputData(samples,0);
                float power=0;
                foreach(float s in samples)power+=s*s;
                open=Mathf.Clamp01((ada?.035f:.09f)+Mathf.Sqrt(power/samples.Length)*9);
            }
            jaw=Drift(jaw,open,open>jaw?18:9);
            float warmth=relief*relief;
            face.SetBlendShapeWeight(blink,96*shut);
            face.SetBlendShapeWeight(search,100*glance*(1-shut));
            face.SetBlendShapeWeight(lowerEyes,94*lower*(1-shut));
            face.SetBlendShapeWeight(concern,100*plea);
            face.SetBlendShapeWeight(ease,80*relief);
            face.SetBlendShapeWeight(smile,softSmile*(94+5*inhale));
            face.SetBlendShapeWeight(breathKey,100*jaw);
            veil.SetFloat("_Attention",focus);
            veil.SetFloat("_Relief",relief);
            if(ada)
            {
                figure.localPosition=new Vector3(-.016f*listening,.009f*inhale-.015f*lower,-.016f*focus);
                hand.localPosition=elbow+figure.localPosition;
                hand.localRotation=Quaternion.Euler(43*strike,0,-3+11*strike+2*inhale-5*lower);
                head.localPosition=nape+figure.localPosition;
                head.localRotation=Quaternion.Euler(1.7f*plea-3*lower+.7f*inhale,
                    5*listening-2*focus+Mathf.Sin(.79f*elapsed),-2.2f*listening+7*lower-1.3f*relief);
                braid.localPosition=head.localPosition+head.localRotation*(plait-nape);
                braid.localRotation=Quaternion.Euler(1.6f*Mathf.Sin(elapsed*1.6f),0,
                    2.7f*Mathf.Sin(elapsed*1.27f)-2.4f*tilt);
                return;
            }
            float lift=.012f*inhale-.032f*warmth+.008f*relief;
            figure.localPosition=new Vector3(.026f*listening,lift,-.026f*focus);
            hand.localPosition=elbow+figure.localPosition;
            hand.localRotation=Quaternion.Euler(-16*strike+4*relief,0,5-19*strike-32*warmth+2*inhale);
            head.localPosition=nape+figure.localPosition;
            head.localRotation=Quaternion.Euler(3*plea-6*lower+.85f*inhale+.85f*strike,
                3*focus-7*listening-4*tilt+.9f*Mathf.Sin(elapsed*.81f),2.5f*listening-2*relief+.75f*inhale);
        }

        internal void Render(Vector3 eye,bool present,Part part=Part.Away,float age=0,AudioSource voice=null,bool looking=false)
        {
            if(!present && fade<=0)return;
            float visibility=Visibility(eye);
            fade=Mathf.MoveTowards(fade,present?1:0,Delta*(present?1.35f:1.05f));
            if(present)
            {
                bool appear=part!=Part.Beckon || looking;
                form=Mathf.MoveTowards(form,appear?1:0,Delta*(appear?2.25f:1.15f));
                if(appear && form>=.23f)Manifest();
            }
            pulse=Mathf.Max(0,pulse-Delta*2.7f);
            Sound(present,part,voice);
            void Draw(MeshRenderer surface,float strength,bool lit)
            {
                surface.enabled=strength>.002f;
                if(!surface.enabled)return;
                surface.sharedMaterial.SetFloat("_Fade",strength);
                surface.sharedMaterial.SetFloat("_Pulse",lit?pulse:0);
            }
            float strike=reply?0:Mathf.SmoothStep(0,1,pulse/.83f)*Mathf.SmoothStep(0,1,(1-pulse)/.17f);
            Perform(part,age,voice,strike,present);
            float mist=visibility*fade;
            float opacity=mist*form;
            foreach(var r in body)r.enabled=opacity>.002f;
            veil.SetFloat("_Fade",opacity);
            veil.SetFloat("_Pulse",strike);
            float trailsVisible=mist*Mathf.Lerp(.20f,1,form);
            Draw(rear,trailsVisible,!reply);
            Draw(front,trailsVisible,!reply);
            Draw(two,fade,!reply);
            Draw(three,fade,reply);
            reflection.enabled=fade>.01f;
            reflection.intensity=fade*(.48f*form+1.65f*pulse);
        }

        void OnDestroy()
        {
            if(veil)Destroy(veil);
            if(front)Destroy(front.sharedMaterial);
            if(rear)Destroy(rear.sharedMaterial);
            if(trails)Destroy(trails);
            if(two)Destroy(two.sharedMaterial);
            if(three)Destroy(three.sharedMaterial);
        }
    }
}
