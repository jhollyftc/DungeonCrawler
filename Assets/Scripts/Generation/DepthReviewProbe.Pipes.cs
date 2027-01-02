#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        IEnumerator PipeReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            Time.timeScale=1;
            yield return new WaitForSecondsRealtime(1);
            var folder=Path.Combine(Root,"Logs/PipeReview");
            Directory.CreateDirectory(folder);
            FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST DUNGEON").onClick.Invoke();
            yield return null;
            FindAnyObjectByType<UnityEngine.UI.InputField>().text="13037";
            bool rite=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-bellReview")>=0;
            for(int i=2;i<(rite?10:7);i++)Button("+").onClick.Invoke();
            Button("ENTER DUNGEON").onClick.Invoke();
            if(rite)
            {
                int lastEcho=10;
                foreach(int d in new[]{10,11,12,14,16})
                {
                    if(d>10)Check(FloorTransition.Begin(lastEcho,d,13037+d,.05f),"travel to memory "+d);
                    lastEcho=d;
                    while(FloorTransition.Active)yield return null;
                    yield return new WaitForSecondsRealtime(.7f);
                    var echo=FindAnyObjectByType<FuneralEcho>();
                    var hero=FindAnyObjectByType<FirstPersonController>();
                    Check(echo && hero,"placed memory entrance "+d);
                    Check(hero.VisitFuneral(),"reachable memory entrance "+d);
                    echo.Interact(hero.transform);
                    yield return null;
                    var memory=FindAnyObjectByType<MemorySession>();
                    Check(memory && Hitstop.Paused,"funeral entry "+d);
                    memory.Skip();
                    yield return null;
                    Check(!MemorySession.Playing && !Hitstop.Paused && !Campaign.Active,"clean exit "+d);
                }
                yield break;
            }
            int last=7;
            int Pick(int depth,bool present)
            {
                int seed=200;
                while(StolenVoice.Eligible(seed,depth)!=present)seed++;
                return seed;
            }
            foreach(var (depth,seed) in new[]{(7,13037),(7,12345),(7,13038),(7,-69755),
                (7,1769125445),(6,Pick(6,true)),(11,Pick(11,true)),(14,Pick(14,false))})
            {
                if(seed!=13037)Check(FloorTransition.Begin(last,depth,seed,.05f),"travel to "+depth);
                last=depth;
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSecondsRealtime(.65f);
                var vis=FindAnyObjectByType<DungeonVisualizer>();
                var all=FindObjectsByType<StolenVoice>();
                bool present=StolenVoice.Eligible(seed,depth);
                Check(vis && vis.seed==seed && vis.config.depth==depth && vis.FailedPasses.Count==0 &&
                    all.Length==(present?1:0),"pipe count at "+depth+" seed "+seed+" found "+all.Length);
                if(!present)continue;
                var pipe=all[0];
                Check(pipe.Closed==(depth<7),"correct initial cover");
                if(pipe.Closed)continue;
                foreach(var ai in FindObjectsByType<NpcBrain>())ai.enabled=false;
                var cam=Camera.main;
                var actor=cam.GetComponentInParent<FirstPersonController>();
                Check(actor.VisitPipe(),"reachable pipe "+seed);
                if(seed!=13037)continue;
                actor.enabled=false;
                cam.transform.rotation=Quaternion.LookRotation(pipe.transform.TransformPoint(0,1.34f,.58f)-cam.transform.position);
                var rt=new RenderTexture(1440,810,24);
                cam.targetTexture=rt;
                for(int n=0;n<150 && !pipe.Speaking;n++)yield return new WaitForSecondsRealtime(.1f);
                Check(pipe.Speaking,"proximity call");
                Capture(cam,Path.Combine(folder,"Open"));
                var inter=actor.GetComponent<PlayerInteractor>();
                Check(Physics.SphereCast(cam.transform.position,inter.castRadius,cam.transform.forward,out var hit,
                    inter.range,inter.mask,QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<StolenVoice>()==pipe,"E targets bell");
                var sources=pipe.GetComponentsInChildren<AudioSource>();
                var original=Resources.Load<AudioClip>("Memories/Matthias");
                bool RepeatingMatthias()=>System.Array.Exists(sources,s=>s.isPlaying &&
                    s.clip==original && s.pitch==1);
                Check(RepeatingMatthias(),"original plea");
                for(int n=0;n<75 && pipe.Speaking;n++)yield return new WaitForSecondsRealtime(.1f);
                Check(!pipe.Speaking,"pause between hearings");
                for(int n=0;n<60 && !pipe.Speaking;n++)yield return new WaitForSecondsRealtime(.1f);
                Check(RepeatingMatthias(),"same breath at close range");
                pipe.Interact(actor.transform);
                Check(pipe.Closed && !pipe.Speaking,"silence at interaction");
                yield return new WaitForSecondsRealtime(.7f);
                Capture(cam,Path.Combine(folder,"Closed"));
                if(Application.isEditor)
                {
                    // A head-on view hides separation between the two rims.
                    var eye=cam.transform;
                    var home=eye.position;
                    var facing=eye.rotation;
                    foreach(int side in new[]{-1,1})
                    {
                        eye.position=pipe.transform.TransformPoint(.94f*side,1.38f,.64f);
                        eye.LookAt(pipe.transform.TransformPoint(0,1.31f,.46f));
                        yield return null;
                        yield return null;
                        Capture(cam,Path.Combine(folder,side>0?"Hinge":"Profile"));
                    }
                    eye.SetPositionAndRotation(home,facing);
                }
                cam.targetTexture=null;
                Destroy(rt);
            }
            Check(!Campaign.Active && !File.Exists(SaveFile),"isolated preview");
        }
    }
}
#endif
