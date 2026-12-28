using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // One performance per goblin. The clip clock includes that goblin's voice
    // pitch. The other actor hears the same beat, then reacts a little later.
    internal sealed class GoblinDialogue
    {
        internal enum Beat
        {
            None, Ask, Shrug, DoubleTake, Scold, Mine, Conspire, Boast, Warn, Hush,
            Protest, Listen, Point, Excuse, Complain, Dismiss, Correct, Bargain, Dread
        }

        Beat beat;
        bool speaker;
        float start, length;
        internal float focus, turn, arm, point, accent, lift;
        internal Vector3 torso, head, wrist, fingers, palm;
        internal bool Uneasy => beat is Beat.Dread or Beat.Listen or Beat.Hush or Beat.Warn;
        internal bool Smug => beat is Beat.Dismiss or Beat.Boast or Beat.Correct or Beat.Bargain;
        internal bool Speaking => speaker;

        internal void Begin(Beat cue, bool speaking, float seconds)
        {
            beat = cue;
            speaker = speaking;
            start = Time.time;
            length = Max(.35f, seconds);
        }

        static float Ease(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a,b,t));

        internal void Sample(Transform root, Transform partner, GoblinPersonality mind, float dt)
        {
            if (!partner && focus == 0) return;
            float t = Time.time - start;
            float blend = 1 - Exp(-dt * (partner ? 17 : 24));
            focus = MoveTowards(focus, partner ? 1 : 0, dt * (partner ? 4 : 7));
            if (!partner)
            {
                // Damage, a noise, or the end of the exchange releases both arms.
                arm *= 1-blend;
                turn *= 1-blend;
                torso *= 1-blend;
                head *= 1-blend;
                lift *= 1-blend;
                if (focus == 0) { arm = turn = lift = 0; head = torso = default; }
                return;
            }

            Vector3 local = root.InverseTransformDirection(partner.position - root.position);
            float bearing = Clamp(Atan2(local.x, local.z) * Rad2Deg, -95, 95);
            turn = Lerp(turn, .38f * bearing, 1 - Exp(-dt * 8));
            float side = Clamp(bearing / 32, -1, 1);
            float delay = speaker ? 0 : Min(.32f, .26f * length);
            float u = Clamp01((t-delay) / Max(.3f, length-delay));
            float peak = beat switch {
                Beat.Hush or Beat.Warn or Beat.DoubleTake => .24f,
                Beat.Bargain or Beat.Mine or Beat.Point or Beat.Protest => .63f,
                _ => .43f
            };
            float hit = Ease(peak-.22f,peak,u) * (1-Ease(peak,peak+.26f,u));
            float pose = Ease(0,Min(.34f,length*.36f),t-delay) *
                         (1-Ease(length-.18f,length+.19f,t));
            float strength = mind.Timid ? .85f : mind.Reckless ? 1.1f : 1;
            accent = pose * (.5f+.5f*hit);
            Vector3 body, look;
            float reach = 0, index = 0, raise = 0;
            if (speaker)
            {
                // Targets are offsets from the left shoulder, in the direction
                // the chest is turning. +Y follows the fingers, +Z faces the palm.
                float sweep = Ease(.23f,.76f,u);
                float nod = 9*hit;
                body = new Vector3(5+5*hit, 0, -4);
                look = new Vector3(nod-3, 0, 4);
                wrist = new Vector3(-.10f, -.125f+.067f*hit, .34f);
                fingers = new Vector3(.21f,.25f+.46f*hit,1);
                palm = new Vector3(.55f,1,-.23f);
                reach = 1;
                switch (beat)
                {
                    case Beat.Ask:
                        look = new Vector3(-7+nod*.55f,0,12);
                        body.x = 7+5*sweep;
                        wrist.z += .057f*sweep;
                        break;
                    case Beat.Complain:
                    case Beat.Shrug:
                        body = new Vector3(-8-5*hit,0,7);
                        look = new Vector3(-7+nod,0,-12);
                        wrist = new Vector3(-.235f-.07f*hit,-.036f+.048f*hit,.24f);
                        fingers = new Vector3(-.46f,.32f,1);
                        raise = .93f;
                        break;
                    case Beat.Scold:
                    case Beat.Point:
                    case Beat.Correct:
                        body = new Vector3(9+5*hit,7,-5);
                        look = new Vector3(nod-2,-5*side,-6);
                        wrist = new Vector3(-.08f+.065f*hit,-.015f-.063f*sweep,.34f+.068f*hit);
                        fingers = new Vector3(.08f,beat==Beat.Point ? -.24f : .29f-.3f*sweep,1);
                        palm = new Vector3(1,-.45f,0);
                        index = 1;
                        break;
                    case Beat.Mine:
                    case Beat.Boast:
                        body = new Vector3(-9+5*hit, -7, 5);
                        look = new Vector3(-11+nod,0,-5);
                        wrist = new Vector3(-.085f+.085f*hit,-.11f,.245f);
                        fingers = new Vector3(1,.22f,-.26f);
                        palm = Vector3.back;
                        raise = .64f;
                        break;
                    case Beat.Hush:
                    case Beat.Warn:
                    case Beat.Protest:
                        body.x = beat==Beat.Protest ? -9 : 8;
                        look = new Vector3(nod*.7f,9*Sin(u*PI*3),-6);
                        wrist = new Vector3(-.10f,-.048f+.055f*hit,.33f+.066f*hit);
                        fingers = new Vector3(-.08f,1,.11f);
                        palm = new Vector3(.32f,0,1);
                        break;
                    case Beat.Conspire:
                    case Beat.Dread:
                        body = new Vector3(14+3*hit,3,-7);
                        look = new Vector3(-5+nod*.45f,0,8);
                        wrist = new Vector3(-.14f,-.084f+.061f*hit,.336f);
                        fingers = new Vector3(.25f,.94f,.18f);
                        palm = Vector3.right;
                        reach = beat==Beat.Dread ? .46f : .9f;
                        break;
                    case Beat.Dismiss:
                    case Beat.Bargain:
                        body = new Vector3(4-8*sweep,7-16*sweep,5);
                        look = new Vector3(-5+nod, -10*Sin(u*PI*3),-5);
                        wrist = new Vector3(.01f-.32f*sweep,.035f*hit-.07f,.31f-.12f*sweep);
                        fingers = new Vector3(.3f-.8f*sweep,.65f,1);
                        palm = new Vector3(.27f,-.16f,1);
                        break;
                    case Beat.Excuse:
                    case Beat.DoubleTake:
                    case Beat.Listen:
                        look = new Vector3(-10+nod,side*(beat==Beat.Listen ? -12 : 4),-14);
                        body = new Vector3(beat==Beat.DoubleTake ? -12 : 8,-6*side,7);
                        reach = beat==Beat.Listen ? .15f : .61f;
                        break;
                }
                // Let the wrist settle after the stress, even on held vowels.
                wrist.y -= .038f*Ease(peak+.1f,1,u);
                wrist.z += .016f*Sin(PI*u);
            }
            else
            {
                // Answer with a cocked head, recoil, or a late nod. Never mirror
                // the speaker's hand beats, particularly in short exchanges.
                bool doubt = beat is Beat.Scold or Beat.Point or Beat.Mine or Beat.Boast;
                float dip = Ease(.42f,.66f,u)*(1-Ease(.66f,.94f,u));
                look = new Vector3(doubt ? -9*hit : 12*dip-3,0,
                    (Uneasy ? 13 : doubt ? -12 : 7)*side);
                body = new Vector3(doubt ? -8*hit : Uneasy ? 11 : 5+3*dip,0,side*4);
            }

            torso = Vector3.Lerp(torso,body*(pose*strength),blend);
            head = Vector3.Lerp(head,look*pose,blend);
            arm = Lerp(arm,Min(1,pose*reach*strength),blend);
            point = Lerp(point,index,blend);
            lift = Lerp(lift,pose*raise,blend);
        }
    }
}
