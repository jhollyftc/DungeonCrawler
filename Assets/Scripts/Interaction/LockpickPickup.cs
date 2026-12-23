using UnityEngine;

namespace DungeonGen
{
    public sealed class LockpickPickup : MonoBehaviour, IInteractable
    {
        public AudioClip pickup;
        public string Prompt => "Take lockpick";

        internal static void Drop(GameObject crate)
        {
            var prefab=Resources.Load<LockpickPickup>("CombatProps/Lockpick");
            if(!prefab || !HealingFlask.TryDropPoint(crate,out var point))return;
            var yaw=Quaternion.Euler(0,crate.transform.eulerAngles.y+28f,0);
            Instantiate(prefab,point,yaw,crate.transform.parent);
        }

        void OnEnable()=>CoopSession.Created(this);
        public void Interact(Transform interactor)
        {
            if(!interactor || !isActiveAndEnabled)return;
            var belt=interactor.GetComponentInParent<PotionBelt>();
            if(!belt || !belt.TakeLockpick(pickup))return;
            gameObject.SetActive(false);
            CoopSession.Taken(this);
            Destroy(gameObject);
        }
    }
}
