using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    // The historical room is rendered separately. The live player never moves
    // or acquires objects. Campaign credit belongs to witnessed story beats.
    [DefaultExecutionOrder(7600)]
    internal sealed partial class MemorySession : MonoBehaviour
    {
        internal static readonly (string title,string place)[] Chapters={
            ("Wet Ink","Depth 3   ·   The Warden’s desk"),
            ("A Second Place","Depth 4   ·   The Provisioner’s Hall"),
            ("The Princess’s Playroom","Depths 10–12   ·   From the nursery to the crypt"),
            ("The First Promise","Depths 13–14   ·   Outside the cell"),
            ("My Little Brother","Depths 15–16   ·   The service stair"),
            ("The Second Promise","Depth 17   ·   The iron door"),
            ("The Lowest Cell","Depth 18   ·   The cup"),
            ("Someone on the Other Side","Depth 19   ·   The first sound"),
            ("The Last Audience","Depth 20   ·   The royal court"),
            ("The Gate of Dawn","Sanctuary   ·   The threshold")
        };
        static MemorySession current;
        internal static bool Playing=>current;
        Campaign.Record run;
        MainMenuController menu;
        RectTransform selector;
        int chapter;
        bool started,finished,leaving,wasPaused,wasPlaying,muted;
        CursorLockMode lockBefore;
        bool visibleBefore;
        float clock,phase,age,exitTime,yaw,pitch,stepTime,height=1.57f;
        int index=-1,boot;
        KeyCode use=KeyCode.E;
        Rect walk=new Rect(-2,-2.85f,4,2.36f);
        Transform stage;
        Camera lens;
        Vector2 origin=new(.5f,.47f);
        RenderTexture surface;
        Material threshold;
        Font letters;
        Text caption,tip,help,reticle;
        readonly List<Object> owned=new();
        readonly List<Beat> beats=new();
        readonly Dictionary<string,AudioClip> clips=new();
        readonly AudioSource[] channels=new AudioSource[12];
        int nextChannel;
        AudioSource bed,voice;
        Action<float> atmosphere;
        T Own<T>(T thing) where T:Object {owned.Add(thing);return thing;}
        internal bool Waiting=>!leaving && index>=0 && index<beats.Count && beats[index].action!=null;
        internal static bool OpenRegister(GameObject owner,bool fromPack=false,Vector3? page=null)
        {
            if(Playing || !Campaign.Active || !Campaign.Run.gear.wardenSlain || CoopSession.Live ||
                (fromPack && !Campaign.Run.Saw(StoryBeat.WetInk)) ||
                FloorTransition.Active || DepthCrossing.Streaming || (!fromPack && Hitstop.Paused))return false;
            if(!Begin(0,null,null,owner,fromPack))return false;
            if(page.HasValue)current.origin=new Vector2(Clamp01(page.Value.x),Clamp01(page.Value.y));
            return true;
        }
        internal static void Preview(int chapter,MainMenuController title,RectTransform panel)
        {
            if(Debug.isDebugBuild && !Playing && !Campaign.Active && !CoopSession.Live)
                Begin(chapter,title,panel,null,false);
        }
        internal static bool VisitHatch(GameObject visitor,Campaign.Record record,AdaEncounter source)
        {
            if(!visitor || Playing || CoopSession.Live || FloorTransition.Active || DepthCrossing.Streaming ||
                (source && Hitstop.Paused) || (record!=null && (!Campaign.Active || Campaign.Run!=record)) ||
                (!source && (record==null || !record.Saw(StoryBeat.Rations|StoryBeat.AdaCounting))))return false;
            return Begin(1,null,null,visitor,!source,source,record);
        }
        static bool Begin(int id,MainMenuController title,RectTransform panel,GameObject owner,bool pack,
            AdaEncounter hatch=null,Campaign.Record record=null,int funeral=0,Transform nave=null)
        {
            var go=new GameObject("Remember · "+Chapters[id].title,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            var m=current=go.AddComponent<MemorySession>();
            m.chapter=id;
            m.funeralDepth=funeral;
            m.naveRoot=nave;
            m.menu=title;
            m.selector=panel;
            m.run=id==1?record:title?null:Campaign.Run;
            m.hatch=hatch;
            m.wasPaused=pack?owner.GetComponent<PauseMenu>().BeforePack:AudioListener.pause;
            m.lockBefore=pack?CursorLockMode.Locked:Cursor.lockState;
            m.visibleBefore=!pack && Cursor.visible;
            try
            {
                if(owner && owner.GetComponentInChildren<PlayerInteractor>() is PlayerInteractor input)m.use=input.key;
                if(title)
                {
                    m.wasPlaying=title.menuMusic && title.menuMusic.isPlaying;
                    if(m.wasPlaying)title.menuMusic.Pause();
                    panel.gameObject.SetActive(false);
                }
                Cursor.lockState=CursorLockMode.Locked;
                Cursor.visible=false;
                Hitstop.Pause(true);
                AudioListener.pause=true;
                m.CreateView();
                m.StageChapter(pack?null:owner);
                m.Look(m.startAt,m.startFocus);
                m.Pose();
                m.Fade(0);
                m.started=true;
                m.Sound("Inhale",.44f);
                if(id is not (1 or 2 or 3 or 4))m.Sound("Moss/Tap0",.36f,0,.46f);
                return true;
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                m.Finish();
                PlayerMessage.Show("The memory couldn’t open. You can try again.");
                return false;
            }
        }
        void CreateView()
        {
            var canvas=GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32760;
            var scaler=GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            RectTransform Area(string label,float y0,float y1)
            {
                var r=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(transform,false);
                r.anchorMin=new Vector2(0,y0);r.anchorMax=new Vector2(1,y1);
                r.offsetMin=r.offsetMax=Vector2.zero;
                return r;
            }
            stage=new GameObject("A room in the past").transform;
            stage.position=new Vector3(0,-256,0);
            lens=New("Witness").gameObject.AddComponent<Camera>();
            lens.fieldOfView=61;
            lens.nearClipPlane=.023f;
            lens.farClipPlane=35;
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(.027f,.04f,.054f);
            lens.depth=-20;
            lens.cullingMask=1<<StageLayer;
            surface=Own(new RenderTexture(8,8,24,RenderTextureFormat.ARGB32));
            Resize();
            threshold=Own(new Material(Resources.Load<Shader>("Memories/Threshold")));
            var image=Area("From the register",0,1).gameObject.AddComponent<RawImage>();
            image.material=threshold;
            image.texture=surface;
            letters=Own(DungeonGen.DungeonType.Face(44));
            Text Label(string name,float bottom,float top,int size,Color tint)
            {
                var text=Area(name,bottom,top).gameObject.AddComponent<Text>();
                text.font=letters;text.fontSize=size;text.alignment=TextAnchor.MiddleCenter;
                text.color=tint;text.raycastTarget=false;
                var stroke=text.gameObject.AddComponent<Outline>();
                stroke.effectDistance=new Vector2(1.5f,-1.5f);
                stroke.effectColor=new Color(.01f,.005f,0,.97f);
                return text;
            }
            caption=Label("Spoken",.062f,.19f,33,new Color(1,.94f,.81f));
            tip=Label("Action",.181f,.26f,27,new Color(1,.82f,.5f));
            help=Label("Return",.009f,.062f,19,new Color(.76f,.85f,.84f));
            reticle=Label("Gaze",.455f,.545f,27,new Color(1,.88f,.64f));
            for(int i=0;i<channels.Length;i++)
            {
                var source=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;source.ignoreListenerPause=true;source.priority=42;
                channels[i]=source;
            }
            voice=channels[^2];
            bed=channels[^1];bed.loop=true;bed.clip=Clip("Wick");bed.volume=0;bed.Play();
        }
        void Resize()
        {
            float k=Min(1,2160f/Max(Screen.width,1));
            int w=Max(64,RoundToInt(Screen.width*k)),h=Max(64,RoundToInt(Screen.height*k));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(DepthReviewProbe.Active){w=1440;h=810;}
#endif
            if(surface.width==w && surface.height==h)return;
            lens.targetTexture=null;
            surface.Release();surface.width=w;surface.height=h;
            surface.Create();lens.targetTexture=surface;lens.aspect=(float)w/h;
        }
        AudioClip Clip(string name)
        {
            if(!clips.TryGetValue(name,out var clip))
                clips[name]=clip=Resources.Load<AudioClip>(name.Contains("/")?name:"Memories/"+name);
            return clip;
        }
        void Sound(string clip,float volume=.65f,float pan=0,float pitch=1,bool line=false)
        {
            var s=line?voice:channels[nextChannel++%(channels.Length-2)];
            s.clip=Clip(clip);
            if(!s.clip){Debug.LogWarning("Missing memory sound "+clip);return;}
            s.volume=volume;s.panStereo=pan;s.pitch=pitch;s.Play();
        }
        void Boot(float volume=.55f,float pan=0)=>Sound("Boot"+(1+(boot++%4)),volume,pan);
        sealed class Beat
        {
            public float length;
            public Action start;
            public Action<float> tick;
            public string words,action;
            public Vector3 aim;
            public float range;
            public bool crossing;
        }
        void Scene(float seconds,string words=null,Action start=null,Action<float> tick=null)=>
            beats.Add(new Beat{length=seconds,words=words,start=start,tick=tick});
        void Act(string title,Vector3 point,string line=null,float range=2.4f,bool crossing=false,Action start=null)=>
            beats.Add(new Beat{action=title,aim=point,words=line,range=range,crossing=crossing,start=start});
        void Say(string name,string words,float duration,string file=null,float pan=0)
        {
            Scene(duration,name+"   ·   "+words,()=>{if(file!=null)Sound(file,.94f,pan,1,true);});
        }
        void Advance()
        {
            index++;age=0;
            tip.text=reticle.text="";
            if(index==beats.Count)
            {
                caption.text=help.text="";
                if(run!=null && chapter==0)MossStory.Record(run,StoryBeat.WetInk);
                leaving=true;
                exitTime=clock;
                if(chapter is not (0 or 1 or 3 or 4 or 9) && funeralDepth!=1)Sound("Moss/VeilDepart",.21f);
                return;
            }
            var beat=beats[index];
            caption.text=beat.words;
            beat.start?.Invoke();
            beat.tick?.Invoke(0);
        }
        void Look(Vector3 from,Vector3 at)
        {
            lens.transform.localPosition=from;
            height=from.y;
            var a=Quaternion.LookRotation(at-from).eulerAngles;
            yaw=a.y;pitch=DeltaAngle(0,a.x);
        }
        void Pose()
        {
            lens.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
            var p=lens.transform.localPosition;p.y=height;lens.transform.localPosition=p;
        }
        void Walk(float dt)
        {
            float look=2.2f*GameOptions.Sensitivity;
            yaw+=look*Input.GetAxis("Mouse X");
            pitch=Clamp(pitch-look*Input.GetAxis("Mouse Y"),-83,85);
            // The live dungeon is paused. Look around from the seat until the ink opens the past.
            if(followDesk || atCounter){Pose();return;}
            int Key(KeyCode k)=>Input.GetKey(k)?1:0;
            var drive=new Vector3(Key(KeyCode.D)-Key(KeyCode.A),0,Key(KeyCode.W)-Key(KeyCode.S));
            var p=lens.transform.localPosition;
            var to=p+Quaternion.Euler(0,yaw,0)*drive.normalized*(dt*1.52f);
            to.x=Clamp(to.x,walk.xMin,walk.xMax);
            to.z=Clamp(to.z,walk.yMin,walk.yMax);
            if(chapter==2)to=ChapelWalk(p,to);
            if(office)to=office.Move(p,to);
            if(provisioner)to=provisioner.Move(p,to);
            // The service stair is around the left edge of the writing table.
            if(followCandle && to.z>-.44f && to.x>-1.69f)
            {
                if(p.z<=-.44f)to.z=-.44f;
                else to.x=-1.69f;
            }
            if((to-p).sqrMagnitude>.000001f && clock>=stepTime)
            {
                Boot(.24f);stepTime=clock+.53f;
            }
            lens.transform.localPosition=to;
            Pose();
        }

        bool accept,followCandle,canStep,directing;
        void WaitForAction(Beat b)
        {
            if(offering)
            {
                if(dungeonView)
                {
                    help.text="WASD   Step away     ·     Esc   Leave memory";
                    if(Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) ||
                       Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.D))
                    {
                        offering=false;
                        index++; // Leave the bowl untouched and ease back to the player.
                        Advance();
                        return;
                    }
                }
                else if(lens.transform.localPosition.z<-.6f)
                {
                    tip.text=reticle.text="";
                    return;
                }
            }
            var delta=lens.transform.InverseTransformPoint(lens.transform.parent.TransformPoint(b.aim));
            bool close=delta.magnitude<=b.range;
            bool facing=delta.normalized.z>.88f;
            if(b.crossing)
            {
                if(!Input.GetKey(KeyCode.W) && !Input.GetKey(KeyCode.S) && !Input.GetKey(KeyCode.A) && !Input.GetKey(KeyCode.D))canStep=true;
                if(!canStep && !accept){tip.text="Release movement to take the last step.";return;}
                walk.yMax=4.65f;
                tip.text="Walk into the light when you’re ready.";
                if(lens.transform.localPosition.z>=b.aim.z)Advance();
                return;
            }
            string direction=Abs(delta.x)>Abs(delta.y) ? (delta.x>0?"right":"left") :
                delta.y>0?"up":"down";
            if(delta.z<0 && Abs(delta.x)<.6f)direction="behind you";
            reticle.text=facing && close?"◇":"·";
            tip.text=facing ? (close?"[ "+use+" ]   "+b.action:"Move closer   ·   "+b.action) :
                "Look "+direction+"   ·   "+b.action;
            if(close && facing && (accept || Input.GetKeyDown(use)))Advance();
        }
        void Fade(float x)
        {
            phase=Clamp01(x);
            threshold.SetFloat("_Clock",clock);
            threshold.SetFloat("_Phase",phase);
            var centre=Vector2.Lerp(origin,new Vector2(.5f,.47f),SmoothStep(0,1,phase));
            threshold.SetVector("_Centre",new Vector4(centre.x,centre.y,0,0));
            if(chapter==0 && index<0)
            {
                // Match the initial viewing angle before moving toward the page.
                threshold.SetFloat("_Approach",phase<1?1:0);
                ApproachRegister(InverseLerp(.16f,1,phase));
            }
            bed.volume=muted || chapter==1 && leaving?0:(chapter==0?.017f:.036f)*phase;
        }
        void Update()
        {
            if(finished || !started)return;
            if(Input.GetKeyDown(KeyCode.Escape) || FloorTransition.Active ||
                (run!=null && (Campaign.Run!=run || !Campaign.Active))){Skip();return;}
            if(Cursor.lockState!=CursorLockMode.Locked && Application.isFocused)
                Cursor.lockState=CursorLockMode.Locked;
            Resize();
            float dt=Min(.1f,Time.unscaledDeltaTime);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(DepthReviewProbe.Active && Time.captureDeltaTime>0)dt=Time.captureDeltaTime;
#endif
            if(Screening())return;
            float before=clock;
            clock+=dt;
            if(leaving)
            {
                float elapsed=clock-exitTime;
                if(dungeonView){Finish();return;}
                if(chapter==9)
                {
                    threshold.SetFloat("_Flare",1-SmoothStep(0,1,elapsed/.55f));
                    threshold.SetFloat("_Black",SmoothStep(0,1,elapsed/.55f));
                    if(elapsed>=1.92f){Finish();return;}
                }
                else Fade(1-elapsed/2.05f);
                if(phase==0){Finish();return;}
            }
            else if(index<0)
            {
                Fade(clock/entryDuration);
                if(chapter is not (1 or 2 or 3 or 4) && before<.29f && clock>=.29f)Sound("Moss/Tap1",.29f,0,.42f);
                if(before<1 && clock>=1)Sound("Moss/VeilGather",.27f);
                if(phase>=1)Advance();
            }
            else
            {
                if(!directing)Walk(dt);
                age+=dt;
                help.text=(menu?"Rehearsal    ·    ":"")+"Esc   Leave memory";
                var b=beats[index];
                if(b.action!=null)WaitForAction(b);
                else
                {
                    b.tick?.Invoke(Min(age,b.length));
                    if(age>=b.length)Advance();
                }
            }
            accept=false;
            if(muted)bed.volume=0;
            atmosphere?.Invoke(dt);
            threshold.SetFloat("_Clock",clock);
        }
        internal void Skip()=>Finish();
        void Finish()
        {
            if(finished)return;
            finished=true;
            StopFilm();
            if(started)returnToAisle?.Invoke();
            RestoreView();
            if(lifting)lifting.SetLocalPositionAndRotation(bowlRest,Quaternion.Euler(0,0,180));
            if(current==this)
            {
                current=null;
                Hitstop.Pause(false);
                AudioListener.pause=wasPaused;
                Cursor.lockState=lockBefore;
                Cursor.visible=visibleBefore;
            }
            if(menu && selector)
            {
                selector.gameObject.SetActive(true);
                if(wasPlaying && menu.menuMusic)menu.menuMusic.UnPause();
                var button=selector.Find("ENTER MEMORY");
                if(button)button.GetComponent<Button>().Select();
            }
            if(lens)lens.targetTexture=null;
            if(outgoing)outgoing.targetTexture=null;
            if(earlier)earlier.Release();
            if(stage)Destroy(stage.gameObject);
            if(ruinedDesk)ruinedDesk.Release();
            if(surface)surface.Release();
            foreach(var item in owned)if(item)Destroy(item);
            Destroy(gameObject);
        }
        void OnDisable(){if(!finished)Skip();}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal Camera View=>lens;
        internal int Step=>index;
        internal float TransitionProgress=>index<0?phase:index is 3 or 9?soak:0;
        internal string Prompt=>Waiting?beats[index].action:"";
        internal void RehearseAction()
        {
            if(!Waiting)return;
            var b=beats[index];
            var offset=lens.transform.InverseTransformPoint(lens.transform.parent.TransformPoint(b.aim));
            if(!b.crossing && offset.magnitude<=b.range && offset.normalized.z>.88f){accept=true;return;}
            var p=lens.transform.localPosition;
            if(b.crossing){walk.yMax=4.65f;p.z=b.aim.z;}
            else if((b.aim-p).magnitude>b.range)
            {
                p.x=Clamp(b.aim.x,walk.xMin,walk.xMax);
                p.z=Clamp(b.aim.z-.8f,walk.yMin,walk.yMax);
            }
            Look(p,b.crossing?p+Vector3.forward:b.aim);Pose();accept=true;
        }
#endif
    }
}
