using UnityEngine;
using UnityEngine.Audio;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // Two streaming sources overlap briefly during transitions.
    internal sealed class DungeonScore
    {
        enum Cue { Stone, Deep, Vault, Pursuit, Fight, Horde, Crypt, Giant, Refuge, Discovery, Sanctuary, Rest }
        static readonly string[] Titles = {
            "Salt in the Mortar", "Sealed in the Deep", "The Profaned Vault",
            "Something Keeps Pace", "A Pulse Under Stone",
            "A Pulse Under Stone - Horde", "The Crypt Draws Breath",
            "The Weight of Giants", "The Last Lamplighter", "A Crown of Dust", "Chapel of the Unnamed"
        };
        // Relative trims for the masters, with extra headroom for combat sounds.
        static readonly float[] Trim={.59f,.72f,.65f,.83f,.86f,.81f,.93f,.85f,.93f,.68f,.53f};
        readonly AudioClip[] clips=new AudioClip[Titles.Length];
        readonly float[] cursor=new float[Titles.Length];
        readonly float[] eligible=new float[Titles.Length];
        readonly float[] retryAt=new float[Titles.Length];
        readonly NpcBrain[] seen=new NpcBrain[12];
        AudioSource source, tail;
        float tailVolume, duration, started;
        bool waiting;
        Health listener;
        CampaignPlayer campaign;
        DungeonGenerator floor;
        System.Random random;
        Cue current=Cue.Rest, tailCue=Cue.Rest, location=Cue.Rest;
        Cue exploration=Cue.Deep;
        float next, entered, ending, gain, dangerUntil, alertedAt, heavyUntil, hitUntil;
        int count;
        float clarity=1;
        bool paused;

        public void Bind(Transform parent,AudioMixerGroup group)
        {
            var go=new GameObject("Buried Kingdom");
            go.transform.SetParent(parent,false);
            source=NewVoice(go,group);
            tail=NewVoice(go,group);
            for(int i=0;i<clips.Length;i++)
                clips[i]=Resources.Load<AudioClip>("BuriedKingdom/"+Titles[i]);
        }

        static AudioSource NewVoice(GameObject go,AudioMixerGroup group)
        {
            var source=go.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.ignoreListenerVolume=true;
            source.loop=false;
            source.volume=0;
            source.priority=48;
            source.spatialBlend=0;
            source.bypassReverbZones=true;
            if(group){
                var music=group.audioMixer.FindMatchingGroups("Music");
                if(music.Length>0)AudioBus.Route(source,music[0]);
            }
            return source;
        }

        public void Stop()
        {
            if(listener)listener.OnDamaged-=Hit;
            listener=null;
            floor=null;
            if(source)source.Stop();
            if(tail)tail.Stop();
            current=tailCue=location=Cue.Rest;
            exploration=Cue.Deep;
            gain=count=0;
            clarity=1;
            paused=waiting=false;
            dangerUntil=heavyUntil=hitUntil=0;
        }

        internal bool UnderThreat => Time.time<hitUntil || Time.time<dangerUntil || (listener && listener.IsDead);
        public void BeginScan()=>count=0;
        public void Observe(NpcBrain brain,Transform player)
        {
            if(count==seen.Length || !brain.TryGetComponent<NpcPerception>(out var sense)
                || sense.CurrentTarget!=player)return;
            for(int i=0;i<count;i++)if(seen[i]==brain)return;
            seen[count++]=brain;
            if(brain.TryGetComponent<OgreEncounter>(out _))heavyUntil=Time.time+5;
        }

        void Hit(DamageInfo hit)
        {
            if(hit.type!=DamageType.Melee && hit.type!=DamageType.Projectile)return;
            float now=Time.time;
            hitUntil=now+3.5f;
        }

        static Cue Place(AudioSpace space)
        {
            // Cells get their character from the local ambience.
            if(space.Kind==SpaceKind.Prison)return Cue.Rest;
            return space.Room?.Type switch {
                RoomType.Shrine or RoomType.Reliquary => Cue.Vault,
                RoomType.Merchant => Cue.Refuge,
                RoomType.Library or RoomType.Study or RoomType.Treasury or RoomType.ThroneRoom or RoomType.Exit => Cue.Discovery,
                _ => Cue.Rest
            };
        }

        float Range(float low,float high)=>Lerp(low,high,(float)random.NextDouble());
        static bool Dangerous(Cue cue)=>cue is Cue.Pursuit or Cue.Fight or Cue.Giant or Cue.Horde or Cue.Crypt;
        static Cue CombatCue(Cue room,int attackers,bool ogre)
        {
            if(room==Cue.Vault)return Cue.Crypt;
            if(ogre)return Cue.Giant;
            return attackers>=3?Cue.Horde:Cue.Fight;
        }
        static bool Exploring(Cue cue)=>cue is Cue.Stone or Cue.Deep;

        void SwapVoices()
        {
            (source,tail)=(tail,source);
            (current,tailCue)=(tailCue,current);
        }

        // Rest has no clip or cursor. A short passage can end while the other
        // voice is still fading, just as another threat interrupts the fade.
        void Remember(float advance)
        {
            if(current!=Cue.Rest && source.isPlaying)
                cursor[(int)current]=source.time+advance;
        }

        // Keep the current voice intact while the other stream seeks.
        void Play(Cue cue,float now,float volume)
        {
            int i=(int)cue;
            var clip=clips[i];
            if(!clip || clip.loadState==AudioDataLoadState.Failed){
                retryAt[i]=now+15;
                return;
            }
            bool danger=Dangerous(cue);
            // A new threat can interrupt a room fade. Keep the louder voice
            // and, if combat just resumed, reverse the fade without seeking.
            if(tail.isPlaying && tailCue==cue){
                Remember(1.25f);
                SwapVoices();
                tailVolume=tail.volume;
                gain=2f/PI*Asin(Clamp01(source.volume/Max(.0001f,volume*Trim[i]*clarity)));
                started=now;
                duration=1.25f;
                ending=cue==Cue.Sanctuary?float.PositiveInfinity:now+clip.length-source.time-.3f;
                return;
            }
            if(tailCue!=Cue.Rest && tail.isPlaying && tail.volume>source.volume){
                Remember(0);
                SwapVoices();
            }
            duration=danger?1.25f:!source.isPlaying?2.6f:Dangerous(current)?3.1f:3.8f;
            Remember(duration);
            tail.Stop();
            SwapVoices();
            tailVolume=tail.volume;
            float start=cursor[i];
            if(start>clip.length-18)start=0;
            // Bring the first rhythmic accent under the opening exchange.
            if(cue==Cue.Fight)start=Max(start,5.8f);
            if(cue==Cue.Horde)start=Max(start,6f);
            if(cue==Cue.Crypt)start=Max(start,4.8f);
            if(cue==Cue.Pursuit)start=Max(start,5.4f);
            source.loop=cue==Cue.Sanctuary;
            source.clip=clip;
            source.volume=gain=0;
            source.time=start;
            source.Play();
            current=cue;
            if(Exploring(cue))exploration=cue;
            waiting=true;
            started=now;
            ending=cue==Cue.Sanctuary?float.PositiveInfinity:now+Min(danger?clip.length:Range(58,86),clip.length-start-.3f);
            if(!danger)eligible[i]=now+Range(70,100);
        }

        public void Tick(DungeonGenerator level,Transform player,AudioSpace space,float volume,bool hush)
        {
            float now=Time.time;
            if(floor!=level || !listener || listener.transform!=player){
                Stop();
                random=new System.Random(level.DecorSalt(73261));
                floor=level;
                listener=player.GetComponent<Health>();
                campaign=player.GetComponent<CampaignPlayer>();
                if(!listener)return;
                listener.OnDamaged+=Hit;
                next=now+Range(3,6);
                System.Array.Clear(eligible,0,eligible.Length);
                System.Array.Clear(retryAt,0,retryAt.Length);
            }
            if(Time.timeScale<=0){
                if(!paused){source.Pause();tail.Pause();paused=true;}
                return;
            }
            if(paused){source.UnPause();tail.UnPause();paused=false;}
            float dt=Time.deltaTime;
            bool close=count>0 || now<hitUntil;
            if(close){
                if(now>=dangerUntil)alertedAt=now;
                // A hit already has a grace period. Only sight extends it.
                dangerUntil=Max(dangerUntil,hitUntil);
                if(count>0)dangerUntil=Max(dangerUntil,now+2.5f);
            }
            var here=Place(space);
            if(here!=location){
                location=here;
                entered=now;
            }

            bool sanctuary=campaign && campaign.InSanctuary;
            bool fighting=Dangerous(current);
            bool battle=!sanctuary && now<dangerUntil && (fighting || (close &&
                (count>=2 || now<heavyUntil || now<hitUntil || now-alertedAt>=.85f)));
            // Attenuate both sides of any active crossfade at the ward.
            bool muted=listener.IsDead || volume<=0;
            float target=muted?0:sanctuary?1:battle?(listener.Health01<.26f?.82f:1):
                ShadeLight.Active?.25f:hush?.64f:listener.Health01<.26f?.62f:
                space.Kind==SpaceKind.Crawlway?.68f:1;
            clarity=MoveTowards(clarity,target,dt*(target<clarity?1.4f:.85f));

            // Never discard a bed on a missed perception scan or a room boundary.
            Cue wanted=Cue.Rest;
            if(!muted && sanctuary){
                if(current!=Cue.Sanctuary && now>=retryAt[(int)Cue.Sanctuary])wanted=Cue.Sanctuary;
            }else if(!muted && battle){
                // Pick once per encounter so a single kill won't change the music.
                if(!fighting || now>=ending-1.5f)
                    wanted=CombatCue(here,count,now<heavyUntil);
                if(wanted==current)wanted=current==Cue.Fight?Cue.Pursuit:Cue.Fight;
            }else if(!muted){
                bool special=here!=Cue.Rest && now-entered>2;
                if(fighting || current==Cue.Sanctuary)wanted=special?here:exploration;
                else if(special && here!=current && now>=eligible[(int)here])
                    wanted=here;
                else if(current==Cue.Rest && space.Valid && space.Kind!=SpaceKind.Prison && now>=next)
                    wanted=special?here:exploration;
                else if(current!=Cue.Rest && !Exploring(current) && here!=current && now-entered>4)
                    wanted=exploration;
            }
            if(wanted!=Cue.Rest && !waiting && (!tail.isPlaying || (battle && !fighting) || sanctuary || current==Cue.Sanctuary)){
                if(now<retryAt[(int)wanted])
                    wanted=battle?(wanted==Cue.Fight?Cue.Pursuit:Cue.Fight):
                        wanted==Cue.Stone?Cue.Deep:Cue.Stone;
                if(wanted!=current && now>=retryAt[(int)wanted])Play(wanted,now,volume);
            }

            if(current==Cue.Rest)return;
            if(waiting){
                if(!source.isPlaying && now-started<2)return;
                waiting=false;
            }
            if(!source.isPlaying){
                retryAt[(int)current]=now+15;
                if(tailCue!=Cue.Rest && tail.isPlaying){
                    SwapVoices();
                    gain=1;
                    ending=now+Min(20,source.clip.length-source.time);
                }else{
                    current=Cue.Rest;
                    next=now+1;
                    return;
                }
            }
            gain=Min(1,gain+dt/duration);
            if(tail.isPlaying){
                tail.volume=Min(volume,tailVolume)*Cos(gain*PI*.5f);
                if(gain>=1)tail.Stop();
            }
            float envelope=Sin(gain*PI*.5f);
            if(!Dangerous(current) && !battle){
                envelope*=SmoothStep(0,1,Clamp01((ending-now)/4));
                if(now>=ending){
                    // Rotate after a complete passage, resume after interruptions.
                    if(Exploring(current))exploration=current==Cue.Deep?Cue.Stone:Cue.Deep;
                    Remember(0);
                    source.Stop();
                    tail.Stop();
                    current=Cue.Rest;
                    next=now+Range(5,11);
                    return;
                }
            }
            source.volume=volume*Trim[(int)current]*envelope*clarity;
        }
    }
}
