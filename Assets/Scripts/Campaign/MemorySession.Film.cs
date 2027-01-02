using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        VideoPlayer film;
        RawImage screen;
        Image curtain;
        RenderTexture frames;
        bool filmOver,filmFailed;
        float loadTime;
        string fallback;
        readonly List<(double from,double until,string words)> subtitles=new();

        void Film(string title,string summary)
        {
            // Hold this beat on the decoder's clock even when the dungeon is paused.
            Scene(.01f,null,()=>{
                fallback=summary;
                filmOver=filmFailed=false;
                subtitles.Clear();
                foreach(var cue in Resources.Load<TextAsset>("Memories/"+title).text.Replace("\r","").Trim().Split("\n\n"))
                {
                    var row=cue.Split('\n');
                    if(row.Length<3)continue;
                    var times=row[1].Replace(',','.').Split(" --> ");
                    if(times.Length==2 && TimeSpan.TryParse(times[0],System.Globalization.CultureInfo.InvariantCulture,out var a) &&
                       TimeSpan.TryParse(times[1],System.Globalization.CultureInfo.InvariantCulture,out var b))
                        subtitles.Add((a.TotalSeconds,b.TotalSeconds,string.Join("\n",row,2,row.Length-2)));
                }
                curtain=new GameObject("Letterbox",typeof(RectTransform)).AddComponent<Image>();
                curtain.transform.SetParent(transform,false);
                curtain.transform.SetSiblingIndex(caption.transform.GetSiblingIndex());
                curtain.rectTransform.anchorMin=Vector2.zero;
                curtain.rectTransform.anchorMax=Vector2.one;
                curtain.rectTransform.offsetMin=curtain.rectTransform.offsetMax=Vector2.zero;
                curtain.color=Color.black;
                screen=new GameObject("Painted memory",typeof(RectTransform)).AddComponent<RawImage>();
                screen.transform.SetParent(transform,false);
                screen.transform.SetSiblingIndex(caption.transform.GetSiblingIndex());
                screen.rectTransform.anchorMin=Vector2.zero;
                screen.rectTransform.anchorMax=Vector2.one;
                screen.rectTransform.offsetMin=screen.rectTransform.offsetMax=Vector2.zero;
                screen.color=Color.black;
                screen.raycastTarget=false;
                frames=new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32);
                frames.Create();
                screen.texture=frames;
                screen.gameObject.AddComponent<AspectRatioFitter>().aspectMode=AspectRatioFitter.AspectMode.FitInParent;
                screen.GetComponent<AspectRatioFitter>().aspectRatio=16f/9;
                film=gameObject.AddComponent<VideoPlayer>();
                film.playOnAwake=false;
                film.source=VideoSource.Url;
                film.url=System.IO.Path.Combine(Application.streamingAssetsPath,title+".mp4");
                film.timeUpdateMode=VideoTimeUpdateMode.UnscaledGameTime;
                film.renderMode=VideoRenderMode.RenderTexture;
                film.targetTexture=frames;
                film.aspectRatio=VideoAspectRatio.FitInside;
                film.audioOutputMode=VideoAudioOutputMode.AudioSource;
                film.controlledAudioTrackCount=1;
                film.EnableAudioTrack(0,true);
                film.SetTargetAudioSource(0,voice);
                voice.Stop();voice.clip=null;voice.volume=1;voice.panStereo=0;
                film.errorReceived+=(v,error)=>{Debug.LogWarning("Memory film: "+error);filmFailed=true;};
                film.loopPointReached+=v=>filmOver=true;
                loadTime=Time.realtimeSinceStartup;
                bed.volume=0;
                film.Play();
            });
        }
        bool Screening()
        {
            if(!film)return false;
            float elapsed=Time.realtimeSinceStartup-loadTime;
            if(filmOver || Input.GetKeyDown(KeyCode.Space))
            {
                Debug.Log("Memory film ended "+film.url+" frame "+film.frame);
                bool skipped=!filmOver;
                StopFilm();
                if(skipped && chapter!=9){
                    caption.text=fallback;
                    age=0;
                    beats[index].length=5.5f;
                }else Advance();
                return true;
            }
            help.text="Space   Skip film     ·     Esc   Leave memory";
            if(filmFailed || elapsed>10 && !film.isPrepared || elapsed>Math.Max(120,film.length+25))
            {
                StopFilm();
                caption.text=fallback;
                beats[index].length=7;
                return true;
            }
            if(film.isPrepared && film.frame>=0)
            {
                screen.color=Color.white;
                double t=film.time;
                caption.text="";
                foreach(var line in subtitles)
                    if(t>=line.from && t<line.until){caption.text=line.words;break;}
            }
            return true;
        }
        void StopFilm()
        {
            if(!film)return;
            film.Stop();film.targetTexture=null;
            Destroy(film);film=null;
            Destroy(screen.gameObject);Destroy(curtain.gameObject);
            frames.Release();Destroy(frames);
            bed.volume=.036f;
        }
    }
}
