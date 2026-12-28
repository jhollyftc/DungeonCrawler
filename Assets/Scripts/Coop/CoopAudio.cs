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
            foreach(var cue in new[]{"Flare","FinalFall","PitPlunge"})
                Include(Resources.Load<AudioClip>("DungeonAtmosphere/"+cue));
            var step=local.GetComponentInChildren<PlayerFootsteps>(true);
            if(step){Include(step.clips);Include(step.stoneSteps);Include(step.landClip);}
            if(hands)Include(hands.throwClips);
            Include(Resources.Load<AudioClip>("Playtest/CastOff"));
            Include(Resources.LoadAll<AudioClip>("Playtest/Throw"));
            Include(Resources.LoadAll<AudioClip>("Playtest/Wood"));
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
        // Route words to the actor's own jaw, including a retreat after a weapon drop.
        internal static bool GoblinInEarshot(Vector3 p) =>
            Sharing && current.host && OtherEye && (OtherEye.position - p).sqrMagnitude <= 18 * 18;

        internal static void GoblinCall(Health life, GoblinLine line)
        {
            if (!GoblinInEarshot(life.transform.position)) return;
            current.Send(Msg.GoblinLine, w =>
            {
                w.Write(current.Register(life));
                w.Write((byte)line);
            });
        }

        // Only the host picks the pair and the next turn. Do not run a second
        // dialogue timer on the client when the actors are moving between rooms.
        internal static void Talk(Health speaker, Health listener, int topic, int turn)
        {
            if (!Sharing || !current.host) return;
            current.Send(Msg.GoblinTalk, w =>
            {
                w.Write(current.Register(speaker));
                w.Write(current.Register(listener));
                w.Write((sbyte)topic);
                w.Write((byte)turn);
            });
        }

        void HearTalk(BinaryReader b)
        {
            if (!actors.TryGetValue(b.ReadInt32(), out var first) ||
                !actors.TryGetValue(b.ReadInt32(), out var second) || !first.life || !second.life ||
                !first.life.TryGetComponent<NpcBrain>(out var a) ||
                !second.life.TryGetComponent<NpcBrain>(out var other)) return;
            int topic = b.ReadSByte(), turn = b.ReadByte();
            if (topic == -1) { a.EndTalk(); other.EndTalk(); return; }
            if (first.life.IsDead || second.life.IsDead || AudioCull.TooFar(a.transform, 18)) return;
            a.TalkTurn(other, topic, turn);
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
