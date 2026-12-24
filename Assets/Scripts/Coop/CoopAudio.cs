using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    public sealed partial class CoopSession
    {
        readonly Dictionary<string,AudioClip> sounds=new();
        PlayerLoadout kit;
        PotionBelt belt;
        PlayerMeleeAudio combatAudio;
        internal void Include(params AudioClip[] clips)
        {
            if(clips!=null)foreach(var clip in clips)if(clip)sounds[clip.name]=clip;
        }
        void PrepareCues()
        {
            combatAudio=local.GetComponent<PlayerMeleeAudio>();
            if(combatAudio)combatAudio.IncludeSounds(this);
            var bowAudio=local.GetComponentInChildren<PlayerBowAudio>(true);
            if(bowAudio)bowAudio.IncludeSounds(this);
            foreach(var obj in objects.Values)
                if(obj is HealingFlask flask && flask)Include(flask.drinks);
            var bottle=Resources.Load<PotionDrinkPose>("CombatProps/Drink");
            if(bottle){Include(bottle.pop);Include(bottle.throws);}
            foreach(var cue in new[]{"PickDraw","PickSlide","PickPin","PickTurn"})
                Include(Resources.Load<AudioClip>("CombatProps/"+cue));
            var step=local.GetComponentInChildren<PlayerFootsteps>(true);
            if(step){Include(step.clips);Include(step.stoneSteps);Include(step.landClip);}
            if(hands)Include(hands.throwClips);
        }
        internal static void PlayLocal(AudioSource source,AudioClip clip,float gain)
        {
            source.PlayOneShot(clip,gain);
            if(Sharing && clip)Cue(clip,gain,source.pitch,current.local.transform.position+Vector3.up);
        }
        internal static void Cue(AudioClip clip,float gain,float pitch,Vector3 where)
        {
            if(!Sharing || !clip || current.replay!=0)return;
            current.Send(Msg.Sound,w=>{w.Write(clip.name);w.Write(gain);w.Write(pitch);Write(w,where);});
        }
        void Hear(BinaryReader b)
        {
            if(!sounds.TryGetValue(b.ReadString(),out var clip) || !clip)return;
            float gain=b.ReadSingle(),pitch=b.ReadSingle();var p=Read(b);
            if(!Valid(p) || !(gain>0 && gain<=2 && pitch>.1f && pitch<3))return;
            var spatial=AudioSpatial.Default;
            spatial.minDistance=2.1f;spatial.maxDistance=21;spatial.spread=34;
            OneShotAudioPool.Play(clip,p,Mathf.Min(.87f,gain*.84f),pitch,combatAudio?combatAudio.CombatGroup:null,spatial);
        }
    }
}
