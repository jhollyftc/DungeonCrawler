#if UNITY_EDITOR
using UnityEngine;

namespace DungeonGen
{
    // Native Scene view handles select the complete assembly, including the hidden attachments.
    [SelectionBase,DisallowMultipleComponent]
    public sealed class SanctuaryPlacement : MonoBehaviour
    {
        [SerializeField,HideInInspector] string key;
        [SerializeField,HideInInspector] Vector3 origin;
        [SerializeField,HideInInspector] bool optional;
        [SerializeField,HideInInspector] GameObject source;
        public string Key=>key;
        public Vector3 Origin=>origin;
        public GameObject Source=>source;
        public bool Optional=>optional || CanRemove(key);

        // Older layout scenes also contain the two statues, originally locked.
        public static bool CanRemove(string id)=>!string.IsNullOrEmpty(id) &&
            (id.StartsWith("Garden/") || id.StartsWith("Ivy/") || id.StartsWith("Lighting/") ||
             id.StartsWith("Ruins/") || id=="Shrine/West watchman" || id=="Shrine/East watchman");

        public void InitializeProp(GameObject model)
        {
            source=model;
            Initialize("Dungeon/"+model.name,transform.localPosition,true);
        }

        public void Initialize(string id,Vector3 pivot,bool decoration)
        {
            key=id;origin=pivot;optional=decoration;
        }

        public void Restore()
        {
            transform.SetLocalPositionAndRotation(origin,Quaternion.identity);
            transform.localScale=Vector3.one;
            gameObject.SetActive(true);
        }
    }
}
#endif
