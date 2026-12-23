using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Projected markings have no physical collider. Resolve the player's
    // existing solid hit so a gate or a prop can still occlude the clue.
    public sealed class PrisonMapClue : MonoBehaviour, IInteractable
    {
        static readonly List<PrisonMapClue> active=new();
        internal DungeonGenerator dungeon;
        internal Material ownedChart;
        void OnDestroy()
        {
            if(!ownedChart)return;
            Destroy(ownedChart.mainTexture);
            Destroy(ownedChart);
        }
        public string Prompt => dungeon.SecretMapped ? "Read map" : "Copy map";
        void OnEnable()=>active.Add(this);
        void OnDisable()=>active.Remove(this);

        internal static PrisonMapClue At(Vector3 hit)
        {
            foreach(var clue in active){
                if(clue.dungeon.SecretOpened || (hit-clue.transform.position).sqrMagnitude>1)continue;
                Vector3 p=clue.transform.InverseTransformPoint(hit);
                if(Mathf.Abs(p.x)<.44f && Mathf.Abs(p.y)<.48f && Mathf.Abs(p.z)<.54f)return clue;
            }
            return null;
        }

        public void Interact(Transform interactor)
        {
            var map=FindFirstObjectByType<DungeonMapper>(FindObjectsInactive.Include);
            if(map)map.CopyArchive(dungeon);
        }
    }
}
