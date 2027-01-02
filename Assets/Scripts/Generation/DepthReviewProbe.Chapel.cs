#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        IEnumerator ChapelReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            Time.timeScale=1;
            yield return new WaitForSecondsRealtime(1);
            bool shortcut=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-chapelShortcut")>=0;
            bool first=shortcut || System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-firstFuneral")>=0;
            if(shortcut){
                FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
                Button("TEST CHAPEL").onClick.Invoke();
                Check(Campaign.Active && Campaign.Run.arrived && !File.Exists(SaveFile),"isolated Chapel shortcut");
            }else{
                Check(Campaign.Begin(false),"isolated Chapel save");
                var setup=Campaign.Run;
                setup.stage=first?Campaign.Stage.Expedition:Campaign.Stage.Sanctuary;
                if(first){setup.trial=true;setup.health=100;}
                setup.depth=1;
                setup.secured=new Campaign.Kit{weapon="Weapon_Sword_01"};
                setup.carried=setup.secured;
                setup.gear=GearLedger.Begin(setup);
                Check(Campaign.Save(),"return to Chapel");
                FloorTransition.Enter("DungeonProc",.05f);
            }
            var r=Campaign.Run;
            while(FloorTransition.Active)yield return null;
            yield return new WaitForSecondsRealtime(1);
            var wing=GameObject.Find("Rose of the forgotten").GetComponentInParent<CampaignWing>();
            var t=wing.transform;
            var cam=Camera.main;
            FindAnyObjectByType<FirstPersonController>().enabled=false;
            var folder=Path.Combine(Root,"Logs/ChapelReview");
            Directory.CreateDirectory(folder);
            if(first){
                var player=FindAnyObjectByType<CampaignPlayer>();
                var funeral=FindAnyObjectByType<FirstFuneral>();
                var altarAction=System.Array.Find(wing.GetComponentsInChildren<CampaignAction>(),a=>a.kind==CampaignAction.Kind.Bind);
                Check(funeral && !player.Sheltered,"unbound and vulnerable");
                void HitAll(string who){
                    foreach(var hp in funeral.GetComponentsInChildren<Health>())
                        if(hp.name.StartsWith(who))hp.TakeDamage(new DamageInfo{amount=150,instigator=player.gameObject,type=DamageType.Melee,direction=funeral.transform.forward,point=hp.transform.position});
                }
                void Shot(string name,float z=59.85f,float y=1.38f){
                    cam.transform.SetPositionAndRotation(t.TransformPoint(3f,1.56f,z),Quaternion.LookRotation(t.TransformPoint(3f,y,y<1?z+3:64f)-t.TransformPoint(3f,1.56f,z)));
                    var tex=new RenderTexture(1440,810,24);
                    cam.targetTexture=tex;cam.Render();Capture(cam,Path.Combine(folder,name));cam.targetTexture=null;Destroy(tex);
                }
                var motor=player.GetComponent<CharacterController>();
                void WalkTo(float z){
                    motor.enabled=false;player.transform.position=t.TransformPoint(3,.04f,z);motor.enabled=true;
                }
                if(shortcut)Check(Mathf.Abs(t.InverseTransformPoint(player.transform.position).z-36)<1,"start in potion hallway");
                WalkTo(37);
                yield return new WaitForSeconds(.4f);
                Check(r.arrived==shortcut && funeral.transform.parent==wing.transform,"encounter prepared before threshold");
                Shot("Supplies",37,.3f);
                foreach(var bottle in funeral.GetComponentsInChildren<HealingFlask>()){
                    var p=t.InverseTransformPoint(bottle.transform.position);
                    Check(Mathf.Abs(p.x-3)>1 && p.y>.7f,"recessed supplies");
                    var shelfEye=t.TransformPoint(3,1.56f,39);
                    var ray=bottle.transform.position+Vector3.up*.14f-shelfEye;
                    Check(!Physics.SphereCast(shelfEye,.2f,ray.normalized,out _,ray.magnitude-.19f,1,QueryTriggerInteraction.Ignore),"shelf reachable");
                }
                player.Use(altarAction);
                Check(!r.Bound,"no early binding");
                Check(funeral.GetComponentsInChildren<HealingFlask>().Length==4,"approach supplies");
                Check(System.Array.FindAll(funeral.GetComponentsInChildren<Health>(),h=>h.name.StartsWith("Nave")||h.name.StartsWith("Brother")).Length==7,"four spiders and three Brothers");
                Shot("Approach",43);
                Check(funeral.GetComponentsInChildren<SpiderEgg>().Length==9,"nine breakable sacs");
                WalkTo(49);
                yield return new WaitForSeconds(.4f);
                Check(r.arrived && wing.GetComponentsInChildren<FirstFuneral>().Length==1,"single encounter on arrival");
                Shot("Infestation",48);
                var pack=funeral.GetComponentsInChildren<DungeonRat>();
                Check(pack.Length==4 && System.Array.FindAll(pack,a=>a.transform.localPosition.y>2).Length==2,"two spiders on silk");
                Shot("Eggs",47,0);
                var life=player.GetComponent<Health>();
                life.damageLocked=true;
                if(!shortcut)yield return new WaitForSeconds(9.5f);
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-spiderFight")>=0){
                    // Draw both hanging spiders down, then retreat into the collapsed doorway.
                    var last=System.Array.ConvertAll(pack,b=>b.transform.position);
                    float jump=0;
                    foreach(var goal in new[]{new Vector3(3,0,52),new Vector3(3,0,47),new Vector3(-4,0,48)}){
                        bool bitten=false;
                        for(float time=0;time<6;time+=Time.deltaTime){
                            var step=t.TransformPoint(goal)-player.transform.position;
                            step.y=0;
                            motor.Move(Vector3.ClampMagnitude(step,Time.deltaTime*3.8f)-Vector3.up*(2*Time.deltaTime));
                            yield return null;
                            for(int i=0;i<pack.Length;i++){
                                var at=pack[i].transform.position;
                                jump=Mathf.Max(jump,Vector3.Distance(last[i],at)-Time.deltaTime*8);
                                last[i]=at;
                                if(time>2 && pack[i].Biting)bitten=true;
                            }
                        }
                        Check(funeral.Hunting && bitten,"spiders still biting at "+t.InverseTransformPoint(player.transform.position));
                        Check(System.Array.TrueForAll(pack,b=>b.transform.localPosition.y<.16f),"all four remain grounded");
                        Check(jump<.4f,"continuous spider movement "+jump);
                    }
                    var remains=pack[0].GetComponentInChildren<SkinnedMeshRenderer>();
                    HitAll("Nave");
                    yield return new WaitForSeconds(7);
                    var height=remains.bounds.center.y;
                    yield return new WaitForSeconds(2);
                    Check(remains && remains.bounds.center.y<height-.1f,"spider remains sink");
                    yield return new WaitForSeconds(2);
                    Check(!remains,"sunken spider removed");
                    yield break;
                }
                WalkTo(52.4f);
                yield return new WaitForSeconds(4.5f);
                Shot("Hunt",49,0);
                foreach(var bug in pack){
                    var bones=bug.GetComponentsInChildren<Transform>();
                    Vector3 Joint(string n)=>System.Array.Find(bones,x=>x.name==n).position;
                    var jaw=(Joint("FangL")+Joint("FangR"))*.5f-Joint("Abdomen");
                    Check(Vector3.Dot(jaw,bug.transform.forward)>0,"fangs forward");
                }
                for(int i=0;i<pack.Length;i++)for(int j=0;j<i;j++)
                    Check(Vector3.Distance(pack[i].transform.position,pack[j].transform.position)>.48f,"separate spiders");
                foreach(var spider in funeral.GetComponentsInChildren<Health>())
                    if(spider.name.StartsWith("Nave"))Check(spider.transform.localPosition.y<.16f && spider.GetComponent<UnityEngine.AI.NavMeshAgent>().isOnNavMesh,"spider can be reached");
                HitAll("Nave");
                yield return new WaitForSeconds(1.2f);
                Shot("Carapaces",49,0);
                life.damageLocked=false;
                Check(r.naveCleared,"spiders cleared");
                motor.enabled=false;player.transform.position=t.TransformPoint(.84f,.04f,54.32f);motor.enabled=true;
                yield return null;
                Shot("Vigil");
                var monk=funeral.transform.Find("Brother 1");
                var joints=monk.GetComponentsInChildren<Transform>();
                var skull=System.Array.Find(joints,b=>b.name=="mixamorig:Head");
                var prayer=skull.position;
                var bow=skull.rotation;
                yield return new WaitForSeconds(.86f);
                Check(Vector3.Distance(prayer,skull.position)<.001f && Quaternion.Angle(bow,skull.rotation)<.1f,"still prayer");
                Check(r.Saw(StoryBeat.MetTom),"Tom before bell");
                var positions=new Vector3[3];
                for(int i=0;i<3;i++)positions[i]=funeral.transform.Find("Brother "+(i+1)).position;
                cam.transform.SetPositionAndRotation(t.TransformPoint(-.04f,1.56f,53.45f),t.rotation);
                var bellFrame=new RenderTexture(1440,810,24);
                cam.targetTexture=bellFrame;cam.Render();Capture(cam,Path.Combine(folder,"Bell"));cam.targetTexture=null;Destroy(bellFrame);
                void Hook(string file,Vector3 eye){
                    var at=t.TransformPoint(eye);
                    cam.transform.SetPositionAndRotation(at,Quaternion.LookRotation(t.TransformPoint(-.04f,1.83f,55.22f)-at));
                    var rt=new RenderTexture(960,540,24);
                    cam.targetTexture=rt;cam.Render();Capture(cam,Path.Combine(folder,file));cam.targetTexture=null;Destroy(rt);
                }
                Hook("Loop",new(-.04f,1.87f,54.76f));
                Hook("Side",new(.45f,1.84f,55.22f));
                var pivot=funeral.transform.Find("Funeral bell pivot");
                var rest=pivot.localRotation;
                pivot.localRotation=rest*Quaternion.Euler(26,0,0);
                Hook("Swing",new(.92f,1.39f,55.12f));
                pivot.localRotation=rest;
                cam.transform.SetPositionAndRotation(t.TransformPoint(.84f,1.56f,54.32f),Quaternion.LookRotation(t.TransformDirection(-.88f,0,.90f)));
                funeral.Interact(player.transform);
                Check(MemorySession.Playing,"funeral started");
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-skipVigil")>=0)
                    FindAnyObjectByType<MemorySession>().Skip();
                float end=Time.realtimeSinceStartup+130;
                var memory=FindAnyObjectByType<MemorySession>();
                bool restored=false,returning=false,closeUp=false;
                while(MemorySession.Playing && Time.realtimeSinceStartup<end){
                    if(memory.Step==3 && !restored){
                        memory.View.Render();
                        Capture(memory.View,Path.Combine(folder,"Glory"));
                        restored=true;
                    }
                    if(memory.Step==5 && !closeUp){
                        memory.View.Render();
                        Capture(memory.View,Path.Combine(folder,"Bier"));
                        closeUp=true;
                    }
                    if(memory.Step==9) returning=true;
                    yield return null;
                }
                if(restored)Check(returning,"reverse dissolve");
                Check(!MemorySession.Playing,"return from funeral");
                var landing=t.InverseTransformPoint(player.transform.position);
                Check(Mathf.Abs(landing.x-3)<.05f && Mathf.Abs(landing.z-53.95f)<.05f &&
                    Vector3.Dot(cam.transform.forward,t.forward)>.98f,"control returned in centre aisle facing Brothers");
                yield return new WaitForSeconds(3.32f);
                void FromAisle(string name){
                    var frame=new RenderTexture(1440,810,24);
                    cam.targetTexture=frame;cam.Render();Capture(cam,Path.Combine(folder,name));cam.targetTexture=null;Destroy(frame);
                }
                FromAisle("Answer");
                yield return new WaitForSeconds(.9f);
                FromAisle("Possession");
                yield return new WaitForSeconds(.63f);
                FromAisle("Lift");
                yield return new WaitForSeconds(1.86f);
                Check(r.bellHeard && !r.Bound,"bell saved");
                Shot("Awake");
                float until=Time.time+4;
                while(!funeral.transform.Find("Hollow voice") && Time.time<until)yield return null;
                Shot("Summon",57);
                Check(funeral.transform.Find("Hollow voice"),"summoned a hostile wisp");
                yield return new WaitForSeconds(5.15f);
                for(int i=0;i<3;i++)
                    Check(Vector3.Distance(positions[i],funeral.transform.Find("Brother "+(i+1)).position)>.5f,"Brother advances");
                Check(player.GetComponent<Health>().Current<100,"wisp damage");
                var spine=System.Array.Find(joints,b=>b.name=="mixamorig:Spine");
                var upright=spine.localRotation;
                var target=monk.GetComponent<Health>();
                target.TakeDamage(new DamageInfo{amount=12,point=skull.position,direction=-monk.forward,instigator=player.gameObject,type=DamageType.Melee});
                yield return new WaitForSeconds(.12f);
                Check(!target.IsDead && Quaternion.Angle(upright,spine.localRotation)>7,"Brother recoil");
                // Kill a Brother during the next spoken invocation, while the other voices are independent.
                var voices=funeral.GetComponentsInChildren<AudioSource>();
                AudioSource Calling()=>System.Array.Find(voices,v=>v && v.clip && v.clip.name.StartsWith("NaveName") && v.isPlaying);
                until=Time.time+5;
                while(!Calling() && Time.time<until)yield return null;
                var speaker=Calling();
                Check(speaker,"Brother speaking before lethal hit");
                var victim=speaker.GetComponentInParent<Health>();
                victim.TakeDamage(new DamageInfo{amount=1000,instigator=player.gameObject,type=DamageType.Melee,
                    direction=t.forward,point=speaker.transform.position});
                Check(victim.IsDead && !speaker.isPlaying && funeral.transform.Find("Expelled spirit"),"voice cut and spirit expelled on lethal hit");
                yield return new WaitForSeconds(.22f);
                Shot("Release",55,1.35f);
                yield return new WaitForSeconds(1.3f);
                Check(!funeral.transform.Find("Expelled spirit") && victim,"burst clears before corpse");
                player.GetComponent<Health>().TakeDamage(new DamageInfo{amount=1000,instigator=funeral.gameObject,type=DamageType.Melee,direction=-t.forward});
                yield return new WaitForSecondsRealtime(2);
                while(FloorTransition.Active)yield return null;
                yield return new WaitForSecondsRealtime(1);
                funeral=FindAnyObjectByType<FirstFuneral>();
                player=FindAnyObjectByType<CampaignPlayer>();
                Check(funeral && Campaign.Run.bellHeard && Campaign.Run.naveCleared && !MemorySession.Playing && !player.GetComponent<Health>().IsDead,"retry after bell");
                yield return new WaitForSeconds(.5f);
                HitAll("Brother");
                Check(Campaign.Run.brothersDefeated,"Brothers defeated");
                yield return new WaitForSeconds(2.4f);
                t=funeral.transform;
                cam=Camera.main;
                Shot("Fallen",59,0);
                Check(System.Array.FindAll(funeral.GetComponentsInChildren<Rigidbody>(),b=>
                    b.name.EndsWith("Hips") && t.InverseTransformPoint(b.position).y>0).Length==3,"grounded Brothers");
                yield return new WaitForSeconds(.9f);
                Check(!Campaign.Run.heardStillness,"silent aftermath");
                var hall=funeral.GetComponentInParent<CampaignWing>();
                player.Use(System.Array.Find(hall.GetComponentsInChildren<CampaignAction>(),a=>a.kind==CampaignAction.Kind.Bind));
                Check(Campaign.Run.Bound,"binding after fight");
                if(shortcut)Check(!File.Exists(SaveFile),"campaign slot untouched");
                yield return new WaitForSeconds(.53f);
                Shot("Binding",62,2);
                yield return new WaitForSeconds(.55f);
                Shot("Cleansing",54,1.2f);
                yield return new WaitForSecondsRealtime(3);
                Check(!funeral || (!funeral.transform.Find("Brother 1") && !funeral.transform.Find("Brother 2") &&
                    !funeral.transform.Find("Brother 3")),"Brothers released at binding");
                yield break;
            }
            var rt=new RenderTexture(1440,810,24);
            cam.targetTexture=rt;
            foreach(var (name,x,z,tx,ty,tz) in new[]{
                ("Altar",3f,60.3f,3f,1.49f,65f),("Steps",.73f,61.4f,3f,.55f,63.9f),
                ("EastAisle",7f,53f,10f,1.42f,52f),
                ("Window1",-.66f,52.65f,-4.5f,4.5f,51f),("Window2",-.66f,57f,-4.5f,4.5f,57f),
                ("Window3",1.52f,63f,-4.5f,4.5f,63f),
                ("Rose",3f,60.5f,3f,6.75f,69f),("Pews",3f,60.85f,.63f,.83f,58.65f),
                ("Nave",3f,48f,3f,3.25f,64f),("West",-.22f,54f,-6f,1.5f,54f),
                ("Smithy",-5.09f,54f,-9f,1.48f,54f),("Study",-5.09f,63f,-9f,1.4f,63f),
                ("Recess",-6.65f,61.3f,-6f,1.47f,58.5f),("Reverse",-6.6f,55.55f,-6f,1.5f,58.5f),
                ("Swords",-6.72f,54f,-10.5f,4.22f,54f),("Lion",-6.8f,63f,-10.5f,4.3f,63f),
                ("EntryFlag",-2.88f,52f,-3f,4.4f,46.5f),
                ("ForgeInside",-6.1f,54.52f,-4.5f,2.05f,54f),("ForgeOutside",-2.86f,53.48f,-4.5f,2.05f,54f),
                ("StudyInside",-6.1f,62.48f,-4.5f,2.05f,63f),("StudyOutside",-2.86f,63.52f,-4.5f,2.05f,63f),
                ("StudyWall",-9.6f,65.9f,-4.6f,3f,63f),("ForgeWall",-9.6f,52f,-4.6f,3f,54f),
                ("Bench",-5.86f,51f,-8f,1.6f,57f),("Focus",-6f,60f,-8f,1.6f,66f)})
            {
                var pos=t.TransformPoint(x,1.6f,z);
                cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(t.TransformPoint(tx,ty,tz)-pos));
                yield return null;
                yield return null;
                Capture(cam,Path.Combine(folder,name));
            }
            cam.targetTexture=null;
            Destroy(rt);
            foreach(int z in new[]{54,63})
            {
                Check(wing.Inside(t.TransformPoint(-7,0,z)),"refuge extends to "+z);
                var start=t.TransformPoint(-2.8f,.45f,z);
                Check(!Physics.CapsuleCast(start,start+Vector3.up, .32f,-t.right,out var hit,3.37f,~0,
                    QueryTriggerInteraction.Ignore),"door clearance "+z+" "+hit.collider);
            }
            foreach(var (z,height) in new[]{(62.27f,0f),(62.57f,.18f),(62.87f,.36f)})
            {
                var foot=t.TransformPoint(3,1,z);
                Check(Physics.Raycast(foot,Vector3.down,out var step,1.2f) &&
                    Mathf.Abs(step.distance+height-1)<.025f,"chancel height "+height+" "+step.collider);
            }
            var eye=t.TransformPoint(3,1.8f,62.96f);
            Check(Physics.Raycast(eye,t.TransformPoint(3,1.23f,64)-eye,out var altar,2) &&
                altar.collider.TryGetComponent<CampaignAction>(out var bind) && bind.kind==CampaignAction.Kind.Bind,
                "bind from altar front "+altar.collider);
            var actor=FindAnyObjectByType<FirstPersonController>().GetComponent<CharacterController>();
            actor.enabled=false;
            actor.transform.position=t.TransformPoint(3,actor.height*.5f-actor.center.y+.04f,62.05f);
            actor.enabled=true;
            Physics.SyncTransforms();
            for(int i=0;i<32;i++)actor.Move(t.forward*.05f-Vector3.up*.04f);
            var feet=t.InverseTransformPoint(actor.transform.position+Vector3.up*(actor.center.y-actor.height*.5f));
            // The capsule stops one radius before the altar. Check against the actual landing edge.
            Check(feet.z>62.78f && feet.y>.34f && feet.y<.49f && actor.isGrounded,"climb altar steps "+feet);
            for(int i=0;i<34;i++)actor.Move(-t.forward*.05f-Vector3.up*.05f);
            Check(t.InverseTransformPoint(actor.transform.position).z<62.3f,"return to nave");
            int count=0;
            foreach(var action in wing.GetComponentsInChildren<CampaignAction>())
                if(CampaignWing.InWorkshop(t.InverseTransformPoint(action.transform.position)))count++;
            Check(count==5,"five workshop actions found "+count);
        }
    }
}
#endif
