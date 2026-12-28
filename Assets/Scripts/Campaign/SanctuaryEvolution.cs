using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        // All art here is local to this copy of the Sanctuary, including recall views.
        Material pavement, mural, pigment;
        Transform refugeDoor, refugeRoom;
        readonly List<(Material material,float peak)> panes=new();
        readonly List<(Light lamp,float peak)> naveLights=new();
        readonly List<(Transform root,int clearAt,Vector3 scale)> neglect=new();
        readonly List<(RepairPart part,Light lamp,Transform leaves)> gardens=new();
        readonly Transform[] exhibits=new Transform[2];
        readonly string[] mounted=new string[2];
        Vector4 life,fromLife,toLife;
        int naveState=-1;
        float nextCheck, change, memoryAt;

        void PrepareNave()
        {
            var picture=Resources.Load<GameObject>("Undercroft/HoodedFlame");
            if(picture)
            {
                var painting=Place(picture,new Vector3(3,3.21f,Threshold+.26f));
                painting.name="The Hooded Flame";
                if(Application.isPlaying)
                {
                    // The second submesh is the inset canvas. Each copy of the
                    // hall (including the portal view) owns its own restoration.
                    var surface=painting.GetComponent<MeshRenderer>();
                    var materials=surface.sharedMaterials;
                    pigment=materials[1]=new Material(materials[1]);
                    finishes.Add(pigment);
                    surface.sharedMaterials=materials;
                    // Pick up the gilt above the two candle banks. Both washes
                    // follow the same repair curve as the light in the nave.
                    for(int side=-1;side<=1;side+=2)
                        SkyLight(Lamp(new Vector3(3+side*2.82f,5.03f,Threshold+2.46f),
                            new Color(1,.69f,.39f),.72f,5.1f));
                }
            }
            if(!Application.isPlaying)return;
            pavement=new Material(Resources.Load<Shader>("Undercroft/NaveLight"));
            finishes.Add(pavement);
            if(picture)return;
            // Retain the original projection for kits without the framed work.
            mural=new Material(pavement);
            mural.SetTexture("_Story",Resources.Load<Texture2D>("Undercroft/LastRefuge"));
            mural.SetFloat("_Panel",1);
            finishes.Add(mural);
        }

        void Trace(GameObject tile,Material finish)
        {
            // Reuse the exact stone surface, including the recessed mortar. Bake
            // tile-to-nave rather than world space so the whole wing can turn.
            foreach(var source in tile.GetComponentsInChildren<MeshFilter>())
            {
                if(!source.sharedMesh || !source.TryGetComponent<MeshRenderer>(out var stoneFace) || !stoneFace.enabled)continue;
                var o=new GameObject(finish==mural?"Fresco":"Window light",typeof(MeshFilter),typeof(MeshRenderer));
                o.transform.SetParent(source.transform,false);
                o.layer=source.gameObject.layer;
                o.GetComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                var r=o.GetComponent<MeshRenderer>();
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.receiveShadows=false;
                var materials=new Material[source.sharedMesh.subMeshCount];
                for(int n=0;n<materials.Length;n++)materials[n]=finish;
                r.sharedMaterials=materials;
                var props=new MaterialPropertyBlock();
                props.SetMatrix("_ToHall",transform.worldToLocalMatrix*source.transform.localToWorldMatrix);
                r.SetPropertyBlock(props);
            }
        }

        void SkyLight(Light lamp)=>naveLights.Add((lamp,lamp.intensity));

        void Glaze(GameObject tile)
        {
            foreach(var r in tile.GetComponentsInChildren<MeshRenderer>())
            {
                var surfaces=r.sharedMaterials;
                for(int i=0;i<surfaces.Length;i++)
                {
                    var old=surfaces[i];
                    if(!old || old.shader.name!="Custom/URP/TextureEmission")continue;
                    var pane=new Material(old);
                    surfaces[i]=pane;
                    finishes.Add(pane);
                    panes.Add((pane,pane.GetFloat("_EmissionIntensity")));
                }
                r.sharedMaterials=surfaces;
            }
        }

        void DressNave()
        {
            // Clear transient debris only. Authored pieces, including player
            // layout edits, keep their own transforms and visibility.
            for(int s=-1;s<=1;s+=2)
            for(int j=0;j<3;j++)
            {
                float x=3+s*4.47f, z=49.5f+6*j;
                var web=Put("Cobweb",x-s*.56f,4.91f,z+.47f,s>0?90:180);
                web.transform.localScale*=1.43f;
                neglect.Add((web.transform,j+1,web.transform.localScale));
                var spill=Put("Rubble_02",x-s*1.29f,.02f,z+.47f,s*37+j*80);
                spill.transform.localScale*=.75f+j*.12f;
                neglect.Add((spill.transform,j+1,spill.transform.localScale));
            }
            var leaf=Finish("Garden");
            foreach(var a in GetComponentsInChildren<CampaignAction>())
            {
                if(a.kind!=CampaignAction.Kind.Fixture)continue;
                var at=transform.InverseTransformPoint(a.transform.position);
                var dir=at.x<3?1:-1;
                var lamp=Lamp(new Vector3(at.x+.52f*dir,1.61f,at.z),
                    a.part==RepairPart.Wheel || a.part==RepairPart.Altar?Patina:Gold,1.83f,3.56f);
                var herbs=new GameObject("Herbs · "+a.name).transform;
                herbs.SetParent(transform,false);
                var sizeLocal=a.GetComponent<BoxCollider>().size*.5f;
                var direction=a.transform.InverseTransformDirection(transform.forward);
                var edge=Mathf.Abs(direction.x*a.transform.lossyScale.x)*sizeLocal.x+
                    Mathf.Abs(direction.z*a.transform.lossyScale.z)*sizeLocal.z;
                herbs.localPosition=new Vector3(at.x,.01f,at.z+(at.z<60?1:-1)*(edge+.18f));
                for(int i=-1;i<=1;i++)
                {
                    float size=i==0?.81f:.49f;
                    var t=Artwork(i==0?"Bracken":"Sedge",herbs.localPosition+new Vector3(.32f*i,0,.1f*i),36+73*i,size,leaf);
                    t.position+=Vector3.up*(transform.position.y-t.GetComponentInChildren<MeshRenderer>().bounds.min.y-.02f);
                    t.SetParent(herbs,true);
                }
                gardens.Add((a.part,lamp,herbs));
            }
            for(int i=0;i<2;i++)
            {
                var hook=new GameObject(i==0?"Left exhibit":"Right exhibit").transform;
                hook.SetParent(transform,false);
                hook.localPosition=new Vector3(i==0?-.58f:6.58f,1.64f,61.5f);
                hook.localRotation=Quaternion.Euler(0,i==0?-90:90,0);
                exhibits[i]=hook;
                Lamp(hook.localPosition+hook.localRotation*new Vector3(0,.66f,-.78f),Gold,1.31f,2.61f).transform.SetParent(hook,true);
            }
            RefreshNave(true);
        }

        void MountExhibit(int index,Possession item)
        {
            var hook=exhibits[index];
            if(item.id==mounted[index] && hook.gameObject.activeSelf==!item.Empty)return;
            var source=CampaignInventory.DisplaySource(item);
            var old=hook.GetComponentInChildren<MeshFilter>(true);
            if(old)Destroy(old.gameObject);
            mounted[index]=item.id;
            hook.gameObject.SetActive(source);
            if(!source)return;
            var mesh=source.sharedMesh;
            var bounds=mesh.bounds;
            var span=Mathf.Max(bounds.size.z,Mathf.Max(bounds.size.y,Mathf.Max(bounds.size.x,.01f)));
            var t=new GameObject(item.Label,typeof(MeshRenderer),typeof(MeshFilter)).transform;
            t.SetParent(hook,false);
            t.localScale=Vector3.one*Mathf.Clamp(1.78f/span,.56f,1.65f);
            // The grip runs along Z. Show the broad face of a blade or bow.
            var facing=Quaternion.LookRotation(Vector3.down,Vector3.forward);
            if(bounds.size.y>bounds.size.x)facing*=Quaternion.AngleAxis(90,Vector3.forward);
            t.localRotation=facing;
            t.localPosition=-(t.localRotation*bounds.center)*t.localScale.x;
            t.GetComponent<MeshFilter>().sharedMesh=mesh;
            var surface=t.GetComponent<MeshRenderer>();
            surface.sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials;
            Craftsmanship.Finish(surface,item.make,item.Restored);
        }

        void RefreshNave(bool initial)
        {
            bool bound=Campaign.Run?.Bound==true;
            int count=bound?Restoration.Count:0;
            bool full=count==Restoration.Total, restored=count>=Restoration.DisplayAt;
            var g=Campaign.Run?.gear;
            MountExhibit(0,restored?g.Exhibit(g.westDisplay):default);
            MountExhibit(1,restored?g.Exhibit(g.eastDisplay):default);
            // Repairs are permanent within one campaign.
            int stage=bound?count:-1;
            if(!initial && stage==naveState)return;
            bool repaired=!initial && count>0 && count>naveState;
            naveState=stage;
            fromLife=life;
            toLife=new Vector4(bound?1:0,(float)count/Restoration.Total,restored?1:0,full?1:0);
            foreach(var (part,lamp,herbs) in gardens)
            {
                bool fitted=bound && part.Installed();
                lamp.gameObject.SetActive(fitted);
                herbs.gameObject.SetActive(fitted && restored);
            }
            refugeRoom.gameObject.SetActive(full);
            if(repaired)
            {
                var at=transform.TransformPoint(3,2,65);
                DawnSeals.Sound(at,"Undercroft/Vow",.21f,.91f+count*.03f);
                if(full)
                {
                    DawnSeals.Sound(transform.TransformPoint(3,1,70),"Undercroft/Masonry",.63f,.82f);
                    PlayerMessage.Show("Sanctuary consecrated   ·   Stone shifts beneath the rose window.");
                }
                else if(count==Restoration.DisplayAt)PlayerMessage.Show("Sanctuary restored   ·   Choose weapons to display from the chest.");
                BindingShrine.Scatter(transform,at,full?Gold:Patina,.77f);
            }
            change=initial?1:0;
            Illuminate(initial?toLife:fromLife);
        }

        void Illuminate(Vector4 v)
        {
            life=v;
            foreach(var (root,clearAt,scale) in neglect)
            {
                float remaining=Mathf.Clamp01(clearAt-v.y*Restoration.Total);
                root.gameObject.SetActive(remaining>.001f);
                root.localScale=scale*remaining;
            }
            float light=.11f+.26f*v.x+.5f*v.y+.31f*v.z+.11f*v.w;
            foreach(var (lamp,peak) in naveLights)if(lamp)lamp.intensity=peak*light;
            foreach(var (pane,peak) in panes)pane.SetFloat("_EmissionIntensity",peak*(.035f+.12f*v.x+.41f*v.y+.62f*v.z));
            window.SetFloat("_Mending",Mathf.Min(1,.156f+.265f*v.x+.49f*v.y+.27f*v.z));
            window.SetFloat("_Vow",v.w);
            pavement.SetVector("_Life",v);
            if(mural)mural.SetVector("_Life",v);
            if(pigment)
            {
                float restored=.16f*v.x+.55f*v.y+.29f*v.w;
                pigment.SetColor("_BaseColor",Color.Lerp(new Color(.66f,.61f,.54f),Color.white,restored));
                // Use the painting itself as the mask, preserving its darks.
                pigment.SetColor("_EmissionColor",new Color(1,.84f,.63f)*(.055f+.17f*restored+.19f*v.w));
            }
            foreach(var (_,_,leaves) in gardens)
                if(leaves.gameObject.activeSelf)leaves.localScale=Vector3.one*Mathf.Max(.001f,v.z);
            refugeDoor.localPosition=Vector3.down*(3.44f*v.w);
        }

        void Update()
        {
            if(!pavement || Campaign.Run==null)return;
            if(Time.unscaledTime>=nextCheck)
            {
                nextCheck=Time.unscaledTime+.2f;
                RefreshNave(false);
            }
            if(change<1)
            {
                change=Mathf.Min(1,change+Time.deltaTime/2.6f);
                Illuminate(Vector4.Lerp(fromLife,toLife,Mathf.SmoothStep(0,1,change)));
            }
            if(life.w>=1 && Time.time>=memoryAt)
            {
                memoryAt=Time.time+3;
                var eye=Camera.main;
                if(!eye || !Inside(eye.transform.position))return;
                var p=transform.InverseTransformPoint(eye.transform.position);
                if(p.z<70.6f || p.z>76.5f || Mathf.Abs(p.x-3)>4.5f)return;
                DawnSeals.Sound(transform.TransformPoint(6,1.25f,74),"Undercroft/SmithBlow",.18f,.79f);
                memoryAt=float.PositiveInfinity;
            }
        }

        void Refuge()
        {
            // The original centre course and its collision slab travel together.
            refugeDoor=new GameObject("The hidden lintel").transform;
            refugeDoor.SetParent(transform,false);
            Put("Wall_Basic_P",3,1.5f,70.5f,180).transform.SetParent(refugeDoor,true);
            Block("Apse",new Vector3(3,1.5f,70.5f),new Vector3(3,3,.36f)).transform.SetParent(refugeDoor,true);
            refugeRoom=new GameObject("Last refuge").transform;
            refugeRoom.SetParent(transform,false);
            int first=transform.childCount;
            Put("Archway_Stone_Doorway_P",3,1.5f,70.59f,180);
            for(int s=-1;s<=1;s+=2)
            {
                Block("Jamb",new Vector3(3+s*1.23f,1.5f,70.59f),new Vector3(.54f,3,.68f));
                Block("Shelter",new Vector3(3+s*4.5f,1.5f,73.5f),new Vector3(.36f,3,6));
                for(int j=0;j<2;j++)
                    Put(j==1?"Wall_Candles_04_P":"Wall_Basic_P",3+s*4.5f,1.5f,72+j*3,-90*s);
                Put("Wall_Basic_P",3+s*3,1.5f,70.74f,0);
                Cot(3+s*3.26f,72.77f,90*s);
                Put("Ivy_Vines_02",3+s*4.24f,2.88f,72.23f,-90*s);
                Lamp(new Vector3(3+s*3.4f,1.72f,74.93f),Gold,2.82f,4.41f);
            }
            Block("Pavement",new Vector3(3,-.11f,73.5f),new Vector3(9,.22f,6));
            Block("Vault",new Vector3(3,3.1f,73.5f),new Vector3(9,.2f,6));
            Block("Shelter",new Vector3(3,1.5f,76.5f),new Vector3(9,3,.36f));
            for(int i=0;i<3;i++)
            {
                for(int j=0;j<2;j++)
                {
                    var p=new Vector3(3*i,0,72+j*3);
                    Place(kit.floorPrefabs[0],p+kit.floorOffset+kit.globalVisualOffset);
                    Place(kit.ceilingPrefabs[0],p+Vector3.up*3+kit.ceilingOffset+kit.globalVisualOffset);
                }
                Put(i==1?"Wall_Shrine_Generic_P":"Wall_Basic_P",3*i,1.5f,76.5f,180);
            }
            Put("StudyDesk_Prefab",3,.035f,75.3f,180);
            Target("Read the worn inscription",new Vector3(3,.56f,75.3f),new Vector3(2.05f,1.12f,1.12f),
                CampaignAction.Kind.Ruin,"“Two children under each blanket. I kept the stair until the last was safe.”");
            Lamp(new Vector3(2.37f,1.61f,74.88f),Gold,1.32f,2.36f);
            Put("Shelf_w_webs",.49f,.02f,76.16f,180,true);
            Lamp(new Vector3(3,2.12f,74.08f),Patina,3.81f,5.94f);
            Lamp(new Vector3(3,1.94f,70.18f),Gold,3.08f,4.6f);
            while(transform.childCount>first)transform.GetChild(first).SetParent(refugeRoom,true);
        }
    }
}
