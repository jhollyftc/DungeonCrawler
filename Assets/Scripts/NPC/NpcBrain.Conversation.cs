using UnityEngine;
using Beat = DungeonGen.GoblinDialogue.Beat;

namespace DungeonGen
{
    public partial class NpcBrain
    {
        // Each topic is a sequence of separate, positional lines (A, B, A, B).
        // Leave a little extra space before the more uneasy replies.
        enum Setting { Either, Guard, Patrol }
        readonly struct Topic
        {
            public readonly string name;
            public readonly Beat[] beats;
            public readonly Setting setting;
            public readonly float pause;

            public Topic(string name, Beat a, Beat b, Beat c = default, Beat d = default,
                Setting setting = Setting.Either, float pause = .21f)
            {
                this.name = name;
                beats = d != default ? new[]{a,b,c,d} : c != default ? new[]{a,b,c} : new[]{a,b};
                this.setting = setting;
                this.pause = pause;
            }
        }

        // The order doubles as the co-op topic ID. Each beat belongs to one
        // recording, including its listener's reaction.
        static readonly Topic[] topics =
        {
            new("Watch", Beat.Ask, Beat.Shrug, Beat.DoubleTake, setting: Setting.Guard),
            new("Key", Beat.Scold, Beat.Mine, setting: Setting.Guard),
            new("Gold", Beat.Conspire, Beat.Boast, Beat.Ask, Beat.Warn, Setting.Guard),
            new("Scratching", Beat.Hush, Beat.Protest, Beat.Listen, setting: Setting.Guard, pause: .39f),
            new("Lead", Beat.Point, Beat.Excuse, Beat.Scold, setting: Setting.Patrol),
            new("Stretch", Beat.Complain, Beat.Dismiss, setting: Setting.Patrol),
            new("Stone", Beat.Point, Beat.Correct, setting: Setting.Patrol),
            new("Blade", Beat.Warn, Beat.Listen, Beat.Dread, setting: Setting.Patrol, pause: .30f),
            new("Purse", Beat.Bargain, Beat.Ask, Beat.Dismiss),
            new("Whispers", Beat.Dread, Beat.Hush, pause: .38f),
            new("Knife", Beat.Conspire, Beat.Dismiss, Beat.Mine),
            new("Rat", Beat.Scold, Beat.Shrug, Beat.Protest),
            new("Depths", Beat.Ask, Beat.Excuse, Beat.DoubleTake, Beat.Dread, pause: .36f),
            new("Shrine", Beat.Warn, Beat.DoubleTake, Beat.Dread, pause: .42f),
            new("Smell", Beat.Listen, Beat.Scold),
            new("Humming", Beat.Listen, Beat.Point),
            new("Boots", Beat.Mine, Beat.Complain),
            new("Lockpick", Beat.Conspire, Beat.Hush)
        };

        static readonly int[] lastTold = new int[topics.Length];
        static readonly System.Random talkRandom = new();
        static int storyNumber;
        static float nextConversation;
        float talkAgain, lookUntil, turnAt, resumeWatch;
        Transform lookAtMate;
        NpcCombatAudio talkAudio;
        NpcHeadTrack talkHead;
        CreatureEyes talkEyes;
        Transform mateEye;
        internal Transform ConversationEye => TalkingTo ? mateEye : null;
        Conversation conversation;
        int part;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetConversation()
        {
            storyNumber = 0;
            nextConversation = 0;
            System.Array.Clear(lastTold, 0, lastTold.Length);
        }

        internal Transform TalkingTo => Time.time < lookUntil && !senses.SeesTarget && !senses.HasLastKnown
            ? lookAtMate : null;

        bool Relaxed => OnDuty && goblin && !IsAlerted && !IsInvestigating &&
            !senses.SeesTarget && !senses.HasLastKnown && senses.Awareness01 < .12f &&
            Time.time >= senses.GuardedUntil && Time.time >= listenUntil && respondAt == 0 &&
            !body.IsPlowed && Time.time >= pushedUntil && (!melee || !melee.IsSwinging) &&
            (!goblin.UsesCombat || !goblin.Combat.Active) && talkAudio && talkAudio.isActiveAndEnabled;
        bool FreeToTalk => conversation == null && !discovery && Time.time >= talkAgain && Relaxed &&
            talkAudio.Goblin?.CanConverse == true;
        Vector3 TalkPoint => transform.position + Vector3.up * senses.eyeHeight;

        bool WithinCallingDistance(NpcBrain mate, float range)
        {
            var delta = transform.position - mate.transform.position;
            return Mathf.Abs(delta.y) < 1.3f && delta.sqrMagnitude < range * range &&
                AudioOcclusion.Manager.TraceFrom(TalkPoint, mate.TalkPoint, out _, out _, .12f) == 0;
        }

        // Find listeners separately from the goblins' perception. A player
        // around a corner may hear them without giving away their position.
        static bool AudiblePair(Transform ear, Vector3 a, Vector3 b)
        {
            if (!ear || (ear.position - a).sqrMagnitude > 169 || (ear.position - b).sqrMagnitude > 169) return false;
            var acoustics = AudioOcclusion.Manager;
            return acoustics.TraceFrom(ear.position, a, out _, out _, .12f) < .87f &&
                   acoustics.TraceFrom(ear.position, b, out _, out _, .12f) < .87f;
        }

        void TryConversation()
        {
            // Piggyback on the staggered patrol check, never scan every frame.
            if (Time.time < nextConversation || !FreeToTalk ||
                (AudioCull.TooFar(transform, 13) && !CoopSession.GoblinInEarshot(transform.position))) return;
            NpcBrain partner = null;
            float closest = 6.4f;
            var ear = AudioCull.Listener;
            foreach (var other in NpcPerception.All)
            {
                if (!SamePatrol(other, out var mate) || !mate.FreeToTalk ||
                    !WithinCallingDistance(mate, closest)) continue;
                if (!AudiblePair(ear ? ear.transform : null, TalkPoint, mate.TalkPoint) &&
                    !AudiblePair(CoopSession.OtherEye, TalkPoint, mate.TalkPoint)) continue;
                closest = Vector3.Distance(transform.position, mate.transform.position);
                partner = mate;
            }
            if (!partner) return;

            // Keep the same two voices on repeat meetings, even if the other
            // goblin's patrol tick happened to run first this time.
            StartExchange(partner);
        }

        internal bool TalkAtPost(NpcBrain partner)
        {
            if(!partner || !FreeToTalk || !partner.FreeToTalk || !WithinCallingDistance(partner,6.4f))return false;
            StartExchange(partner);
            // These two off-duty gaolers can start another exchange after a
            // short lull. The usual awareness and interruption checks still apply.
            talkAgain=partner.talkAgain=Time.time+talkRandom.Next(12,18);
            return true;
        }

        void StartExchange(NpcBrain partner)
        {
            var first = part > partner.part ? partner : this;
            var second = first == this ? partner : this;
            int topic = PickTopic(first, second);
            var chat = new Conversation(first, second, topic);
            first.conversation = second.conversation = chat;
            first.part = -1;
            second.part = 1;
            first.talkAgain = second.talkAgain = Time.time + talkRandom.Next(51, 86);
            nextConversation = Time.time + talkRandom.Next(17, 28);
            lastTold[topic] = ++storyNumber;
            chat.Tick();
        }

        static int PickTopic(NpcBrain a, NpcBrain b)
        {
            bool walking = a.post?.Role == DungeonPopulation.Duty.Patrol ||
                           b.post?.Role == DungeonPopulation.Duty.Patrol;
            bool guarding = a.post?.Role == DungeonPopulation.Duty.Guard ||
                            b.post?.Role == DungeonPopulation.Duty.Guard;
            int best = int.MaxValue, pick = 0, tied = 0;
            for (int i = 0; i < topics.Length; i++)
            {
                if ((topics[i].setting == Setting.Guard && !guarding) ||
                    (topics[i].setting == Setting.Patrol && !walking)) continue;
                // Prefer unheard conversations. Once exhausted, rotate out
                // the oldest eligible one, even after changing floors.
                if (lastTold[i] > best) continue;
                if (lastTold[i] < best) { best = lastTold[i]; tied = 0; }
                if (talkRandom.Next(++tied) == 0) pick = i;
            }
            return pick;
        }

        sealed class Conversation
        {
            internal readonly NpcBrain first;
            readonly NpcBrain second;
            readonly int topic;
            int turn;
            float nextTurn, checkPath;

            internal Conversation(NpcBrain a, NpcBrain b, int topic)
            {
                first = a;
                second = b;
                this.topic = topic;
            }

            internal bool WalkingTogether()
            {
                if (first.state != State.WanderWalk || second.state != State.WanderWalk) return false;
                var a = first.transform;
                var b = second.transform;
                var to = b.position - a.position;
                return to.sqrMagnitude > 1.6f && Vector3.Dot(a.forward, b.forward) > .6f &&
                    Vector3.Angle(a.forward, to) < 99 && Vector3.Angle(b.forward, -to) < 99;
            }

            internal void Tick()
            {
                if (!first || !second || !first.Relaxed || !second.Relaxed)
                {
                    End();
                    return;
                }
                if (Time.time >= checkPath)
                {
                    checkPath = Time.time + .32f;
                    if (!first.WithinCallingDistance(second, 7.5f)) { End(); return; }
                }
                if (Time.time < nextTurn) return;
                if (turn == topics[topic].beats.Length) { End(); return; }
                var speaker = turn % 2 == 0 ? first : second;
                var listener = speaker == first ? second : first;
                float duration = speaker.TalkTurn(listener, topic, turn);
                if (duration <= 0) { End(); return; }
                CoopSession.Talk(speaker.health, listener.health, topic, turn);
                nextTurn = Time.time + duration + topics[topic].pause + .14f * (float)talkRandom.NextDouble();
                turn++;
            }

            internal void End()
            {
                if (first) first.EndTalk();
                if (second) second.EndTalk();
                if (first && second && first.health && second.health) CoopSession.Talk(first.health, second.health, -1, 0);
            }
        }

        internal float TalkTurn(NpcBrain mate, int topic, int turn)
        {
            if (!goblin || !mate || !mate.goblin || topic < 0 || topic >= topics.Length ||
                turn < 0 || turn >= topics[topic].beats.Length ||
                !talkAudio || !mate.talkAudio || !talkAudio.isActiveAndEnabled || !mate.talkAudio.isActiveAndEnabled)
                return 0;
            var clip = Resources.Load<AudioClip>("GoblinTalk/" + topics[topic].name + "ABCD"[turn]);
            float seconds = talkAudio.Goblin.Converse(clip);
            if (seconds <= 0) return 0;
            talkAudio.Goblin.Listen(seconds + .85f);
            mate.talkAudio.Goblin.Listen(seconds + .85f);
            var line = topics[topic];
            Attend(mate, line, turn, seconds, true);
            mate.Attend(this, line, turn, seconds, false);
            return seconds;
        }

        void Attend(NpcBrain mate, Topic line, int turn, float seconds, bool speaking)
        {
            // Leave time for the reply and tolerate a delayed packet on a guest.
            if (!TalkingTo) turnAt = Time.time + (speaking ? .09f : .19f);
            lookAtMate = mate.talkHead && mate.talkHead.headBone ? mate.talkHead.headBone : mate.transform;
            mateEye = mate.talkEyes && mate.talkEyes.left ? mate.talkEyes.left : lookAtMate;
            lookUntil = Time.time + seconds + line.pause + .32f;
            goblin.Dialogue.Begin(line.beats[turn], speaking, seconds);
        }

        bool FaceCompanion()
        {
            if (conversation == null || !TalkingTo) return false;
            // Two patrols walking abreast can talk on the move. If one stops,
            // or they would have to look backwards, pause at this waypoint.
            if (state == State.WanderWalk)
            {
                if (conversation.WalkingTogether()) return false;
                Enter(State.WanderIdle);
                timer = .22f;
            }
            if (Time.time < turnAt) return true;
            // Eyes lead, then the feet shuffle into a three-quarter stance.
            // Leave some of the turn for the ribcage and neck.
            Vector3 to = lookAtMate.position - transform.position;
            to.y = 0;
            float remaining = Vector3.Angle(transform.forward, to) - 32;
            if (remaining > .5f)
                body.FaceTowards(lookAtMate.position, Mathf.Min(148f, remaining * 8f));
            return true;
        }

        internal void BreakConversation() => conversation?.End();

        internal void EndTalk()
        {
            if (conversation != null) resumeWatch = Time.time + .85f;
            conversation = null;
            lookAtMate = null;
            mateEye = null;
            lookUntil = 0;
            if (talkAudio) talkAudio.Goblin?.Quiet();
        }
    }
}
