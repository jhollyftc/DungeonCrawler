using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Independent of the renderer's distance budget. A culled lamp is still burning.
    public sealed class WallEmber : MonoBehaviour
    {
        static readonly List<WallEmber> sconces=new();
        // Rebuild the shortlist only after moving beyond its padding or
        // regenerating the sconces. Turning in place still updates aim every frame.
        static readonly List<WallEmber> nearby=new();
        static Vector3 center;
        static bool dirty=true;
        static int cover;
        Light lamp;
        Behaviour flame, flicker;
        internal bool Out {get;private set;}
        internal Vector3 Wick => flame.transform.position;

        internal void Bind(Light lightSource,Behaviour fire,Behaviour pulse)
        {
            if(cover==0)cover=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            lamp=lightSource;
            flame=fire;
            flicker=pulse;
            sconces.Add(this);
            dirty=true;
        }
        void OnDestroy()
        {
            sconces.Remove(this);
            nearby.Remove(this);
            dirty=true;
        }

        internal static WallEmber Find(Vector3 point)
        {
            foreach(var s in sconces)
                if(s && s.flame && (s.Wick-point).sqrMagnitude<.01f)return s;
            return null;
        }

        internal bool Reachable(Vector3 eye)
        {
            Vector3 delta=Wick-eye;
            return delta.sqrMagnitude<2.65f*2.65f && !Physics.Raycast(eye,delta,delta.magnitude-.24f,
                cover,QueryTriggerInteraction.Ignore);
        }

        internal static WallEmber Target(Transform eye,bool fire)
        {
            WallEmber best=null;
            Vector3 pos=eye.position;
            if(dirty || (center-pos).sqrMagnitude>2.25f)
            {
                dirty=false;
                center=pos;
                nearby.Clear();
                foreach(var s in sconces)
                    if(s && s.flame && (s.Wick-pos).sqrMagnitude<18)nearby.Add(s);
            }
            float aim=.962f;
            foreach(var s in nearby)
            {
                if(!s || !s.flame || !s.isActiveAndEnabled || (s.Out && !fire))continue;
                Vector3 delta=s.Wick-eye.position;
                if(delta.sqrMagnitude>7.03f)continue;
                float dot=Vector3.Dot(eye.forward,delta.normalized);
                if(dot>aim && s.Reachable(eye.position)){best=s;aim=dot;}
            }
            return best;
        }

        internal static event System.Action<Vector3> Snuffed;
        internal void SetOut(bool extinguish,bool silent=false)
        {
            if(Out==extinguish)return;
            Out=extinguish;
            lamp.enabled=flame.enabled=!Out;
            if(flicker)flicker.enabled=!Out;
            if(silent)return;
            if(Out)Snuffed?.Invoke(Wick);
            OneShotAudioPool.Play(Resources.Load<AudioClip>(Out?"Playtest/Snuff":"DungeonAtmosphere/Flare"),Wick,
                Out?.64f:.33f,Out?1:1.16f,null,AudioSpatial.Default);
            if(!CoopSession.Guest)NoiseBus.Emit(Wick,Out?.24f:.42f,transform,Faction.Player,NoiseKind.World);
        }
    }
}
