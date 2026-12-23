using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DungeonGen
{
    [DefaultExecutionOrder(-9000)]
    public sealed class PauseMenu : MonoBehaviour
    {
        GameObject overlay;
        MenuOptions menu;
        bool open, resuming, leaving, viewingMap;
        bool audioWasPaused;
        DungeonMapper atlas;

        void Update()
        {
            if (viewingMap)
            {
                if (!atlas || !atlas.isActiveAndEnabled || FloorTransition.Active || !atlas.AtlasInput()) CloseMap();
                return;
            }
            if (leaving || FloorTransition.Active) return;
            if (resuming)
            {
                // Keep UI clicks and submit presses out of the gameplay input frame.
                Resume();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) HandleEscape();
            else if (!open && Input.GetKeyDown(KeyCode.Tab)) OpenMap();
        }

        internal void OpenMap()
        {
            if (Hitstop.Paused || FloorTransition.Active ||
                (TryGetComponent<PlayerLockpicking>(out var lockpick) && lockpick.isActiveAndEnabled)) return;
            var map=FindAnyObjectByType<DungeonMapper>();
            if (!map || !map.isActiveAndEnabled || !map.OpenAtlas()) return;
            atlas=map;
            viewingMap=true;
            audioWasPaused=AudioListener.pause;
            Hitstop.Pause(true);
            AudioListener.pause=true;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        void CloseMap()
        {
            if (atlas) atlas.CloseAtlas();
            atlas=null;
            viewingMap=false;
            resuming=true;
        }

        internal void HandleEscape()
        {
            if (viewingMap) { CloseMap(); return; }
            if (open)
            {
                if (menu.InSubmenu) menu.Back();
                else resuming = true;
                return;
            }

            // The lockpick action consumes Escape to withdraw the pick.
            if (TryGetComponent<PlayerLockpicking>(out var pick) && pick.isActiveAndEnabled) return;
            var map = FindAnyObjectByType<DungeonMapper>();
            if (map && map.visible) { map.visible = false; return; }
            if (!overlay) Build();
            open = true;
            audioWasPaused = AudioListener.pause;
            Hitstop.Pause(true);
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            overlay.SetActive(true);
            menu.FocusResume();
        }

        void Build()
        {
            if (!EventSystem.current)
                new GameObject("Dungeon UI input",typeof(EventSystem),typeof(InputSystemUIInputModule));
            overlay = new GameObject("Pause canvas",typeof(RectTransform),typeof(Canvas),
                typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var shade = new GameObject("Veil",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            shade.rectTransform.SetParent(overlay.transform,false);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;
            shade.color = new Color32(3,10,14,155);
            menu = new MenuOptions(overlay.transform,null,()=>resuming=true,ReturnToTitle);
        }

        void ReturnToTitle()
        {
            if (leaving) return;
            if (!Application.CanStreamedLevelBeLoaded("MainMenu"))
            {
                Debug.LogError("Enable MainMenu in the active build profile.");
                return;
            }
            leaving = true;
            overlay.AddComponent<CanvasGroup>().interactable = false;
            OneShotAudioPool.StopAll();
            PlayerMessage.Clear();
            SceneManager.LoadSceneAsync("MainMenu");
        }

        void Resume()
        {
            open = resuming = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            if (overlay) overlay.SetActive(false);
            Hitstop.Pause(false);
            AudioListener.pause = audioWasPaused;
            if (!leaving)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void OnDisable()
        {
            if (viewingMap) CloseMap();
            if (open || resuming) Resume();
        }

        void OnDestroy()
        {
            menu?.Dispose();
            if (overlay) Destroy(overlay);
        }
    }
}
