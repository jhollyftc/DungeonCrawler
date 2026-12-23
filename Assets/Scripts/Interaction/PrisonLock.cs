using UnityEngine;

namespace DungeonGen
{
    [RequireComponent(typeof(PhysicsDoor))]
    public sealed class PrisonLock : MonoBehaviour, IInteractable
    {
        public string Prompt => "Pick lock (1 lockpick)";

        public void Interact(Transform interactor)
        {
            var panel=GetComponent<PhysicsDoor>();
            if(!interactor || !panel.IsLocked)return;
            var belt=interactor.GetComponentInParent<PotionBelt>();
            if(!belt || belt.Lockpicks==0)
            {
                panel.ShoveLocked(1,true);
                return;
            }
            // Center of the keyway on the imported Prison_Door leaf, in mesh units.
            Vector3 socket=transform.TransformPoint(-.000333f,.001902f,-.00206f);
            PlayerLockpicking.Begin(belt,panel,socket,-transform.right);
        }
    }
}
