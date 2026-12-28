using UnityEngine;

namespace DungeonGen
{
    internal sealed class CampaignAction : MonoBehaviour, IInteractable
    {
        internal enum Kind { Arm, Bind, Stairs, Bone, Part, Fixture, Bench, Gate, Ruin, Seal, Passage }
        internal Kind kind;
        internal RepairPart part;
        internal string label, detail;
        public string Prompt => kind switch
        {
            Kind.Part => "Recover "+part.Tool(),
            Kind.Fixture => part.Prompt(),
            Kind.Bench => "Supplies, salvage and bowcraft",
            Kind.Gate => DawnSeals.Prompt,
            Kind.Ruin or Kind.Seal or Kind.Passage => label,
            Kind.Bone => "Take finger bone",
            Kind.Arm => "Pull the dagger free",
            Kind.Bind => Campaign.Run.Bound ? "Sanctuary   ·   Bound" : "Bind at the shrine",
            _ => Campaign.Run.linked ? "Abandon expedition…" : Campaign.Run.Bound ? "Prison routes" : "Bind at the shrine to open the way"
        };

        public void Interact(Transform interactor)
        {
            if (interactor && interactor.GetComponentInParent<CampaignPlayer>() is CampaignPlayer player)
            {
                if(kind==Kind.Seal)GetComponent<DawnSeals>().Collect(player);
                else if(kind==Kind.Passage)player.GetComponent<PrisonAscent>()?.UseFallback();
                else player.Use(this);
            }
        }
    }
}
