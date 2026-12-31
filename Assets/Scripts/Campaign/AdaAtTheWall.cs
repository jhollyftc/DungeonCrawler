using UnityEngine;
using Part=DungeonGen.AnsweringKnock.Part;

namespace DungeonGen
{
    // A single performance, independent of progression and encounter placement.
    // The caller owns the sight gate, replay policy and story checkpoint.
    internal sealed class AdaAtTheWall : MonoBehaviour
    {
        MossEcho echo;
        AudioSource voice,reflection,wood;
        AudioClip search,game,count,ten,again,listen;
        int taps,spoken;
        float began;
        bool memoryClock;
        Part emotion=Part.Beckon;
        internal bool Finished { get; private set; }
        internal bool LastLineHeard { get; private set; }
        internal bool Ready=>search && game && count && ten && again && listen;
        internal bool InView(Camera camera)=>echo.InView(camera);
        internal bool Revealed=>echo.Revealed;
        internal bool Speaking=>voice.isPlaying;
        internal void Wait(Vector3 eye,bool present,bool looking)=>
            echo.Render(eye,present,Part.Beckon,0,voice,looking);

        internal void Interrupt()
        {
            voice.Stop();
            reflection.Stop();
            wood.Stop();
            taps=spoken=0;
            emotion=Part.Beckon;
            Finished=LastLineHeard=false;
        }

        // Reveal only the numbers already spoken. Nine must hang in the
        // silence by itself, even with the sound turned off.
        internal string Caption(float seconds)
        {
            float t=seconds-began;
            return spoken switch
            {
                0 when taps>0=>taps==1?"Knock":"Knock   ·   Knock",
                1=>"Ada   ·   Tom?",
                2=>"Ada   ·   You can’t pretend you’re asleep.\nI know when you’re pretending.",
                3=>t switch
                {
                    <.94f=>"Ada   ·   One…", <1.62f=>"Ada   ·   One… two…",
                    <2.49f=>"Ada   ·   One… two… three…", <3.36f=>"Ada   ·   Four…",
                    <4.5f=>"Ada   ·   Four… five…", <5.81f=>"Ada   ·   Four… five… six…",
                    <7.1f=>"Ada   ·   Seven…", <8.08f=>"Ada   ·   Seven… eight…",
                    _=>"Ada   ·   Nine…"
                },
                4 when t<1.9f=>"Ada   ·   Ten.",
                5=>"Ada   ·   It’s all right. I’ll start again.",
                _=>null
            };
        }

        internal void Prepare(Vector3 at,Vector3 mark,Vector3 forward,bool memory=false)
        {
            memoryClock=memory;
            var ambient=FindAnyObjectByType<AmbientDirector>();
            echo=gameObject.AddComponent<MossEcho>();
            echo.Prepare(ambient?ambient.oneShotGroup:null,true);
            echo.Show(at,mark,mark,forward,4,false);
            AudioSource Sound(string label,Vector3 point)
            {
                var s=new GameObject(label).AddComponent<AudioSource>();
                s.transform.SetParent(transform,false);
                s.transform.position=point;
                s.playOnAwake=false;
                s.dopplerLevel=0;
                s.spatialBlend=.77f;
                s.minDistance=3;
                s.maxDistance=14;
                s.priority=AudioPriority.PlayerAction;
                AudioBus.Route(s,null);
                return s;
            }
            voice=Sound("Ada’s voice",at+Vector3.up*1.13f);
            // Only the direct voice drives Ada's jaw and the timing of the count.
            reflection=Sound("Ada’s reflection",voice.transform.position);
            var room=reflection.gameObject.AddComponent<AudioReverbFilter>();
            room.reverbPreset=AudioReverbPreset.User;
            room.dryLevel=-10000;
            room.room=-1550;
            room.roomHF=-850;
            room.decayTime=1.25f;
            room.decayHFRatio=.64f;
            room.reflectionsLevel=-1100;
            room.reflectionsDelay=.023f;
            room.reverbLevel=0;
            room.reverbDelay=.035f;
            room.diffusion=95;
            room.density=93;
            wood=Sound("Through the wall",mark);
            AudioClip Line(string name)=>Resources.Load<AudioClip>("Moss/AdaVoice/"+name);
            search=Line("Search");game=Line("Game");count=Line("Count");
            ten=Line("Ten");again=Line("Again");listen=Line("Listen");
            // The memory camera moves independently of the paused player's
            // listener. Include the spirit's arrival, drift and departure.
            if(memory)
                foreach(var source in GetComponentsInChildren<AudioSource>(true))
                {
                    source.ignoreListenerPause=true;
                    source.spatialBlend=0;
                }
        }

        void Speak(AudioClip line)
        {
            voice.clip=line;
            voice.Play();
            reflection.PlayOneShot(line);
        }

        internal void Call()
        {
            if(spoken!=0 || voice.isPlaying)return;
            Speak(listen);
        }

        internal void Perform(Vector3 eye,float seconds,float rehearsalDelta=0)
        {
            if(Finished)return;
            echo.rehearsalDelta=rehearsalDelta;
            if(taps<2 && seconds>=1.35f+taps*.65f)
            {
                wood.PlayOneShot(MossStory.Tap(taps),taps==0?.75f:.65f);
                echo.Knock(false,taps++);
            }
            // Keep the silence after nine separate from the recorded count.
            float rest=spoken switch {1=>.97f,2=>.63f,3=>1.48f,4=>1.91f,_=>1.44f};
            // Review may advance faster than the audio device. Base the cue
            // and the journal checkpoint on the same clock as the captions.
            if((memoryClock || !voice.isPlaying) && seconds>=(spoken==0?2.85f:began+voice.clip.length+rest))
            {
                void Say(Part part,AudioClip line)
                {
                    emotion=part;
                    began=seconds;
                    Speak(line);
                    spoken++;
                }
                switch(spoken)
                {
                    case 0:Say(Part.Intro,search);break;
                    case 1:Say(Part.Call,game);break;
                    case 2:Say(Part.Counting,count);break;
                    case 3:Say(Part.Wait,ten);break;
                    case 4:Say(Part.Thanks,again);break;
                    case 5:emotion=Part.Rest;began=seconds;spoken++;break;
                }
            }
            LastLineHeard=spoken>5 || (spoken==5 && (memoryClock?seconds>=began+again.length:!voice.isPlaying));
            float age=spoken==0?0:Mathf.Clamp01((seconds-began)/voice.clip.length);
            echo.Render(eye,emotion!=Part.Rest,emotion,age,voice,seconds>=.35f);
            Finished=emotion==Part.Rest && seconds-began>=2.75f;
        }
    }
}
