using UnityEngine;

namespace DungeonGen
{
    // Use the actual detached buckler, including its collision and impact foley.
    internal sealed class GaolerShield : MonoBehaviour, IInteractable
    {
        public string Prompt=>Campaign.Prisoner?"Find a weapon first":
            Campaign.Run.Prison && !Campaign.Run.trial?"Take the shield":"Recover shield";

        public void Interact(Transform user)
        {
            if(!isActiveAndEnabled || !user || Campaign.Prisoner ||
               !user.TryGetComponent<CampaignInventory>(out var bag) || !bag.TakeShield())return;
            WorldCue.Latch.Play(transform.position,.24f,.84f);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        internal static void Fit(PlayerLoadout kit)
        {
            // Both shields share a grip pivot and local axes. Preserve the equipped
            // rig so the block, bash and impact effects still follow the hand.
            var shield=Resources.Load<GameObject>("PatrolShield");
            if(!shield || kit.offhandViewmodels==null)return;
            foreach(var obj in kit.offhandViewmodels)
            {
                if(!obj || !obj.TryGetComponent<MeshFilter>(out var mesh) ||
                    !obj.TryGetComponent<MeshRenderer>(out var view))continue;
                mesh.sharedMesh=shield.GetComponent<MeshFilter>().sharedMesh;
                view.sharedMaterials=shield.GetComponent<MeshRenderer>().sharedMaterials;
                break;
            }
        }

        internal static GameObject Restore(Vector3 at,Quaternion facing)
        {
            var item=Instantiate(Resources.Load<GameObject>("PatrolShield"),at,facing);
            item.name="Shield";
            item.layer=LayerMask.NameToLayer("Props");
            item.transform.localScale=Vector3.one*66;
            var box=item.AddComponent<BoxCollider>();
            box.excludeLayers=LayerMask.GetMask("NPC","Player","Projectile");
            var rb=item.AddComponent<Rigidbody>();
            rb.mass=3.5f;
            PropFoley.Attach(rb,PropFoley.Kind.Shield);
            item.AddComponent<GaolerShield>();
            return item;
        }
    }
}
