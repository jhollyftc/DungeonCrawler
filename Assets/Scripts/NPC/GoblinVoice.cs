using System.Collections;
using UnityEngine;

namespace DungeonGen
{
    // Values are the matching numbered clips under Resources/Playtest/Goblin.
    internal enum GoblinLine : byte
    {
        FoundYou = 0, SmellBlood = 1, LostAreWe = 2, GoldIsMine = 3,
        HoldStill = 4, GutYou = 5, GetBack = 6, CutThemOff = 7, RoundTheBack = 8,
        TooSlow = 9, MissedMe = 10, WhereDidYouGo = 11, HearYou = 12,
        StayBack = 13, DownYouGo = 14, LeaveMeBe = 15, NoMore = 16, SmellYou = 17, TryAgain = 18,
        GetUp = 19, GoneCold = 20, NotYou = 21, OneOfOurs = 22, OverHere = 23, Murder = 24
    }

    // All performances use the same spatial source that drives NpcFace.
    // A single pitch for each creature keeps its breath, words and efforts together.
    internal sealed class GoblinVoice
    {
        internal enum Cue { Conversation, Effort, Discovery, Words, Hurt, Stagger, Flight, Death }

        // +4 dB for goblin vocals. The source also carries body impacts.
        const float VocalGain = 1.585f;

        readonly NpcCombatAudio owner;
        readonly Health health;
        readonly GoblinBodyLanguage body;
        readonly System.Random random;
        readonly float pitch;
        static float nextWords;
        static GoblinLine? lastWords;
        float nextPhrase;
        double busyUntil;
        Cue current;
        bool fled;
        float listeningUntil;

        internal GoblinVoice(NpcCombatAudio owner, Health health, GoblinBodyLanguage body)
        {
            this.owner = owner;
            this.health = health;
            this.body = body;
            random = new System.Random(owner.GetEntityId().GetHashCode());
            pitch = 1.145f + .03f * (float)random.NextDouble();
            owner.Source.dopplerLevel = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetWords()
        {
            nextWords = 0;
            lastWords = null;
        }

        bool Available(Cue cue)
        {
            if (!owner.Source || !owner.isActiveAndEnabled) return false;
            if (cue == Cue.Death) return true;
            if (health.IsDead || health.Current <= 0 || (fled && cue < Cue.Hurt)) return false;
            if (cue == Cue.Effort && Time.time < listeningUntil) return false;
            if (cue == Cue.Discovery && current <= Cue.Discovery) return true;
            if (current == Cue.Discovery && cue >= Cue.Words) return true;
            if (current == Cue.Conversation && cue >= Cue.Words) return true;
            if (AudioSettings.dspTime >= busyUntil && !owner.Source.isPlaying) return true;
            return cue >= Cue.Hurt && cue > current;
        }

        internal bool Play(AudioClip clip, float gain, Cue cue, bool warning = false)
        {
            if (!clip || !Available(cue)) return false;
            if (cue == Cue.Effort && !owner.ReserveCall(clip)) return false;
            var source = owner.Source;
            source.Stop();
            source.priority = warning && !AudioCull.TooFar(owner.transform, 5)
                ? AudioPriority.NearbyWarning : AudioPriority.NpcVoice;
            source.pitch = pitch;
            current = cue;
            busyUntil = AudioSettings.dspTime + clip.length / pitch;
            AudioOcclusion.PlayOneShot(source, clip, gain * VocalGain * AmbientDirector.Crowd(owner.transform.position));
            return true;
        }

        internal bool CanConverse => Time.time >= nextWords && Time.time >= nextPhrase &&
            Available(Cue.Conversation);

        // Leave the combat call budget untouched. Breaking stealth can always
        // cut off a conversation, including during the gap before a reply.
        internal void Listen(float seconds) => listeningUntil = Time.time + seconds;

        internal float Converse(AudioClip clip)
        {
            // Keep both sides of a conversation audible across a room. Retain
            // the source's distance falloff beyond the normal listening range.
            var ear = AudioCull.Listener;
            float distance = ear ? Vector3.Distance(ear.transform.position, owner.transform.position) : 0;
            float gain = Mathf.Lerp(1.16f, 3.6f, Mathf.InverseLerp(1.8f, 7.5f, distance));
            if (!Play(clip, gain, Cue.Conversation)) return 0;
            float seconds = clip.length / pitch;
            AmbientDirector.Dialogue(owner.transform.position, seconds);
            return seconds;
        }

        internal void Quiet()
        {
            listeningUntil = 0;
            if (current != Cue.Conversation) return;
            if (owner.Source) owner.Source.Stop();
            AmbientDirector.Dialogue(owner.transform.position, 0);
            busyUntil = 0;
        }

        internal bool Wary => body.Personality?.Timid == true || health.Health01 <= .3f;

        internal bool Attack()
        {
            if (Wary) return Say(GoblinLine.GetBack);
            return Either(GoblinLine.HoldStill, GoblinLine.GutYou);
        }

        internal bool Taunt()
        {
            if (Wary) return Say(GoblinLine.GetBack);
            return Either(GoblinLine.LostAreWe, GoblinLine.GoldIsMine);
        }

        internal bool Either(GoblinLine a, GoblinLine b)
        {
            if (lastWords == a) return Say(b);
            if (lastWords == b) return Say(a);
            return Say(random.Next(2) == 0 ? a : b);
        }

        internal void Retreat()
        {
            if (fled || !owner.isActiveAndEnabled) return;
            fled = true;
            if (current < Cue.Hurt) owner.Source.Stop();
            owner.StartCoroutine(AfterDrop());
        }

        IEnumerator AfterDrop()
        {
            // The immediate reaction and the dropped weapon need a beat of their own.
            yield return new WaitForSeconds(.52f);
            if (!Available(Cue.Flight)) yield break;
            var line = random.Next(3) switch
            {
                0 => GoblinLine.StayBack,
                1 => GoblinLine.LeaveMeBe,
                _ => GoblinLine.NoMore
            };
            if (line == lastWords)
                line = line == GoblinLine.StayBack ? GoblinLine.NoMore : GoblinLine.StayBack;
            Say(line);
        }

        static bool Flight(GoblinLine line) =>
            line == GoblinLine.StayBack || line == GoblinLine.LeaveMeBe || line == GoblinLine.NoMore;

        static AudioClip Clip(GoblinLine line) => Resources.Load<AudioClip>("Playtest/Goblin/" + ((int)line).ToString("00"));

        internal bool Say(GoblinLine line)
        {
            bool panic = Flight(line);
            if (CoopSession.Guest || (fled && !panic)) return false;
            var cue = panic ? Cue.Flight : Cue.Words;
            if (panic) fled = true;
            if (!Available(cue)) return false;
            if (!panic && (Time.time < nextWords || Time.time < nextPhrase ||
                (line == lastWords && Time.time < nextWords + 6))) return false;

            bool nearby = !AudioCull.TooFar(owner.transform, panic ? 18 : 10);
            if (!nearby && !CoopSession.GoblinInEarshot(owner.transform.position)) return false;
            var clip = Clip(line);
            if (!clip || (nearby && !panic && !owner.ReserveCall(clip))) return false;
            if (nearby) Play(clip, Gain(line), cue);
            CoopSession.GoblinCall(health, line);
            lastWords = line;
            nextWords = Time.time + random.Next(5, 9);
            nextPhrase = Time.time + random.Next(9, 15);
            return true;
        }

        static float Gain(GoblinLine line) => line switch
        {
            GoblinLine.WhereDidYouGo or GoblinLine.SmellYou or GoblinLine.HearYou => .93f,
            GoblinLine.HoldStill or GoblinLine.GutYou or GoblinLine.GetBack => 1.27f,
            GoblinLine.StayBack or GoblinLine.LeaveMeBe or GoblinLine.NoMore => 1.2f,
            _ => 1.08f
        };

        internal float Discover(bool alarm)
        {
            var line = (GoblinLine)((alarm ? (int)GoblinLine.OneOfOurs : (int)GoblinLine.GetUp) + random.Next(3));
            CoopSession.GoblinCall(health, line);
            return DiscoveryLine(line);
        }

        float DiscoveryLine(GoblinLine line)
        {
            bool alarm = line >= GoblinLine.OneOfOurs;
            var clip = Clip(line);
            float seconds = clip ? clip.length / pitch : 1.5f;
            if (alarm) body.CallOver();
            else body.CheckBody(seconds);
            if (clip && !AudioCull.TooFar(owner.transform, alarm ? 18 : 9))
                Play(clip, alarm ? 1.62f : .91f, Cue.Discovery, alarm);
            if (alarm) nextWords = Mathf.Max(nextWords, Time.time + seconds);
            return seconds;
        }

        internal void CancelDiscovery()
        {
            body.StopChecking();
            if (current != Cue.Discovery) return;
            if (owner.Source) owner.Source.Stop();
            busyUntil = 0;
        }

        internal void HearPeer(GoblinLine line)
        {
            if (line > GoblinLine.Murder || fled) return;
            if (line >= GoblinLine.GetUp) { DiscoveryLine(line); return; }
            fled = Flight(line);
            if (AudioCull.TooFar(owner.transform, fled ? 18 : 10)) return;
            Play(Clip(line), Gain(line), fled ? Cue.Flight : Cue.Words);
        }
    }
}

