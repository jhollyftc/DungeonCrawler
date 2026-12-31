using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal static class TradeGoods
    {
        internal const string Ring="Orra’s signet", Gem="Tide opal", Vase="Burial urn", Cup="Vigil chalice";
        internal static string Model(string key) => key switch {
            Ring=>"Signet", Gem=>"Opal", Vase=>"Vessel", Cup=>"Crown", _=>null };
        internal static string Lore(string key) => key switch {
            Ring=>"Bring this ring home. Fit its imprint at the scales. The imprint survives smelting.",
            Gem=>"Cut from a flooded vein. A sliver of the old sea still moves beneath its facets.",
            Vase=>"A prisoner’s name has been carefully scraped from the clay.",
            Cup=>"The last watch drank from this cup before the prison was sealed.",
            _=>"" };
        static readonly Dictionary<string,Material> materials=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach(var m in materials.Values)if(m)Object.Destroy(m);
            materials.Clear();
        }

        internal static Transform Display(string model,Vector3 at,Quaternion rotation)
        {
            if(!materials.TryGetValue(model,out var material) || !material)
            {
                material=new Material(Resources.Load<Shader>("Trade/Gilt"));
                if(model=="Orra" || model=="Hadrik")material.SetFloat("_Cloth",1);
                else material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Trade/"+model+"Color"));
                materials[model]=material;
            }
            var view=Object.Instantiate(Resources.Load<GameObject>("Trade/"+model),at,rotation);
            foreach(var render in view.GetComponentsInChildren<MeshRenderer>())render.sharedMaterial=material;
            return view.transform;
        }

        internal static RelicPickup Find(Vector3 at,string key)
        {
            var holder=new GameObject(key);
            holder.transform.position=at;
            holder.layer=LayerMask.NameToLayer("Props");
            var view=Display(Model(key),at,Quaternion.identity);
            view.SetParent(holder.transform,true);
            var hit=holder.AddComponent<SphereCollider>();
            hit.radius=key==Ring?.14f:.132f;
            hit.isTrigger=true;
            var pickup=holder.AddComponent<RelicPickup>();
            pickup.key=key;
            return pickup;
        }

        // The well is installed after world restoration. A dropped signet is
        // restored as loose treasure, so never add a second one at the rim.
        internal static void AtWell(SoulWell well,CampaignInventory bag)
        {
            if(!well || bag.Ledger.orra || RepairPart.Signet.Secured() || RepairPart.Signet.Carried(bag.Items) ||
                Campaign.Run.visited.Exists(m=>m.loose.Exists(item=>item.kind==Ring)))return;
            foreach(var item in Object.FindObjectsByType<RelicPickup>())
                if(item.key==Ring)return;
            var at=well.Mouth+well.Facing*.63f+well.transform.right*.42f+Vector3.up*.31f;
            var signet=Find(at,Ring);
            signet.transform.SetParent(well.transform,true);
            var light=signet.gameObject.AddComponent<Light>();
            light.color=new Color(1,.52f,.16f);
            light.range=1.19f;
            light.intensity=2.4f;
            signet.transform.GetChild(0).localScale*=1.29f;
        }
    }
}
