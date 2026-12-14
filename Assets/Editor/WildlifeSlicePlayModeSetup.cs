using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
internal static class WildlifeSlicePlayModeSetup
{
    private const string ForestScenePath = "Assets/Scenes/Game/Forest.unity";

    static WildlifeSlicePlayModeSetup()
    {
        EditorApplication.delayCall += ConfigurePlayModeStartScene;
        EditorApplication.projectChanged += ConfigurePlayModeStartScene;
    }

    private static void ConfigurePlayModeStartScene()
    {
        SceneAsset forestScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ForestScenePath);
        if (forestScene == null)
            return;

        SceneAsset currentStartScene = EditorSceneManager.playModeStartScene;
        if (currentStartScene == null || currentStartScene.name == "SampleScene" || currentStartScene.name == "Lab")
            EditorSceneManager.playModeStartScene = forestScene;
    }
}
