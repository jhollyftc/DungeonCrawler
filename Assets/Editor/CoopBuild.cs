using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
public static class CoopBuild
{
    public static void Run()=>Build(BuildOptions.Development);
    public static void Quick()=>Build(BuildOptions.Development|BuildOptions.BuildScriptsOnly);
    static void Build(BuildOptions options)
    {
        const string path="Assets/Resources/CoopGear.asset";
        if (!AssetDatabase.LoadAssetAtPath<DungeonGen.CoopGear>(path))
        {
            var gear=ScriptableObject.CreateInstance<DungeonGen.CoopGear>();
            MeshFilter Model(string name)=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Prefabs/Props/"+name+".prefab").GetComponentInChildren<MeshFilter>(true);
            gear.sword=Model("Sword_01_Pickup");
            gear.shield=Model("Shield_P");
            AssetDatabase.CreateAsset(gear,path);
        }
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/MainMenu.unity","Assets/Scenes/DungeonProc.unity"},
            locationPathName="Builds/Coop/Forgotten.exe",
            target=BuildTarget.StandaloneWindows64, options=options
        });
        EditorApplication.Exit(result.summary.result==BuildResult.Succeeded?0:1);
    }
}
