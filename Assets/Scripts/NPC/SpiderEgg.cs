using UnityEngine;

namespace DungeonGen
{
    public sealed class SpiderEgg : MonoBehaviour
    {
        internal Vector3Int Cell { get; private set; }
        Collider shell;
        internal static void Attach(GameObject go,Vector3Int cell,bool stir)
        {
            var egg=go.AddComponent<SpiderEgg>();
            egg.Cell=cell;
            egg.shell=go.GetComponent<Collider>();
            if(!egg.shell){
                var sphere=go.AddComponent<SphereCollider>();
                var b=go.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(0).bounds;
                sphere.center=b.center;
                sphere.radius=b.extents.z*.94f;
                egg.shell=sphere;
            }
            egg.shell.isTrigger=false;
            go.layer=LayerMask.NameToLayer("Destructible");
            go.SetActive(false);
            var hp=go.AddComponent<Health>();
            hp.max=1;
            hp.debugDamage=false;
            hp.OnDied+=egg.Burst;
            if(stir)SpiderEggMotion.Attach(go);
            go.SetActive(true);
        }
        void Burst(DamageInfo hit)
        {
            var p=shell.bounds.center;
            var fx=FindAnyObjectByType<DungeonEffects>();
            if(fx)fx.EggSplash(p,shell.bounds.extents.y,hit.direction);
            OneShotAudioPool.Play(Resources.Load<AudioClip>("StoneSpider/Rupture"),p,.48f,
                .98f+.055f*Mathf.Sin(p.x+p.z),null,AudioSpatial.Default);
            shell.enabled=false;
            Destroy(gameObject);
        }
    }
}
