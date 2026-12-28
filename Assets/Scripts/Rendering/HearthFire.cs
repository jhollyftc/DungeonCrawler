using UnityEngine;

namespace DungeonGen
{
    // On the lit log prefab only. One warm light shared by the whole firebox.
    public sealed class HearthFire : MonoBehaviour
    {
        readonly HeldTorchFire[] tongues=new HeldTorchFire[5];
        Light glow;
        float seed;
        AudioSource crackle;
        void OnDisable()
        {
            if(!crackle)return;
            AudioOcclusion.Unregister(crackle);
            crackle.Stop();
        }

        void HearFire(float squaredDistance)
        {
            if(!crackle || !crackle.clip)return;
            if(squaredDistance<81 && !crackle.isPlaying && Time.timeScale>0)
            {
                crackle.time=Mathf.Repeat(seed*1.79f,crackle.clip.length);
                crackle.Play();
                AudioOcclusion.Register(crackle,.47f);
            }
            else if(squaredDistance>100 && crackle.isPlaying)
            {
                AudioOcclusion.Unregister(crackle);
                crackle.Stop();
            }
        }
        public Vector3 Facing {get;private set;}
        public Vector3 Bed {get;private set;}
        void Start()
        {
            var logs=transform.parent;
            var wood=logs.GetComponentInChildren<MeshRenderer>();
            glow=logs.GetComponentInChildren<Light>(true);
            var material=Resources.Load<Material>("CombatProps/WorldFire");
            if(!wood || !glow || !material){enabled=false;return;}
            var b=wood.bounds;
            Bed=b.center+Vector3.up*b.extents.y*.65f;
            var axis=b.size.x>b.size.z?Vector3.right:Vector3.forward;
            Facing=Vector3.Cross(axis,Vector3.up);
            if(Physics.Raycast(Bed+Vector3.up*.36f,Facing,1.6f,1,QueryTriggerInteraction.Ignore))Facing=-Facing;
            glow.transform.position=Bed+Vector3.up*.51f+Facing*.44f;
            glow.color=new Color(1,.45f,.17f);
            glow.range=7.2f;
            if(logs.TryGetComponent<TorchFlicker>(out var flicker))flicker.SetBaseIntensity(8.5f);
            else glow.intensity=8.5f;
            PlayerExposure.Register(glow,true);
            seed=Bed.x+Bed.z;
            var source=new GameObject("Hearth crackle");
            source.transform.SetParent(transform,false);
            source.transform.position=Bed+Facing*.3f;
            crackle=source.AddComponent<AudioSource>();
            crackle.playOnAwake=false;
            crackle.clip=Resources.Load<AudioClip>("Playtest/Hearth");
            crackle.loop=true;
            crackle.spatialBlend=1;
            crackle.dopplerLevel=0;
            crackle.pitch=.91f+.06f*Mathf.Sin(seed);
            crackle.rolloffMode=AudioRolloffMode.Linear;
            crackle.minDistance=1.2f;
            crackle.maxDistance=8.5f;
            crackle.volume=.47f;
            var pool=FindAnyObjectByType<TorchAudioPool>();
            if(pool)AudioBus.Route(crackle,pool.settings.mixerGroup);
            float wide=Mathf.Clamp(Mathf.Max(b.size.x,b.size.z),.7f,1.55f);
            for(int i=0;i<5;i++)
            {
                var flame=new GameObject("Hearth coals");
                flame.SetActive(false);
                flame.transform.position=Bed+axis*((i-2)*.181f*wide)+Facing*(i%2==0?.063f:-.049f);
                flame.transform.SetParent(transform,true);
                var fire=tongues[i]=flame.AddComponent<HeldTorchFire>();
                fire.worldFire=true;fire.fire=material;
                fire.radius=wide*.147f;
                fire.sparksPerSecond=i==2?12:4;
                fire.height=.48f;
                flame.SetActive(true);
            }
        }
        void Update()
        {
            var cam=Camera.main;
            if(!cam)return;
            float distance=(cam.transform.position-Bed).sqrMagnitude;
            HearFire(distance);
            for(int i=0;i<tongues.Length;i++)
            {
                var fire=tongues[i];
                bool show=distance<225;
                if(fire.gameObject.activeSelf!=show)fire.gameObject.SetActive(show);
                if(show)fire.height=(.71f-.117f*Mathf.Abs(i-2))*(.72f+.59f*Mathf.PerlinNoise(seed+3.7f*i,Time.time*3.2f));
            }
        }
    }
}
