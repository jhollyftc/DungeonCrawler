#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        void ReviewProfiles(string folder,int d)
        {
            var profiles=FindObjectsByType<CreatureProfile>();
            Check(profiles.Length>0 && profiles.All(p=>p.Size>=.89f && p.Size<=1.13f && p.Tint.a>0),"spawned profiles "+profiles.Length);
            foreach(var group in profiles.GroupBy(p=>p.GetComponent<KoboldBodyLanguage>()?"Kobold":p.GetComponent<SlimeBodyLanguage>()?"Slime":"Skeleton"))
            {
                var sorted=group.OrderBy(p=>p.Size).ToArray();
                Check(sorted.Length<2 || sorted.First().Size!=sorted.Last().Size,group.Key+" mix "+sorted.Length);
                foreach(var p in new[]{sorted.First(),sorted[sorted.Length/2],sorted.Last()}.Distinct())
                {
                    var t=p.transform;
                    var rig=t.Find("Armature");
                    var skins=t.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    var props=new MaterialPropertyBlock();
                    skins[0].GetPropertyBlock(props);
                    Check(props.HasColor("_BaseColor") || props.HasColor("_BoneTint") || props.HasColor("_KoboldSkinTint"),group.Key+" tint "+skins[0].sharedMaterial.name+" size "+p.Size+" rig "+(rig?rig.localScale:Vector3.zero));
                    if(group.Key=="Kobold"){
                        var body=p.GetComponent<KoboldBodyLanguage>().skin;
                        body.GetPropertyBlock(props);
                        Check(props.HasColor("_KoboldSkinTint") && !props.HasColor("_BaseColor"),"separate scales and clothing");
                        body.GetPropertyBlock(props,1);
                        Check(props.HasColor("_IrisTint") && Mathf.Abs(body.bones[0].localScale.x-p.Size)<.001f,"kobold stature and eyes");
                    }
                    var renderers=t.GetComponentsInChildren<Renderer>();
                    var layers=renderers.Select(r=>r.gameObject.layer).ToArray();
                    var flags=renderers.Select(r=>r.forceRenderingOff).ToArray();
                    foreach(var r in renderers){r.gameObject.layer=30;r.forceRenderingOff=false;}
                    var view=new GameObject("Profile").AddComponent<Camera>();
                    view.cullingMask=1<<30;view.clearFlags=CameraClearFlags.SolidColor;
                    view.backgroundColor=new Color(.12f,.13f,.16f);view.fieldOfView=39;
                    var texture=new RenderTexture(512,512,24);
                    view.targetTexture=texture;
                    var point=new GameObject("Profile key").AddComponent<Light>();
                    point.type=LightType.Point;point.range=5;point.intensity=5;point.cullingMask=1<<30;
                    float h=group.Key=="Slime"?.75f:group.Key=="Skeleton"?1f:.79f;
                    var focus=t.position+Vector3.up*h;
                    view.transform.position=focus+t.forward*3.36f*h+Vector3.up*.23f;
                    view.transform.LookAt(focus);
                    point.transform.position=focus+t.forward*1.48f-t.right*.72f+Vector3.up*.82f;
                    view.Render();
                    Capture(view,Path.Combine(folder,group.Key+d+"_"+System.Array.IndexOf(sorted,p)));
                    for(int j=0;j<renderers.Length;j++){renderers[j].gameObject.layer=layers[j];renderers[j].forceRenderingOff=flags[j];}
                    view.targetTexture=null;texture.Release();Destroy(texture);Destroy(view.gameObject);Destroy(point.gameObject);
                }
            }
        }
        // Transfer only appearance to the same posed subject, keeping the gear,
        // camera, expression and lighting fixed for an honest silhouette comparison.
        static IEnumerator CompareProfiles(GoblinBodyLanguage[] mobs,SkinnedMeshRenderer skin,SkinnedMeshRenderer plates,
            Transform subject,Camera cam,Light key,Light rim,string path,bool baseline)
        {
            var armature=subject.Find("Armature");
            var originalScale=armature.localScale;
            var oldBody=new MaterialPropertyBlock();
            var oldEye=new MaterialPropertyBlock();
            var oldArmor=new MaterialPropertyBlock();
            skin.GetPropertyBlock(oldBody,0);skin.GetPropertyBlock(oldEye,1);plates.GetPropertyBlock(oldArmor,0);
            var slots=new[]{"EarL","EarR","Nose","Chin","TuskL","TuskR"}
                .Select(n=>skin.sharedMesh.GetBlendShapeIndex("Profile"+n)).ToArray();
            var weights=slots.Select(i=>skin.GetBlendShapeWeight(i)).ToArray();
            // Advance one render frame for each new GPU skin, keeping game time still.
            float speed=Time.timeScale;
            Time.timeScale=0;
            var bones=armature.GetComponentsInChildren<Transform>();
            var pose=bones.Select(t=>(t.localPosition,t.localRotation)).ToArray();
            var samples=mobs.OrderBy(g=>g.GetComponent<GoblinProfile>().Size).ToArray();
            const int count=6,width=344,height=496;
            var row=new Texture2D(width*count,height,TextureFormat.RGB24,false);
            var oldTarget=cam.targetTexture;
            var rt=new RenderTexture(width,height,24);
            var active=RenderTexture.active;
            cam.targetTexture=rt;
            var center=subject.position+Vector3.up*.68f;
            cam.transform.position=center+subject.forward*2.39f+Vector3.up*.13f;
            cam.transform.LookAt(center);
            key.transform.position=center+subject.forward*1.1f-subject.right*.68f+Vector3.up*1.18f;
            rim.transform.position=center-subject.forward*.79f+subject.right*.83f+Vector3.up*.88f;
            var block=new MaterialPropertyBlock();
            for(int k=0;k<count;k++){
                var example=samples[Mathf.RoundToInt((samples.Length-1)*k/(count-1f))];
                var from=example.GetComponent<GoblinFace>().skin;
                var iron=from.transform.Find("Riveted armor").GetComponent<Renderer>();
                var profile=example.GetComponent<GoblinProfile>();
                armature.localScale=Vector3.one*(baseline?1+.1f*Mathf.InverseLerp(GoblinProfile.MinSize,GoblinProfile.MaxSize,profile.Size):profile.Size);
                if(from==skin){
                    skin.SetPropertyBlock(oldBody,0);skin.SetPropertyBlock(oldEye,1);plates.SetPropertyBlock(oldArmor,0);
                }else{
                    for(int slot=0;slot<2;slot++){from.GetPropertyBlock(block,slot);skin.SetPropertyBlock(block,slot);}
                    iron.GetPropertyBlock(block,0);plates.SetPropertyBlock(block,0);
                }
                for(int j=0;j<slots.Length;j++)skin.SetBlendShapeWeight(slots[j],(baseline?1/GoblinProfile.FeatureStrength:1)*(from==skin?weights[j]:from.GetBlendShapeWeight(slots[j])));
                yield return null;
                for(int j=0;j<bones.Length;j++)bones[j].SetLocalPositionAndRotation(pose[j].localPosition,pose[j].localRotation);
                skin.enabled=plates.enabled=true;
                skin.forceRenderingOff=plates.forceRenderingOff=false;
                cam.Render();
                RenderTexture.active=rt;
                row.ReadPixels(new Rect(0,0,width,height),k*width,0);
            }
            row.Apply();
            File.WriteAllBytes(path+".jpg",row.EncodeToJPG(95));
            RenderTexture.active=active;cam.targetTexture=oldTarget;
            Destroy(row);rt.Release();Destroy(rt);
            Time.timeScale=speed;
            armature.localScale=originalScale;
            skin.SetPropertyBlock(oldBody,0);skin.SetPropertyBlock(oldEye,1);plates.SetPropertyBlock(oldArmor,0);
            for(int j=0;j<slots.Length;j++)skin.SetBlendShapeWeight(slots[j],weights[j]);
        }
        IEnumerator IronReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;Time.timeScale=1;
            yield return new WaitForSecondsRealtime(1);
            var folder=Path.Combine(Root,"Logs/IronReview");
            Directory.CreateDirectory(folder);
            FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST DUNGEON").onClick.Invoke();
            yield return null;
            FindAnyObjectByType<UnityEngine.UI.InputField>().text="13037";
            for(int i=2;i<10;i++)Button("+").onClick.Invoke();
            Button("ENTER DUNGEON").onClick.Invoke();
            int last=10;
            bool checkGear=System.Environment.GetCommandLineArgs().Contains("-fieldReview");
            WeaponRoll prior=default;
            foreach(int d in checkGear?new[]{10,2,4,7,11,14,17,20}:new[]{10,7,4,3})
            {
                if(d!=10)Check(FloorTransition.Begin(last,d,13037+d,.05f),"travel to "+d);
                last=d;
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSecondsRealtime(.8f);
                if(checkGear)
                {
                    var actors=FindObjectsByType<DepthCombat>();
                    var finds=FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include).Where(p=>p.roll.depth>0).ToArray();
                    var kit=FindAnyObjectByType<PlayerWeaponSlots>();
                    Check(actors.Length>0 && actors.All(p=>p.rules.d==d),"scaled actors "+d+" count "+actors.Length);
                    Check(finds.All(p=>p.roll.Fits(p.weapon,p.make) && p.roll.depth==d),"generated gear "+d+" count "+finds.Length);
                    if(prior.depth>0)Check(kit.fieldMark.roll.Equals(prior),"stair carry "+d);
                    var item=finds.FirstOrDefault(p=>p.weapon.Forgeable);
                    if(item)
                    {
                        prior=item.roll;
                        kit.EquipFind(item);
                        Check(kit.CurrentMelee==item.weapon && kit.melee.HeldWork().roll.Equals(prior),"equipped "+item.weapon.name);
                    }
                    if(d==20)Check(prior.depth>0,"field gear tested");
                    continue;
                }
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-profileReview")>=0)
                {
                    ReviewProfiles(folder,d);
                    continue;
                }
                var mobs=FindObjectsByType<GoblinBodyLanguage>();
                int tier=GoblinArmor.Tier(d);
                Check(mobs.Length>0 && mobs.All(g=>(g.GetComponent<GoblinArmor>()?.Grade??0)==tier),"armor on "+mobs.Length+" goblins at "+d);
                foreach(var mob in mobs){
                    var profile=mob.GetComponent<GoblinProfile>();
                    var skin=mob.GetComponent<GoblinFace>().skin;
                    Check(profile && profile.Size>=GoblinProfile.MinSize && profile.Size<=GoblinProfile.MaxSize &&
                        Mathf.Abs(mob.transform.Find("Armature").localScale.y-profile.Size)<.001f &&
                        skin.sharedMesh.blendShapeCount==17,"profile "+mob.name+" "+profile?.Size);
                    var props=new MaterialPropertyBlock();
                    skin.GetPropertyBlock(props,0);
                    Check(props.GetColor("_GoblinSkinTint").a>0 && !props.HasColor("_BaseColor"),"skin tint leaves the clothing material alone");
                    skin.GetPropertyBlock(props,1);
                    Check(props.GetColor("_IrisTint").a>0,"eye tint");
                }
                if(tier==0)continue;
                var armor=mobs.OrderBy(g=>(g.transform.position-Camera.main.transform.position).sqrMagnitude).First().GetComponent<GoblinArmor>();
                var hp=armor.GetComponent<Health>();
                float before=hp.Current;
                hp.TakeDamage(new DamageInfo{amount=4,type=DamageType.Thrown});
                Check(Mathf.Abs(before-hp.Current-4*(d==10?.65f:d==7?.75f:.85f))<.01f,"mitigation at "+d+" applied "+(before-hp.Current));
                foreach(var type in new[]{DamageType.Fall,DamageType.Burn,DamageType.Venom,DamageType.Projectile})
                {
                    var blow=new DamageInfo{amount=10,type=type,spell=type==DamageType.Projectile};
                    armor.Mitigate(ref blow);
                    Check(blow.amount==10,"armor bypass "+type);
                }
                var body=armor.GetComponentInChildren<SkinnedMeshRenderer>();
                var plates=body.transform.Find("Riveted armor").GetComponent<SkinnedMeshRenderer>();
                Check(plates.sharedMaterial.shader.name=="Dungeon/ToonLit" && plates.bones.SequenceEqual(body.bones),"shared rig and dungeon shader");
                Check(plates.sharedMaterial.GetTexture("_BumpMap") && plates.sharedMaterial.GetTexture("_MaskMap")
                    && plates.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent),"armor surface maps and tangents");
                var rig=armor.GetComponentInChildren<Animator>();
                rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                foreach(var r in armor.GetComponentsInChildren<Renderer>())r.gameObject.layer=30;
                var cam=new GameObject("Portrait").AddComponent<Camera>();
                cam.cullingMask=1<<30;cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.12f,.13f,.16f);cam.fieldOfView=37;
                cam.nearClipPlane=.02f;cam.farClipPlane=7;
                var rt=new RenderTexture(960,960,24);
                cam.targetTexture=rt;
                var light=new GameObject("Key").AddComponent<Light>();
                light.type=LightType.Point;light.color=new Color(1,.86f,.7f);light.range=5;light.intensity=5;light.cullingMask=1<<30;
                var fill=new GameObject("Rim").AddComponent<Light>();
                fill.type=LightType.Point;fill.color=new Color(.55f,.72f,1);fill.range=4;fill.intensity=3;fill.cullingMask=1<<30;
                foreach(int angle in new[]{0,60,-75,155})
                {
                    var t=armor.transform;
                    var center=t.position+Vector3.up*.62f;
                    var head=rig.GetBoneTransform(HumanBodyBones.Head).position;
                    if(angle==-75)center=head;
                    cam.transform.position=center+Quaternion.Euler(0,angle,0)*t.forward*(angle==-75?1.31f:2.18f)+Vector3.up*.16f;
                    cam.transform.LookAt(center);
                    light.transform.position=head+t.forward*1.12f-t.right*.62f+Vector3.up*.76f;
                    fill.transform.position=head-t.forward*.81f+t.right*.83f+Vector3.up*.44f;
                    yield return null;
                    foreach(var r in armor.GetComponentsInChildren<Renderer>())
                    {
                        r.forceRenderingOff=false;
                        if(r is SkinnedMeshRenderer)r.enabled=true;
                    }
                    cam.Render();
                    Capture(cam,Path.Combine(folder,"Armor"+tier+"_"+angle));
                    if(tier==1 && angle==0){
                        var block=new MaterialPropertyBlock();
                        body.GetPropertyBlock(block,0);
                        var tint=block.GetColor("_GoblinSkinTint");
                        block.SetColor("_GoblinSkinTint",Color.clear);
                        body.SetPropertyBlock(block,0);
                        cam.Render();
                        Capture(cam,Path.Combine(folder,"LightNeutral"));
                        block.SetColor("_GoblinSkinTint",tint);
                        body.SetPropertyBlock(block,0);
                    }
                    if(angle==0){
                        foreach(bool baseline in new[]{false,true}){
                            var row=CompareProfiles(mobs,body,plates,armor.transform,cam,light,fill,Path.Combine(folder,(baseline?"Original":"Lineup")+tier),baseline);
                            while(row.MoveNext())yield return row.Current;
                        }
                    }

                }
#if UNITY_EDITOR
                if(tier==3)
                {
                    var stand=new GameObject("Armor reference");
                    stand.SetActive(false);
                    stand.transform.position=Vector3.up*200;
                    var sample=Instantiate(Resources.Load<GameObject>("ArmoredSkeleton"),stand.transform,false);
                    sample.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    foreach(var b in sample.GetComponentsInChildren<Behaviour>(true))b.enabled=false;
                    foreach(var r in sample.GetComponentsInChildren<Renderer>(true))r.gameObject.layer=30;
                    stand.SetActive(true);
                    var center=stand.transform.position+Vector3.up*1.15f;
                    cam.transform.position=center+Vector3.forward*2.62f+Vector3.up*.16f;
                    cam.transform.LookAt(center);
                    light.transform.position=center+new Vector3(-.62f,1.2f,1.12f);
                    fill.transform.position=center+new Vector3(.83f,.88f,-.81f);
                    cam.Render();
                    Capture(cam,Path.Combine(folder,"Skeleton"));
                    Destroy(stand);
                }
#endif
                cam.targetTexture=null;rt.Release();Destroy(rt);Destroy(cam.gameObject);Destroy(light.gameObject);Destroy(fill.gameObject);
            }
        }
    }
}
#endif
