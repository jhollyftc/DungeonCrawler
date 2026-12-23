using UnityEngine;

namespace DungeonGen
{
    // One hostile manifestation at a time. The same envelope drives live lights
    // and instanced candle vertices, without mutating a torch's authored base.
    internal static class ShadeLight
    {
        static readonly int Field=Shader.PropertyToID("_HollowShadeLight");
        static ShadowAmbush owner;
        static Vector3 center;
        static float strength, started;
        internal static bool Active => strength>0;

        internal static void Tick(ShadowAmbush sender,ShadowSpirit shade)
        {
            if(shade && !shade.Dispersing){
                if(!Active){
                    started=Time.time;
                    center=shade.transform.position+Vector3.up*1.25f;
                }
                owner=sender;
                // Ease after the shade, so the room remains dim as it approaches.
                center=Vector3.Lerp(center,shade.transform.position+Vector3.up*1.25f,1-Mathf.Exp(-Time.deltaTime*1.65f));
                float t=Time.time-started;
                float catchLight=Mathf.Exp(-Mathf.Pow((t-.4f)*10,2));
                strength=Mathf.SmoothStep(0,1,(t+.015f)/.64f)*(1-.52f*catchLight);
            }else{
                if(sender!=owner || !Active)return;
                strength=Mathf.MoveTowards(strength,0,Time.deltaTime/.78f);
            }
            Shader.SetGlobalVector(Field,new Vector4(center.x,center.y,center.z,strength));
        }

        internal static void Clear(ShadowAmbush sender)
        {
            if(sender!=owner)return;
            strength=0;
            owner=null;
            Shader.SetGlobalVector(Field,Vector4.zero);
        }

        internal static float Loss(Vector3 point)
        {
            if(!Active)return 0;
            var d=point-center;
            d.y*=2.6f;
            float distance=d.sqrMagnitude;
            if(distance>=64)return 0;
            float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,64,distance));
            float phase=point.x*1.37f+point.z*.85f;
            float wave=Mathf.Sin(Time.time*19+phase)*Mathf.Sin(Time.time*8.3f-phase*.3f);
            return strength*weight*(.69f+.23f*wave);
        }
    }
}
