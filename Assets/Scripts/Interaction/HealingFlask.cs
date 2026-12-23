using UnityEngine;

namespace DungeonGen
{
    public sealed class HealingFlask : MonoBehaviour, IInteractable
    {
        public const int Healing = 30;
        public bool isMana;
        public AudioClip pickup;
        public AudioClip[] drinks;
        public string Prompt => isMana ? "Take mana potion" : "Take health potion";
        bool used;

        internal static void Drop(GameObject container, bool mana = false)
        {
            var flask = Resources.Load<GameObject>(mana ? "CombatProps/ManaFlask" : "CombatProps/HealingFlask");
            if (flask && TryDropPoint(container,out var point))
                Instantiate(flask,point,Quaternion.identity,container.transform.parent);
        }

        internal static bool TryDropPoint(GameObject container,out Vector3 position)
        {
            position=default;
            var collider = container.GetComponentInChildren<Collider>();
            if (!collider) return false;
            var start = collider.bounds.center;
            // Keep the reward out of the fragment simulation. A thrown
            // container over a pit should not leave a pickup in midair.
            if (!Physics.Raycast(start, Vector3.down,out var ground,4,1,QueryTriggerInteraction.Ignore)
                || ground.normal.y < .65f) return false;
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
                    if (c.TryGetComponent<HealingFlask>(out _) || c.TryGetComponent<LockpickPickup>(out _) || (!c.isTrigger && !c.GetComponentInParent<Health>()) ||
                        c.GetComponentInParent<DestructibleProp>()) { blocked=true; break; }
                }
                if (blocked) continue;
                position=point+Vector3.up*.012f;
                return true;
            }
            return false;
        }

        void OnEnable()=>CoopSession.Created(this);
        public void Interact(Transform interactor)
        {
            if (!interactor || used || !isActiveAndEnabled) return;
            var belt = interactor.GetComponentInParent<PotionBelt>();
            if (!belt || !belt.Take(this)) return;
            used = true;
            gameObject.SetActive(false);
            CoopSession.Taken(this);
            Destroy(gameObject);
        }
    }
}
