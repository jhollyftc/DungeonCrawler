using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonGen
{
    // Individual stems share one mesh per saved stalk mask. A grouped wall harvest
    // keeps the supplied cluster meshes and one reward for the whole arrangement.
    internal sealed class GlowcapPatch : MonoBehaviour, IInteractable
    {
        // Both sizes of mushroom by the bowl and urn form one harvest. Each mesh
        // retains its original name and position so old expedition keys still match.
        internal sealed class Bundle
        {
            internal readonly List<GlowcapPatch> clusters=new(2);
            internal readonly Portion[] reward;
            internal readonly int potential;
            internal readonly string prompt;
            internal Bundle(int count)
            {
                potential=count;count=2;
                reward=new[]{new Portion(Ingredient.Glowcap,count)};
                prompt="Gather "+count+" glowcaps   ·   Alchemy";
            }
        }

        Bundle bundle;
        Mesh original;
        BoxCollider groupHit;
        internal int Potential=>Grouped?(bundle.clusters[0]==this?bundle.potential:0):4;
        internal bool Grouped=>bundle!=null;
        const int Full=15;
        static readonly Mesh[] stages=new Mesh[16];
        static readonly Portion[] picked=new[]{new Portion(Ingredient.Glowcap)};
        static readonly Portion[] bloom={new(Ingredient.Glowcap),new(Ingredient.Essence)};
        bool amber;
        bool ripe;
        internal int Available=>ripe && Remaining!=0 && Potential>0?(Grouped?2:1):0;
        void SelectCrop(bool selected)
        {
            ripe=selected;
            Restore(Remaining);
            if(selected)return;
            var renderer=GetComponent<MeshRenderer>();
            var tint=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(tint);
            tint.SetColor("_EmissionColor",Color.black);
            tint.SetColor("_BaseColor",new Color(.45f,.44f,.39f));
            renderer.SetPropertyBlock(tint);
        }
        static readonly Matrix4x4[] plants={
            Stalk(.01f,-.082f,.99f,30),Stalk(-.235f,.016f,.63f,133),
            Stalk(.232f,.058f,.71f,245),Stalk(-.04f,.185f,.49f,310)
        };
        static Matrix4x4 Stalk(float x,float z,float size,float yaw)=>
            Matrix4x4.TRS(new Vector3(x,.016f,z),Quaternion.Euler(0,yaw,0),Vector3.one*size);
        readonly SphereCollider[] caps=new SphereCollider[4];
        MeshFilter filter;
        internal int Remaining {get; private set;}
        public string Prompt=>Grouped?bundle.prompt:amber?"Gather amber glowcap   ·   +1 essence":"Gather glowcap   ·   Alchemy";
        internal static void Place(Transform parent,Matrix4x4 pose,Mesh mesh,Material material,bool shadows,Bundle bundle)
        {
            var patch=new GameObject("Glowcaps");
            patch.transform.SetPositionAndRotation(pose.GetColumn(3),pose.rotation);
            patch.transform.localScale=pose.lossyScale;
            patch.transform.SetParent(parent,true);
            var filter=patch.AddComponent<MeshFilter>();
            filter.sharedMesh=mesh;
            var renderer=patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            if(!shadows)renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(bundle==null)return;
            var group=patch.AddComponent<GlowcapPatch>();
            bundle.clusters.Add(group);
            group.bundle=bundle;
            group.filter=filter;
            group.original=mesh;
            patch.layer=LayerMask.NameToLayer("Props");
            group.groupHit=patch.AddComponent<BoxCollider>();
            group.groupHit.isTrigger=true;
            group.Restore(Full);
        }

        internal static void Install(DungeonVisualizer dungeon)
        {
            foreach(var mf in dungeon.GetComponentsInChildren<MeshFilter>(true)){
                if(!mf.sharedMesh || mf.name=="Bittercap")continue;
                if(mf.name!="Glowcap colony" && mf.sharedMesh.name!="Glowcaps")continue;
                if(!mf.TryGetComponent<MeshRenderer>(out _) || mf.TryGetComponent<GlowcapPatch>(out _))continue;
                var patch=mf.gameObject.AddComponent<GlowcapPatch>();
                patch.filter=mf;
                // Only the full-size amber cavern colonies have a mature root.
                // The four saved stalk bits already track the one-time bonus.
                patch.amber=mf.name=="Glowcap colony" && mf.transform.localScale.x>=.8f &&
                    mf.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_EmissionColor").r>4;
                mf.gameObject.layer=LayerMask.NameToLayer("Props");
                for(int i=0;i<4;i++){
                    var hit=patch.caps[i]=mf.gameObject.AddComponent<SphereCollider>();
                    hit.isTrigger=true;
                    hit.center=plants[i].MultiplyPoint3x4(Vector3.up*.368f);
                    hit.radius=plants[i].lossyScale.x*.176f;
                }
                patch.Restore(Full);
            }
            // Sample once per layout, without consuming the dungeon random stream.
            uint Score(MonoBehaviour p)
            {
                uint x=unchecked((uint)(ExpeditionIndex.Key(p)^dungeon.seed));
                unchecked{x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);}
            }
            var patches=dungeon.GetComponentsInChildren<GlowcapPatch>(true)
                .Where(p=>p.Potential>0).OrderBy(Score).ToList();
            int budget=5+dungeon.config.depth/4;
            var selected=new HashSet<GlowcapPatch>();
            foreach(var p in patches.Where(p=>p.amber).Take(1))selected.Add(p);
            foreach(var p in patches.Where(p=>p.Grouped).Take(1))selected.Add(p);
            foreach(var p in patches)if(selected.Count<budget)selected.Add(p);
            foreach(var p in patches)
                if(p.Grouped){foreach(var member in p.bundle.clusters)member.SelectCrop(selected.Contains(p));}
                else p.SelectCrop(selected.Contains(p));
        }
        internal void Restore(int mask)
        {
            Remaining=mask&Full;
            // Keep the luminous, rock-covered cluster until gathered. Previous
            // saves with a partly picked group still show only their surviving stems.
            if(Remaining!=0 && !(Grouped && Remaining==Full) && !stages[Remaining]){
                var stalk=Resources.Load<Mesh>("Harvest/Stem");
                var pieces=new List<CombineInstance>(4);
                for(int i=0;i<4;i++)if((Remaining&(1<<i))!=0)
                    pieces.Add(new CombineInstance{mesh=stalk,transform=plants[i]});
                var mesh=new Mesh{name="Glowcaps"};
                mesh.CombineMeshes(pieces.ToArray());
                stages[Remaining]=mesh;
            }
            filter.sharedMesh=Grouped && Remaining==Full ? original : stages[Remaining];
            if(Grouped){
                groupHit.enabled=ripe && Remaining!=0;
                if(groupHit.enabled){
                    var bounds=filter.sharedMesh.bounds;
                    groupHit.center=bounds.center;
                    groupHit.size=bounds.size;
                }
                return;
            }
            for(int i=0;i<4;i++)caps[i].enabled=ripe && (Remaining&(1<<i))!=0;
        }
        public void Interact(Transform interactor)
        {
            if(!ripe || !interactor || Remaining==0)return;
            var bag=interactor.GetComponentInParent<CampaignInventory>();
            var input=interactor.GetComponentInParent<PlayerInteractor>();
            if(Grouped){
                bool gathered=Campaign.Active ? bag && bag.Gather(bundle.reward)
                    : input && input.GatherTestGlowcaps(bundle.reward);
                if(gathered)foreach(var cluster in bundle.clusters)if(cluster)cluster.Restore(0);
                return;
            }
            var yieldParts=amber?bloom:picked;
            if(bag?bag.Gather(yieldParts):input && input.GatherTestGlowcaps(yieldParts))Restore(0);
        }
    }
}
