#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        static void CaptureMemory(MemorySession memory,Camera ui,string file)
        {
            // A minimized Windows player can tick without submitting a frame.
            // Request the source before the composite, just for capture.
            if(!Application.isEditor)
            {
                Canvas.ForceUpdateCanvases();
                memory.View.Render();
                ui.Render();
            }
            Capture(ui,file);
        }
        IEnumerator MemoriesReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            Time.timeScale=1;
            yield return new WaitForSecondsRealtime(.86f);
            var folder=Path.Combine(Root,"Logs/MemoryReview");
            Directory.CreateDirectory(folder);
            Object.FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST MEMORIES").onClick.Invoke();
            var testAll=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-allChapters")>=0;
            var film=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-inkCapture")>=0;
            for(int i=0;i<(testAll?MemorySession.Chapters.Length:1);i++)
            {
                if(i>0)Button("›").onClick.Invoke();
                Button("ENTER MEMORY").onClick.Invoke();
                var m=Object.FindAnyObjectByType<MemorySession>();
                Check(m && Hitstop.Paused && !Campaign.Active,"entered "+MemorySession.Chapters[i].title);
                // Capture the final composition with the same type, prompts and threshold as the player.
                var canvas=m.GetComponent<Canvas>();
                var composite=new GameObject("Rehearsal capture").AddComponent<Camera>();
                var target=new RenderTexture(1440,810,24);
                composite.targetTexture=target;
                composite.cullingMask=1<<5;
                composite.transform.position=Vector3.down*450;
                composite.clearFlags=CameraClearFlags.SolidColor;
                composite.backgroundColor=Color.black;
                composite.depth=50;
                composite.farClipPlane=3;
                foreach(var t in canvas.GetComponentsInChildren<RectTransform>(true))t.gameObject.layer=5;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=composite;
                canvas.planeDistance=1;
                Time.captureDeltaTime=film?1f/30:1f/14;
                using var audio=film?new StoryAudio(folder):null;
                int seen=0,frame=0,action=0,prev=-1;
                bool repeated=false;
                for(;frame<2400 && MemorySession.Playing;frame++)
                {
                    yield return null;
                    if(!m || !m.View || !m.View.targetTexture)break;
                    if(film)
                    {
                        m.RehearseLook();
                        audio.Frame();
                        CaptureMemory(m,composite,Path.Combine(folder,"Ink"+frame.ToString("D4")));
                    }
                    if(m.Step!=prev){prev=m.Step;seen=0;}
                    seen++;
                    if(m.Step>=0 && seen==5)CaptureMemory(m,composite,Path.Combine(folder,$"Room{i:00}-{m.Step:00}"));
                    if(i==9 && m.Prompt=="Approach the throne" && !repeated)
                    {
                        if(seen<775)continue;
                        if(m.GetComponentInChildren<Canvas>().transform.Find("Spoken").GetComponent<UnityEngine.UI.Text>().text.Contains("Father"))
                        {
                            repeated=true;
                            Check(seen>=775 && seen<=785,"the king hears her again at one minute");
                        }
                        if(!repeated && seen<=785)continue;
                        Check(repeated,"repeat while waiting");
                        seen=0;
                    }
                    int wait=film?(m.Prompt=="Examine the ink stain"?151:46):10;
                    if(m.Waiting && seen>=wait)
                    {
                        Check(seen<wait+9,"reachable action "+m.Prompt);
                        Debug.Log($"Memory {i} action {m.Prompt}");
                        m.RehearseAction();action++;
                    }
                }
                composite.targetTexture=null;
                Object.Destroy(composite.gameObject);
                target.Release();
                Object.Destroy(target);
                Debug.Log($"Room {i} frames {frame} actions {action} beat {prev} still playing {MemorySession.Playing}");
                Check(!MemorySession.Playing && action>0 && !Hitstop.Paused && !AudioListener.pause &&
                    !Campaign.Active && !File.Exists(SaveFile),"returned without progress "+i);
                Time.captureDeltaTime=0;
                yield return null;
            }
            Button("ENTER MEMORY").onClick.Invoke();
            yield return null;
            Object.FindAnyObjectByType<MemorySession>().Skip();
            yield return null;
            Check(!MemorySession.Playing && !Hitstop.Paused && !Campaign.Active && !File.Exists(SaveFile),"leave at entry");
            Button("B A C K").onClick.Invoke();
            Check(Button("TEST MEMORIES").isActiveAndEnabled,"selector back");
        }
    }
}
#endif
