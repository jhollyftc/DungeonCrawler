#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        // Advance audio with the review frames so that the jaw and voice
        // stay together even when capture runs faster than real time.
        sealed class StoryAudio : System.IDisposable
        {
            readonly FileStream output;
            readonly int channels;
            bool closed;

            public StoryAudio(string folder)
            {
                channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono?1:2;
                if(!AudioRenderer.Start())throw new System.InvalidOperationException("Audio capture unavailable");
                output=File.Create(Path.Combine(folder,$"Mix-{AudioSettings.outputSampleRate}-{channels}.f32"));
                AudioListener.volume=1;
            }

            public void Frame()
            {
                int count=AudioRenderer.GetSampleCountForCaptureFrame()*channels;
                using var block=new Unity.Collections.NativeArray<float>(count,Unity.Collections.Allocator.Temp);
                if(!AudioRenderer.Render(block))throw new System.InvalidOperationException("Audio capture failed");
                var bytes=new byte[count*sizeof(float)];
                System.Buffer.BlockCopy(block.ToArray(),0,bytes,0,bytes.Length);
                output.Write(bytes,0,bytes.Length);
            }

            public void Dispose()
            {
                if(closed)return;
                closed=true;
                AudioListener.volume=0;
                AudioRenderer.Stop();
                output.Dispose();
            }
        }

        IEnumerator StoryReview()
        {
            Application.runInBackground=true;
            Time.timeScale=1;
            AudioListener.volume=0;
            yield return new WaitForSecondsRealtime(.75f);
            var path=Path.Combine(Root,Application.isEditor?"Logs/StoryReview":"Logs/PlayerStoryReview");
            Directory.CreateDirectory(path);
            var target=new RenderTexture(1200,720,24);
            Check(Campaign.Begin(false) && Campaign.Summit==DepthAtlas.Finale,"story test uses isolated campaign save");
            var r=Campaign.Run;
            bool stairs=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-stairReview");
            bool artOnly=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-echoReview");
            bool record=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-driftReview");
            bool portrait=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-portraitReview");
            bool wide=portrait && System.Environment.GetCommandLineArgs().Contains("-wispReview");
            bool landing=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-tomLandingReview");
            bool arch=Application.isEditor && System.Environment.GetCommandLineArgs().Contains("-tomArchReview");
            r.seed=landing?1769125445:stairs?-69755:12345;
            Campaign.Save();
            FloorTransition.Enter("DungeonProc",.05f);
            float[] taps={0,0};
            float reveal=0;
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var voiceField=typeof(AnsweringKnock).GetField("voice",flags);
            foreach(string cue in new[]{"Ada","AdaAgain","Intro","Rest","Call","Thanks","Counting","Transfer","Warden","Book","Request"})
            {
                var clip=Resources.Load<AudioClip>("Moss/Tom/"+cue);
                Check(clip && clip.channels==1 && clip.frequency==48000 && clip.length>.5f,"Tom voice "+cue);
            }
            var knockField=typeof(FloorTransition).GetField("knocks",flags);
            var opacityField=typeof(FloorTransition).GetField("opacity",flags);
            var opening=Object.FindAnyObjectByType<FloorTransition>();
            while(FloorTransition.Active){
                int n=(int)knockField.GetValue(opening);
                if(n>0 && taps[n-1]==0)taps[n-1]=Time.unscaledTime;
                if(n>0 && (float)opacityField.GetValue(opening)<1 && reveal==0)reveal=Time.unscaledTime;
                yield return null;
            }
            Check(taps[0]>0 && taps[1]-taps[0]>1.6f && reveal-taps[1]>1.4f && Time.unscaledTime-reveal>2.1f,
                $"opening times {taps[1]-taps[0]:F2}, {reveal-taps[1]:F2}, {Time.unscaledTime-reveal:F2}");
            Check(Campaign.Load().Saw(StoryBeat.Awakening) && !r.Saw(StoryBeat.MetTom),"two knocks before awakening");
            r.secured=r.carried=new Campaign.Kit{weapon="Weapon_Sword_01"};
            r.gear=GearLedger.Begin(r);
            for(int depth=1;depth<=3;depth++)
            {
                r.ClearDepth();
                if(arch)r.seed=depth==2?1769125445:12345;
                r.depth=depth;r.trial=depth==1;r.collapsed=depth!=1;
                r.stage=Campaign.Stage.Expedition;
                r.health=100;r.mana=PlayerMana.Capacity;
                r.gear.highestLanding=depth;
                if(depth>1)r.gear.FinishRoute(depth-1);
                Check(Campaign.Save() && Campaign.Load()!=null,"story D"+depth+" checkpoint");
                FloorTransition.Enter("DungeonProc",.05f);
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSecondsRealtime(.6f);
                var actor=Object.FindAnyObjectByType<CampaignPlayer>();
                var map=Object.FindAnyObjectByType<DungeonVisualizer>();
                var ascent=actor.GetComponent<PrisonAscent>();
                Check(ascent && ascent.story && map.FailedPasses.Count==0,"story D"+depth+" placed");
                foreach(var ai in Object.FindObjectsByType<NpcBrain>())ai.enabled=false;
                // Script the one interruption below. A live rat can otherwise
                // keep resetting the retry timer while the test player stands still.
                foreach(var rat in Object.FindObjectsByType<DungeonRat>())rat.enabled=false;
                actor.GetComponent<FirstPersonController>().enabled=false;
                var cc=actor.GetComponent<CharacterController>();
                var cam=Camera.main;
                cam.targetTexture=target;
                void Stand(Vector3 floor,Vector3 focus)
                {
                    cc.enabled=false;
                    actor.transform.position=floor+Vector3.up*.98f;
                    cc.enabled=true;
                    cam.transform.rotation=Quaternion.LookRotation(focus-cam.transform.position);
                    Physics.SyncTransforms();
                }
#if UNITY_EDITOR
                if(stairs)
                {
                    var review=LandingReview(actor,map,cam,path,Stand);
                    while(review.MoveNext())yield return review.Current;
                    cam.targetTexture=null;
                    target.Release();
                    yield break;
                }
#endif
                var prison=MossStory.Cell(map.Generator,depth,out var pair,map);
                Check(prison!=null,"story cell D"+depth+" of "+map.Generator.Prisons.Count+" paired "+(pair!=null));
                Vector3 f=prison.Direction;
                var face=MossStory.Face(map,prison);
                var hall=face-f*1.95f;
                Time.timeScale=1.6f;
                var focus=face+Vector3.up*1.18f;
                var speech=(AudioSource)voiceField.GetValue(ascent.story);
#if UNITY_EDITOR
                if(System.Environment.GetCommandLineArgs().Contains("-adaReview"))
                {
                    cam.targetTexture=null;
                    target.Release();
                    target=new RenderTexture(1800,1080,24);
                    cam.targetTexture=target;
                    ascent.story.gameObject.SetActive(false);
                    var right=Vector3.Cross(Vector3.up,f);
                    var at=face-f*.52f-right*.637f;
                    Stand(at-f*2.15f,at+Vector3.up);
                    var fov=actor.GetComponent<PlayerFov>();
                    if(fov)fov.enabled=false;
                    var held=actor.GetComponentInChildren<ViewmodelCamera>();
                    if(held)held.SetViewmodelVisible(false);
                    foreach(var src in Object.FindObjectsByType<AudioSource>())src.mute=true;
                    var ada=new GameObject("Ada at the wall").AddComponent<AdaAtTheWall>();
                    ada.Prepare(at,face-f*.39f-right*.966f+Vector3.up*1.042f,f);
                    var skin=ada.GetComponentInChildren<SkinnedMeshRenderer>();
                    Check(ada.Ready && skin && skin.sharedMesh.blendShapeCount==7,"Ada's six cues and seven expressions");
                    var folder=Path.Combine(path,"Ada");
                    Directory.CreateDirectory(folder);
                    Time.timeScale=1;
                    Time.captureDeltaTime=1f/24;
                    using var track=new StoryAudio(folder);
                    int i=0;
                    float peak=0,low=0;
                    while(!ada.Finished && i<900)
                    {
                        float t=i/24f;
                        float Push(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
                        float push=.65f*Push(1,8)+.35f*Push(11,20)-.82f*Push(24,29);
                        var point=at+Vector3.up*Mathf.Lerp(.86f,1.156f,push)-right*.105f;
                        var from=at-f*2.15f+Vector3.up*Mathf.Lerp(1.24f,1.21f,push)-right*(.31f-.34f*Push(0,23));
                        cam.transform.SetPositionAndRotation(from,Quaternion.LookRotation(point-from));
                        cam.fieldOfView=Mathf.Lerp(29.5f,11.6f,push);
                        ada.Perform(from,t);
                        yield return null;
                        // Isolate the performance from one-shots spawned by the level.
                        foreach(var src in Object.FindObjectsByType<AudioSource>())
                            if(src.isPlaying && !src.transform.IsChildOf(ada.transform))src.mute=true;
                        track.Frame();
                        Capture(cam,Path.Combine(folder,i.ToString("D3")));
                        i++;
                        peak=Mathf.Max(peak,skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("Breath")));
                        low=Mathf.Max(low,skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("LowerEyes")));
                    }
                    Check(ada.Finished && !skin.enabled && low>65 && peak>32 && !r.Saw(StoryBeat.MetTom),
                        $"Ada's unanswered count, jaw {peak:F1}, gaze {low:F1}, {i} frames, no progress written");
                    Time.captureDeltaTime=0;
                    cam.targetTexture=null;
                    target.Release();
                    yield break;
                }
#endif
                if(landing)
                {
                    // On this seed the through route crosses a landing two
                    // tiles away from Tom. Follow the flight, facing the exit.
                    Check(map.seed==1769125445 && prison.HallCell==new Vector3Int(13,5,22) &&
                          map.Generator.Stairs.Count==52 && map.Generator.Prisons.Count==4,"original stair junction");
                    var at=map.transform.position+new Vector3(13.5f,5,24.5f)*map.cellSize;
                    var tom=ascent.story.GetComponentInChildren<MossEcho>();
                    var faceMesh=tom.GetComponentInChildren<SkinnedMeshRenderer>();
                    var caption=typeof(AnsweringKnock).GetField("caption",flags);
                    var folder=Path.Combine(path,"Landing");
                    Directory.CreateDirectory(folder);
                    Time.timeScale=1;
                    Time.captureDeltaTime=1f/24;
                    using var track=new StoryAudio(folder);
                    float formed=-1,spoke=-1;
                    bool first=false,again=false,rest=false;
                    for(int i=0;i<432;i++)
                    {
                        float t=i/24f;
                        float cells=Mathf.Max(0,3-t*1.5f);
                        var floor=at+map.cellSize*(Vector3.left*cells+Vector3.up*Mathf.Clamp01((cells-.5f)/2));
                        var turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.6f,7.6f,t));
                        floor=Vector3.Lerp(floor,hall,Mathf.SmoothStep(0,1,Mathf.InverseLerp(7.55f,9.12f,t)));
                        var ahead=floor+Vector3.right*6+Vector3.up*(1.25f-cells*.83f);
                        Stand(floor,Vector3.Lerp(ahead,focus,turn));
                        yield return null;
                        track.Frame();
                        Capture(cam,Path.Combine(folder,i.ToString("D3")));
                        if(speech.clip && speech.isPlaying)
                        {
                            if(speech.clip.name=="Ada" && t<2.5f)first=true;
                            if(speech.clip.name=="AdaAgain" && t<6.6f)again=true;
                            if(speech.clip.name=="Intro" && spoke<0)spoke=t;
                            if(speech.clip.name=="Rest")rest=true;
                        }
                        if(tom.Revealed && formed<0)formed=t;
                        if(i==144)Check(first && again && !faceMesh.enabled && !r.Saw(StoryBeat.MetTom) &&
                            ((string)caption.GetValue(ascent.story))?.Contains("to your right")==true,
                            "both spatial calls and rightward caption on the stair route before Tom appears");
                    }
                    Check(formed>6.6f && spoke-formed>=1.05f && rest && r.Saw(StoryBeat.MetTom),
                        $"landing reveal {formed:F2}s, introduction {spoke:F2}s, followed by the wall line");
                    Time.captureDeltaTime=0;
                    cam.targetTexture=null;
                    target.Release();
                    yield break;
                }
                if(depth==1)
                {
                    var part=typeof(AnsweringKnock).GetField("part",flags);
                    string Stage()=>part.GetValue(ascent.story).ToString();
                    Stand(hall,hall-f+Vector3.up*1.4f);
                    yield return new WaitForSeconds(1.7f);
                    Check(Stage()=="Beckon" && ((string)typeof(AnsweringKnock).GetField("caption",flags)
                        .GetValue(ascent.story))?.Contains("Ada?")==true,"only a call when facing away");
                    Check(speech.clip && speech.clip.name=="Ada","offscreen name");
                    var presence=ascent.story.GetComponentInChildren<MossEcho>().GetComponentsInChildren<AudioSource>();
                    Check(!presence.Any(s=>s.isPlaying) && !presence.Single(s=>!s.loop).clip,
                        "no spirit sound before seeing Tom");
                    Time.timeScale=1;
                    // An alert near the landing can overlap the second cry.
                    var ambient=Object.FindAnyObjectByType<AmbientDirector>();
                    typeof(AmbientDirector).GetField("combatUntil",flags).SetValue(ambient,Time.time+4);
                    yield return new WaitForSeconds(3.6f);
                    Check(ambient.InCombat && speech.clip && speech.clip.name=="AdaAgain" && speech.spatialBlend>.85f &&
                        !ascent.story.GetComponentInChildren<SkinnedMeshRenderer>().enabled,
                        "second call while enemies are alert and Tom remains hidden");
                    yield return new WaitForSeconds(8);
                    Check(speech.clip && speech.clip.name=="Ada" && Stage()=="Beckon","calls repeat until noticed");
                    Stand(hall,focus);
                    yield return new WaitForSeconds(.65f);
                    Stand(hall,hall-f+Vector3.up*1.4f);
                    yield return new WaitForSeconds(.35f);
                    Stand(hall,focus);
                    yield return new WaitForSeconds(.65f);
                    Check(Stage()=="Beckon","brief glances do not accumulate");
                    var block=new GameObject("Temporary sight obstruction").AddComponent<BoxCollider>();
                    block.transform.SetPositionAndRotation(face-f*.52f+Vector3.up*1.2f,Quaternion.LookRotation(f));
                    block.size=new Vector3(1.1f,2,.08f);
                    Physics.SyncTransforms();
                    yield return new WaitForSeconds(5);
                    Check(Stage()=="Beckon" && !Campaign.Load().Saw(StoryBeat.MetTom),"no story through a solid obstruction");
                    Object.Destroy(block.gameObject);
                }
                // Speech plays in real time. Verify the final syllable lands
                // before the next line, prompt or story checkpoint.
                Time.timeScale=1;
                Stand(hall,focus);
                if(depth==2 && record)
                {
                    string drift=Path.Combine(path,"Drift");
                    Directory.CreateDirectory(drift);
                    Time.timeScale=1;
                    Time.captureDeltaTime=1f/24;
                    using var track=new StoryAudio(drift);
                    for(int i=0;i<192;i++)
                    {
                        yield return null;
                        track.Frame();
                        if(i==72)Check(speech.clip && speech.clip.name=="Call","Tom teaches the knocks");
                        Capture(cam,Path.Combine(drift,i.ToString("D3")));
                    }
                    Time.captureDeltaTime=0;
                }
                else yield return new WaitForSeconds(2.12f);
                Capture(cam,Path.Combine(path,"D"+depth+"-Tom"));
                Check(!r.Saw(depth==1?StoryBeat.MetTom:depth==2?StoryBeat.Answer:StoryBeat.Promise),"proximity alone D"+depth);
                if(depth!=2 || !record)
                {
                    string cue=depth==1?"Intro":depth==2?"Call":"Transfer";
                    Check(speech.clip && speech.clip.name==cue,"spatial dialogue "+cue);
                    yield return new WaitForSeconds(4.18f);
                    Check(!ascent.story.Invitation.gameObject.activeInHierarchy &&
                        (depth!=1 || !r.Saw(StoryBeat.MetTom)) && speech.clip && speech.clip.name==cue,
                        "no early interruption of "+cue);
                    yield return new WaitForSeconds(2.1f);
                    if(depth==3)
                    {
                        var step=typeof(AnsweringKnock).GetField("part",flags);
                        foreach(string next in new[]{"Warden","Book","Request","Wait"})
                        {
                            float limit=Time.time+9;
                            while(Time.time<limit && step.GetValue(ascent.story).ToString()!=next)yield return null;
                            if(next!="Wait")Check(speech.clip && speech.clip.name==next,"Tom plays "+next);
                            Check(step.GetValue(ascent.story).ToString()==next && (next=="Wait" ||
                                !r.Saw(StoryBeat.Transfer) && !ascent.story.Invitation.gameObject.activeInHierarchy),
                                "register request before voluntary promise "+next);
                        }
                    }
                }
                else yield return new WaitForSeconds(.4f);
                if(depth==1)
                {
                    Check(speech.clip && speech.clip.name=="Rest","Tom confides after the complete introduction");
                    yield return new WaitForSeconds(1.05f);
                }
                else Check(!speech.isPlaying,"line finishes before invitation D"+depth);
                Time.timeScale=1.6f;
                var action=ascent.story.Invitation;
                var aim=typeof(PlayerInteractor).GetField("current",flags);
                var interactor=actor.GetComponentInChildren<PlayerInteractor>();
                IEnumerator Visit(string label,StoryBeat fact,float y,float duration)
                {
                    var prop=Object.FindObjectsByType<CampaignAction>().FirstOrDefault(i=>i.label==label);
                    Check(prop!=null,"found "+label);
                    var point=prop.transform.position;
                    // Aim from the position actually reached on foot in XVII, clear of the jamb.
                    var approach=fact==StoryBeat.Matthias ? actor.transform.position-Vector3.up*.98f :
                        point-prop.transform.forward*1.53f-Vector3.up*y;
                    Stand(approach,point);
                    yield return new WaitForSeconds(.44f);
                    Capture(cam,Path.Combine(path,fact.ToString()));
                    Check(ReferenceEquals(aim.GetValue(interactor),prop),"aim "+label+" got "+aim.GetValue(interactor));
                    Transform cup=null;
                    if(fact==StoryBeat.Matthias)
                    {
                        var memory=map.Generator.Office.room.transform.Find("Cell XVII remains");
                        cup=memory.Find("Cup");
                        Check(!cup.GetComponent<Rigidbody>() && !cup.GetComponent<Collider>() &&
                            Vector3.Distance(cup.position,memory.Find("Within reach").position)>.25f,"cup begins beyond reach");
                        Stand(memory.TransformPoint(0,0,-2.28f),memory.TransformPoint(-.2f,.54f,-.36f));
                        yield return new WaitForSeconds(.33f);
                        Capture(cam,Path.Combine(path,"Prisoner"));
                        Stand(approach,point);
                        yield return new WaitForSeconds(.3f);
                    }
                    Transform beam=null;
                    if(fact==StoryBeat.Orra)
                    {
                        beam=ascent.story.transform.Find("OrraBalance(Clone)/Beam");
                        Check(beam && beam.childCount==2 && beam.GetChild(0).position.y-beam.GetChild(1).position.y>.1f
                            && beam.GetChild(1).up.y>.999f,"uneven beam with upright pans");
                    }
                    prop.Interact(actor.transform);
                    if(beam)
                    {
                        yield return new WaitForSeconds(.44f);
                        Check(beam.GetChild(0).position.y<beam.GetChild(1).position.y && beam.GetChild(0).up.y>.999f,
                            "pan swing reverses without tipping");
                        duration-=.44f;
                    }
                    yield return new WaitForSeconds(duration);
                    if(beam)
                    {
                        Check(Mathf.Abs(beam.GetChild(0).position.y-beam.GetChild(1).position.y)<.001f,"Orra settles level");
                        Capture(cam,Path.Combine(path,"Level"));
                    }
                    Check(Campaign.Load().Saw(fact) && r.AfterDeath().Saw(fact),"remember "+label);
                    if(cup)
                    {
                        Check(Vector3.Distance(cup.position,cup.parent.Find("Within reach").position)<.001f,
                            "cup rests at the free hand");
                        Stand(cup.parent.TransformPoint(0,0,-2.28f),cup.parent.TransformPoint(-.2f,.54f,-.36f));
                        yield return new WaitForSeconds(.33f);
                        Capture(cam,Path.Combine(path,"WithinReach"));
                    }
                }
                if(depth==1)
                {
                    Check(Campaign.Load().Saw(StoryBeat.MetTom),"introduction");
                    Check(!ascent.story.transform.Find("Merrit(Clone)"),"cup reserved for XVII");
                }
                else
                {
                    Check(action.gameObject.activeInHierarchy,"invitation D"+depth);
                    if(depth==2)
                    {
                        if(arch)Check(pair!=null && map.seed==1769125445,"reported adjacent-cell layout");
                        var spirit=ascent.story.GetComponentInChildren<MossEcho>().transform;
                        var two=spirit.Find("Are you there?");
                        var three=spirit.Find("I’m here");
                        var delta=two.position-three.position;
                        var onArch=three.position-face;
                        Check(delta.y>.21f && delta.y<.4f && Vector3.ProjectOnPlane(delta,Vector3.up).magnitude<.01f &&
                            Mathf.Abs(Vector3.Dot(onArch,f))<.52f && Mathf.Abs(Vector3.Dot(onArch,Vector3.Cross(Vector3.up,f)))<1.2f,
                            "both rows on one upright at Tom's cell");
                        Check(action.GetComponent<BoxCollider>().bounds.Contains(three.position),"reply target contains the three cuts");
                    }
                    Stand(hall,action.transform.position);
                    yield return new WaitForSeconds(.28f);
                    Capture(cam,Path.Combine(path,"D"+depth+"-marks"));
                    var current=typeof(PlayerInteractor).GetField("current",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                    var input=actor.GetComponentInChildren<PlayerInteractor>();
                    Check(ReferenceEquals(current.GetValue(input),action),"actual player aim D"+depth+" got "+current.GetValue(input));
                    if(depth==2)
                    {
                        action.Interact(actor.transform);
                        yield return new WaitForSeconds(.47f);
                        actor.GetComponent<Health>().TakeDamage(new DamageInfo{amount=3,point=actor.transform.position,direction=Vector3.left});
                        yield return new WaitForSeconds(.6f);
                        Check(!Campaign.Load().Saw(StoryBeat.Answer),"damage before third knock");
                        Stand(hall,focus);
                        float until=Time.time+14;
                        while(Time.time<until && !action.gameObject.activeInHierarchy)yield return null;
                        Check(action.gameObject.activeInHierarchy,"retry after interruption");
                        Stand(hall,action.transform.position);
                        var marks=ascent.story.GetComponentInChildren<MossEcho>().transform.Find("I’m here").GetComponent<MeshRenderer>();
                        int viewLayer=LayerMask.NameToLayer("Viewmodel");
                        var held=cam.GetComponentsInChildren<MeshRenderer>().Where(m=>m.gameObject.layer==viewLayer && !m.forceRenderingOff).ToArray();
                        string sequence=Path.Combine(path,"Answer");
                        if(record)Directory.CreateDirectory(sequence);
                        Time.timeScale=1;
                        Time.captureDeltaTime=1f/24;
                        var echo=ascent.story.GetComponentInChildren<MossEcho>();
                        var sounds=echo.GetComponentsInChildren<AudioSource>();
                        var air=sounds.Single(s=>s.loop);
                        var chime=sounds.Single(s=>!s.loop);
                        Check(air.clip && air.clip.name=="VeilDrift" && air.volume>.1f && air.spatialBlend>.7f &&
                            chime.clip && chime.clip.name=="VeilGather","spatial mist resumes on retry");
                        var smoke=echo.GetComponentsInChildren<MeshRenderer>().Where(m=>m.enabled &&
                            m.sharedMaterial.shader.name=="Forgotten/Moss Wisps").ToArray();
                        Check(smoke.Length==2 && smoke.All(m=>m.sharedMaterial.shader.isSupported) &&
                            smoke.Any(m=>m.sharedMaterial.renderQueue<3000) && smoke.Any(m=>m.sharedMaterial.renderQueue>3000),
                            "smoke behind and in front of Tom");
                        var faceMesh=echo.GetComponentInChildren<SkinnedMeshRenderer>();
                        Check(faceMesh && faceMesh.enabled && faceMesh.sharedMesh.blendShapeCount==7,"Tom's expression rig");
                        int smileKey=faceMesh.sharedMesh.GetBlendShapeIndex("Smile");
                        int browKey=faceMesh.sharedMesh.GetBlendShapeIndex("Ease");
                        float lastSmile=faceMesh.GetBlendShapeWeight(smileKey),peakSmile=0,maxStep=0;
                        Check(lastSmile<1 && faceMesh.GetBlendShapeWeight(browKey)<1,"interrupted reply resets Tom's relief");
                        var originalFov=cam.fieldOfView;
                        var fov=actor.GetComponent<PlayerFov>();
                        var viewmodel=actor.GetComponentInChildren<ViewmodelCamera>();
                        var close=Path.Combine(path,"Portrait");
                        if(portrait)Directory.CreateDirectory(close);
                        using var answerTrack=portrait?new StoryAudio(close):null;
                        if(portrait)
                        {
                            var eyes=echo.transform.TransformPoint(.04f,1.43f,-.08f);
                            if(fov)fov.enabled=false;
                            if(viewmodel)viewmodel.SetViewmodelVisible(false);
                            cam.fieldOfView=12;
                            // Move only the review camera. Stepping sideways
                            // with the player can trigger a nearby thorn gate.
                            Stand(hall,eyes);
                            var origin=cam.transform.position;
                            foreach(int side in new[]{-1,1})
                            {
                                var offset=origin+Vector3.Cross(Vector3.up,f)*(.92f*side);
                                cam.transform.SetPositionAndRotation(offset,Quaternion.LookRotation(eyes-offset));
                                yield return null;
                                yield return null;
                                Capture(cam,Path.Combine(path,side<0?"TomLeft":"TomRight"));
                            }
                            cam.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(eyes-origin));
                            yield return null;
                            for(int i=0;i<36;i++)
                            {
                                yield return null;
                                answerTrack.Frame();
                                Capture(cam,Path.Combine(close,i.ToString("D3")));
                            }
                        }
                        action.Interact(actor.transform);
                        int flashes=0;
                        // Let the full departing breath reach the recording after the fade.
                        for(int i=0;i<(portrait?336:36);i++)
                        {
                            if(wide && i>=66)
                            {
                                float back=Mathf.SmoothStep(0,1,(i-66)/94f);
                                cam.fieldOfView=Mathf.Lerp(12,42,back);
                                var targetPoint=echo.transform.TransformPoint(.04f,1.43f-.48f*back,-.08f);
                                cam.transform.rotation=Quaternion.LookRotation(targetPoint-cam.transform.position);
                            }
                            yield return null;
                            answerTrack?.Frame();
                            if(portrait && (i==65 || i==167))
                            {
                                var cue=i==65?"Thanks":"Counting";
                                Check(speech.clip && speech.clip.name==cue,"Tom answers with "+cue);
                            }
                            float smile=faceMesh.GetBlendShapeWeight(smileKey);
                            maxStep=Mathf.Max(maxStep,Mathf.Abs(smile-lastSmile));
                            peakSmile=Mathf.Max(peakSmile,smile);
                            lastSmile=smile;
                            if(portrait)Capture(cam,Path.Combine(close,(i+36).ToString("D3")));
                            if(record && !portrait)Capture(cam,Path.Combine(sequence,i.ToString("D3")));
                            var mat=marks.sharedMaterial;
                            if(mat.GetFloat("_Pulse")<.5f || mat.GetFloat("_Strike")!=flashes)continue;
                            Check(!ascent.story.GetComponentsInChildren<Renderer>().Any(m=>m.gameObject.layer==viewLayer) &&
                                held.All(m=>m && !m.forceRenderingOff),"unseen player, equipment unchanged on knock "+(flashes+1));
                            if(++flashes==2 && !portrait)Capture(cam,Path.Combine(path,"Reply"));
                        }
                        Check(peakSmile>(portrait?80:30) && maxStep<12 && faceMesh.GetBlendShapeWeight(browKey)>65,
                            $"relief builds across the reply (peak {peakSmile:F1}, max change {maxStep:F1} at 24 fps)");
                        if(portrait)
                        {
                            answerTrack.Dispose();
                            Check(chime.clip && chime.clip.name=="VeilDepart" && !air.isPlaying &&
                                smoke.All(m=>!m.enabled),"Tom dissolves, leaving only the release");
                            cam.fieldOfView=originalFov;
                            if(fov)fov.enabled=true;
                            if(viewmodel)viewmodel.SetViewmodelVisible(true);
                        }
                        Time.captureDeltaTime=0;
                        Time.timeScale=1.6f;
                        Check(flashes==3,"three answer marks in sequence");
                        var saved=Campaign.Load();
                        Check(saved.Saw(StoryBeat.Answer) && saved.AfterDeath().Saw(StoryBeat.MetTom|StoryBeat.Answer),"third tap and death");
                        var stair=Object.FindObjectsByType<DepthCrossing>().Single(s=>s.Port.Upper);
                        Check(stair.Control.Prompt=="Pull lever","explored route lever unchanged");
                        Stand(stair.transform.TransformPoint(3.46f,0,-.83f),stair.transform.TransformPoint(3.57f,1,1));
                        yield return new WaitForSeconds(.45f);
                        Capture(cam,Path.Combine(path,"Station"));
                        var seal=Visit("Lift Orra’s imprint",StoryBeat.Impression,.799f,3.7f);
                        while(seal.MoveNext())yield return seal.Current;
                        var pans=Visit("Let the empty balance settle",StoryBeat.Orra,.98f,4.1f);
                        while(pans.MoveNext())yield return pans.Current;
                    }
                    else
                    {
                        Check(r.Saw(StoryBeat.Transfer) && !r.Saw(StoryBeat.Promise),"transfer without promise");
                        action.Interact(actor.transform);
                        Check(Campaign.Load().Saw(StoryBeat.Promise),"voluntary promise");
                        var slips=Visit("Read the transfer slips",StoryBeat.TransferSheet,1.39f,4.5f);
                        while(slips.MoveNext())yield return slips.Current;
                        var bowl=Visit("Take the upturned bowl",StoryBeat.Bowl,.17f,4);
                        while(bowl.MoveNext())yield return bowl.Current;
                        var hatch=Visit("Set down the matching bowl",StoryBeat.Tovin,.842f,4.2f);
                        while(hatch.MoveNext())yield return hatch.Current;
                        var bolt=Object.FindObjectsByType<CampaignAction>().First(i=>i.label=="Hold the passage open");
                        Stand(bolt.transform.position-bolt.transform.forward*1.49f-Vector3.up*1.13f,bolt.transform.position);
                        yield return new WaitForSeconds(.44f);
                        Capture(cam,Path.Combine(path,"Bolt"));
                        bolt.Interact(actor.transform);
                        yield return new WaitForSeconds(.4f);
                        Check(!r.Saw(StoryBeat.Guard),"release before footsteps");
                        bolt.Interact(actor.transform);
                        // Drive the held half of the real interaction without a keyboard in batch mode.
                        var hold=typeof(AnsweringKnock).GetMethod("PlayAct",flags);
                        ascent.story.enabled=false;
                        float deadline=Time.time+4;
                        while(!r.Saw(StoryBeat.Guard) && Time.time<deadline)
                        {
                            hold.Invoke(ascent.story,new object[]{true});
                            yield return null;
                        }
                        ascent.story.enabled=true;
                        Check(Campaign.Load().Saw(StoryBeat.Guard),"held for the last pair of feet");
                        var port=map.Generator.Office;
                        var door=map.transform.position+port.Mouth;
                        var centre=map.transform.position+port.centre;
                        var forward=port.rotation*Vector3.forward;
                        Stand(door-forward*2.32f,door+Vector3.up*1.51f);
                        yield return new WaitForSeconds(.55f);
                        Capture(cam,Path.Combine(path,"OfficeDoor"));
                        foreach(var wait in EnterCourt(actor,map))yield return wait;
                        var locked=Object.FindObjectsByType<CampaignAction>().Single(a=>a.label=="Locked   ·   Warden Rusk holds the key");
                        Stand(locked.transform.position-locked.transform.forward*1.54f-Vector3.up*1.13f,locked.transform.position);
                        yield return new WaitForSeconds(.3f);
                        locked.Interact(actor.transform);
                        Check(!r.Saw(StoryBeat.OfficeOpened) && locked.gameObject.activeSelf,"key unavailable before Rusk falls");
                        var boss=ascent.Warden;
                        Check(ascent.Journal.Contains("Find the Warden’s register"),"register objective before fight");
                        Stand(boss.transform.position+boss.transform.forward*1.6f,boss.transform.position+Vector3.up*1.5f);
                        yield return new WaitForSeconds(1.2f);
                        Check(boss.GetComponents<AudioSource>().Any(src=>src.clip && src.clip.name=="RuskPrison"),
                            "Rusk speaks on sight");
                        boss.TakeDamage(new DamageInfo{amount=10000,point=boss.transform.position+Vector3.up,direction=Vector3.back});
                        yield return new WaitForSeconds(.3f);
                        Check(ascent.Journal.Contains(PrisonAscent.KeysPrompt) && Campaign.Load().gear.recoveredSeals==8 &&
                            !r.gear.OfficeKey && !r.Saw(StoryBeat.WetInk) && !port.room.Gate.IsOpen,"seal before memory");
                        Check(r.NeedsRegister && !MemorySession.OpenRegister(actor.gameObject,true),
                            "first visit requires the real desk");
                        Check(!Object.FindObjectsByType<CampaignAction>().Any(i=>i.label=="Slide the cup within reach"),
                            "prisoner’s identity held until the register");
                        yield return new WaitForSeconds(4);
                        Check(boss && boss.IsDead && ascent.KeysAction && ascent.SwordAction,"body and loot persist after settling");
                        foreach(var loot in new[]{ascent.KeysAction,ascent.SwordAction})
                        {
                            var point=loot.transform.position;
                            var floor=point-forward*.88f;
                            floor.y=centre.y;
                            Stand(floor,point);
                            yield return new WaitForSeconds(.33f);
                            Capture(cam,Path.Combine(path,loot==ascent.KeysAction?"Keys":"Greatsword"));
                            Check(ReferenceEquals(current.GetValue(input),loot),"aim at "+loot.label+" got "+current.GetValue(input));
                            loot.Interact(actor.transform);
                            yield return null;
                            Check(!loot.gameObject.activeSelf,"take "+loot.label);
                            loot.Interact(actor.transform);
                        }
                        var inventoryState=Campaign.Load().gear;
                        Check(inventoryState.OfficeKey && inventoryState.ruskSwordTaken &&
                            inventoryState.home.All().Single(p=>p.key==RuskBlade.Key).id==
                            inventoryState.landing.All().Single(p=>p.key==RuskBlade.Key).id &&
                            !port.room.Gate.IsOpen && ascent.Journal.Contains("Search the register for Ada Moss"),
                            "both rewards persist, blade bound once, portcullis locked");
                        Stand(centre-forward*6.1f,port.room.Keyway.position);
                        var oak=Object.FindObjectsByType<CampaignAction>().Single(a=>a.label==AnsweringKnock.UseKey);
                        cam.transform.rotation=Quaternion.LookRotation(oak.transform.position-cam.transform.position);
                        yield return new WaitForSeconds(.38f);
                        Capture(cam,Path.Combine(path,"OakDoor"));
                        Check(ReferenceEquals(current.GetValue(input),oak),"aim at oak door got "+current.GetValue(input));
                        oak.Interact(actor.transform);
                        yield return new WaitForSeconds(2.57f);
                        Check(Campaign.Load().Saw(StoryBeat.OfficeOpened) && !oak.gameObject.activeSelf,
                            "Rusk’s key opens the office and persists");
                        foreach(var wait in PushThroughOffice(actor,port))yield return wait;
                        var ink=Object.FindObjectsByType<CampaignAction>().First(i=>i.label=="Search the register for Ada Moss");
                        Stand(centre-forward*2.56f,centre-forward*4.5f+Vector3.up*1.36f);
                        yield return new WaitForSeconds(.34f);
                        Capture(cam,Path.Combine(path,"InsideOffice"));
                        Stand(centre-forward*3.3f,centre+Vector3.up*1.36f);
                        yield return new WaitForSeconds(.37f);
                        Capture(cam,Path.Combine(path,"Archive"));
                        Stand(centre+port.rotation*new Vector3(2.58f,0,-2),centre+Vector3.up*1.35f);
                        yield return new WaitForSeconds(.36f);
                        Capture(cam,Path.Combine(path,"OfficeSide"));
                        Stand(ink.transform.position-ink.transform.forward*1.59f-Vector3.up*1.12f,ink.transform.position);
                        yield return new WaitForSeconds(.35f);
                        Capture(cam,Path.Combine(path,"Desk"));
                        Check(ReferenceEquals(current.GetValue(input),ink),"aim at Warden memory got "+current.GetValue(input));
                        if(artOnly){cam.targetTexture=null;target.Release();yield break;}
                        ink.Interact(actor.transform);
                        yield return new WaitForSecondsRealtime(.25f);
                        Check(MemorySession.Playing && Hitstop.Paused && !ink.gameObject.activeSelf,"memory started");
                        Object.FindAnyObjectByType<MemorySession>().Skip();
                        yield return new WaitForSecondsRealtime(.35f);
                        Check(!Hitstop.Paused && !Campaign.Load().Saw(StoryBeat.WetInk) && ink.gameObject.activeSelf &&
                            Campaign.Load().gear.wardenSlain && r.courtSealed && !port.room.Gate.IsOpen,"skip preserves victory and sealed court");
                        var still=actor.transform.position;
                        var state=(r.depth,r.health,r.mana,r.charge,r.linked,r.gear.recoveredSeals,JsonUtility.ToJson(r.carried));
                        ink.Interact(actor.transform);
                        float stopped=Time.time;
                        var actions=new System.Collections.Generic.HashSet<string>();
                        while(MemorySession.Playing)
                        {
                            var memory=Object.FindAnyObjectByType<MemorySession>();
                            if(memory && memory.Waiting)
                            {
                                actions.Add(memory.Prompt);
                                Check(Hitstop.Paused && AudioListener.pause && Mathf.Abs(Time.time-stopped)<.05f &&
                                    (actor.transform.position-still).sqrMagnitude<.0001f,"player and clock frozen during "+memory.Prompt);
                                memory.RehearseAction();
                            }
                            yield return null;
                        }
                        yield return new WaitForSeconds(.3f);
                        Check(!r.courtSealed && port.room.Gate.IsOpen,"completed memory raises the portcullis");
                        Check(ascent.Journal.Contains("Return to Sanctuary") && Campaign.Load().Saw(StoryBeat.WetInk) && ink.gameObject.activeSelf,"memory persists and can replay");
                        Check(actions.SetEquals(new[]{"Examine the ink stain","Record the prisoner’s death"}) && !Hitstop.Paused && !AudioListener.pause,
                            "search and verdict with restored controls");
                        Check(state.Equals((r.depth,r.health,r.mana,r.charge,r.linked,r.gear.recoveredSeals,JsonUtility.ToJson(r.carried))),
                            "depth, vital signs, charge, link, seal and carried kit preserved");
                        var inventory=actor.GetComponent<CampaignInventory>();
                        Check(inventory.Show(),"open pack");
                        void Click(string label)=>Object.FindObjectsByType<UnityEngine.UI.Button>().Single(x=>x.name==label).onClick.Invoke();
                        Click("Second Roll");
                        yield return null;
                        var layer=Object.FindObjectsByType<Canvas>().First(x=>x.name=="Pilgrim's inventory");
                        var ui=new GameObject("Roll capture").AddComponent<Camera>();
                        ui.targetTexture=new RenderTexture(1600,900,24);
                        ui.clearFlags=CameraClearFlags.SolidColor;
                        ui.backgroundColor=Color.black;
                        ui.transform.position=Vector3.up*2500;
                        layer.renderMode=RenderMode.ScreenSpaceCamera;
                        layer.worldCamera=ui;
                        layer.planeDistance=1;
                        yield return new WaitForSecondsRealtime(.4f);
                        Capture(ui,Path.Combine(path,"SecondRoll"));
                        var sheet=ui.targetTexture;
                        layer.renderMode=RenderMode.ScreenSpaceOverlay;
                        ui.targetTexture=null;
                        sheet.Release();
                        Object.Destroy(ui.gameObject);
                        Click("The Warden’s desk");
                        yield return null;
                        Check(Object.FindObjectsByType<UnityEngine.UI.Text>().Any(t=>t.text.Contains("Matthias Grey")),"read witnessed memory");
                        Click("Back to pack");
                        yield return null;
                        inventory.Close();
                        yield return new WaitForSecondsRealtime(.3f);
                        Check(!Hitstop.Paused,"resume after journal");
                        Check(!r.Saw(StoryBeat.Matthias) && !r.NeedsRegister,"the gesture remains optional");
                        // Prove a player can get round the furniture and into XVII without a teleport.
                        void WalkOffice(float x,float z)
                        {
                            var delta=centre+port.rotation*new Vector3(x,0,z)-actor.transform.position;
                            delta.y=0;
                            int steps=Mathf.CeilToInt(delta.magnitude*10);
                            for(int k=0;k<steps;k++)cc.Move(delta/steps-Vector3.up*.025f);
                        }
                        WalkOffice(-1.79f,-2.55f);
                        WalkOffice(-1.79f,1.54f);
                        WalkOffice(-.5f,1.54f);
                        WalkOffice(0,3.45f);
                        WalkOffice(-.20f,5.95f);
                        Check(Vector3.Dot(forward,actor.transform.position-centre)>5.66f,
                            "walk from desk into XVII "+(Quaternion.Inverse(port.rotation)*(actor.transform.position-centre)));
                        var cup=Visit("Slide the cup within reach",StoryBeat.Matthias,.14f,1.55f);
                        while(cup.MoveNext())yield return cup.Current;
                    }
                }
                cam.targetTexture=null;
                Time.timeScale=1;
            }
            var old=Campaign.Load();
            old.version=23;old.story=StoryBeat.None;
            File.WriteAllText(Campaign.FileName,JsonUtility.ToJson(old));
            var restored=Campaign.Load();
            Check(restored.version==Campaign.SaveVersion && restored.story==0 && restored.gear.wardenSlain,"old save keeps seal, no manufactured memory");
            restored.depth=2;
            Check(!restored.OwesAnswer(3) && restored.CanTravel(3),"earned descent stays open");
            r.ClearDepth();
            r.depth=1;
            r.stage=Campaign.Stage.Sanctuary;
            Check(Campaign.Save(),"return to Sanctuary");
            FloorTransition.Enter("DungeonProc",.05f);
            while(FloorTransition.Active)yield return null;
            yield return new WaitForSecondsRealtime(.75f);
            {
                var rose=GameObject.Find("Rose of the forgotten");
                var pane=rose.GetComponentInChildren<MeshRenderer>();
                Check(pane.sharedMaterial.shader.isSupported && pane.sharedMaterial.GetTexture("_BaseMap").name=="SanctuaryRose" &&
                    pane.bounds.size.y>6.9f && pane.GetComponent<MeshFilter>().sharedMesh.vertexCount>1000,
                    "Rose of the Forgotten mesh and glass");
                var cam=Camera.main;
                var controller=Object.FindAnyObjectByType<FirstPersonController>();
                controller.enabled=false;
                var previous=cam.targetTexture;
                cam.targetTexture=target;
                var origin=cam.transform.position;
                var rotation=cam.transform.rotation;
                var wing=rose.transform.parent;
                var cathedral=wing.GetComponent<CampaignWing>();
                var restore=typeof(CampaignWing).GetMethod("Illuminate",flags);
                var state=typeof(CampaignWing).GetField("life",flags).GetValue(cathedral);
                var at=wing.TransformPoint(3,1.65f,59.8f);
                var gaze=wing.TransformPoint(3,5.3f,69.36f);
                for(int i=0;i<3;i++)
                {
                    if(i>0)restore.Invoke(cathedral,new object[]{i==1?Vector4.zero:Vector4.one});
                    cam.transform.SetPositionAndRotation(at,Quaternion.LookRotation(gaze-at));
                    yield return null;
                    yield return null;
                    Capture(cam,Path.Combine(path,"Rose"+i));
                }
                restore.Invoke(cathedral,new[]{state});
                cam.transform.SetPositionAndRotation(origin,rotation);
                cam.targetTexture=previous;
                controller.enabled=true;
            }
            target.Release();
            var pack=Object.FindAnyObjectByType<CampaignInventory>();
            Check(pack.Home && pack.Show(),"Sanctuary inventory");
            void Select(string label)=>Object.FindObjectsByType<UnityEngine.UI.Button>().Single(x=>x.name==label).onClick.Invoke();
            Select("Second Roll");
            Select("The Warden’s desk");
            Select("Replay Wet Ink");
            yield return new WaitForSecondsRealtime(.8f);
            Check(MemorySession.Playing && Hitstop.Paused && !pack.Open,"journal replay from Sanctuary");
            Object.FindAnyObjectByType<MemorySession>().Skip();
            yield return new WaitForSecondsRealtime(.4f);
            Check(!Hitstop.Paused && !AudioListener.pause && Campaign.Load().Saw(StoryBeat.WetInk),"skip replay keeps memory and restores controls");

            // Exercise the actual brass-mark interaction even on seeds where
            // both normal flights fit. Force the failed prefetch result in QA only.
            Check(Campaign.Begin(false),"isolated fallback save");
            r=Campaign.Run;
            r.seed=13037;r.depth=2;r.collapsed=true;r.stage=Campaign.Stage.Expedition;
            r.health=100;r.mana=PlayerMana.Capacity;
            r.secured=r.carried=new Campaign.Kit{weapon="Weapon_Sword_01"};
            r.gear=GearLedger.Begin(r);
            r.gear.highestLanding=2;r.gear.FinishRoute(1);
            r.story=StoryBeat.MetTom;
            Check(Campaign.Save(),"fallback ready");
            FloorTransition.Enter("DungeonProc",.05f);
            while(FloorTransition.Active)yield return null;
            yield return new WaitForSecondsRealtime(.7f);
            foreach(var ai in Object.FindObjectsByType<NpcBrain>())ai.enabled=false;
            foreach(var rat in Object.FindObjectsByType<DungeonRat>())rat.enabled=false;
            var walker=Object.FindAnyObjectByType<CampaignPlayer>();
            walker.GetComponent<FirstPersonController>().enabled=false;
            var down=Object.FindObjectsByType<DepthCrossing>().FirstOrDefault(s=>s.Port.Upper);
            if(down)
            {
                typeof(DepthCrossing).GetField("unavailable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .SetValue(down,true);
                walker.GetComponent<PrisonAscent>().OpenFallback();
            }
            var mark=Object.FindObjectsByType<CampaignAction>().Single(a=>a.kind==CampaignAction.Kind.Passage && !a.returning);
            Check(mark.Prompt=="Answer and descend","fallback prompt");
            var body=walker.GetComponent<CharacterController>();
            body.enabled=false;
            var outward=(Vector3)typeof(PrisonAscent).GetField("facing",flags).GetValue(walker.GetComponent<PrisonAscent>());
            Vector3 near=mark.transform.position+outward*1.75f+Vector3.up*.98f;
            walker.transform.position=near;
            Physics.SyncTransforms();
            mark.Interact(walker.transform);
            yield return new WaitForSeconds(.7f);
            walker.transform.position=near+Vector3.right*10;
            yield return new WaitForSeconds(4.5f);
            Check(r.depth==2 && !r.Saw(StoryBeat.Answer),"leaving cancels queued travel");
            walker.transform.position=near;
            body.enabled=true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.3f);
            Check(DepthCrossing.Unavailable && walker.GetComponent<CampaignInventory>().ReadyForRecall &&
                r.CanTravel(3),"mark can be used on return");
            mark.Interact(walker.transform);
            Camera.main.transform.LookAt(near+outward);
            yield return new WaitForSeconds(5.5f);
            Check(r.depth==2 && !r.Saw(StoryBeat.Answer) &&
                typeof(AnsweringKnock).GetField("part",flags).GetValue(walker.GetComponent<PrisonAscent>().story)
                    .ToString()=="Beckon","pressing the mark while facing away waits for Tom");
            Camera.main.transform.LookAt(mark.transform.position+Vector3.up*1.2f);
            var start=Time.time;
            while(Time.time-start<12 && r.depth==2)yield return null;
            Check(r.depth==3 && r.Saw(StoryBeat.Answer),"one press on brass mark "+r.story+" after "+(Time.time-start));
            while(FloorTransition.Active)yield return null;
            Check(Campaign.Load().depth==3 && Campaign.Load().Saw(StoryBeat.Answer),"fallback survived reload");
            Debug.Log("9A story review passed");
        }
    }
}
#endif
