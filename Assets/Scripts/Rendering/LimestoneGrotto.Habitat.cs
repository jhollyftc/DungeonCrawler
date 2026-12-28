using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        Mesh motes;
        Material sporeMaterial,caps,amber,crystal;
        readonly List<(MeshFilter filter, Mesh near, Mesh far, Vector3 center, float radius)> colonies=new();
        float nextDetail;

        void UpdateColonies(Camera cam)
        {
            if(!shown || Time.unscaledTime<nextDetail)return;
            nextDetail=Time.unscaledTime+.1f;
            var eye=cam.transform.position;
            // Projected size keeps the original geometry when the player
            // approaches or zooms. Hysteresis prevents swaps during head bob.
            float projection=Abs(cam.projectionMatrix.m11)*QualitySettings.lodBias;
            foreach(var c in colonies){
                bool far=c.filter.sharedMesh==c.far;
                float range=c.radius*projection*(far?6:7);
                bool distant=(eye-c.center).sqrMagnitude>range*range;
                if(far!=distant)c.filter.sharedMesh=distant?c.far:c.near;
            }
        }
        readonly Dictionary<Material,Material> relics=new();
        void ReleaseHabitat()
        {
            foreach(var m in relics.Values)Destroy(m);
            Destroy(motes);Destroy(sporeMaterial);Destroy(caps);Destroy(amber);Destroy(crystal);
        }

        void DressCavern(MeshCollider stone)
        {
            void Atmosphere(Material material){
                Vector4 axis=transform.forward;
                axis.w=transform.position.y;
                material.SetVector("_CaveAxis",axis);
                material.SetFloat("_CaveStart",Vector3.Dot(transform.position,transform.forward));
            }
            Atmosphere(rock);
            if(river)Atmosphere(river);
            var art=Resources.Load<GrottoCollection>("GrottoCollection");
            if(!art)return;
            var capLod=Resources.Load<Mesh>("GlowcapsDistant");
            var gemLod=Resources.Load<Mesh>("AzuriteDistant");
            var outcrop=transform.Find("Calcite curtains").GetComponent<MeshCollider>();
            var rng=new System.Random(3973+RoundToInt(seed*50)+variant);
            float R(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            Material Glow(GameObject model,Color emission,Color tint){
                var m=new Material(model.GetComponent<MeshRenderer>().sharedMaterial);
                Atmosphere(m);
                m.SetFloat("_GrottoAir",1);
                m.SetFloat("_OutlineWidth",.0023f);
                m.SetColor("_EmissionColor",emission);
                m.SetColor("_BaseColor",tint);
                return m;
            }
            caps=Glow(art.caps,new Color(.42f,6.3f,4.5f),new Color(.78f,1,.75f));
            amber=Glow(art.caps,new Color(5.8f,1.8f,.25f),new Color(1,.74f,.5f));
            crystal=Glow(art.azurite,new Color(.4f,2.1f,4.2f),new Color(.76f,.84f,1));

            // Project onto this cave only. The deposits and the shell share the
            // same coordinate frame; an overhang can obscure the nominal floor.
            bool Seat(Vector3 p,out Vector3 foot,out Vector3 up){
                var ray=new Ray(transform.TransformPoint(new Vector3(p.x,Ground(p.x,p.z)+1.65f,p.z)),Vector3.down);
                bool found=stone.Raycast(ray,out var hit,2.9f);
                if(outcrop.Raycast(ray,out var shelf,found?hit.distance:2.9f)){
                    found=true;hit=shelf;
                }
                foot=transform.InverseTransformPoint(hit.point);
                up=transform.InverseTransformDirection(hit.normal);
                return found && up.y>.71f && (Bank(p.x*Hand,p.z)<-.45f || foot.y>Level(p.z)+.055f);
            }
            var root=new GameObject("The lost survey").transform;
            root.SetParent(transform,false);
            // Only reuse the visual parts. Story prefabs can also contain
            // interaction scripts and pickups which require their regular hosts.
            Transform Model(string label,MeshFilter src,Material[] mats,Vector3 at,Quaternion turn,Vector3 scale){
                var go=new GameObject(label);
                go.transform.SetParent(root,false);
                go.transform.localPosition=at;
                go.transform.localRotation=turn;
                go.transform.localScale=scale;
                go.AddComponent<MeshFilter>().sharedMesh=src.sharedMesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=mats;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                return go.transform;
            }
            var used=new List<(Vector3 p,float r)>();
            bool Clear(Vector3 p,float radius){
                foreach(var item in used)
                    if((p-item.p).sqrMagnitude<(radius+item.r)*(radius+item.r))return false;
                return true;
            }
            void Bounce(Vector3 p,Color color,float range,float power){
                Lamp(p.x*Hand,p.y,p.z,range,power,color);
            }
            void Remains(GameObject kit,Vector3 goal,float yaw){
                for(int j=0;j<32;j++){
                    var point=goal+new Vector3(R(-1,1),0,R(-1,1));
                    if(Clearance(point)<.25f || !Seat(point,out var center,out var normal) ||
                       normal.y<.94f || !Clear(center,1.6f))continue;
                    var heading=Quaternion.Euler(0,yaw,0);
                    int placed=0;
                    void Prop(GameObject source,Vector3 offset,float width){
                        var src=source.GetComponentInChildren<MeshFilter>();
                        if(!src || !src.sharedMesh || !src.TryGetComponent<MeshRenderer>(out var renderer))return;
                        Vector3 target=center+heading*offset;
                        if(!Seat(target,out var at,out var axis) || Abs(at.y-center.y)>.37f || axis.y<.83f)return;
                        var rot=Quaternion.FromToRotation(Vector3.up,axis)*heading*src.transform.rotation;
                        if(source==art.hammer)rot=Quaternion.AngleAxis(90,heading*Vector3.forward)*rot;
                        var bounds=src.sharedMesh.bounds;
                        var scale=src.transform.lossyScale;
                        var s=Vector3.Scale(bounds.size,scale);
                        if(width>0)scale*=width/Max(.001f,Max(Abs(s.x),Max(Abs(s.z),Abs(s.y))));
                        var e=Vector3.Scale(bounds.extents,scale);
                        var localUp=Quaternion.Inverse(rot)*axis;
                        float bottom=Abs(localUp.x*e.x)+Abs(localUp.y*e.y)+Abs(localUp.z*e.z);
                        // Respect the authored ground pivot for assembled story pieces.
                        var pos=width==0 ? at+axis*(offset.y-.012f)
                            : at+axis*(bottom-.018f)-rot*Vector3.Scale(bounds.center,scale);
                        var mats=renderer.sharedMaterials;
                        for(int i=0;i<mats.Length;i++){
                            var original=mats[i];
                            if(!original||!original.HasProperty("_GrottoAir"))continue;
                            if(!relics.TryGetValue(original,out var copy)){
                                copy=new Material(original);
                                Atmosphere(copy);
                                copy.SetFloat("_GrottoAir",source==art.lantern?2:1);
                                if(source==art.lantern)
                                    copy.SetVector("_LanternBand",new Vector4(bounds.min.z,1f/bounds.size.z,0,0));
                                copy.SetFloat("_OutlineWidth",.0025f);
                                relics.Add(original,copy);
                            }
                            mats[i]=copy;
                        }
                        Model("Abandoned "+source.name,src,mats,pos,rot,scale);
                        if(source==art.lantern)Bounce(at+axis*.39f,new Color(1,.45f,.12f),4.1f,4.2f);
                        placed++;
                    }
                    foreach(Transform child in kit.transform)
                        if(child.name!="LostTome")Prop(child.gameObject,child.localPosition,0);
                    if(placed<1)continue;
                    used.Add((center,1.5f));
                    camps.Add(center);
                    surveySites.Add((center,Feature.Camp));
                    Prop(art.hammer,new Vector3(.12f,0,-.56f),.66f);
                    Prop(art.lantern,kit==art.camp?new Vector3(.73f,0,.07f):Vector3.zero,.53f);
                    break;
                }
            }
            if(Generated){
                Vector2 perch=path[path.Length-3];
                Remains(art.expedition,new Vector3((perch.x+1.65f)*Hand,0,perch.y),Hand*32);
                var refuge=path[path.Length-5];
                Remains(art.camp,new Vector3((refuge.x+1.9f)*Hand,0,refuge.y),Hand*-66);
            }else{
                Remains(art.expedition,new Vector3(3.23f*Hand,0,11.6f),Hand*32);
                Remains(art.camp,new Vector3(-4.66f*Hand,0,19.6f),Hand*-66);
            }

            var verts=new List<Vector3>();
            var uv=new List<Vector4>();
            var indices=new List<int>();
            // One batched mesh. Kinds 0-1 drift, 2-4 scatter light, 5 clings to rock.
            void Sprite(Vector3 p,float sizeOrPhase,float kind){
                int k=verts.Count;
                for(int corner=0;corner<4;corner++){
                    verts.Add(p);
                    uv.Add(new Vector4(corner%2*2-1,corner/2*2-1,sizeOrPhase,kind));
                }
                indices.Add(k);indices.Add(k+2);indices.Add(k+1);
                indices.Add(k+1);indices.Add(k+2);indices.Add(k+3);
            }
            void Colony(float x,float z,bool gem,bool lit,bool gold=false){
                float size=gem?R(1.85f,2.72f):R(.83f,1.27f);
                Vector3 anchor=new Vector3(x*Hand,0,z);
                for(int j=0;j<32;j++){
                    Vector3 test=anchor+new Vector3(R(-1.24f,1.24f),0,R(-1.42f,1.42f));
                    if(!Seat(test,out var at,out var axis) || !Clear(at,size*.42f))continue;
                    if(Clearance(at)<(gem?.18f:-.38f))continue;
                    if (gem) resonators.Add(at);
                    var prefab=gem?art.azurite:art.caps;
                    var mat=gem?crystal:gold?amber:caps;
                    var src=prefab.GetComponent<MeshFilter>();
                    void Plant(Vector3 spot,Vector3 slope,float scale){
                        var turn=Quaternion.FromToRotation(Vector3.up,slope)*Quaternion.Euler(0,R(0,360),0);
                        var plant=Model(gem?"Azurite seam":"Glowcap colony",src,new[]{mat},spot-slope*(scale*.056f),
                              turn,new Vector3(scale,scale*R(.91f,1.38f),scale));
                        var lod=gem?gemLod:capLod;
                        if(lod && (gem || !Campaign.Active)){
                            var b=src.sharedMesh.bounds;
                            colonies.Add((plant.GetComponent<MeshFilter>(),src.sharedMesh,lod,plant.TransformPoint(b.center),
                                Vector3.Scale(b.extents,plant.lossyScale).magnitude));
                        }
                        used.Add((spot,scale*.34f));
                    }
                    Plant(at,axis,size);
                    if(gem)seams.Add(root.GetChild(root.childCount-1).GetComponent<MeshRenderer>());
                    else if(at.z>11 && at.z<26)blooms.Add(root.GetChild(root.childCount-1).GetComponent<MeshRenderer>());
                    for(int k=0;k<3;k++){
                        float a=R(0,2*PI),r=size*R(.44f,.89f),scale=size*R(.27f,.59f);
                        Vector3 q=at+new Vector3(Cos(a)*r,0,Sin(a)*r);
                        if(Clearance(q)<-.52f || !Seat(q,out var foot,out var up) || Abs(foot.y-at.y)>.4f ||
                           !Clear(foot,scale*.22f))continue;
                        Plant(foot,up,scale);
                    }
                    if(!gem)for(int i=0;i<17;i++)Sprite(at,R(0,32),gold?1:0);
                    Vector3 core=at+axis*size*(gem?.32f:.39f);
                    Sprite(core,size,gem?4:gold?3:2);
                    if(lit)surveySites.Add((at,gem?Feature.Crystal:Feature.Caps));
                    Bounce(core+axis*.25f,gem?new Color(.085f,.47f,1):gold?
                        new Color(1,.38f,.085f):new Color(.08f,1,.64f),
                        gem?7.5f:lit?5.6f:3.8f,gem?8.1f:lit?3.8f:1.55f);
                    break;
                }
            }

            if(Generated){
                Colony(Course(SpringZ)-1.4f,SpringZ+2.45f,true,true);
                Colony(Course(PoolZ)-4.75f,PoolZ,true,true);
                Colony(1.9f,7.65f,false,true);
                if(Layout==CavernType.Ravine)Colony(6.75f,19,true,true);
                if(Layout==CavernType.Cathedral){
                    Colony(5.3f,17.3f,true,true);
                    Colony(-5,18.7f,false,true);
                }
                for(int i=1;i<path.Length-1;i++){
                    Vector2 p=path[i];
                    if(i>3 && p==path[i-2])continue;
                    bool gem=Layout==CavernType.Gallery || i%3==0;
                    float side=p.x<Course(p.y)?-1:1;
                    float offset=Max(1.58f,Width(p.y)+.7f-Abs(p.x-Course(p.y)));
                    Colony(p.x+side*offset,p.y,gem,true,!gem && i%4==0);
                }
            }else{
                Colony(-2.35f,8,false,true);
                Colony(2.23f,8.7f,false,false,true);
                Colony(-7.2f,14.1f,true,true);
                Colony(-3.6f,14,false,false);
                Colony(.21f,16,false,true,true);
                Colony(4.38f,18,true,false);
                Colony(-3.91f,22,false,true);
                Colony(1.33f,22.4f,true,true);
                Colony(6.58f,24.8f,false,false,true);
                Colony(8.7f,28.2f,true,true);
                Colony(1,29,false,true);
                Colony(6.8f,30.7f,false,false);
                Colony(8.6f,14.5f,false,false);
            }
            if(trollDen){
                Colony(-8.2f,26.4f,true,true);
                Colony(-11.6f,32.2f,false,true,true);
            }
            // Trace up from free space so the lights follow the generated roof,
            // including the undersides of the calcite curtains.
            void Glowworms(float x,float z){
                Vector3 source=new Vector3(x*Hand,Level(z)+2.6f,z);
                Vector3 first=default;
                int count=0;
                for(int i=0;i<48;i++){
                    float a=R(0,2*PI),r=R(0,1);
                    Vector3 from=source+new Vector3(2.55f*Cos(a)*r,0,1.28f*Sin(a)*r);
                    from.y=Max(from.y,Ground(from.x,from.z)+1.7f);
                    var ray=new Ray(transform.TransformPoint(from),Vector3.up);
                    if(!stone.Raycast(ray,out var hit,16))continue;
                    if(outcrop.Raycast(ray,out var crust,hit.distance))hit=crust;
                    if(hit.distance<1.2f||hit.normal.y>-.22f)continue;
                    Vector3 anchor=transform.InverseTransformPoint(hit.point)-Vector3.up*.06f;
                    if(count++==0)first=anchor;
                    float phase=R(0,32);
                    Sprite(anchor,phase,5);
                    if(R(0,1)<.33f){
                        int beads=rng.Next(2,7);
                        for(int j=1;j<=beads;j++)Sprite(anchor-Vector3.up*(j*.095f),phase+.035f*j,5);
                    }
                }
                if(count>=6)Bounce(first-Vector3.up*.78f,new Color(.11f,.76f,1),6.8f,5.6f);
            }
            if(Layout==CavernType.Cathedral){
                Glowworms(1,15);
                Glowworms(5.5f,22);
            }
            Glowworms(.55f,10.8f);
            Glowworms(-4.4f,15.5f);
            if(Generated){
                var node=path[path.Length-4];
                Glowworms(node.x,node.y);
                if(Layout==CavernType.Chambers || Layout==CavernType.Gallery)Glowworms(path[5].x,path[5].y);
            }else Glowworms(6.8f,19.4f);
            Glowworms(-.85f,24.8f);
            Glowworms(5.2f,29.7f);
            if(verts.Count==0)return;
            motes=new Mesh{name="Drifting spores"};
            motes.SetVertices(verts);motes.SetUVs(0,uv);motes.SetTriangles(indices,0);
            var b=motes.bounds;b.Expand(4);motes.bounds=b;
            sporeMaterial=new Material(Resources.Load<Shader>("GrottoSpores"));
            var cloud=new GameObject("Spore clouds");
            cloud.transform.SetParent(root,false);
            cloud.AddComponent<MeshFilter>().sharedMesh=motes;
            var mr=cloud.AddComponent<MeshRenderer>();
            mr.sharedMaterial=sporeMaterial;mr.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
}
