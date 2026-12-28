using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Only the edits travel in a build. Everything else still comes from the room generator.
    public sealed class SanctuaryLayout : ScriptableObject
    {
        [Serializable]
        public struct Edit
        {
            public string key;
            public Vector3 offset,scale;
            public Quaternion turn;
            public bool hidden;
        }

        [SerializeField,HideInInspector] Edit[] edits=Array.Empty<Edit>();
        [Serializable]
        public struct Addition
        {
            public GameObject source;
            public Vector3 position,scale;
            public Quaternion turn;
            public bool solid;
        }

        [SerializeField,HideInInspector] Addition[] additions=Array.Empty<Addition>();
        Dictionary<string,List<Edit>> lookup;

        internal bool TryRead(string key,out List<Edit> instances)
        {
            if(lookup==null){
                lookup=new Dictionary<string,List<Edit>>(StringComparer.Ordinal);
                foreach(var entry in edits){
                    if(!lookup.TryGetValue(entry.key,out var group))
                        lookup.Add(entry.key,group=new List<Edit>());
                    group.Add(entry);
                }
            }
            return lookup.TryGetValue(key,out instances);
        }

        internal void AddProps(Transform parent)
        {
            foreach(var prop in additions){
                if(!prop.source)continue;
                var t=CreateProp(prop.source,prop.solid);
                t.SetParent(parent,false);
                t.SetLocalPositionAndRotation(prop.position,prop.turn);
                t.localScale=prop.scale;
            }
        }

        // Only copy the visible model. A dresser or goblet in the palette must never
        // activate loot, breakage, rigidbodies or prefab scripts in the refuge.
        public static Transform CreateProp(GameObject source,bool solid)
        {
            var mount=new GameObject(source.name).transform;
            bool found=false;
            Bounds bounds=default;
            void Copy(Transform input,Transform parent)
            {
                var part=new GameObject(input.name).transform;
                part.SetParent(parent,false);
                part.SetLocalPositionAndRotation(input==source.transform?Vector3.zero:input.localPosition,input.localRotation);
                part.localScale=input.localScale;
                if(input.TryGetComponent<MeshRenderer>(out var r) && r.enabled &&
                   input.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh){
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;
                    var model=part.gameObject.AddComponent<MeshRenderer>();
                    model.sharedMaterials=r.sharedMaterials;
                    model.shadowCastingMode=r.shadowCastingMode;
                    model.receiveShadows=r.receiveShadows;
                    if(!found)bounds=model.bounds;
                    else bounds.Encapsulate(model.bounds);
                    found=true;
                }
                foreach(Transform child in input)
                    if(child.gameObject.activeSelf && child.GetComponentInChildren<MeshRenderer>())Copy(child,part);
            }
            Copy(source.transform,mount);
            if(!found){
                if(Application.isPlaying)Destroy(mount.gameObject);
                else DestroyImmediate(mount.gameObject);
                throw new ArgumentException("No visible mesh in "+source.name);
            }
            // Asset origins range from the feet to the middle of the mesh. Use a
            // consistent bottom-centre pivot for rotation, scaling and floor drops.
            mount.GetChild(0).localPosition=-bounds.center+Vector3.up*bounds.extents.y;
            if(solid){
                var box=mount.gameObject.AddComponent<BoxCollider>();
                box.center=Vector3.up*bounds.extents.y;
                box.size=bounds.size;
            }
            return mount;
        }

#if UNITY_EDITOR
        [SerializeField,HideInInspector] string[] catalog;
        public string[] Catalog=>catalog;
        public void Initialize(string[] ids)=>catalog=ids;
        public void SetEdits(Edit[] values,Addition[] props){edits=values;additions=props;lookup=null;}
        void OnValidate()=>lookup=null;

        public static GameObject CreateReference(DungeonVisualizer source)=>
            CampaignWing.CreateReference(source);
#endif
    }

    internal sealed partial class CampaignWing
    {
        SanctuaryLayout layout;
        Transform shrineMount;
        internal Vector3 ShrinePoint(Vector3 offset)=>shrineMount?
            shrineMount.TransformPoint(offset):transform.TransformPoint(new Vector3(3,0,ShrineZ)+offset);

#if UNITY_EDITOR
        internal static GameObject CreateReference(DungeonVisualizer source)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit Mode for the Sanctuary reference.");
            var model=new GameObject("Sanctuary source");
            var wing=model.AddComponent<CampaignWing>();
            wing.kit=source.kit;
            wing.art=Resources.Load<CampaignKit>("CampaignKit");
            int count=source.windowSites.Count;
            try{wing.Cathedral(source);}
            finally{source.windowSites.RemoveRange(count,source.windowSites.Count-count);}
            return model;
        }
#endif

        // A placement owns a contiguous set of new siblings. Register it immediately after
        // creating its art, gameplay targets and lights, before the wing rotates into the dungeon.
        Transform Furnish(string key,Transform first,Vector3? pivot=null,bool optional=false)
        {
            List<SanctuaryLayout.Edit> instances=null;
            if(Application.isPlaying && (!layout || !layout.TryRead(key,out instances)))return null;
            var at=pivot??first.localPosition;
            var mount=new GameObject(key.Substring(key.IndexOf('/')+1)).transform;
            int begin=first.GetSiblingIndex(),count=transform.childCount-begin;
            mount.SetParent(transform,false);
            mount.localPosition=at;
            for(int i=0;i<count;i++){
                var t=transform.GetChild(begin);
                t.SetParent(mount,false);
                t.localPosition-=at;
            }
#if UNITY_EDITOR
            if(!Application.isPlaying){
                mount.gameObject.AddComponent<SanctuaryPlacement>().Initialize(key,at,optional);
                return mount;
            }
#endif
            // Clone the intact assembly before applying any transforms or visibility.
            // Never clone a campaign action, even if layout data was hand edited.
            for(int i=optional?instances.Count-1:0;i>=0;i--){
                var item=i==0?mount:Instantiate(mount,transform,false);
                var edit=instances[i];
                item.SetLocalPositionAndRotation(at+edit.offset,edit.turn);
                item.localScale=edit.scale;
                if(optional && edit.hidden)item.gameObject.SetActive(false);
            }
            return mount;
        }
    }
}
