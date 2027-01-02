using UnityEngine;

namespace DungeonGen
{
    // A single living vein. Keep the rock in place once its charge is spent.
    public sealed class GrottoBloom : MonoBehaviour,IInteractable
    {
        internal bool silver;
        internal void Silver()
        {
            silver=true;
            if(surface)TintSilver();
        }
        void TintSilver()
        {
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_BaseColor",new Color(.75f,.84f,.89f));
            tint.SetColor("_EmissionColor",new Color(1.6f,1.85f,2));
            surface.SetPropertyBlock(tint);
            glow.color=new Color(.72f,.87f,1);
            glow.range=1.65f;
        }
        public string Prompt => silver?"Scrape silver dust":FieldMaterials.Outside ? "Gather frost crystal and draw mana" : "Draw mana from violet azurite";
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
            PlayerExposure.Register(glow);
            if(silver)TintSilver();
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
            var bag=interactor.GetComponentInParent<CampaignInventory>();
            if(silver)
            {
                var parts=new[]{new Portion(Ingredient.Dust)};
                var input=interactor.GetComponentInParent<PlayerInteractor>();
                if(bag?bag.Gather(parts):input && input.GatherTestGlowcaps(parts))Deplete();
                return;
            }
            bool harvest=bag && FieldMaterials.Outside;
            if(!harvest && mana.Current>=PlayerMana.Capacity){PlayerMessage.Show("Mana is full");return;}
            CoopSession.Taken(this);
            float amount=mana.Refill();
            string gain=amount>0?$"Violet azurite   +{amount:0.#} MP":"Violet azurite";
            if(!harvest || !bag.Gather(new[]{new Portion(Ingredient.Frost)},gain+"   ·   "))
                PlayerMessage.Show(gain);
            Deplete();
        }

        internal bool Spent=>spent;
        internal void Deplete(bool silent=false)
        {
            spent=true;
            if(!silent)OneShotAudioPool.Play(Resources.Load<AudioClip>("Feedback/Frost"),glow.transform.position,
                .32f,1.35f,null,AudioSpatial.Default);
            surface.SetPropertyBlock(null);
            focus.enabled=false;
            glow.enabled=false;
            enabled=false;
        }
    }
}

