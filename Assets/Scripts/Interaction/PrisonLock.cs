using UnityEngine;

namespace DungeonGen
{
    [RequireComponent(typeof(PhysicsDoor))]
    public sealed class PrisonLock : MonoBehaviour, IInteractable
    {
        public string Prompt => GetComponentInParent<CampaignWing>() ?
            (Campaign.Run.stage==Campaign.Stage.Pick ? "Pick lock with finger bone" : "Examine the lock") : "Pick lock (1 lockpick)";

        public void Interact(Transform interactor)
        {
            var panel=GetComponent<PhysicsDoor>();
            if(!interactor || !panel.IsLocked)return;
            var belt=interactor.GetComponentInParent<PotionBelt>();
            var prison=GetComponentInParent<CampaignWing>();
            if(prison && prison.Gate==panel)
            {
                if(belt && Campaign.Run.stage==Campaign.Stage.Pick)
                    PlayerLockpicking.Begin(belt,panel,prison.Keyway,-prison.transform.right);
                else PlayerMessage.Show("Search the bones by the wall");
                return;
            }
            if(!belt || belt.Lockpicks==0)
            {
                panel.ShoveLocked(1,true);
                return;
            }
            var keyway=GetComponentInParent<PrisonDoorMarker>().Keyway;
            PlayerLockpicking.Begin(belt,panel,keyway.position,keyway.forward);
        }
    }
}
