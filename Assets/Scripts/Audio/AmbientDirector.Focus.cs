using UnityEngine;
using UnityEngine.Audio;

namespace DungeonGen
{
    // Short listener-side envelopes. Overlapping events extend a hold, never
    // multiply the number of dB removed. Keep dialogue and attacks outside it.
    public partial class AmbientDirector
    {
        static float hushEnd, warningEnd, impactEnd, dialogueEnd;
        static int nearbyCalls, alerts;
        static float alertUntil;
        static float countUntil;
        float airDb, scoreDb, baseDb;
        AudioMixer airMixer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFocus()
        {
            hushEnd=warningEnd=impactEnd=dialogueEnd=countUntil=0;
            nearbyCalls=alerts=0;
            alertUntil=0;
        }

        static bool Near(Vector3 p,float metres)
        {
            var ear=AudioCull.Listener;
            return ear && (ear.transform.position-p).sqrMagnitude<metres*metres;
        }

        internal static void Withdraw(Vector3 p,float seconds)
        {
            if (Near(p,15)) hushEnd=Mathf.Max(hushEnd,Time.time+seconds);
        }

        internal static void Dialogue(Vector3 p, float seconds)
        {
            if (seconds <= 0) dialogueEnd = 0;
            else if (Near(p, 13) && AudioOcclusion.Sample(p + Vector3.up) < .87f)
                dialogueEnd = Time.time + seconds + .3f;
        }

        internal static void Heavy(Vector3 p)
        {
            if (Near(p,8)) impactEnd=Time.time+.26f;
        }

        internal static void Telegraph(Vector3 p)
        {
            if (!Near(p,7) || AudioOcclusion.Sample(p+Vector3.up)>.85f) return;
            warningEnd=Time.time+.46f;
            if (Time.time>=countUntil) { nearbyCalls=0; countUntil=Time.time+.65f; }
            nearbyCalls++;
        }

        // Keep the first recognition call clear when a pack spots the player
        // together. Attacks use a separate budget so the tell survives the chorus.
        internal static float Recognition(Vector3 p)
        {
            if (!Near(p,12)) return .74f;
            if (Time.time>=alertUntil) { alerts=0; alertUntil=Time.time+.58f; }
            return ++alerts switch { 1=>1f, 2=>.72f, 3=>.48f, _=>.24f };
        }

        internal static float Crowd(Vector3 p)
        {
            if (Time.time>=countUntil || nearbyCalls<2) return 1;
            return Near(p,3.7f) ? .93f : nearbyCalls>=3 ? .53f : .72f;
        }

        AudioListener protectedListener;
        void Focus(float dt)
        {
            var ear=AudioCull.Listener;
            if (ear && ear!=protectedListener)
            {
                protectedListener=ear;
                if (!ear.TryGetComponent<DungeonPeakGuard>(out _))
                    ear.gameObject.AddComponent<DungeonPeakGuard>();
            }
            if (!airMixer && oneShotGroup && oneShotGroup.audioMixer.GetFloat("AmbientVolume",out baseDb))
                airMixer=oneShotGroup.audioMixer;
            float now=Time.time;
            bool hush=now<hushEnd, warn=now<warningEnd, hit=now<impactEnd;
            bool talking=now<dialogueEnd;
            float target=hush ? -17 : hit ? -5 : warn || talking ? -3 : 0;
            float music=hush ? -6 : warn ? -3.8f : hit || talking ? -2.4f : 0;
            scoreDb=Mathf.MoveTowards(scoreDb,music,dt*(music<scoreDb ? 44 : 6));
            float next=Mathf.MoveTowards(airDb,target,dt*(target<airDb ? 110 : 14));
            if (airMixer && next!=airDb) airMixer.SetFloat("AmbientVolume",baseDb+next);
            airDb=next;
        }

        void ReleaseFocus()
        {
            if (airMixer && airDb!=0) airMixer.SetFloat("AmbientVolume",baseDb);
            airMixer=null;
            airDb=scoreDb=0;
        }
    }
}
