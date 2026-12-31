using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace DungeonGen
{
    public class MainMenuController : MonoBehaviour
    {
        public Button playButton;
        public GameObject menuRoot;
        public VideoPlayer hall;
        public RawImage backdrop;
        public CanvasGroup foreground;
        public AudioSource menuMusic;
        public float musicFadeDuration = 1.6f;
        public string dungeonSceneName = "DungeonProc";

        Texture poster;
        float musicLevel, fade;
        bool leaving;
        MenuOptions options;

        void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (hall && backdrop && hall.clip)
            {
                poster = backdrop.texture;
                hall.renderMode = VideoRenderMode.APIOnly;
                hall.audioOutputMode = VideoAudioOutputMode.None;
                hall.isLooping = true;
                hall.sendFrameReadyEvents = true;
                hall.frameReady += ShowHall;
                hall.errorReceived += HallFailed;
                hall.Play();
            }
            foreground.alpha = 0;
            if (menuMusic)
            {
                menuMusic.ignoreListenerVolume = true;
                musicLevel = menuMusic.volume;
                menuMusic.volume = 0;
                if (!menuMusic.isPlaying && menuMusic.clip) menuMusic.Play();
            }
            Campaign.Leave();
            options = new MenuOptions(this);
            options.SetupCampaign(this);
            playButton.onClick.AddListener(options.ShowCampaign);
        }

        void Update()
        {
            if (leaving || MemorySession.Playing) return;
            fade = Mathf.Min(2.4f, fade + Time.unscaledDeltaTime);
            foreground.alpha = Mathf.SmoothStep(0,1,fade/1.15f);
            if (menuMusic) menuMusic.volume = musicLevel * options.Music * Mathf.SmoothStep(0,1,fade/2.4f);
            if (Input.GetKeyDown(KeyCode.Escape)) options.Back();
        }

        void ShowHall(VideoPlayer player, long frame)
        {
            if (!player.texture) return;
            backdrop.texture = player.texture;
            player.sendFrameReadyEvents = false;
        }

        void HallFailed(VideoPlayer player, string message)
        {
            backdrop.texture = poster;
            Debug.LogWarning("Throne hall still in use. " + message);
        }

        internal void OnPlayPressed()=>Launch(0,null);

        internal void Launch(int previewDepth,int? seed)
        {
            if (leaving || FloorTransition.Active) return;
            if (!Application.isEditor && !Application.CanStreamedLevelBeLoaded(dungeonSceneName))
            {
                Debug.LogError("Enable DungeonProc in the active build profile.");
                return;
            }
            leaving = true;
            foreground.interactable = foreground.blocksRaycasts = false;
            Cursor.visible = false;
            EventSystem.current?.SetSelectedGameObject(null);
            FloorTransition.Enter(dungeonSceneName, musicFadeDuration,previewDepth,seed);
            StartCoroutine(FadeMenu());
        }

        IEnumerator FadeMenu()
        {
            float volume = menuMusic ? menuMusic.volume : 0;
            float alpha = foreground.alpha;
            for (float t=0; t<musicFadeDuration; t+=Mathf.Min(Time.unscaledDeltaTime,.05f))
            {
                foreground.alpha = Mathf.SmoothStep(alpha,0,t/.45f);
                if (menuMusic) menuMusic.volume = Mathf.SmoothStep(volume,0,t/musicFadeDuration);
                yield return null;
            }
            if (menuMusic) menuMusic.Stop();
            if (hall) hall.Stop();
            menuRoot.SetActive(false);
        }

        void OnDestroy()
        {
            if (hall)
            {
                hall.frameReady -= ShowHall;
                hall.errorReceived -= HallFailed;
            }
            if (playButton) if (options != null) playButton.onClick.RemoveListener(options.ShowCampaign);
            options?.Dispose();
        }
    }
}
