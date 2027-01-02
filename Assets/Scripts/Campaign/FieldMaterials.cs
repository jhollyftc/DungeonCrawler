using System;
using UnityEngine;
using static DungeonGen.Ingredient;

namespace DungeonGen
{
    // These are world pickups. Keep their string keys stable for ExpeditionMemory.
    internal static class FieldMaterials
    {
        internal const string Caps="Glowcap spores", Fuel="Hearth coals", Scrap="Iron fittings", Supplies="Bowyer’s supplies", Spirit="Spirit residue",
            Gland="Venom sac", Guard="Warden’s crest", Gem="Bloodstone";
        static readonly System.Collections.Generic.Dictionary<string,Portion[]> bundles=new()
        {
            [Caps]=new[]{new Portion(Glowcap)},
            [Fuel]=new[]{new Portion(Coal),new Portion(Ash)},
            [Supplies]=new[]{new Portion(Iron),new Portion(Hardwood),new Portion(Sinew)},
            [Scrap]=new[]{new Portion(Iron,2)},
            [Spirit]=new[]{new Portion(Essence)},
            [Gland]=new[]{new Portion(Venom)},
            [Guard]=new[]{new Portion(Ward),new Portion(Iron)},
            [Gem]=new[]{new Portion(Blood)}
        };
        internal static Portion[] Contents(string key)=>
            key!=null && bundles.TryGetValue(key,out var parts)?parts:null;

        internal static bool Outside=>Campaign.Active && Campaign.Run.stage==Campaign.Stage.Expedition;

        internal static void Drop(Vector3 point,string key)
        {
            if(!Outside || FloorTransition.Active)return;
            if(!Physics.Raycast(point+Vector3.up*.56f,Vector3.down,out var hit,9,
                LayerMask.GetMask("Default","Ground"),QueryTriggerInteraction.Ignore) || hit.normal.y<.58f)return;
            // The centre often contains the crate's flask, a lockpick or a corpse.
            // Prefer a clear spot on the same floor, with no intervening wall.
            var floor=hit.point;
            int solid=LayerMask.GetMask("Default","Ground","Doors");
            for(int i=0;i<8;i++)
            {
                var from=floor+Vector3.up*.24f;
                var to=from+Quaternion.Euler(0,i*135,0)*Vector3.forward*.59f;
                if(Physics.Linecast(from,to,solid,QueryTriggerInteraction.Ignore) ||
                    !Physics.Raycast(to,Vector3.down,out var edge,.44f,solid,QueryTriggerInteraction.Ignore) ||
                    edge.normal.y<.8f)continue;
                bool blocked=false;
                foreach(var c in Physics.OverlapSphere(edge.point+Vector3.up*.18f,.17f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
                {
                    if(c.GetComponentInParent<DebrisCleanup>())continue;
                    if(!c.isTrigger || c.GetComponentInParent<IInteractable>()!=null){blocked=true;break;}
                }
                if(blocked)continue;
                floor=edge.point;
                break;
            }
            RelicPickup.Make(floor+Vector3.up*(key is Scrap or Supplies?.066f:.145f),key);
        }

        // Only track selected sources. Destroyed scenery and slain creatures
        // already have stable keys, so continuing a run cannot refill them.
        internal static string Yield(Health source,int key,DungeonVisualizer vis=null)
        {
            if(source.TryGetComponent<DestructibleProp>(out _) &&
                source.TryGetComponent<Carryable>(out var prop) && prop.displayName=="Crate")return Supplies;
            if(source.TryGetComponent<SpiderHunt>(out _))return (uint)key%3==0?null:Gland;
            // SlimeStomach releases its actual pickup. Never roll a second, invisible item.
            if(source.TryGetComponent<SlimeCombat>(out _) || source.TryGetComponent<SlimeStomach>(out _))return null;
            if(source.name.StartsWith("ArmoredSkeleton",StringComparison.OrdinalIgnoreCase))return Guard;
            if(source.TryGetComponent<NpcBrain>(out _) && (uint)key%5==0)
            {
                // Vary only a fraction of existing common drops. Snapshot the
                // habitat at spawn, before a patrol can leave its home room.
                if((uint)key%10==0 && vis && vis.Generator?.Regions is {Any:true} field)
                {
                    int i=field.Strongest(AudioSpace.CellOf(vis,source.transform.position),out float w);
                    if(i>=0 && w>.38f)
                    {
                        var regional=field.Sites[i].Definition.habitat switch
                        {
                            RegionDefinition.Habitat.Dawn or RegionDefinition.Habitat.Overgrowth=>Caps,
                            RegionDefinition.Habitat.Infestation=>Gland,
                            RegionDefinition.Habitat.Haunted or RegionDefinition.Habitat.Corruption=>Spirit,
                            RegionDefinition.Habitat.Garrison=>Scrap,
                            _=>null
                        };
                        if(regional!=null)return regional;
                    }
                }
                return source.TryGetComponent<SkeletonCombat>(out _)?Scrap:Gem;
            }
            return null;
        }

        // Collect ash from the cool front edge of a hearth. Its lit core and
        // fire audio remain untouched. Register before the generation snapshot.
        internal static void Hearths()
        {
            foreach(var fire in UnityEngine.Object.FindObjectsByType<HearthFire>())
            {
                if(fire.GetComponentInParent<CampaignWing>() || !fire.transform.parent)continue;
                var wood=fire.transform.parent.GetComponentInChildren<MeshRenderer>();
                if(!wood)continue;
                var bounds=wood.bounds;
                var mid=bounds.center+Vector3.up*bounds.extents.y*.65f;
                var facing=Vector3.Cross(bounds.size.x>bounds.size.z?Vector3.right:Vector3.forward,Vector3.up);
                if(Physics.Raycast(mid+Vector3.up*.36f,facing,1.6f,1,QueryTriggerInteraction.Ignore))facing=-facing;
                var at=mid+facing*.54f+Vector3.Cross(facing,Vector3.up)*.27f;
                if(Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var hit,1.8f,1,QueryTriggerInteraction.Ignore))
                    RelicPickup.Make(hit.point+Vector3.up*.105f,Fuel);
            }
        }

        // Build one small cluster of chipped pieces per resource type. The
        // collision and lifetime use the existing relic pickup/restore path.
        static readonly System.Collections.Generic.Dictionary<string,Mesh> clusters=new();
        static Material surface;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach(var pair in clusters)if(pair.Value)UnityEngine.Object.Destroy(pair.Value);
            clusters.Clear();
            if(surface)UnityEngine.Object.Destroy(surface);
        }

        static Mesh Cluster(string key)
        {
            var mesh=new Mesh{name=key};
            var points=new System.Collections.Generic.List<Vector3>();
            var colors=new System.Collections.Generic.List<Color>();
            var tris=new System.Collections.Generic.List<int>();
            var tint=key switch {
                Scrap=>new Color(.61f,.42f,.25f), Fuel=>new Color(.29f,.23f,.21f),
                Caps=>new Color(.29f,.69f,.75f), Gland=>new Color(.46f,.74f,.21f), Spirit=>new Color(.11f,.71f,.63f),
                Guard=>new Color(.84f,.57f,.26f), Gem=>new Color(.74f,.12f,.18f),
                _=>new Color(.88f,.32f,.08f)};
            bool rough=key is Fuel or Scrap;
            for(int i=0;i<3;i++)
            {
                var center=new Vector3(i==0?0:i==1?-.078f:.076f,i==0?-.011f:-.048f,i==0?.019f:-.036f);
                var rot=Quaternion.Euler(11+i*21,i*72,i==0?9:i==1?32:-42);
                var size=rough?new Vector3(.102f,.051f,.068f):new Vector3(.062f,.109f,.062f);
                if(i!=0)size*=.73f;
                Vector3 P(float x,float y,float z)=>center+rot*Vector3.Scale(new Vector3(x,y,z),size);
                void Face(Vector3 a,Vector3 b,Vector3 c,Color tone)
                {
                    int n=points.Count;
                    points.Add(a);points.Add(b);points.Add(c);
                    colors.Add(tone);colors.Add(tone);colors.Add(tone);
                    tris.Add(n);tris.Add(n+1);tris.Add(n+2);
                }
                if(key==Scrap)
                {
                    // Three broken lengths of iron strapping with hammered edges and square studs.
                    center=new Vector3(i==0?-.024f:i==1?.078f:-.068f,i==0?.014f:-.04f,i==0?.018f:-.015f);
                    rot=Quaternion.Euler(0,i==0?-32:i==1?11:47,i==0?7:0);
                    size=Vector3.one;
                    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tone)
                    {
                        Face(a,b,c,tone); Face(c,d,a,tone);
                    }
                    void Plate(float x,float y,float z,float length,float height,float width,Color iron)
                    {
                        var a=P(x-length,y,z-width);var b=P(x-length,y,z+width);
                        var c=P(x+length,y,z+width);var d=P(x+length,y,z-width);
                        float v=height+.004f;
                        var A=P(x-length+.006f,y+v,z-width+.005f);var B=P(x-length+.006f,y+v,z+width-.005f);
                        var C=P(x+length-.006f,y+v,z+width-.005f);var D=P(x+length-.006f,y+v,z-width+.005f);
                        Quad(A,B,C,D,iron);Quad(a,d,c,b,iron*.48f);
                        Quad(a,b,B,A,iron*.62f);Quad(b,c,C,B,iron*.79f);
                        Quad(c,d,D,C,iron*.54f);
                        var lipA=Vector3.Lerp(A,a,.18f);var lipD=Vector3.Lerp(D,d,.18f);
                        Quad(d,a,lipA,lipD,iron*.74f);Quad(lipD,lipA,A,D,iron*1.41f);
                    }
                    float half=.146f-i*.016f;
                    Plate(0,-.019f,0,half,.029f,.047f,new Color(.43f,.37f,.31f)*(1-.12f*i));
                    for(int s=-1;s<=1;s+=2)
                        Plate(s*(half-.034f),.014f,0,.017f,.01f,.017f,new Color(.66f,.51f,.34f));
                    continue;
                }
                for(int j=0;j<5;j++)
                {
                    var a=Quaternion.Euler(0,j*72,0)*Vector3.forward;
                    var b=Quaternion.Euler(0,(j+1)*72,0)*Vector3.forward;
                    Vector3 lo=P(a.x,-.65f,a.z),hi=P(a.x,.4f,a.z);
                    Vector3 l=P(b.x,-.65f,b.z),h=P(b.x,.4f,b.z);
                    var color=tint*(.54f+.116f*((i+2*j)%5));
                    Face(lo,l,hi,color*.92f);Face(hi,l,h,color);
                    Face(hi,h,P(.11f,rough?.92f:1.26f,0),j==2?Color.Lerp(tint,Color.white,.41f):color*1.22f);
                    Face(l,lo,P(0,-1,0),color*.65f);
                }
            }
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
            return mesh;
        }

        internal static RelicPickup Make(Vector3 at,string key)
        {
            string model=key==Supplies?Scrap:key;
            if(!clusters.TryGetValue(model,out var mesh) || !mesh)clusters[model]=mesh=Cluster(model);
            if(!surface)surface=new Material(Resources.Load<Shader>("RecallCrystal"));
            var item=new GameObject(key){layer=LayerMask.NameToLayer("Props")};
            item.transform.position=at;
            item.AddComponent<MeshFilter>().sharedMesh=mesh;
            var view=item.AddComponent<MeshRenderer>();
            view.sharedMaterial=surface;
            view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var hit=item.AddComponent<SphereCollider>();hit.radius=.205f;hit.isTrigger=true;
            var pickup=item.AddComponent<RelicPickup>();pickup.key=key;
            return pickup;
        }
    }

    internal sealed partial class CampaignInventory
    {
        internal bool Gather(Portion[] parts,string prefix="")
        {
            if(!FieldMaterials.Outside || Items==null || Open || !player.HandsFree || Hitstop.Paused)return false;
            var pouch=Items.pouch;
            foreach(var p in parts)
                if((long)pouch[p.kind]+Ledger.stock[p.kind]+p.count>int.MaxValue)return false;
            pouch.Adjust(parts,1);
            PlayerMessage.Show(prefix+"+"+Portion.List(parts)+"   ·   Carried");
            Chime();
            return true;
        }
    }
}
