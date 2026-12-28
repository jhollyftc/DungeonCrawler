using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    /// Render the destination room into the passage from the eye's off-axis viewpoint.
    /// Draw the room outside the level so its lights and the player's lights never overlap.
    [DefaultExecutionOrder(550)]
    internal sealed class RecallWindow : MonoBehaviour
    {
        const int Layer=31;
        const float Range=25, HalfWidth=1.095f, HalfHeight=1.585f;
        static readonly Vector3 Centre=Vector3.up*1.2f;
        static readonly Vector3 Stage=new(800,0,0);
        sealed class Group
        {
            internal Mesh mesh;
            internal Material surface;
            internal int part;
            internal readonly List<(Matrix4x4 pose,Bounds box,MaterialPropertyBlock properties)> pieces=new();
        }
        readonly Dictionary<(Mesh,Material,int),Group> groups=new();
        readonly Matrix4x4[] visible=new Matrix4x4[512];
        readonly Plane[] planes=new Plane[6];
        readonly List<Light> lights=new();
        Camera view;
        RenderTexture target;
        Material glass;
        CampaignWing nave;
        Quaternion facing;
        Vector3 shift;
        float opened;
        public void Open(Material face,CampaignWing wing,ExpeditionMemory memory)
        {
            glass=face;
            glass.SetFloat("_Window",0);
            opened=Time.time;
            var vis=FindAnyObjectByType<DungeonVisualizer>();
            if(!vis)return;
            bool home=memory==null;
            Vector3 origin;
            if(home){
                if(!wing){
                    if(!nave)nave=CampaignWing.PortalNave(vis);
                    wing=nave;
                }
                origin=wing.transform.TransformPoint(6,0,61.15f)+Centre;
                facing=Quaternion.LookRotation(-wing.transform.right);
            }else{
                origin=memory.feet+Centre;
                facing=Quaternion.Euler(0,memory.facing,0);
            }
            shift=Stage-origin;
            Transform root=home?wing.transform:vis.transform;
            // A detached nave is inactive as a whole. Still respect disabled props
            // and their lights beneath that root, just as in a connected Sanctuary.
            bool Visible(Transform item)
            {
                if(item.gameObject.activeInHierarchy)return true;
                if(!home || !nave || wing!=nave)return false;
                for(var t=item;t && t!=root;t=t.parent)
                    if(!t.gameObject.activeSelf)return false;
                return true;
            }
            if(!home)
                foreach(var instancer in vis.GetComponentsInChildren<InstancedDungeonRenderer>(true))
                    instancer.CollectPortalRoom(this,origin,Range);

            // Sample the actual generated meshes, including architecture culled from the player's grid.
            var culled=new HashSet<Renderer>();
            foreach(var culling in vis.GetComponentsInChildren<DungeonRendererCulling>(true))
                culling.CollectHidden(culled);
            var materials=new List<Material>();
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
                if((!r.enabled && !culled.Contains(r)) || r.shadowCastingMode==ShadowCastingMode.ShadowsOnly ||
                   !Visible(r.transform) || r.bounds.SqrDistance(origin)>Range*Range ||
                   !r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                   r.GetComponentInParent<SoulEffect>(true))continue;
                r.GetSharedMaterials(materials);
                // The fresco and ward lighting use a per-tile object-to-hall
                // transform. Preserve it when redrawing the room in portal space.
                MaterialPropertyBlock tile=null;
                if(materials.Count>0 && materials[0] && materials[0].HasProperty("_Panel") && r.HasPropertyBlock())
                {
                    tile=new MaterialPropertyBlock();
                    r.GetPropertyBlock(tile);
                }
                for(int i=0;i<Mathf.Min(materials.Count,filter.sharedMesh.subMeshCount);i++){
                    var mat=materials[i];
                    if(mat && mat!=glass)Add(filter.sharedMesh,mat,i,r.localToWorldMatrix,r.bounds,tile);
                }
            }
            if(groups.Count==0)return;
            target=new RenderTexture(496,718,24,RenderTextureFormat.DefaultHDR){
                name="Beyond the veil",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            target.Create();
            glass.SetTexture("_Beyond",target);
            view=new GameObject("Recall perspective",typeof(Camera)).GetComponent<Camera>();
            view.enabled=false;
            view.targetTexture=target;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color(.025f,.055f,.076f);
            view.allowMSAA=false;
            view.useOcclusionCulling=false;
            view.cullingMask=1<<Layer;
            var local=root.GetComponentsInChildren<Light>(true);
            System.Array.Sort(local,(a,b)=>((a.transform.position-origin).sqrMagnitude).CompareTo((b.transform.position-origin).sqrMagnitude));
            foreach(var src in local){
                if(src.type!=LightType.Point || !Visible(src.transform) || src.intensity<=0 || src.range<.7f ||
                    (src.transform.position-origin).sqrMagnitude>225)continue;
                Lamp(src.transform.position+shift,src.color,src.intensity,src.range);
                if(lights.Count>=16)break;
            }
            Lamp(Stage+Vector3.up*.25f+facing*Vector3.forward*.4f,new Color(.41f,.91f,.9f),9,7);
        }

        void Lamp(Vector3 pos,Color tint,float power,float radius)
        {
            var l=new GameObject("Veil light",typeof(Light)).GetComponent<Light>();
            l.transform.position=pos;
            l.type=LightType.Point;
            l.cullingMask=1<<Layer;
            l.shadows=LightShadows.None;
            l.color=tint;
            l.range=radius;
            l.intensity=power;
            l.enabled=false;
            lights.Add(l);
        }

        internal void Add(Mesh mesh,Material surface,int part,Matrix4x4 pose,Bounds box,MaterialPropertyBlock properties=null)
        {
            var key=(mesh,surface,part);
            if(!groups.TryGetValue(key,out var group)){
                group=new Group{mesh=mesh,surface=surface,part=part};
                groups.Add(key,group);
            }
            box.center+=shift;
            group.pieces.Add((Matrix4x4.Translate(shift)*pose,box,properties));
        }

        void LateUpdate()
        {
            if(!view || Time.timeScale<=0)return;
            var player=Camera.main;
            Vector3 here=transform.position+Centre;
            bool watch=player && (player.transform.position-here).sqrMagnitude<22*22;
            if(watch){
                GeometryUtility.CalculateFrustumPlanes(player,planes);
                watch=GeometryUtility.TestPlanesAABB(planes,new Bounds(here,new Vector3(2.3f,3.3f,2.3f)));
            }
            if(lights.Count>0 && lights[0].enabled!=watch){
                foreach(var lamp in lights)lamp.enabled=watch;
            }
            if(!watch)return;
            var eye=transform.InverseTransformPoint(player.transform.position)-Centre;
            float side=eye.z<=0?1:-1;
            float x=side*eye.x,y=eye.y,d=Mathf.Max(.035f,Mathf.Abs(eye.z));
            view.transform.SetPositionAndRotation(Stage+facing*new Vector3(x,y,-d),facing);
            // The portal itself is the near plane. Geometry between the virtual eye
            // and the plane must never occlude the room, even at a grazing angle.
            view.nearClipPlane=d;
            view.farClipPlane=d+Range;
            view.projectionMatrix=Matrix4x4.Frustum(-HalfWidth-x,HalfWidth-x,-HalfHeight-y,HalfHeight-y,d,d+Range);
            glass.SetFloat("_Side",side);
            glass.SetFloat("_Window",Mathf.SmoothStep(0,1,(Time.time-opened)*2.9f));
            GeometryUtility.CalculateFrustumPlanes(view,planes);
            foreach(var group in groups.Values){
                if(!group.mesh || !group.surface)continue;
                var rp=new RenderParams(group.surface){
                    layer=Layer,camera=view,receiveShadows=false,shadowCastingMode=ShadowCastingMode.Off};
                bool batch=group.pieces.Count>1 && group.surface.enableInstancing && SystemInfo.supportsInstancing;
                int count=0;
                foreach(var piece in group.pieces){
                    if(!GeometryUtility.TestPlanesAABB(planes,piece.box))continue;
                    if(!batch || piece.properties!=null){
                        var draw=rp;
                        draw.matProps=piece.properties;
                        Graphics.RenderMesh(draw,group.mesh,group.part,piece.pose);
                        continue;
                    }
                    visible[count++]=piece.pose;
                    if(count==visible.Length){
                        Graphics.RenderMeshInstanced(rp,group.mesh,group.part,visible,count);
                        count=0;
                    }
                }
                if(count>0)Graphics.RenderMeshInstanced(rp,group.mesh,group.part,visible,count);
            }
            // Render once before the player's camera samples the texture. Keep it out
            // of Unity's automatic camera list to avoid a second pass or a stale frame.
            view.Render();
        }

        void OnDisable()
        {
            if(view){view.enabled=false;view.targetTexture=null;Destroy(view.gameObject);}
            foreach(var lamp in lights)if(lamp){lamp.enabled=false;Destroy(lamp.gameObject);}
            lights.Clear();
            if(glass){glass.SetFloat("_Window",0);glass.SetTexture("_Beyond",null);}
            if(target){target.Release();Destroy(target);}
            groups.Clear();
        }
        void OnDestroy(){if(nave)Destroy(nave.gameObject);}
    }
}