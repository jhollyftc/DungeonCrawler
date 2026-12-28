using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
public static class DepthReviewBuild
{
    public static void Run()
    {
        if(!Application.isBatchMode)throw new System.InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
    }

    public static void Build()
    {
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/MainMenu.unity","Assets/Scenes/DungeonProc.unity"},
            locationPathName="Builds/DepthProfiles/Forgotten.exe",
            target=BuildTarget.StandaloneWindows64, options=BuildOptions.Development
        });
        if(result.summary.result!=BuildResult.Succeeded)throw new System.Exception("Standalone build failed");
        Debug.Log("7A build done "+result.summary.totalTime);
    }
}
