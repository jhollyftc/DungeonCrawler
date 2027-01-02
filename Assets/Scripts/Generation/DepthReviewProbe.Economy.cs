#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        internal static readonly bool EconomyAudit=StoryTest && System.Environment.GetCommandLineArgs().Contains("-economyReview");
        static void CheckEconomy(string dir)
        {
            var sword=Resources.LoadAll<WeaponDefinition>("Armoury").First(w=>w.Forgeable);
            var fine=new WeaponRoll{grade=Workmanship.Fine,quality=86,depth=3};
            RequireBalance(fine.Title(sword)!=sword.Label && fine.Title(sword)==JsonUtility.FromJson<WeaponRoll>(JsonUtility.ToJson(fine)).Title(sword),"persistent weapon title");
            for(int d=1;d<=20;d++)
            {
                var deck=new ExpeditionLoot(d,new System.Collections.Generic.List<WeaponDefinition>());
                var seen=new System.Collections.Generic.HashSet<string>();
                while(deck.Charm(137,true) is string key)RequireBalance(GearBook.FirstDepth(key)<=d && seen.Add(key),"relic depth");
                RequireBalance(seen.Count==GearBook.Charms.Count(k=>GearBook.FirstDepth(k)<=d),"relic availability");
            }
            var maxed=new SoulProgress{fragments=8};
            var tested=new System.Collections.Generic.HashSet<string>();
            for(int d=2;d<=20;d++){maxed.Enter(d);maxed.Earn(d,12,false);}
            maxed.Earn(3,6,true);
            maxed.atRisk=0;
            while(maxed.Buy(maxed.Total%6)){}
            RequireBalance(maxed.Total==SoulProgress.Limit && maxed.Valid,"achievable rank ceiling");
            var sample=new SoulProgress();
            RequireBalance(sample.Enter(2)==5 && sample.Enter(2)==0,"landing duplicates");
            RequireBalance(sample.Earn(2,16,false)==12 && sample.Earn(2,1,false)==0 &&
                sample.Earn(3,6,true)==6 && sample.Earn(3,6,true)==0 && !sample.Buy(0),"hunt budget");
            sample.Fall();
            sample=JsonUtility.FromJson<SoulProgress>(JsonUtility.ToJson(sample));
            RequireBalance(sample.Valid && sample.fragments==14 && sample.lost==9 && sample.Buy(0),"death / save");
            for(int i=0;i<Recipes.Bench.Length;i++)
            {
                var recipe=Recipes.Bench[i];
                var stock=new MaterialStock();
                RequireBalance(!stock.Has(recipe.cost),"free recipe "+i);
                stock.Adjust(recipe.cost,1);
                RequireBalance(stock.Has(recipe.cost) && (recipe.belt>=0 || (i>=11?recipe.product.count<stock.Total:recipe.product.count<=stock.Total)),"recipe "+i);
                stock.Adjust(recipe.cost,-1);
                RequireBalance(stock.Valid && stock.Total==0,"recipe debit "+i);
            }
            using var report=File.CreateText(Path.Combine(dir,"SoulProgression.csv"));
            report.WriteLine("Depth,HuntsPerDepth,P10Ranks,MedianRanks,P90Ranks");
            foreach(int kills in new[]{8,20,40})
            {
                var random=new System.Random(7019+kills);
                var runs=Enumerable.Range(0,1000).Select(_=>new SoulProgress{fragments=8}).ToArray();
                for(int depth=2;depth<=20;depth++)
                {
                    foreach(var run in runs)
                    {
                        run.Enter(depth);
                        for(int j=0;j<kills;j++)
                            run.Earn(depth,random.Next(10)==0?2:random.Next(100)<36?1:0,false);
                        if(depth==3)run.Earn(3,6,true);
                        run.atRisk=0;
                        while(run.Buy(run.Total%6)){}
                        RequireBalance(run.Valid,"rank bounds");
                    }
                    var levels=runs.Select(r=>r.Total).OrderBy(n=>n).ToArray();
                    report.WriteLine($"{depth},{kills},{levels[100]},{levels[500]},{levels[900]}");
                    if(depth==20 && kills==40)RequireBalance(levels[500]>=30,"insufficient fragments");
                }
            }
        }
        void Portrait(Transform t,string title)
        {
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
            float h=title.StartsWith("Guard")?1f:.89f;
            var focus=t.position+Vector3.up*h;
            view.transform.position=focus+t.forward*3.36f*h+Vector3.up*.23f;
            if(title.StartsWith("Garments/")){
                float elevation=title.Contains("Mage")?1f:.68f;
                focus=t.position+Vector3.up*elevation;
                view.transform.position=focus+(t.forward*3.48f-t.right*.96f)*elevation;
            }
            if(title.StartsWith("Spear") && title!="SpearFront")
            {
                focus+=t.forward*.52f;
                view.transform.position=focus+t.forward*1.48f-t.right*3.65f+Vector3.up*.24f;
                point.range=6f;
            }
            if(title.StartsWith("Frames/Spear")){
                focus+=t.forward*.38f;
                view.transform.position=focus+t.forward*1.1f-t.right*3.98f+Vector3.up*.18f;
                point.range=6;
            }
            if(title.StartsWith("Frames/Top")){
                focus+=t.forward*.31f;
                view.transform.position=focus+Vector3.up*4.25f-t.forward*.03f;
            }
            if(title.StartsWith("Frames/Front"))view.transform.position=focus+t.forward*3.48f+Vector3.up*.3f;
            if(title.StartsWith("Frames/GaitSide")){
                focus=t.position+Vector3.up*.84f-t.forward*.22f;
                view.transform.position=focus-t.right*4.36f+Vector3.up*.13f;
            }
            if(title=="SpearRear")view.transform.position=focus-t.forward*2.9f+t.right*2.2f+Vector3.up*.45f;
            if(title=="SpearFront")view.transform.position=t.position+t.forward*2.6f+Vector3.up*1.53f;
            if(title=="SpearGrip")view.transform.position=focus+t.forward*1.25f+t.right*3.2f+Vector3.up*1.68f;
            bool detail=title.Contains("Hands");
            if(detail){
                var rig=t.GetComponent<KoboldBodyLanguage>();
                focus=rig.pike.position-rig.pike.up*.18f;
                view.transform.position=focus+t.right*(title.EndsWith("Left")?-1.25f:1.25f)
                    +t.forward*.55f+Vector3.up*(title.EndsWith("Left")?.30f:.94f);
            }
            view.transform.LookAt(focus);
            point.transform.position=focus+t.forward*1.48f-t.right*.72f+Vector3.up*.82f;
            if(title=="SpearRear")point.transform.position=focus-t.forward*1.28f+t.right*.93f+Vector3.up*.88f;
            if(detail)point.transform.position=view.transform.position+Vector3.up*.4f;
            view.Render();
            Capture(view,Path.Combine(Root,"Balance",title));
            for(int j=0;j<renderers.Length;j++){renderers[j].gameObject.layer=layers[j];renderers[j].forceRenderingOff=flags[j];}
            view.targetTexture=null;texture.Release();Destroy(texture);Destroy(view.gameObject);Destroy(point.gameObject);
        }
        IEnumerator SpearReview(DepthCombat fighter)
        {
            var t=fighter.transform;
            var rig=fighter.GetComponent<KoboldBodyLanguage>();
            var ai=fighter.GetComponent<NpcBrain>();
            var melee=fighter.GetComponent<MeleeAttack>();
            var combat=fighter.GetComponent<KoboldEncounter>();
            ai.enabled=false;
            var agent=fighter.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if(agent && agent.isOnNavMesh){agent.isStopped=true;agent.ResetPath();}
            var dummy=new GameObject("Footwork target");
            dummy.layer=LayerMask.NameToLayer("Player");
            var col=dummy.AddComponent<CapsuleCollider>();
            col.center=Vector3.up*.9f;col.height=1.8f;col.radius=.29f;
            dummy.AddComponent<FactionMember>().faction=Faction.Player;
            var hp=dummy.AddComponent<Health>();
            hp.max=100;hp.SyncLife(100);
            float until=Time.time+4;
            while((!melee.CanAttack || rig.Attacking) && Time.time<until)yield return null;
            Vector3 lane=Vector3.zero;
            for(int i=0;i<16;i++)
            {
                var dir=Quaternion.Euler(0,22.5f*i,0)*Vector3.forward;
                if(Physics.SphereCast(t.position+Vector3.up*.93f,.3f,dir,out _,1.9f,LayerMask.GetMask("Default","Doors","Props"),QueryTriggerInteraction.Ignore))continue;
                lane=dir;break;
            }
            Check(lane.sqrMagnitude>.9f,"open spear lane");
            var bones=rig.skin.bones;
            var original=bones.Select(j=>j.localRotation).ToArray();
            rig.pike.gameObject.SetActive(false);
            foreach(var bone in bones)bone.localRotation=Quaternion.identity;
            // Bake this pose immediately. A camera render in the same frame
            // can otherwise show the previous skinned pose under the plates.
            var preview=new GameObject("Rest pose",typeof(MeshFilter),typeof(MeshRenderer));
            preview.transform.SetParent(rig.skin.transform,false);
            var restMesh=new Mesh();
            rig.skin.BakeMesh(restMesh);
            preview.GetComponent<MeshFilter>().sharedMesh=restMesh;
            preview.GetComponent<MeshRenderer>().sharedMaterials=rig.skin.sharedMaterials;
            rig.skin.enabled=false;
            Portrait(t,"KoboldPlate");
            rig.skin.enabled=true;
            preview.SetActive(false);Destroy(preview);Destroy(restMesh);
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=original[i];
            rig.pike.gameObject.SetActive(true);
            void Hands(string phase){
                Portrait(t,"Hands"+phase+"Left");
                Portrait(t,"Hands"+phase+"Right");
            }
            bool film=System.Environment.GetCommandLineArgs().Contains("-scoutFilm");
            int oldRate=Time.captureFramerate;
            if(film){
                Directory.CreateDirectory(Path.Combine(Root,"Balance","Frames"));
                Time.captureFramerate=60;
            }
            using var poses=film?new BinaryWriter(File.Create(Path.Combine(Root,"Balance","Frames","Thrust.bin"))):null;
            int frame=0;
            float hemPeak=0;
            void Record()
            {
                for(int k=3;k<Mathf.Min(35,rig.skin.sharedMesh.blendShapeCount);k++)
                    hemPeak=Mathf.Max(hemPeak,rig.skin.GetBlendShapeWeight(k));
                float stature=bones[0].lossyScale.y/t.lossyScale.y;
                foreach(var joint in bones){
                    var p=t.InverseTransformPoint(joint.position)/stature;
                    var q=Quaternion.Inverse(t.rotation)*joint.rotation;
                    poses.Write(p.x);poses.Write(p.y);poses.Write(p.z);
                    poses.Write(q.x);poses.Write(q.y);poses.Write(q.z);poses.Write(q.w);
                }
                Portrait(t,$"Frames/Spear{frame:D3}");
                Portrait(t,$"Frames/Hands{frame:D3}Left");
                Portrait(t,$"Frames/Front{frame:D3}");
                Portrait(t,$"Frames/Top{frame:D3}");
                frame++;
            }
            // Sample the posed trunk in spear space, so both scaled variants and
            // translation of the spear during the windup are accounted for.
            var posed=new Mesh();
            var skinPoints=new System.Collections.Generic.List<Vector3>();
            var trunk=rig.skin.sharedMesh.boneWeights.Select((w,i)=>(w.boneIndex0,i))
                .Where(p=>p.boneIndex0<=2).Select(p=>p.i).ToArray();
            float closest=float.PositiveInfinity,when=0;
            for(int test=0;test<2;test++)
            {
                t.rotation=Quaternion.LookRotation(lane);
                dummy.transform.position=t.position+lane*1.46f+t.right*(test*.82f);
                Physics.SyncTransforms();
                float before=hp.Current;
                combat.PlayMove(KoboldBodyLanguage.Attack.Rake);
                Check(rig.Attacking && melee.PoseDriven,"spear committed "+test);
                float start=Time.time;
                var peak=new float[bones.Length];
                var timing=new float[bones.Length];
                float bendTime=0,offTime=0;
                float minLift=1,drift=0,frontBend=0,rearBend=0,clearance=float.PositiveInfinity;
                var measured=new[]{5,6,7,10,11,12};
                foreach(int i in measured)original[i]=bones[i].localRotation;
                IEnumerator Observe(float end)
                {
                    while(Time.time-start<end)
                    {
                        yield return null;
                        if(film && test==0)Record();
                        if(test!=1)continue;
                        if(film && bones.Length>=62)
                        {
                            rig.skin.BakeMesh(posed);
                            posed.GetVertices(skinPoints);
                            float thisFrame=float.PositiveInfinity;
                            var toShaft=rig.pike.worldToLocalMatrix*rig.skin.localToWorldMatrix;
                            foreach(int v in trunk)
                            {
                                Vector3 pt=toShaft.MultiplyPoint3x4(skinPoints[v]);
                                if(pt.y<-.51f || pt.y>.55f)continue;
                                float gap=Mathf.Sqrt(pt.x*pt.x+pt.z*pt.z)-(Mathf.Abs(pt.y)<.1f?.031f:.025f);
                                thisFrame=Mathf.Min(thisFrame,gap);
                                if(gap<closest){closest=gap;when=Time.time-start;}
                            }
                            if(thisFrame<.01f)Debug.Log($"Shaft clearance {thisFrame:F3} at {Time.time-start:F3}");
                        }
                        for(int side=-1;side<=1;side+=2)
                        {
                            int h=side<0?7:12;
                            var wrist=bones[h];
                            // Side grip in transit, underhand on the thrust.
                            if(side>0 || Vector3.Dot(rig.pike.up,t.forward)>.998f)
                                minLift=Mathf.Min(minLift,Vector3.Dot(wrist.forward,Vector3.up));
                            var socket=wrist.TransformPoint(KoboldBodyLanguage.ScoutSocket(side));
                            float off=Vector3.Cross(socket-rig.pike.position,rig.pike.up).magnitude;
                            if(off>drift)offTime=Time.time-start;
                            drift=Mathf.Max(drift,off);
                            var incoming=wrist.position-bones[h-1].position;
                            float bend=Vector3.Angle(incoming,wrist.right*side);
                            if(side==1)frontBend=Mathf.Max(frontBend,bend);
                            else if(bend>rearBend){rearBend=bend;bendTime=Time.time-start;}
                        }
                        var chest=Vector3.Lerp(bones[2].position,(bones[5].position+bones[10].position)*.5f,.45f);
                        clearance=Mathf.Min(clearance,Vector3.Cross(chest-rig.pike.position,rig.pike.up).magnitude);
                        foreach(int i in measured){
                            float delta=Quaternion.Angle(original[i],bones[i].localRotation);
                            if(delta>peak[i]){peak[i]=delta;timing[i]=Time.time-start;}
                            original[i]=bones[i].localRotation;
                        }
                    }
                }
                var tell=Observe(.49f);while(tell.MoveNext())yield return tell.Current;
                Check(hp.Current==before,"no contact in tell");
                if(test==0){Portrait(t,"SpearGather");Hands("Gather");}
                var reach=Observe(.80f);while(reach.MoveNext())yield return reach.Current;
                if(bones.Length>=62)Check(Vector3.Angle(rig.pike.up,lane)<1f,"forward thrust");
                if(test==0){
                    Portrait(t,"SpearImpact");
                    Portrait(t,"SpearFront");
                    Portrait(t,"SpearRear");
                    Portrait(t,"SpearGrip");Hands("Impact");
                }
                Debug.Log($"Spear trial {test} loss={before-hp.Current} tip={t.InverseTransformPoint(rig.pike.position+rig.pike.up*.869f)}");
                Check(test==0?hp.Current<before:hp.Current==before,"spear lane "+test);
                var rest=Observe(1.32f);while(rest.MoveNext())yield return rest.Current;
                if(test==0){Portrait(t,"SpearRecovery");Hands("Recovery");}


                if(test==1)Debug.Log($"Grip metrics minimum upward palm {minLift:F2}, max offset {drift:F4} m, front/rear wrist {frontBend:F1}/{rearBend:F1}, min chest axis {clearance:F3} m, peak bend {bendTime:F3}s, peak offset {offTime:F3}s");
                if(film && test==1)Debug.Log($"Nearest trunk {closest:F4} at {when:F3}s");
                if(test==1 && bones.Length>=62)Check(minLift>.3f && drift<.01f && rearBend<60 && frontBend<60 && clearance>.15f,"scout grip and chest clearance");
                if(test==1)foreach(int i in measured)
                    Debug.Log($"Joint {i} peak frame rotation {peak[i]:F1} degrees at {timing[i]:F3}s");
                Check(!melee.CanAttack,"spear recovery "+test);
                while((rig.Attacking || !melee.CanAttack) && Time.time<start+4f){
                    yield return null;
                    if(film && test==0 && frame<108)Record();
                }
                Check(melee.CanAttack,"spear reset");
            }
            Destroy(posed);
            if(film && bones.Length>=62)
            {
                Check(closest>0 && !float.IsInfinity(closest),"clear trunk");
                Check(hemPeak>90,"baked hem plays");
            }
            if(bones.Length>=62){
                dummy.transform.position=t.position+lane*.79f;
                Physics.SyncTransforms();
                combat.PlayMove(KoboldBodyLanguage.Attack.Feint);
                yield return new WaitForSeconds(.82f);
                Portrait(t,"SpearClose");
                yield return new WaitForSeconds(.94f);
                Portrait(t,"HandsRegripLeft");
            }
            if(film){
                while(rig.Attacking)yield return null;
                var motor=t.GetComponent<KoboldLocomotion>();
                if(!motor)motor=t.gameObject.AddComponent<KoboldLocomotion>();
                var origin=t.position;
                if(agent)agent.enabled=false;
                var controller=t.GetComponent<CharacterController>();
                bool wasEnabled=controller && controller.enabled;
                if(wasEnabled)controller.enabled=false;
                var facing=t.rotation;
                float gaitSlip=0,gaitBend=0,peakRoll=0;
                var previousFore=bones[6].localRotation;
                var previousTwist=bones[60].localRotation;
                float[] cyclePeaks=new float[3];
                using var gait=new BinaryWriter(File.Create(Path.Combine(Root,"Balance","Frames","Gait.bin")));
                for(int i=0;i<480;i++){
                    var mode=i<30 || i>=432 ? KoboldLocomotion.Mode.Idle :
                        i<162 ? KoboldLocomotion.Mode.Patrol : i<312 ? KoboldLocomotion.Mode.Pursue :
                        i<354 ? KoboldLocomotion.Mode.Idle : KoboldLocomotion.Mode.Retreat;
                    motor.Drive(mode,lane);
                    yield return null;
                    gait.Write(rig.HemPhase);
                    if(i>0){
                        peakRoll=Mathf.Max(peakRoll,Quaternion.Angle(previousFore,bones[6].localRotation));
                        peakRoll=Mathf.Max(peakRoll,Quaternion.Angle(previousTwist,bones[60].localRotation));
                    }
                    previousFore=bones[6].localRotation;
                    previousTwist=bones[60].localRotation;
                    for(int key=35;key<rig.skin.sharedMesh.blendShapeCount && key<71;key++){
                        int cycle=(key-35)/12;
                        cyclePeaks[cycle]=Mathf.Max(cyclePeaks[cycle],rig.skin.GetBlendShapeWeight(key));
                    }
                    float scale=bones[0].lossyScale.y/t.lossyScale.y;
                    foreach(var joint in bones){
                        var local=t.InverseTransformPoint(joint.position)/scale;
                        var rot=Quaternion.Inverse(t.rotation)*joint.rotation;
                        gait.Write(local.x);gait.Write(local.y);gait.Write(local.z);
                        gait.Write(rot.x);gait.Write(rot.y);gait.Write(rot.z);gait.Write(rot.w);
                    }
                    if(i%2==0){
                        foreach(int side in new[]{-1,1}){
                            int h=side<0?7:12;
                            var palm=bones[h];
                            var grip=palm.TransformPoint(KoboldBodyLanguage.ScoutSocket(side));
                            gaitSlip=Mathf.Max(gaitSlip,Vector3.Cross(grip-rig.pike.position,rig.pike.up).magnitude);
                            gaitBend=Mathf.Max(gaitBend,Vector3.Angle(palm.position-bones[h-1].position,palm.right*side));
                        }
                        Portrait(t,$"Frames/GaitSide{i/2:D3}");
                        Portrait(t,$"Frames/GaitFront{i/2:D3}");
                    }
                    if(i%60==0)Debug.Log($"Gait {i} {mode} position {t.position}");
                }
                Debug.Log($"Travel grip {gaitSlip:F4} bend {gaitBend:F1}");
                Debug.Log("Gait cloth peaks "+string.Join(", ",cyclePeaks));
                Check(cyclePeaks.All(x=>x>25),"walk, run and retreat cloth playback");
                Debug.Log($"Peak rear forearm step {peakRoll:F2} degrees");
                Check(peakRoll<60,"continuous rear arm roll");
                motor.Release();
                t.SetPositionAndRotation(origin,facing);
                if(wasEnabled)controller.enabled=true;
                if(agent)agent.enabled=true;
                Time.captureFramerate=oldRate;
            }
            Destroy(dummy);
        }

        IEnumerator BashHudReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            yield return new WaitForSecondsRealtime(1);
            FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST DUNGEON").onClick.Invoke();
            yield return null;
            FindAnyObjectByType<UnityEngine.UI.InputField>().text="13037";
            Button("ENTER DUNGEON").onClick.Invoke();
            yield return new WaitForSecondsRealtime(3);
            var wielder=FindAnyObjectByType<PlayerWeaponSlots>();
            wielder.RestoreWeapon(GearBook.Lookup("WatchSword"));
            yield return new WaitForSecondsRealtime(2);
            var cam=Camera.main ?? wielder.GetComponentInChildren<Camera>();
            var layers=FindObjectsByType<Canvas>(FindObjectsInactive.Include).Where(c=>c.isActiveAndEnabled && c.isRootCanvas &&
                c.renderMode==RenderMode.ScreenSpaceOverlay && (c.name=="Player HUD" || c.name=="Field guide")).ToArray();
            var prev=cam.targetTexture;
            var mask=cam.cullingMask;
            var rt=RenderTexture.GetTemporary(1440,810,24);
            cam.targetTexture=rt;
            // Hidden windows have no readable swap chain. Render the
            // complete world and hands, then the live overlay in UI order.
            cam.Render();
            cam.targetTexture=prev;
            var hud=new GameObject("HUD proof").AddComponent<Camera>();
            hud.cullingMask=1<<LayerMask.NameToLayer("UI");
            hud.clearFlags=CameraClearFlags.SolidColor;
            hud.targetTexture=RenderTexture.GetTemporary(rt.width,rt.height,24);
            var plate=new GameObject("World",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));
            plate.layer=LayerMask.NameToLayer("UI");
            var backdrop=plate.GetComponent<UnityEngine.UI.RawImage>();
            backdrop.texture=rt;
            var rect=backdrop.rectTransform;
            rect.SetParent(layers.First(c=>c.name=="Player HUD").transform,false);
            rect.SetAsFirstSibling();
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            foreach(var layer in layers){
                layer.renderMode=RenderMode.ScreenSpaceCamera;
                layer.worldCamera=hud;
                layer.planeDistance=hud.nearClipPlane+.025f;
            }
            yield return null;

            var vitals=FindAnyObjectByType<PlayerVitals>();
            var melee=wielder.GetComponent<PlayerMelee>();
            var stamina=wielder.GetComponent<MeleeStamina>();
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var held=typeof(PlayerMelee).GetField("bashCharging",flags);
            var start=typeof(PlayerMelee).GetField("bashPressed",flags);
            Check(melee.BashEquipped,"shield equipped");
            for(int i=0;i<32;i++)
            {
                held.SetValue(melee,i>0 && i<26);
                start.SetValue(melee,Time.time-i/30f);
                if(i==26)stamina.Spend(MeleeStamina.Bash);
                if(i==30)stamina.Spend(MeleeStamina.Heavy);
                vitals.SendMessage("LateUpdate");
                Canvas.ForceUpdateCanvases();
                hud.Render();
                Capture(hud,Path.Combine(Root,"Balance",$"Bash{i:D2}"));
            }
        }

        IEnumerator ClothReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            yield return new WaitForSecondsRealtime(1);
            FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST DUNGEON").onClick.Invoke();
            yield return null;
            FindAnyObjectByType<UnityEngine.UI.InputField>().text="13037";
            Button("ENTER DUNGEON").onClick.Invoke();
            yield return new WaitForSecondsRealtime(3);
            Directory.CreateDirectory(Path.Combine(Root,"Balance","Garments"));
            var gob=FindObjectsByType<GoblinBodyLanguage>(FindObjectsInactive.Include).First();
            gob.gameObject.SetActive(true);
            var mage=Instantiate(Resources.Load<GameObject>("ShrineSkeleton"),gob.transform.position,gob.transform.rotation);
            var speed=typeof(NpcLocomotion).GetField("trueVelocity",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            Time.captureFramerate=30;
            foreach(var actor in new[]{gob.gameObject,mage}){
                var t=actor.transform;
                var motor=actor.GetComponent<NpcLocomotion>();
                var anim=actor.GetComponentInChildren<Animator>();
                var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.sharedMesh && (actor==mage ? r.sharedMesh.name=="ShrineSkeleton" : r.sharedMesh.GetBlendShapeIndex("TravelCloth0")>=0));
                int start=skin.sharedMesh.GetBlendShapeIndex("TravelCloth0");
                if(actor==mage)Check(start<0,"original mage mesh without cloth");
                string kind=actor==mage?"Mage":"Goblin";
                motor.enabled=false;
                var nav=actor.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if(nav){nav.updatePosition=false;nav.updateRotation=false;}
                anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                skin.updateWhenOffscreen=true;
                var used=new System.Collections.Generic.HashSet<int>();
                for(int i=0;i<126;i++){
                    float pace=i<12 || i>=104 ? 0 : i<64 ? 1.16f : 2.4f;
                    speed.SetValue(motor,t.forward*pace);
                    t.position+=t.forward*(pace/30);
                    yield return null;
                    if(start>=0)for(int k=0;k<12;k++)if(skin.GetBlendShapeWeight(start+k)>1)used.Add(k);
                    Portrait(t,$"Garments/{kind}{i:D3}");
                }
                if(actor==mage)continue;
                Debug.Log($"Cloth playback {kind} {used.Count}/12");
                Check(used.Count>=6,kind+" clothing");
            }
        }

        IEnumerator EconomyReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            yield return new WaitForSecondsRealtime(1);
            FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST DUNGEON").onClick.Invoke();
            yield return null;
            FindAnyObjectByType<UnityEngine.UI.InputField>().text="13037";
            Button("ENTER DUNGEON").onClick.Invoke();
            Directory.CreateDirectory(Path.Combine(Root,"Balance"));
            using var file=File.CreateText(Path.Combine(Root,"Balance","Availability.csv"));
            using var arms=File.CreateText(Path.Combine(Root,"Balance","FieldKits.csv"));
            arms.AutoFlush=true;
            arms.WriteLine("Depth,Family,Kit,Count");
            file.AutoFlush=true;
            file.WriteLine("Depth,Seed,UnrestrictedCaps,LooseCaps,BundleCaps,Herbs,Materials,Health,Mana,Picks,Weapons,Actors,Chests,RipeYield,Silver,Frost");
            var tested=new System.Collections.Generic.HashSet<string>();
            for(int d=2;d<=20;d++)
            {
                if(d>2)Check(FloorTransition.Begin(d-1,d,13035+d,.05f),"audit "+d);
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSecondsRealtime(.6f);
                var world=FindAnyObjectByType<DungeonVisualizer>();
                Check(world && world.config.depth==d,"floor "+d);
                
                T[] All<T>() where T:Component=>FindObjectsByType<T>(FindObjectsInactive.Include);
                if(d==2 || d==14)
                {
                    var wielder=FindAnyObjectByType<PlayerWeaponSlots>();
                    wielder.RestoreWeapon(GearBook.Lookup(d==2?"WatchSword":"Burrowthorn"));
                    yield return new WaitForSecondsRealtime(2);
                    var cam=Camera.main ?? wielder.GetComponentInChildren<Camera>();
                    var layers=All<Canvas>().Where(c=>c.isActiveAndEnabled && c.isRootCanvas &&
                        c.renderMode==RenderMode.ScreenSpaceOverlay && (c.name=="Player HUD" || c.name=="Field guide")).ToArray();
                    var prev=cam.targetTexture;
                    var mask=cam.cullingMask;
                    var rt=RenderTexture.GetTemporary(1440,810,24);
                    cam.targetTexture=rt;
                    // Hidden windows have no readable swap chain. Render the
                    // complete world and hands, then the live overlay in UI order.
                    cam.Render();
                    cam.targetTexture=prev;
                    var hud=new GameObject("HUD proof").AddComponent<Camera>();
                    hud.cullingMask=1<<LayerMask.NameToLayer("UI");
                    hud.clearFlags=CameraClearFlags.SolidColor;
                    hud.targetTexture=RenderTexture.GetTemporary(rt.width,rt.height,24);
                    var plate=new GameObject("World",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));
                    plate.layer=LayerMask.NameToLayer("UI");
                    var backdrop=plate.GetComponent<UnityEngine.UI.RawImage>();
                    backdrop.texture=rt;
                    var rect=backdrop.rectTransform;
                    rect.SetParent(layers.First(c=>c.name=="Player HUD").transform,false);
                    rect.SetAsFirstSibling();
                    rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                    rect.offsetMin=rect.offsetMax=Vector2.zero;
                    foreach(var layer in layers){
                        layer.renderMode=RenderMode.ScreenSpaceCamera;
                        layer.worldCamera=hud;
                        layer.planeDistance=hud.nearClipPlane+.025f;
                    }
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    hud.Render();
                    var old=RenderTexture.active;
                    RenderTexture.active=hud.targetTexture;
                    var screen=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    screen.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    screen.Apply();
                    RenderTexture.active=old;
                    foreach(var layer in layers)layer.renderMode=RenderMode.ScreenSpaceOverlay;
                    cam.targetTexture=prev;
                    Destroy(plate);Destroy(hud.gameObject);
                    var output=hud.targetTexture;hud.targetTexture=null;
                    RenderTexture.ReleaseTemporary(output);
                    cam.cullingMask=mask;
                    RenderTexture.ReleaseTemporary(rt);
                    File.WriteAllBytes(Path.Combine(Root,"Balance","FieldHUD"+d+".png"),screen.EncodeToPNG());
                    Destroy(screen);
                }
                var trained=All<DepthCombat>();
                foreach(var g in trained.GroupBy(x=>(x.family,x.kit)))
                    arms.WriteLine($"{d},{g.Key.family},{g.Key.kit},{g.Count()}");
                foreach(var foe in trained.Where(x=>x.carried!=null))
                {
                    Check(GearBook.Lookup(foe.carried),"registered "+foe.carried);
                }
                var pike=trained.FirstOrDefault(x=>x.plating>0 && x.gameObject.activeInHierarchy);
                if(pike && d>=12)Portrait(pike.transform,"Scout"+d);
                if(d==20)
                {
                    Check(pike,"D20 seed armored kobold");
                    var equipped=pike.GetComponent<KoboldBodyLanguage>().pike;
                    Check((bool)equipped==(bool)Resources.Load<GameObject>("Kobold/KoboldSpear"),"gear matches available spear");
                    if(equipped)
                    {
                        var trials=SpearReview(pike);
                        while(trials.MoveNext())yield return trials.Current;
                    }
                }
                var guard=trained.FirstOrDefault(x=>x.weaponBonus>0 && x.family==Family.Captain && x.gameObject.activeInHierarchy);
                if(guard && d>=12)Portrait(guard.transform,"Guard"+d);
                if(d==20)
                {
                    var player=FindAnyObjectByType<PlayerWeaponSlots>();
                    foreach(var id in new[]{"Burrowthorn","WatchSword","WatchMace","WatchHammer","GoblinHammer","GoblinMace","GoblinSword"})
                    {
                        var def=GearBook.Lookup(id);
                        Check(def && def.viewmodelPrefab && def.worldPrefab && def.worldPrefab.GetComponent<WeaponPickup>().weapon==def,"hand and drop "+id);
                        player.RestoreWeapon(def);
                        Check(player.CurrentMelee==def,"equip "+id);
                    }
                }
                var caps=All<GlowcapPatch>();
                int raw=caps.Sum(c=>c.Potential);
                Check(caps.Sum(c=>c.Available)>0 && caps.Sum(c=>c.Available)<=6+d/4,"harvest budget D"+d);
                Check(world.FailedPasses.Count==0,"generation D"+d);
                var drops=All<Health>().Select(h=>FieldMaterials.Yield(h,ExpeditionIndex.Key(h),world)).Where(k=>k!=null).ToArray();
                file.WriteLine($"{d},{world.seed},{raw},{caps.Where(c=>!c.Grouped).Sum(c=>c.Potential)},{caps.Where(c=>c.Grouped).Sum(c=>c.Potential)},{drops.Count(k=>k==FieldMaterials.Caps)},{drops.Length},{All<HealingFlask>().Count(h=>!h.isMana)},{All<HealingFlask>().Count(h=>h.isMana)},{All<LockpickPickup>().Length},{All<WeaponPickup>().Count(w=>w.roll.depth>0)},{All<DepthCombat>().Length},{All<TreasureChest>().Length},{caps.Sum(c=>c.Available)},{All<GrottoBloom>().Count(b=>b.silver)},{All<GrottoBloom>().Count(b=>!b.silver)}");
                foreach(var foe in trained.Where(f=>f && f.gameObject.activeInHierarchy))
                {
                    var id=foe.carried ?? (foe.kit switch {
                        "tempered Sword"=>"GoblinSword","tempered Hammer"=>"GoblinHammer",
                        "tempered mace_spiked"=>"GoblinMace",_=>null});
                    if(id==null || tested.Contains(id+"False"))continue;
                    var life=foe.GetComponent<Health>();
                    if(!life || life.IsDead)continue;
                    bool award=!tested.Contains(id+"True");
                    foe.PrizeForTest=award;
                    var prior=All<WeaponPickup>();
                    life.TakeDamage(new DamageInfo{amount=10000,point=foe.transform.position+Vector3.up,
                        direction=foe.transform.forward,instigator=FindAnyObjectByType<PlayerWeaponSlots>().gameObject});
                    if(!life.IsDead)continue;
                    var spawned=All<WeaponPickup>().Except(prior).ToArray();
                    Check(award?spawned.Length==1 && spawned[0].weapon==GearBook.Lookup(id):spawned.Length==0,
                        $"pickup {id} award={award} count={spawned.Length}");
                    tested.Add(id+award);
                }
            }
        }
    }
}
#endif
