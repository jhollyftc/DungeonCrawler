using UnityEngine;

namespace DungeonGen
{
    // Shared by the colony. Limit incidental movement across nearby creatures,
    // but always let an incoming attack play. Keep audio RNG out of navigation.
    internal sealed class CritterCue
    {
        static readonly System.Random choices=new();
        readonly string path;
        readonly float spacing;
        AudioClip[] clips;
        int previous=-1;
        float lastTime=-100;

        internal CritterCue(string name,float spacing=0)
        {
            path="CreatureFoley/"+name;
            this.spacing=spacing;
        }

        internal void Play(Vector3 point,float volume,float pitch=1)
        {
            float elapsed=Time.time-lastTime;
            if(elapsed>=0 && elapsed<spacing)return;
            clips??=Resources.LoadAll<AudioClip>(path);
            if(clips.Length==0)return;
            int i=choices.Next(clips.Length);
            if(i==previous)i=(i+1)%clips.Length;
            previous=i;
            lastTime=Time.time;
            OneShotAudioPool.Play(clips[i],point,volume,pitch*(.955f+.09f*(float)choices.NextDouble()),null,AudioSpatial.Default);
        }
    }
}
