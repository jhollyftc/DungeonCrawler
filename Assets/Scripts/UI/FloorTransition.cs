using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DungeonGen
{
    /// <summary>Owns the depth and seed handoff until the destination finishes Start.</summary>
    [DefaultExecutionOrder(30000)]
    public sealed class FloorTransition : MonoBehaviour
    {
        static FloorTransition current;
        public static bool Active => current != null;

        bool binding;
        Vector3 shrinePosition;
        Quaternion shrineRotation;
        float shrinePitch;

        internal static bool BindAt(CampaignWing hall,FirstPersonController player)
        {
            if(!Begin(1,2,Campaign.Run.seed,.46f))return false;
            current.binding=true;
            current.shrinePosition=hall.transform.InverseTransformPoint(player.transform.position);
            current.shrineRotation=Quaternion.Inverse(hall.transform.rotation)*player.transform.rotation;
            current.shrinePitch=Mathf.DeltaAngle(0,player.cam.localEulerAngles.x);
            return true;
        }

        internal static bool RestoreBinding(CampaignWing hall,FirstPersonController player,CharacterController body)
        {
            if(!current || !current.binding)return false;
            body.enabled=false;
            player.transform.SetPositionAndRotation(hall.transform.TransformPoint(current.shrinePosition),
                hall.transform.rotation*current.shrineRotation);
            player.FaceOpening(current.shrinePitch);
            body.enabled=true;
            return true;
        }

        float opacity;
        Texture2D emblem;
        GUIStyle title, caption;
        string heading, direction;
        bool awakening;
        // Test Dungeon replaces the whole scene on stair travel. Own the two
        // equipped copies only for this crossing, never across menu entries.
        WeaponDefinition blade,bow;
        Smithwork bladeWork,bowWork;
        int knocks;
        float lastKnock;
        const float KnockSpacing = 1.75f, AfterKnocks = 1.55f, CellReveal = 2.25f;

        public static bool Begin(int from, int to, int? seed, float fadeSeconds = .35f, bool returningHome = false, bool resumeLink = false)
        {
            if(Campaign.Active && (!DepthAtlas.Current.Playable(to) ||
                to>from && (Campaign.Run.gear?.RouteClear(to)!=true || Campaign.Run.OwesAnswer(to) || Campaign.Run.OwesRegister(to))))return false;
            if (Active || !CoopSession.Travel(from,to,ref seed)) return false;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex < 0 && (!Application.isEditor || string.IsNullOrEmpty(scene.path)))
            {
                Debug.LogError("Cannot reload an unsaved floor scene.");
                return false;
            }

            var root = new GameObject("Floor transition");
            DontDestroyOnLoad(root);
            current = root.AddComponent<FloorTransition>();
            current.heading = $"Depth {to:00}";
            current.direction = to > from ? "D E S C E N D I N G" :
                to < from ? "A S C E N D I N G" : "R E B U I L D I N G";
            if (Campaign.Active)
            {
                current.heading = resumeLink || !returningHome && to>from ? Campaign.Region(to)+"   ·   "+to :
                    returningHome || Campaign.Run.stage == Campaign.Stage.Sanctuary ? "Sanctuary" : Campaign.Region(to);
                current.direction = returningHome && Campaign.Run.trial ? "T H E   W A R D" :
                    resumeLink ? "T H R O U G H   T H E   V E I L" : returningHome ? "F I N D S   S E C U R E D" : to > from ? "D E S C E N D I N G" :
                    Campaign.Run.Bound ? "B O U N D   O N C E   M O R E" : "A W A K E N I N G";
            }
            if(!Campaign.Active && !CoopSession.Live && from!=to && FindAnyObjectByType<PlayerWeaponSlots>() is PlayerWeaponSlots kit)
            {
                current.blade=kit.CurrentMelee;
                current.bow=kit.FieldBow;
                current.bladeWork=kit.fieldMark;
                current.bowWork=kit.fieldBow;
            }
            current.StartCoroutine(current.Reload(scene, to, seed, Mathf.Max(0f, fadeSeconds)));
            return true;
        }

        public static void Enter(string destination, float duration,int previewDepth=0,int? seed=null)
        {
            if (Active) return;
            var root = new GameObject("Dungeon entrance");
            DontDestroyOnLoad(root);
            current = root.AddComponent<FloorTransition>();
            current.heading = "The Dungeon";
            current.direction = "D E S C E N D I N G";
            if (Campaign.Active)
            {
                current.heading = Campaign.Run.Place;
                current.direction = Campaign.Run.stage == Campaign.Stage.Cell ? "A W A K E N I N G" : "R E T U R N I N G";
            }
            else if(previewDepth>0)current.heading=$"Depth {previewDepth}   ·   {PrisonAscent.Name(previewDepth)}";
            current.StartCoroutine(current.Reload(default,previewDepth,seed??CoopSession.Seed,duration,destination));
        }

        IEnumerator Reload(Scene scene, int depth, int? seed, float duration, string destination = null)
        {
            try
            {
                awakening = Campaign.Active && Campaign.Run.stage == Campaign.Stage.Cell &&
                    !Campaign.Run.Saw(StoryBeat.Awakening);
                if (!awakening) emblem = Resources.Load<Texture2D>("FloorEmblem");
                yield return Fade(0f, 1f, duration);
                // Present the fully opaque frame before scene activation. Generation
                // and the NavMesh bake still require the main thread.
                yield return null;
                DungeonVisualizer.PendingDepth = destination == null || depth>0 ? depth : (int?)null;
                DungeonVisualizer.PendingSeed = seed;
                AsyncOperation loading;
                if (destination != null)
                {
#if UNITY_EDITOR
                    if (!Application.CanStreamedLevelBeLoaded(destination))
                        loading = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                            "Assets/Scenes/" + destination + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                    else
#endif
                        loading = SceneManager.LoadSceneAsync(destination);
                }
                else
#if UNITY_EDITOR
                if (scene.buildIndex < 0)
                    loading = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                        scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                else
#endif
                    loading = SceneManager.LoadSceneAsync(scene.buildIndex);
                if (loading != null)
                {
                    yield return loading;
                    yield return null;
                    yield return null;
                    if((blade || bow) && FindAnyObjectByType<PlayerWeaponSlots>() is PlayerWeaponSlots kit)
                    {
                        kit.Wear(blade?blade:kit.CurrentMelee,bow,PlayerLoadout.Slot.Melee);
                        kit.fieldMark=bladeWork;
                        kit.fieldBow=bowWork;
                    }
                }
                if (awakening)
                {
                    var sound=gameObject.AddComponent<AudioSource>();
                    sound.playOnAwake=false;
                    AudioBus.Route(sound,null);
                    // Let scene activation settle in darkness before counting either beat.
                    var first=MossStory.Tap(0);
                    var second=MossStory.Tap(1);
                    yield return new WaitForSecondsRealtime(.55f);
                    for(int i=0;i<2;i++)
                    {
                        knocks=i+1;
                        lastKnock=Time.unscaledTime;
                        sound.PlayOneShot(i==0?first:second,.67f);
                        yield return new WaitForSecondsRealtime(i==0?KnockSpacing:AfterKnocks);
                    }
                    if(Campaign.Active)
                    {
                        Campaign.Run.story|=StoryBeat.Awakening;
                        Campaign.Save();
                    }
                }
                yield return Fade(1f, 0f, awakening ? CellReveal : .45f);
            }
            finally
            {
                DungeonVisualizer.PendingDepth = null;
                DungeonVisualizer.PendingSeed = null;
                Destroy(gameObject);
            }
        }

        IEnumerator Fade(float start, float end, float duration)
        {
            float elapsed = 0;
            while (elapsed < duration)
            {
                opacity = Mathf.SmoothStep(start, end, elapsed / duration);
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f);
            }
            opacity = end;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        // Draw ahead of the existing IMGUI reticle, interaction prompts and map.
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || opacity <= 0f) return;
            int oldDepth = GUI.depth;
            Color oldColor = GUI.color;
            GUI.depth = -30000;
            float w = Screen.width, h = Screen.height;
            float scale = Mathf.Min(w / 1100f, h / 900f);
            GUI.color = awakening ? new Color(0, 0, 0, opacity) : new Color(0.025f, 0.042f, 0.063f, opacity);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            if (awakening && knocks > 0)
            {
                float age = Time.unscaledTime - lastKnock;
                float pulse = 1f - Mathf.SmoothStep(0f, 1f, age / .75f);
                float captionAlpha = 1f - Mathf.SmoothStep(0f, 1f, (age - .85f) / .62f);
                GUI.color = new Color(1, 1, 1, captionAlpha);
                caption ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                caption.normal.textColor = Color.Lerp(new Color(.88f, .74f, .5f), Color.white, pulse);
                caption.fontSize = Mathf.Max(17, Mathf.RoundToInt(23 * scale));
                GUI.Label(new Rect(0, h / 2 + 153 * scale, w, 52 * scale),
                    knocks == 1 ? "A knock beyond the wall   ·" : "Beyond the wall   ·   ·", caption);
            }
            if (binding || awakening)
            {
                GUI.color=oldColor;
                GUI.depth=oldDepth;
                return;
            }
            float ink = opacity * opacity;
            GUI.color = new Color(1, 1, 1, ink);
            float size = 344 * scale;
            if (emblem) GUI.DrawTexture(new Rect((w - size) / 2, h / 2 - 251 * scale, size, size), emblem);

            title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            caption ??= new GUIStyle(title) { fontStyle = FontStyle.Bold };
            title.fontSize = Mathf.RoundToInt(46 * scale);
            caption.fontSize = Mathf.RoundToInt(14 * scale);
            title.normal.textColor = new Color(1f, .898f, .713f);
            caption.normal.textColor = new Color(.83f, .61f, .32f);
            GUI.Label(new Rect(0, h / 2 + 82 * scale, w, 72 * scale), heading, title);
            GUI.Label(new Rect(0, h / 2 + 163 * scale, w, 32 * scale), direction, caption);
            GUI.color = oldColor;
            GUI.depth = oldDepth;
        }
    }
}
