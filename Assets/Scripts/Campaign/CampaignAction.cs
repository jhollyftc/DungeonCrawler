using UnityEngine;

namespace DungeonGen
{
    internal sealed class CampaignAction : MonoBehaviour, IInteractable
    {
        internal enum Kind { Arm, Bind, Stairs, Bone, Part, Fixture, Bench, Gate, Ruin, Seal, Passage, Story, WardenLoot }
        internal Kind kind;
        internal bool returning;
        internal RepairPart part;
        internal string label, detail;
        public string Prompt => kind switch
        {
            Kind.Part => "Recover "+part.Tool(),
            Kind.Fixture => part.Prompt(),
            Kind.Bench => "Supplies, salvage and bowcraft",
            Kind.Gate => DawnSeals.Prompt,
            Kind.Passage when !returning && Campaign.Run.OwesAnswer(Campaign.Run.depth+1) => "Answer and descend",
            Kind.Ruin or Kind.Seal or Kind.Passage or Kind.Story or Kind.WardenLoot => label,
            Kind.Bone => "Take finger bone",
            Kind.Arm => "Pull the dagger free",
            Kind.Bind => Campaign.Run.Bound ? "Offer soul fragments   ·   "+Campaign.Run.gear.soul.fragments : Campaign.Run.arrived && !Campaign.Run.brothersDefeated ? FirstFuneral.Hint : "Bind at the shrine",
            _ => Campaign.Run.linked ? "Abandon expedition…" : Campaign.Run.Bound ? "Dungeon routes" : "Bind at the shrine to open the way"
        };

        public void Interact(Transform interactor)
        {
            if (interactor && interactor.GetComponentInParent<CampaignPlayer>() is CampaignPlayer player)
            {
                if(kind==Kind.Seal)GetComponent<DawnSeals>().Collect(player);
                else if(kind==Kind.Passage)player.GetComponent<PrisonAscent>()?.UseFallback(returning);
                else if(kind==Kind.WardenLoot)player.GetComponent<PrisonAscent>()?.LootWarden(this);
                else if(kind==Kind.Story)player.GetComponent<PrisonAscent>()?.story?.Use(this);
                else player.Use(this);
            }
        }
    }
}
