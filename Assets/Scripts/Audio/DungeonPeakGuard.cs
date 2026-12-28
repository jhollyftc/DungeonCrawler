using UnityEngine;

namespace DungeonGen
{
    // Post-mix safety for coincident transients (a pack landing in unison).
    // No lookahead latency, locks, allocations or Unity calls on the audio thread.
    [RequireComponent(typeof(AudioListener)), DisallowMultipleComponent]
    public sealed class DungeonPeakGuard : MonoBehaviour
    {
        const float Knee=.63f, Span=.20f;
        float gain=1, recovery;

        void Awake()
        {
            recovery=1-Mathf.Exp(-1f/(AudioSettings.outputSampleRate*.026f));
        }

        void OnAudioFilterRead(float[] data,int channels)
        {
            for(int i=0;i<data.Length;i+=channels)
            {
                float peak=0;
                for(int j=0;j<channels;j++)
                {
                    float x=System.Math.Abs(data[i+j]);
                    if(x>peak) peak=x;
                }
                if(peak<=Knee && gain==1) continue;

                // The curve meets unity gain with a continuous slope at the knee.
                float over=peak-Knee;
                float target=over>0 ? (Knee+Span*over/(Span+over))/peak : 1;
                gain=target<gain ? target : gain+recovery*(target-gain);
                if(gain>.99995f) gain=1;
                for(int j=0;j<channels;j++) data[i+j]*=gain;
            }
        }
    }
}
