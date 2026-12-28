using UnityEngine;

namespace DungeonGen
{
    internal sealed class ForgeStation : MonoBehaviour
    {
        static readonly int Firebox=Shader.PropertyToID("_Firebox");
        Material masonry;
        Light key;
        GameObject embers;
        AudioSource crackle;
        readonly HeldTorchFire[] tongues=new HeldTorchFire[5];

        // Keep the effect inside the sculpted firebox, behind the grate.
        internal void SetHearth(Transform room,Light light,Vector3 bed,Material kiln)
        {
            masonry=kiln;
            key=light;
            key.enabled=false;
            embers=new GameObject("Forge embers");
            embers.SetActive(false);
            embers.transform.SetParent(room,false);
            embers.transform.localPosition=bed;
            var fire=Resources.Load<Material>("CombatProps/WorldFire");
            for(int i=0;i<tongues.Length;i++)
            {
                var plume=new GameObject("Firebox flame");
                plume.transform.SetParent(embers.transform,false);
                var tongue=tongues[i]=plume.AddComponent<HeldTorchFire>();
                tongue.transform.localPosition=new Vector3(i%2==0?-.13f:.068f,0,(i-2)*.154f);
                tongue.worldFire=true;
                tongue.fire=fire;
                tongue.radius=i==2?.15f:.123f;
                tongue.sparksPerSecond=i==2?7:2;
            }
            crackle=embers.AddComponent<AudioSource>();
            crackle.clip=Resources.Load<AudioClip>("Playtest/Hearth");
            crackle.playOnAwake=false;
            crackle.loop=true;
            crackle.spatialBlend=1;
            crackle.dopplerLevel=0;
            crackle.volume=.38f;
            crackle.pitch=.93f;
            crackle.rolloffMode=AudioRolloffMode.Linear;
            crackle.minDistance=1.35f;
            crackle.maxDistance=8;
            var pool=FindAnyObjectByType<TorchAudioPool>();
            if(pool)AudioBus.Route(crackle,pool.settings.mixerGroup);
        }
        AudioSource strike;
        float flash;
        Transform hearth,iron,vat;
        internal ForgeSequence Sequence {get;private set;}

        internal void SetTools(Transform furnace,Transform anvil,Transform basin)
        {
            hearth=furnace;
            iron=anvil;
            vat=basin;
        }

        internal void Temper(WeaponDefinition weapon,int rank,GearPanel panel,Workmanship make)
        {
            if(!weapon || !weapon.Forgeable)return;
            var mesh=weapon.worldPrefab ? weapon.worldPrefab.GetComponentInChildren<MeshFilter>() : null;
            var hammer=GetComponent<WorkshopFitting>()?.Tool;
            var view=Camera.main;
            if(!view || !hammer || !mesh || !mesh.sharedMesh || !iron || !hearth || !vat || !embers)
            {
                Strike();
                return;
            }
            Sequence=gameObject.AddComponent<ForgeSequence>();
            foreach(var flame in tongues)flame.animateWhilePaused=true;
            Sequence.Begin(this,panel,view,hearth,embers.transform,iron,hammer,vat,weapon,mesh,rank,make);
        }

        internal void ReleaseTools()
        {
            foreach(var flame in tongues)if(flame)flame.animateWhilePaused=false;
            Sequence=null;
        }

        internal void Strike()
        {
            if(!strike)
            {
                strike=gameObject.AddComponent<AudioSource>();
                strike.playOnAwake=false;
                strike.ignoreListenerPause=true;
                AudioBus.Route(strike,null);
            }
            strike.pitch=1.23f;
            strike.PlayOneShot(Resources.Load<AudioClip>("WorldFoley/IronStop2"),.37f);
            strike.PlayOneShot(Resources.Load<AudioClip>("CombatProps/PickPin"),.28f);
            flash=1;
        }

        void LateUpdate()
        {
            flash=Mathf.Max(0,flash-Time.unscaledDeltaTime*1.9f);
            var view=Camera.main;
            bool lit=Campaign.Run is {smith:true,Bound:true} && view &&
                (view.transform.position-embers.transform.position).sqrMagnitude<18*18;
            if(embers.activeSelf!=lit)
            {
                embers.SetActive(lit);
                key.enabled=lit;
                if(lit)crackle.Play();
                else masonry.SetVector(Firebox,Vector4.zero);
            }
            if(!lit)return;
            float tick=(Sequence ? Time.unscaledTime : Time.time)*2.72f;
            float heat=Mathf.PerlinNoise(tick,.31f);
            key.intensity=7.3f+flash*5+2.6f*heat;
            var p=embers.transform.position;
            masonry.SetVector(Firebox,new Vector4(p.x,p.y+.052f,p.z,.78f+.35f*heat+flash*.31f));
            for(int i=0;i<tongues.Length;i++)
                tongues[i].height=(.52f-.081f*Mathf.Abs(2-i))*(.71f+.52f*Mathf.PerlinNoise(i*5.13f,tick));
        }
    }
}
