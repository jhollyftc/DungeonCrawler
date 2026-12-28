using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System;
using System.Linq;
using System.Reflection;
using DungeonGen;
using Object=UnityEngine.Object;

// Batch Play Mode encounter on generated stone flooring. The mage uses its
// normal perception, AI, pose, attacks and combat audio throughout.
[InitializeOnLoad]
public static class MagePlay
{
    const string Key="Mage.Play";
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
    static MagePlay(){
        if(!Application.isBatchMode || !SessionState.GetBool(Key,false))return;
        SceneManager.sceneLoaded+=(scene,mode)=>{
            if(scene.name!="DungeonProc")return;
            DungeonVisualizer.PendingSeed=14721;
            DungeonVisualizer.PendingDepth=6;
        };
        EditorApplication.update+=Step;
    }
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/DungeonProc.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }

    static readonly bool Film=Environment.GetCommandLineArgs().Contains("-mageFilm");
    static int frames;
    static Camera cam;
    static ShrineNecromancer mage;
    static Transform player;
    static Health hp;
    static Vector3 origin,site,side,foot;
    static int frame,number,snaps;
    static bool casting,summoning,interrupted,raised,recalled;
    static GameObject sacrifice;
    static float before,started;
    static string spell;
    static readonly Vector3 Y=Vector3.up;
    static T Read<T>(string name)=>(T)typeof(ShrineNecromancer).GetProperty(name,Flags).GetValue(mage);
    static void Snap(string id){
        var rt=cam.targetTexture;
        RenderTexture.active=rt;
        var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        img.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);img.Apply();
        RenderTexture.active=null;
        System.IO.File.WriteAllBytes("Logs/Mage"+id+".jpg",img.EncodeToJPG(94));
        Object.Destroy(img);
    }

    static void Look(Vector3 feet){
        player.position=feet-foot;
        var eye=feet+Y*1.59f;
        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(origin+Y*.52f-eye));
        Physics.SyncTransforms();
    }

    static void Setup(PlayerWeaponSlots slots){
        var vis=Object.FindAnyObjectByType<DungeonVisualizer>();
        player=slots.transform;
        hp=slots.GetComponent<Health>();
        slots.GetComponent<FirstPersonController>().enabled=false;
        var cc=slots.GetComponent<CharacterController>();
        foot=cc.center-Y*(cc.height*.5f);
        cc.enabled=false;
        foreach(var npc in Object.FindObjectsByType<NpcBrain>(FindObjectsSortMode.None))npc.gameObject.SetActive(false);
        cam=Camera.main;
        cam.targetTexture=new RenderTexture(1152,648,24);
        Physics.SyncTransforms();
        var walls=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
        foreach(var room in vis.Generator.Rooms.OrderByDescending(r=>r.Type==RoomType.Start)){
            var center=vis.transform.position+((Vector3)room.InteriorFloorCell+new Vector3(.5f,0,.5f))*vis.cellSize;
            for(int i=0;i<8;i++){
                var dir=Quaternion.Euler(0,45*i,0)*Vector3.forward;
                side=Vector3.Cross(Y,dir);
                if(!NavMesh.SamplePosition(center-dir*2.35f,out var h,.52f,NavMesh.AllAreas))continue;
                origin=h.position;
                site=origin+dir*4.8f;
                if(Physics.CheckBox((site+origin)*.5f+Y*1.2f,new Vector3(.68f,.87f,2.9f),Quaternion.LookRotation(dir),walls,QueryTriggerInteraction.Ignore)
                    || Physics.CheckBox(site+side*1.1f+Y*1.2f,new Vector3(1.62f,.87f,.5f),Quaternion.LookRotation(dir),walls,QueryTriggerInteraction.Ignore)
                    || !Physics.Raycast(site+Y*.45f,Vector3.down,out var floor,.95f,walls,QueryTriggerInteraction.Ignore)
                    || !Physics.Raycast(site+side*2.25f+Y*.45f,Vector3.down,.95f,walls,QueryTriggerInteraction.Ignore))continue;
                site.y=floor.point.y;
                Look(site);
                mage=Object.Instantiate(Resources.Load<GameObject>("ShrineSkeleton"),origin,
                    Quaternion.LookRotation(dir),vis.transform).GetComponent<ShrineNecromancer>();
                mage.GetComponent<NpcPerception>().ForceAlert(player.position,1);
                Debug.Log($"MAGE arena {room.Type} at {origin} player {site} hp {hp.Current}");
                Time.timeScale=1;
                Time.captureDeltaTime=1/30f;
                started=Time.time;
                return;
            }
        }
        throw new Exception("No clear lane");
    }

    static void Step(){
        if(!EditorApplication.isPlaying || !Application.isPlaying || Time.frameCount==frame)return;
        frame=Time.frameCount;
        try{
            if(frame<24)return;
            if(!cam){
                var slots=Object.FindAnyObjectByType<PlayerWeaponSlots>();
                if(!slots && frame<120)return;
                Setup(slots);
                return;
            }
            if(Film){
                Snap("Frame"+frames.ToString("D4"));
                frames++;
            }
            float elapsed=Time.time-started;
            bool swing=mage.GetComponent<MeleeAttack>().IsSwinging;
            if(elapsed>38 || frame>1550)throw new Exception("Encounter timeout at "+mage.transform.position+" "+mage.GetComponent<NpcPerception>().CurrentTarget);
            if(interrupted){
                if(Read<bool>("Casting"))throw new Exception("Cast continued after interrupt");
                if(swing){
                    Debug.Log("MAGE PASS interrupted cast stopped, close melee at "+Vector3.Distance(mage.transform.position,player.position+foot));
                    if(!Film)CheckBusyPool();
                    Done(0);
                }
                return;
            }
            if(swing)throw new Exception("Melee at range");
            if(sacrifice && !sacrifice.GetComponent<Health>().IsDead){
                sacrifice.GetComponent<Health>().TakeDamage(new DamageInfo{amount=300,instigator=player.gameObject,
                    type=DamageType.Projectile,point=sacrifice.transform.position+Y,direction=side});
            }
            if(Read<bool>("Casting")){
                var age=Read<float>("After");
                if(!casting){
                    casting=true;
                    snaps=0;
                    summoning=Read<bool>("Raising");
                    if(!summoning)number++;
                    var voice=mage.GetComponentsInChildren<AudioSource>().First(x=>x.name=="Incantation");
                    spell=voice.clip.name;
                    if(voice.clip.length<Read<float>("Duration"))throw new Exception("Short warning");
                    if(!summoning && spell!=new[]{"ChantStorm","ChantRime","ChantHunger"}[(number-1)%3])
                        throw new Exception("Wrong attack or chant");
                    if(summoning){
                        var target=Read<Vector3>("Site")+Y*.55f;
                        cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position);
                    }
                    before=hp.Current;
                    Debug.Log($"MAGE {number} {spell} at {elapsed:F2}s charge {Read<float>("Duration"):F2} distance {Vector3.Distance(mage.transform.position,site):F2}m sample {frames}");
                    if((mage.transform.position-origin).magnitude>.9f)throw new Exception("Caster closed during cooldown");
                }
                if(!summoning && number==7 && age>-.95f){
                    mage.GetComponent<Health>().TakeDamage(new DamageInfo{amount=2,instigator=player.gameObject,type=DamageType.Projectile,point=mage.transform.position+Y});
                    if(!raised || !recalled)throw new Exception("Missing raise or recall");
                    interrupted=true;
                    Look(mage.transform.position+mage.transform.forward*1.15f);
                    return;
                }
                if(!summoning && number>3 && snaps==0 && age>-.94f)Look(site+side*2.25f);
                if(snaps==0 && age>-.46f){Snap(spell+number+"Wind");snaps++;}
                if(snaps==1 && age>(spell=="ChantRime"?.22f:spell=="ChantStorm"?.092f:spell=="ChantWake"?.19f:.145f)){
                    Snap(spell+number+"Hit");
                    string effect=spell switch{
                        "ChantStorm"=>"Thunder", "ChantRime"=>"Shatter", "ChantRaise"=>"Gravebreak",
                        "ChantWake"=>"Rejoin", _=>number<=3?"Extract":"Dissipate" };
                    var shot=Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).FirstOrDefault(
                        a=>a.clip && a.clip.name==effect && a.isPlaying && a.priority==AudioPriority.WorldImpact);
                    if(!shot || !shot.outputAudioMixerGroup || shot.clip.length<1.5f || shot.minDistance<4)throw new Exception("Missing impact "+effect);
                    Debug.Log($"RITE {effect} gain={shot.volume:F2} frames={frames} playing={shot.isPlaying} group={shot.outputAudioMixerGroup}");
                    snaps++;
                }
            }else if(casting){
                casting=false;
                Debug.Log("MAGE "+spell+" damage "+(before-hp.Current));
                if(summoning){
                    var name=spell=="ChantWake"?"Revenant":"Oathbound dead";
                    var mob=GameObject.Find(name);
                    if(!mob)throw new Exception("Missing "+name);
                    if(spell=="ChantRaise")raised=true;
                    if(spell=="ChantWake")recalled=true;
                    mob.SetActive(false);
                    Look(site);
                }else{
                    if(number<=3 && before<=hp.Current)throw new Exception("No impact on stationary target");
                    if(number>3 && before>hp.Current)throw new Exception("Damage after dodge");
                    Look(site);
                    if(number==1){
                        // Fresh, non-conjured remains that the mage can claim once.
                        sacrifice=Object.Instantiate(mage.servant,origin+(site-origin)*.47f+side*1.15f,
                            mage.transform.rotation,mage.transform.parent);
                    }
                }
            }
        }catch(Exception e){Debug.LogException(e);Done(1);}
    }
    static void CheckBusyPool(){
        var impact=Resources.Load<AudioClip>("DeathRites/Thunder");
        var incidental=Resources.Load<AudioClip>("DeathRites/Fracture");
        OneShotAudioPool.Play(impact,site,.75f,1,null,AudioSpatial.Default,AudioPriority.WorldImpact);
        for(int i=0;i<12;i++)
            OneShotAudioPool.Play(incidental,site,.08f,1,null,AudioSpatial.Default);
        if(!Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(a=>
            a.clip==impact && a.isPlaying && a.priority==AudioPriority.WorldImpact))
            throw new Exception("Ambient impacts stole a spell release");
        Debug.Log("RITE PASS busy pool");
    }

    static void Done(int result){
        SessionState.EraseBool(Key);EditorApplication.update-=Step;EditorApplication.Exit(result);
    }
}
