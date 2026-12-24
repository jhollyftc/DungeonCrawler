using UnityEngine;

namespace DungeonGen
{
    // A single living vein. Keep the rock in place once its charge is spent.
    public sealed class GrottoBloom : MonoBehaviour,IInteractable
    {
        public string Prompt => "Draw mana from violet azurite";
        MeshRenderer surface;
        Light glow;
        SphereCollider focus;
        bool spent;
        void Awake()
        {
            surface=GetComponent<MeshRenderer>();
            var b=GetComponent<MeshFilter>().sharedMesh.bounds;
            gameObject.layer=LayerMask.NameToLayer("Props");
            focus=gameObject.AddComponent<SphereCollider>();
            focus.center=b.center;
            focus.radius=b.extents.magnitude*.54f;
            focus.isTrigger=true;
            var color=new MaterialPropertyBlock();
            color.SetColor("_BaseColor",new Color(1.6f,.42f,1));
            color.SetColor("_EmissionColor",new Color(9,.36f,4.6f));
            surface.SetPropertyBlock(color);
            glow=new GameObject("Amethyst glow").AddComponent<Light>();
            glow.transform.SetParent(transform,false);
            glow.transform.localPosition=b.center+Vector3.up*b.extents.y;
            glow.color=new Color(.82f,.21f,1);
            glow.range=3.6f;
        }

        void Update()
        {
            glow.enabled=surface.enabled;
            glow.intensity=2.7f+.72f*Mathf.Sin(Time.time*2.3f);
        }

        public void Interact(Transform interactor)
        {
            if(spent || !interactor)return;
            var mana=interactor.GetComponentInParent<PlayerMana>();
            if(!mana)return;
            if(mana.Current>=PlayerMana.Capacity){PlayerMessage.Show("Mana is full");return;}
            CoopSession.Taken(this);
            float amount=mana.Refill();
            PlayerMessage.Show($"Violet azurite   +{amount:0.#} MP");
            Deplete();
        }

        internal void Deplete()
        {
            spent=true;
            OneShotAudioPool.Play(Resources.Load<AudioClip>("Feedback/Frost"),glow.transform.position,
                .32f,1.35f,null,AudioSpatial.Default);
            surface.SetPropertyBlock(null);
            focus.enabled=false;
            glow.enabled=false;
            enabled=false;
        }
    }
}

