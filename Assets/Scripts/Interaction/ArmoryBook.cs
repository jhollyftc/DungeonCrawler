using UnityEngine;

namespace DungeonGen
{
    public sealed class ArmoryBook : MonoBehaviour, IInteractable
    {
        internal WeaponDefinition[] entries;
        int index;
        void Awake()
        {
            var obstacle=gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape=UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center=Vector3.up*.49f;
            obstacle.size=new Vector3(.95f,.98f,.67f);
            obstacle.carving=true;
            var glow=new GameObject("Candlelight").AddComponent<Light>();
            glow.transform.SetParent(transform,false);
            glow.transform.localPosition=new Vector3(0,1.24f,.04f);
            glow.type=LightType.Point;
            glow.range=2.15f;
            glow.color=new Color(1,.64f,.32f);
            glow.intensity=.78f;
            glow.shadows=LightShadows.None;
            glow.gameObject.AddComponent<TorchFlicker>().amount=0;
        }
        public string Prompt => $"Draw   ·   Wheel to browse   {index+1} / {entries.Length}\n{entries[index].Summary}";
        internal void Browse(float wheel)
        {
            if (wheel != 0) index=(index+(wheel<0?1:-1)+entries.Length)%entries.Length;
        }

        public void Interact(Transform interactor)
        {
            var slots=interactor.GetComponentInParent<PlayerWeaponSlots>();
            if (!slots || !slots.weaponSocket) return;
            var hand=slots.melee;
            if (hand && (hand.IsSwinging || hand.IsCharging || hand.IsBashing || hand.WindingBash)) return;
            // The book recalls its loans; ordinary dungeon finds are dropped normally.
            if (slots.CurrentMelee == entries[index])
                slots.GetComponent<PlayerLoadout>()?.TryEquip(PlayerLoadout.Slot.Melee);
            else
                slots.DrawFromBook(entries[index]);
        }
    }
}
