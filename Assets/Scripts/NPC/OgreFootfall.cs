using UnityEngine;

namespace DungeonGen
{
    [DisallowMultipleComponent]
    public sealed class OgreFootfall : MonoBehaviour
    {
        public AudioSource source;
        public AudioClip[] steps;
        public ParticleSystem dust;
        [Range(0,1)] public float volume=.79f;
        [Range(0,.3f)] public float cameraImpulse=.105f;
        [Min(0)] public float vibrationRadius=6;
        public event System.Action<int,Vector3,float> Landed;
        internal static event System.Action<Vector3,float,float> GroundStrike;
        CameraKick kick;
        AudioListener listener;
        int strike;

        void Awake()
        {
            if(source)source.priority=AudioPriority.NpcFootstep;
        }

        internal void Land(Vector3 point,Quaternion facing,float strength,int side,float spread=0,bool playStep=true,bool debris=true)
        {
            if (!isActiveAndEnabled) return;
            point+=facing*Vector3.forward*(.13f*transform.lossyScale.y);
            int index=strike++;
            Landed?.Invoke(side,point,strength);
            if (playStep && source && steps!=null && steps.Length>0 && !AudioCull.TooFar(point,source.maxDistance))
            {
                var clip=steps[index%steps.Length];
                if (clip) AudioOcclusion.PlayOneShot(source,clip,volume*strength,point);
            }
            if (cameraImpulse>0 && vibrationRadius>0 && !AudioCull.TooFar(point,vibrationRadius))
            {
                if (!listener || listener!=AudioCull.Listener)
                {
                    listener=AudioCull.Listener;
                    if(listener)kick=listener.transform.root.GetComponentInChildren<CameraKick>();
                }
                if(kick && kick.isActiveAndEnabled)
                {
                    float dist=Vector3.Distance(kick.transform.position,point);
                    float amount=strength*Mathf.SmoothStep(1,0,dist/vibrationRadius)*cameraImpulse;
                    kick.Kick(new Vector3(amount,0,(side==0?-.26f:.26f)*amount),Vector3.down*(amount*.033f));
                }
            }
            if (!debris) return;
            if (GroundStrike!=null)
            {
                GroundStrike(point,strength,spread);
                return;
            }
            if (!dust || AudioCull.TooFar(point,16)) return;
            if (!dust.isPlaying) dust.Play();
            int count=Mathf.RoundToInt(5+6*strength)*(spread>0?2:1);
            Vector3 offset=facing*Vector3.right*spread;
            for(int i=0;i<count;i++)
            {
                float angle=i*2.4f+index;
                Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var p=new ParticleSystem.EmitParams{
                    position=point+(i%2==0?offset:-offset)+radial*.12f+Vector3.up*.046f,
                    velocity=radial*(.39f+.19f*(i%3))*strength+Vector3.up*(.13f+.07f*(i%4)),
                    startColor=new Color(.61f,.49f,.35f,.26f*strength),
                    startSize=.12f+.04f*(i%4),startLifetime=.29f+.061f*(i%4)
                };
                dust.Emit(p,1);
            }
        }
    }
}
