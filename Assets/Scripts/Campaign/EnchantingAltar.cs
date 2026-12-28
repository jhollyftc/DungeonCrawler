using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        void BuildEnchantingAltar()
        {
            const float x=9.27f,z=65.4f,size=.82f;
            var altar=Put("Altar_P",x,.04f,z,-90);
            altar.transform.localScale*=size;
            var target=Target("Enchanting altar",new Vector3(x,.04f+.81f*size,z),new Vector3(1.54f,1.7f,2.92f),CampaignAction.Kind.Fixture);
            target.transform.localScale=Vector3.one*size;
            // Include the hovering focus in the interaction volume.
            var hit=target.GetComponent<BoxCollider>();
            hit.center=Vector3.up*.20f;
            hit.size+=Vector3.up*.40f;
            target.part=RepairPart.Altar;
            Lamp(new Vector3(x-.85f*size,.04f+2.11f*size,z),new Color(.52f,.66f,1),2.25f,4);
            if(Application.isPlaying)target.gameObject.AddComponent<EnchantingAltar>();
            Furnish("Workshops/Enchanting altar",altar.transform);
        }
    }

    internal sealed class AltarStone:MonoBehaviour
    {
        Material surface;
        internal Material Tint(GameObject model,Color tint)
        {
            surface=new Material(Resources.Load<Shader>("Undercroft/Focus"));
            surface.SetColor("_Tint",tint);
            foreach(var mesh in model.GetComponentsInChildren<MeshRenderer>())mesh.sharedMaterial=surface;
            return surface;
        }
        void OnDestroy(){if(surface)Destroy(surface);}
    }

    internal sealed class EnchantingAltar:MonoBehaviour
    {
        internal static readonly Color Violet=new(.49f,.42f,1);
        internal Vector3 Anchor=>transform.TransformPoint(Vector3.up*.98f);
        Transform focus;
        ParticleSystem sparks;
        Light radiance;
        float next;
        void Start()
        {
            if(RepairPart.Altar.Installed() && !focus)LightAltar();
        }

        internal void Reveal()
        {
            LightAltar();
            WorldCue.Latch.Play(Anchor,.34f,.82f);
            var chime=gameObject.AddComponent<AudioSource>();
            chime.spatialBlend=1;chime.maxDistance=7;
            var pool=FindAnyObjectByType<TorchAudioPool>();
            if(pool)AudioBus.Route(chime,pool.settings.mixerGroup);
            chime.PlayOneShot(Resources.Load<AudioClip>("Feedback/Spells/WinterbellCharge"),.46f);
        }

        void LightAltar()
        {
            focus=Instantiate(Resources.Load<GameObject>("Trade/Opal"),transform,false).transform;
            focus.localScale*=1.68f;
            focus.localPosition=Vector3.up*.98f;
            foreach(var c in focus.GetComponentsInChildren<Collider>())c.enabled=false;
            focus.gameObject.AddComponent<AltarStone>().Tint(focus.gameObject,Violet);
            radiance=focus.gameObject.AddComponent<Light>();
            radiance.range=2.7f;radiance.color=Violet;
            sparks=BindingShrine.Sparks(focus,1.2f);
        }

        internal void Present(bool visible)
        {
            if(focus)focus.gameObject.SetActive(visible);
        }

        void Update()
        {
            if(!focus || !focus.gameObject.activeInHierarchy)return;
            float t=Time.time;
            focus.localPosition=Vector3.up*(.98f+.044f*Mathf.Sin(1.8f*t));
            focus.localRotation=Quaternion.Euler(15,36*t,18);
            radiance.intensity=2.9f+.8f*Mathf.Sin(2.8f*t);
            if(t<next)return;
            next=t+.046f;
            var radial=new Vector3(Mathf.Cos(8*t),0,Mathf.Sin(8*t));
            sparks.Emit(new ParticleSystem.EmitParams{position=Anchor+radial*.26f-Vector3.up*.13f,
                velocity=Vector3.up*.34f-radial*.18f,startColor=new Color(.62f,.69f,1),startSize=.065f},1);
        }
    }
}
