using UnityEngine;

namespace DungeonGen
{
    public sealed class HealingFlask : MonoBehaviour, IInteractable
    {
        public const int Healing = 30;
        public AudioClip pickup;
        public AudioClip[] drinks;
        public string Prompt => "Take health potion";
        bool used;

        internal static void Drop(GameObject container)
        {
            var collider = container.GetComponentInChildren<Collider>();
            if (!collider) return;
            var start = collider.bounds.center;
            // Keep the reward out of the fragment simulation. A thrown
            // container over a pit should not leave a pickup in midair.
            if (!Physics.Raycast(start, Vector3.down,out var ground,4,1,QueryTriggerInteraction.Ignore)
                || ground.normal.y < .65f) return;
            var flask = Resources.Load<GameObject>("CombatProps/HealingFlask");
            if (!flask) return;
            // A lower crate in a stack can still be intact. Search around
            // the base rather than burying a reward inside it.
            for (int i=0;i<=8;i++)
            {
                var offset = Quaternion.Euler(0,45*i,0) * Vector3.forward * .72f;
                var point = ground.point;
                if (i>0)
                {
                    if (Physics.Linecast(point+Vector3.up*.24f,point+offset+Vector3.up*.24f,1) ||
                        !Physics.Raycast(point+offset+Vector3.up*.3f,Vector3.down,out var floor,.5f,1) ||
                        floor.normal.y < .8f) continue;
                    point = floor.point;
                }
                bool blocked = false;
                foreach (var c in Physics.OverlapSphere(point+Vector3.up*.17f,.15f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
                {
                    if (c.transform.IsChildOf(container.transform) || c.GetComponentInParent<DebrisCleanup>()) continue;
                    if (c.TryGetComponent<HealingFlask>(out _) || (!c.isTrigger && !c.GetComponentInParent<Health>()) ||
                        c.GetComponentInParent<DestructibleProp>()) { blocked=true; break; }
                }
                if (blocked) continue;
                Instantiate(flask,point+Vector3.up*.012f,Quaternion.identity,container.transform.parent);
                return;
            }
        }

        public void Interact(Transform interactor)
        {
            if (!interactor || used) return;
            var belt = interactor.GetComponentInParent<PotionBelt>();
            if (!belt || !belt.Take(this)) return;
            used = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
