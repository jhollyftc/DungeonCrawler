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
        const float Range=30;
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
        internal Camera ReviewCamera=>view;
        RenderTexture target;
        Material glass;
        AudioSource echo;
        Quaternion facing;
        Vector3 shift;
        internal bool standby;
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
                origin=wing.RecallPoint+Centre;
                facing=Quaternion.LookRotation(wing.RecallInward);
            }else{
                origin=memory.feet+Centre;
                facing=Quaternion.Euler(0,memory.facing,0);
            }
            shift=Stage-origin;
            Transform root=home?wing.transform:vis.transform;
            bool Visible(Transform item)=>item.gameObject.activeInHierarchy;
            if(!echo){
                echo=gameObject.AddComponent<AudioSource>();
                echo.spatialBlend=1;echo.dopplerLevel=0;echo.loop=true;echo.playOnAwake=false;
                echo.minDistance=1;echo.maxDistance=12;echo.rolloffMode=AudioRolloffMode.Linear;
                AudioBus.Route(echo,null);
            }
            echo.clip=Resources.Load<AudioClip>(home?"DungeonAtmosphere/Vigil1":"DungeonAtmosphere/Undercurrent");
            echo.volume=0;
            if(echo.clip)echo.Play();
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
            target=new RenderTexture(896,896,24,RenderTextureFormat.DefaultHDR){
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

        // One fixed mapping per mouth keeps opposite views distinct all the way around.
        internal static Quaternion PassageRotation(Transform mouth,Quaternion exit) =>
            exit*Quaternion.Inverse(mouth.rotation);

        void LateUpdate()
        {
            if(standby || !view || Time.timeScale<=0)return;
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
            float distance=player?Vector3.Distance(player.transform.position,here):100;
            echo.volume=Mathf.MoveTowards(echo.volume,.32f*Mathf.InverseLerp(9,1,distance),Time.deltaTime);
            if(!watch || distance>10 && (Time.frameCount&1)!=0)return;
            // A circular aperture can be viewed obliquely. Project its sight cone into
            // the far room, widening to full peripheral vision as the eye passes inside.
            var offset=player.transform.position-here;
            var turn=PassageRotation(transform,facing);
            var look=Quaternion.Slerp(player.transform.rotation,
                Quaternion.LookRotation(distance>.001f?-offset:player.transform.forward,Vector3.up),
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.32f,2.55f,distance)));
            view.transform.SetPositionAndRotation(Stage+turn*offset,turn*look);
            float angle=Mathf.Asin(Mathf.Clamp01(1.19f/Mathf.Max(distance,.001f)));
            float half=Mathf.Lerp(1.05f,Mathf.Min(1.05f,angle*1.82f),Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,3,distance)));
            view.fieldOfView=2*half*Mathf.Rad2Deg;
            view.aspect=1;
            view.nearClipPlane=Mathf.Max(.035f,distance-.09f);
            view.farClipPlane=distance+Range;
            float scale=.5f/Mathf.Tan(half);
            glass.SetVector("_RayX",look*Vector3.right*scale);
            glass.SetVector("_RayY",look*Vector3.up*scale);
            glass.SetVector("_Axis",look*Vector3.forward);
            glass.SetFloat("_Facing",Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.2f,.45f,
                Vector3.Dot(player.transform.forward,-offset.normalized)+Mathf.Max(0,distance-1.2f))));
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
            if(echo)echo.Stop();
            if(view){view.enabled=false;view.targetTexture=null;Destroy(view.gameObject);view=null;}
            foreach(var lamp in lights)if(lamp){lamp.enabled=false;Destroy(lamp.gameObject);}
            lights.Clear();
            if(glass){glass.SetFloat("_Window",0);glass.SetTexture("_Beyond",null);}
            if(target){target.Release();Destroy(target);target=null;}
            groups.Clear();
        }
        void OnDestroy(){OnDisable();}
    }
}