#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using System.Linq;
namespace DungeonGen
{
    public sealed partial class CoopSession
    {
        internal static string Report => current?$"stage {current.generation} poses {current.received} matches {current.matched} misses {current.missed} peer {current.remoteHP}":"offline";
        internal static void RescueTest()=>current.Send(Msg.Revive);
    }
    sealed class CoopSmoke:MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-coopTest");
            if(index<0 || index+1>=args.Length)return;
            var go=new GameObject("Coop smoke");
            DontDestroyOnLoad(go);
            go.AddComponent<CoopSmoke>().role=args[index+1];
            Application.runInBackground=true;
            Application.targetFrameRate=40;
        }
        static bool WearTest=>Array.IndexOf(Environment.GetCommandLineArgs(),"-wearTest")>=0;
        string role;
        float start;
        void Update(){if(Time.realtimeSinceStartup-start>110){Debug.LogError("[Probe] timeout "+CoopSession.Report);Application.Quit(2);}}
        static void Press(string key)
        {
            var button=FindObjectsByType<Button>()
                .First(x=>x.GetComponent<Text>() && x.GetComponent<Text>().text.Replace(" ","").Contains(key));
            button.onClick.Invoke();
        }
        IEnumerator SaveFrame(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D image;
            {
                // Hidden Windows players may not present a backbuffer.
                var fpc=FindAnyObjectByType<FirstPersonController>();
                var camera=fpc && fpc.cam?fpc.cam.GetComponent<Camera>():FindAnyObjectByType<Camera>();
                if(!camera)camera=Camera.main;
                if(!camera)yield break;
                var rt=RenderTexture.GetTemporary(1120,700,24);
                var old=RenderTexture.active;
                var prev=camera.targetTexture;
                var menu=FindAnyObjectByType<MainMenuController>();
                var canvas=menu?menu.menuRoot.GetComponent<Canvas>():null;
                var oldMask=camera.cullingMask;
                var previousRotation=camera.transform.rotation;
                try
                {
                    camera.targetTexture=rt;
                    if(canvas)
                    {
                        camera.cullingMask=-1;
                        canvas.renderMode=RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera=camera;
                        canvas.planeDistance=camera.nearClipPlane+1;
                        Canvas.ForceUpdateCanvases();
                    }
                    if(fpc && CoopSession.Ally)camera.transform.LookAt(CoopSession.Ally.position+Vector3.up*1.25f);
                    camera.Render();
                    RenderTexture.active=rt;
                    image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    image.Apply();
                }
                finally
                {
                    if(canvas){canvas.worldCamera=null;canvas.renderMode=RenderMode.ScreenSpaceOverlay;}
                    camera.transform.rotation=previousRotation;
                    camera.cullingMask=oldMask;
                    camera.targetTexture=prev;
                    RenderTexture.active=old;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
            var path=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,
                WearTest?"../../../AssetReview/Wear":"../../../AssetReview/Coop"));
            System.IO.Directory.CreateDirectory(path);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(path,name+".png"),image.EncodeToPNG());
            Debug.Log("[Probe] frame "+name);
            Destroy(image);
        }
        IEnumerator Start()
        {
            start=Time.realtimeSinceStartup;
            bool host=role=="host" || role=="keeper";
            bool relay=role=="keeper" || role=="wanderer";
            yield return new WaitForSecondsRealtime(2);
            var menu=FindAnyObjectByType<MainMenuController>();
            Debug.Log("[Probe] menu "+role+" linked "+!string.IsNullOrEmpty(Application.cloudProjectId));
            if(role=="online")
            {
                CoopSession.Connect(menu,true,false,"",s=>Debug.Log("[Probe] online "+(s.StartsWith("Invite")?"code issued":s)));
                yield return new WaitForSecondsRealtime(24);
                CoopSession.Cancel();Application.Quit();yield break;
            }
            void Capture(string name)=>StartCoroutine(SaveFrame(name));
            Capture(role+"-title");
            yield return new WaitForSecondsRealtime(.35f);
            if(role=="solo")
            {
                menu.OnPlayPressed();
                yield return new WaitUntil(()=>FindAnyObjectByType<FirstPersonController>() && !FloorTransition.Active);
                Debug.Log("[Probe] solo "+CoopSession.Report);
                Application.Quit();yield break;
            }
            Press(host?"HOST":"JOIN");
            if(!relay)Press("ONLINE");
            if(!host)
            {
                var field=FindAnyObjectByType<InputField>();
                if(relay)
                {
                    string file=System.IO.Path.Combine(Application.temporaryCachePath,"coop-join.tmp");
                    yield return new WaitUntil(()=>System.IO.File.Exists(file) &&
                        (DateTime.UtcNow-System.IO.File.GetLastWriteTimeUtc(file)).TotalSeconds<40);
                    field.text=System.IO.File.ReadAllText(file);
                    System.IO.File.Delete(file);
                }
                else field.text="127.0.0.1";
            }
            if(!relay){Capture(role+"-hall");yield return new WaitForSecondsRealtime(.4f);}
            Press(host?"CREATESESSION":"JOINSESSION");
            if(host && relay)
            {
                var labels=FindObjectsByType<Text>();
                yield return new WaitUntil(()=>labels.Any(l=>l && l.text.StartsWith("Invite code")));
                var code=labels.First(l=>l && l.text.StartsWith("Invite code")).text.Substring("Invite code".Length).Trim();
                System.IO.File.WriteAllText(System.IO.Path.Combine(Application.temporaryCachePath,"coop-join.tmp"),code);
            }
            yield return new WaitUntil(()=>CoopSession.Ally);
            var local=FindAnyObjectByType<FirstPersonController>();
            var hp=local.GetComponent<Health>();
            var cc=local.GetComponent<CharacterController>();
            if(host && Vector3.Distance(local.transform.position,CoopSession.Ally.position)<1.2f)cc.Move(local.transform.forward*1.5f);
            yield return new WaitForSecondsRealtime(2);
            Debug.Log("[Probe] "+CoopSession.Report+" distance "+Vector3.Distance(local.transform.position,CoopSession.Ally.position));
            Capture(role+"-player");
            var origin=host?LimestoneGrotto.Feet(local.transform):CoopSession.Ally.position;
            var p=new Vector3(Mathf.Round(origin.x),Mathf.Round(origin.y),Mathf.Round(origin.z));
            var dummy=new GameObject("Probe target");
            dummy.transform.position=p;
            // Give the stationary test fixture the critter damage rules without navigation.
            if(WearTest)dummy.AddComponent<DungeonRat>().enabled=false;
            var target=dummy.AddComponent<Health>();
            target.max=100;target.SyncLife(100);
            var pick=Instantiate(Resources.Load<LockpickPickup>("CombatProps/Lockpick"),p,Quaternion.identity);
            if(pick.TryGetComponent<Rigidbody>(out var rb))rb.isKinematic=true;
            var belt=local.GetComponent<PotionBelt>();
            belt.SpendLockpick();
            var initial=belt.Lockpicks;
            Debug.Log("[Probe] fixture "+p+" picks "+initial);
            yield return new WaitForSecondsRealtime(.8f);
            if(host)
            {
                foreach(var skeleton in FindObjectsByType<SkeletonCombat>())
                {
                    if(!skeleton.isActiveAndEnabled || !skeleton.GetComponent<MeleeAttack>().CanAttack ||
                        !skeleton.TryGetComponent<Animator>(out var anim) || !anim.enabled)continue;
                    skeleton.PlayMove(skeleton.Guard?SkeletonCombat.Move.Cleave:SkeletonCombat.Move.Rake);
                    Debug.Log("[Probe] sent attack "+skeleton.Current);
                    break;
                }
            }
            if(WearTest)
            {
                // Host confirms that the dynamic target exists before the guest attacks.
                // This also checks that a periodic tick never invents an injury site.
                if(host)target.TakePeriodicDamage(new DamageInfo{amount=3,type=DamageType.Burn,point=p});
                else
                {
                    float timeout=Time.realtimeSinceStartup+6;
                    yield return new WaitUntil(()=>target.Current<=97 || Time.realtimeSinceStartup>=timeout);
                }
                Debug.Log($"[Probe] burn hp={target.Current} regions={target.Wear?.Regions}");
            }
            if(!host)
            {
                foreach(var type in new[]{DamageType.Melee,DamageType.Projectile,DamageType.Melee})
                    target.TakeDamage(new DamageInfo{amount=11,point=WearTest?p+new Vector3(-.28f,.1f,0):p,direction=Vector3.forward,type=type,instigator=local.gameObject});
                CoopSession.Intercept(pick);
                CoopSession.Mark(Vector3Int.one,1,"Danger",null);
                PlayerMelee.ReplaySpell(WeaponDefinition.Power.Frost,p,p+Vector3.forward*3,2,WeaponDefinition.Edge.None);
            }
            if(WearTest && host)
            {
                float deadline=Time.realtimeSinceStartup+6;
                yield return new WaitUntil(()=>target.Current<=64 || Time.realtimeSinceStartup>=deadline);
            }
            yield return new WaitForSecondsRealtime(1.8f);
            if(WearTest)
            {
                bool ok=target.Current==64 && target.Wear && target.Wear.Last==CreatureWear.Zone.LeftLeg &&
                    target.Wear.Regions==(1<<(int)CreatureWear.Zone.LeftLeg);
                Debug.Log($"[Probe] wear {ok} hp={target.Current} regions={target.Wear?.Regions} last={target.Wear?.Last}");
            }
            Debug.Log("[Probe] fixture result hp "+target.Current+" pick exists "+(bool)pick+" gained "+(belt.Lockpicks-initial));
            if(host)
            {
                var map=FindAnyObjectByType<DungeonMapper>();
                Debug.Log("[Probe] map opened "+map.OpenAtlas());
                yield return new WaitForSecondsRealtime(.15f);
                map.CloseAtlas();
            }
            if(!host)hp.TakeDamage(new DamageInfo{amount=hp.max*2,point=local.transform.position,direction=Vector3.forward});
            yield return new WaitForSecondsRealtime(2);
            Debug.Log("[Probe] down "+CoopSession.Down+" "+CoopSession.Report);
            if(host){yield return new WaitForSecondsRealtime(.4f);CoopSession.RescueTest();}
            yield return new WaitForSecondsRealtime(2);
            Debug.Log("[Probe] recovered "+hp.Current+" "+CoopSession.Report);
            if(host)FloorTransition.Begin(1,2,24681);
            yield return new WaitUntil(()=>!local);
            yield return new WaitUntil(()=>CoopSession.Ally);
            yield return new WaitForSecondsRealtime(2);
            Debug.Log("[Probe] next "+CoopSession.Report);
            if((host && !relay) || (!host && relay))yield return new WaitForSecondsRealtime(5);
            Debug.Log("[Probe] exit "+CoopSession.Report);
            Application.Quit();
        }
    }
}
#endif
