using UnityEngine;

namespace DungeonGen
{
    // Keep the real pickup on the vine, but out of physics and interaction
    // queries until it has fallen clear of the remaining strands.
    public sealed class VinePrize : MonoBehaviour
    {
        static readonly string[] Blades={"Gatewarden","Mercy","RedTithe","Rimefang"};
        internal bool Weapon {get;private set;}
        internal Vector3 Anchor {get;private set;}
        Collider hit;
        Rigidbody body;
        Vector3 start,end;
        Quaternion initial,settled;
        float elapsed,duration;

        internal static VinePrize Grow(Transform barrier,System.Random rng)
        {
            var world=barrier.GetComponentInParent<DungeonVisualizer>();
            var curve=new DepthBalance(world?world.config.depth:1);
            bool weapon=DepthBalance.Enabled?rng.NextDouble()<curve.Chance(FindSource.Wild):rng.Next(3)==0;
            var blade=weapon ? (CampaignArsenal.NewLoot || DepthBalance.Enabled ? CampaignArsenal.FindInWild(barrier,rng.Next()) :
                Resources.Load<WeaponDefinition>("Arsenal/"+Blades[rng.Next(Blades.Length)])) : null;
            var prefab=weapon ? blade?.worldPrefab :
                Resources.Load<GameObject>(rng.Next(2)==0?"CombatProps/HealingFlask":"CombatProps/ManaFlask");
            if(!prefab)return null;
            var item=Instantiate(prefab,barrier,false);
            if(DepthBalance.Enabled && weapon)curve.Dress(item.GetComponent<WeaponPickup>(),rng.Next());
            var prize=item.AddComponent<VinePrize>();
            prize.Weapon=weapon;
            prize.Anchor=barrier.position;
            prize.hit=item.GetComponent<Collider>();
            prize.hit.enabled=false;
            if(item.TryGetComponent(out prize.body))
            {
                prize.body.interpolation=RigidbodyInterpolation.None;
                prize.body.isKinematic=true;
            }
            prize.enabled=false;
            return prize;
        }

        internal void Place(Vector3 center,Quaternion orientation)
        {
            transform.SetLocalPositionAndRotation(Weapon?center:center-orientation*(Vector3.up*.14f),orientation);
        }

        internal void Release(Transform barrier,Transform player)
        {
            transform.SetParent(barrier.parent,true);
            start=transform.position;
            initial=transform.rotation;
            float side=player?Mathf.Sign(barrier.InverseTransformPoint(player.position).z):1;
            var point=barrier.TransformPoint(0,0,side*.77f);
            if(Physics.Raycast(point+Vector3.up*.65f,Vector3.down,out var floor,1.1f,1,QueryTriggerInteraction.Ignore))
                point=floor.point;
            settled=barrier.rotation;
            end=point+Vector3.up*.014f;
            if(Weapon && hit is BoxCollider box)
            {
                settled*=Quaternion.Euler(0,90,90);
                end+=Vector3.up*box.size.x*.51f-settled*box.center;
            }
            duration=Mathf.Sqrt(2*Mathf.Max(.1f,start.y-end.y)/9.81f);
            enabled=true;
        }

        void Update()
        {
            elapsed+=Time.deltaTime;
            float t=Mathf.Clamp01(elapsed/duration);
            var p=Vector3.Lerp(start,end,Mathf.SmoothStep(0,1,t));
            p.y=Mathf.Lerp(start.y,end.y,t*t);
            transform.SetPositionAndRotation(p,Quaternion.Slerp(initial,settled,t));
            if(t<1)return;
            hit.enabled=true;
            if(body)body.isKinematic=false;
            Destroy(this);
        }
    }
}
