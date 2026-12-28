using UnityEngine;

namespace DungeonGen
{
    // The string and both prods use the same Draw morph from the restored GLB.
    // Time spent winding belongs to the wielder, so swapping slots cannot skip it.
    [DisallowMultipleComponent]
    public sealed class SiegeRig : MonoBehaviour
    {
        internal const float Reload=2.35f;
        public static readonly Vector3 BoltScale=new(1.15f,1.15f,.82f);
        SkinnedMeshRenderer bow;
        Transform bolt;
        float nock;
        float focus;
        AudioSource winding;
        AudioClip ratchet,lockClick,feedClick;
        internal bool Braced=>focus>=.999f;

        void Awake()
        {
            bow=GetComponent<SkinnedMeshRenderer>();
            bolt=transform.Find("Quarrel");
            nock=bolt.GetComponent<MeshFilter>().sharedMesh.bounds.min.z*bolt.localScale.z;
            winding=gameObject.AddComponent<AudioSource>();
            winding.playOnAwake=false;
            winding.spatialBlend=0;
            var audio=GetComponentInParent<PlayerMeleeAudio>();
            if(audio)AudioBus.Route(winding,audio.CombatGroup);
            ratchet=Resources.Load<AudioClip>("WorldFoley/LooseBolt2");
            lockClick=Resources.Load<AudioClip>("Feedback/ShieldSnap");
            feedClick=Resources.Load<AudioClip>("WorldFoley/Unlock1");
        }

        void OnDisable()=>focus=0;

        void Click(AudioClip clip,float pitch,float volume)
        {
            if(!clip)return;
            winding.pitch=pitch;
            winding.PlayOneShot(clip,volume);
        }

        internal void Release()
        {
            focus=0;
            bolt.gameObject.SetActive(false);
            bow.SetBlendShapeWeight(0,0);
            Click(lockClick,.69f,.58f);
        }

        internal void Pose(ViewmodelSway socket,float remaining,bool aim,PlayerFov fov,float step=0)
        {
            if(!bow || !socket)return;
            float dt=Time.deltaTime;
            float elapsed=Reload-remaining;
            float Phase(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,elapsed));
            bool loading=remaining>0;
            bool wasBraced=Braced;
            focus=Mathf.MoveTowards(focus,aim && !loading?1:0,dt*(aim?1.8f:4.8f));
            if(!wasBraced && Braced)Click(ratchet,1.16f,.13f);
            float sight=Mathf.SmoothStep(0,1,focus);
            if(fov && sight>0)fov.AddOffset(-11*sight,65);
            // A quick kick, a rolled-in stock, three pulls against the ratchet,
            // then the bolt settles down into the channel as the weapon rises.
            float kick=1-Phase(.03f,.34f);
            float tilt=Phase(.12f,.6f)*(1-Phase(1.81f,Reload));
            float draw=0;
            for(int i=0;i<3;i++)
            {
                float end=.78f+i*.35f;
                draw+=Phase(end-.27f,end)/3;
                if(loading && elapsed>=end && elapsed-step<end)Click(ratchet,.88f+i*.13f,.23f);
            }
            bow.SetBlendShapeWeight(0,100*draw);
            float feed=Phase(1.55f,1.98f);
            bolt.gameObject.SetActive(feed>0);
            if(loading && elapsed>=1.95f && elapsed-step<1.95f)Click(feedClick,1.04f,.39f);
            bolt.localPosition=new Vector3((feed-1)*.108f,.069f+.085f*(1-feed),
                .155f-nock-.11f*(1-feed));
            bolt.localRotation=Quaternion.Euler(0,10*(feed-1),0);
            var origin=Vector3.Lerp(new Vector3(.17f,-.205f,.31f),new Vector3(0,-.13f,.25f),sight);
            origin+=new Vector3(-.096f*tilt,.053f*tilt,.095f*tilt-.108f*kick);
            var rotation=Quaternion.Euler(-2-6*kick+3*tilt,-8*(1-sight)+13*tilt,-4*(1-sight)+25*tilt);
            var inv=Quaternion.Inverse(socket.RestRotation);
            transform.localPosition=inv*(origin-socket.RestPosition);
            transform.localRotation=inv*rotation;
            socket.SetAttackPose(Vector3.zero,Quaternion.identity,Mathf.Max(sight,.55f*tilt));
        }
    }
}
