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

        float opacity;
        Texture2D emblem;
        GUIStyle title, caption;
        string heading, direction;

        public static bool Begin(int from, int to, int? seed, float fadeSeconds = .35f)
        {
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
            current.StartCoroutine(current.Reload(scene, to, seed, Mathf.Max(0f, fadeSeconds)));
            return true;
        }

        public static void Enter(string destination, float duration)
        {
            if (Active) return;
            var root = new GameObject("Dungeon entrance");
            DontDestroyOnLoad(root);
            current = root.AddComponent<FloorTransition>();
            current.heading = "The Dungeon";
            current.direction = "D E S C E N D I N G";
            current.StartCoroutine(current.Reload(default, 0, CoopSession.Seed, duration, destination));
        }

        IEnumerator Reload(Scene scene, int depth, int? seed, float duration, string destination = null)
        {
            try
            {
                emblem = Resources.Load<Texture2D>("FloorEmblem");
                yield return Fade(0f, 1f, duration);
                // Present the fully opaque frame before scene activation. Generation
                // and the NavMesh bake still require the main thread.
                yield return null;
                DungeonVisualizer.PendingDepth = destination == null ? depth : (int?)null;
                DungeonVisualizer.PendingSeed = seed;
                AsyncOperation loading;
                if (destination != null)
                    loading = SceneManager.LoadSceneAsync(destination);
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
                }
                yield return Fade(1f, 0f, .45f);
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
            GUI.color = new Color(0.025f, 0.042f, 0.063f, opacity);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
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
