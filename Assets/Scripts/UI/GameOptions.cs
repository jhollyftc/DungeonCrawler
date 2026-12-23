using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DungeonGen
{
    internal static class GameOptions
    {
        const string Key = "Forgotten.Options.";
        public static readonly string[] Presets = { "Low", "Medium", "High", "Ultra" };
        public static int Graphics { get; private set; }
        public static float Music { get; private set; }
        public static float Effects { get; private set; }
        public static float Sensitivity { get; private set; }
        static UniversalRenderPipelineAsset runtimePipeline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Load()
        {
            Set(PlayerPrefs.GetInt(Key+"Graphics",2),
                PlayerPrefs.GetFloat(Key+"Music",1),
                PlayerPrefs.GetFloat(Key+"Effects",1),
                PlayerPrefs.GetFloat(Key+"Sensitivity",1));
        }

        public static void Set(int quality, float music, float effects, float sensitivity)
        {
            Graphics = Mathf.Clamp(quality,0,Presets.Length-1);
            Music = Mathf.Clamp01(music);
            Effects = Mathf.Clamp01(effects);
            Sensitivity = Mathf.Clamp(sensitivity,.25f,3f);
            AudioListener.volume = Effects;
            // Leave the project's PC asset untouched, including after Play Mode.
            if (!runtimePipeline)
            {
                if (Graphics == 2 || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)) return;
                runtimePipeline = Object.Instantiate(asset);
                runtimePipeline.hideFlags = HideFlags.DontSave;
                QualitySettings.renderPipeline = runtimePipeline;
            }
            runtimePipeline.renderScale = Graphics switch { 0 => .7f, 1 => .85f, 3 => 1.2f, _ => 1f };
            runtimePipeline.shadowDistance = Graphics switch { 0 => 6, 1 => 8, 3 => 14, _ => 10 };
            runtimePipeline.shadowCascadeCount = Graphics switch { 0 => 1, 1 => 2, _ => 4 };
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(Key+"Graphics",Graphics);
            PlayerPrefs.SetFloat(Key+"Music",Music);
            PlayerPrefs.SetFloat(Key+"Effects",Effects);
            PlayerPrefs.SetFloat(Key+"Sensitivity",Sensitivity);
            PlayerPrefs.Save();
        }
    }
}
