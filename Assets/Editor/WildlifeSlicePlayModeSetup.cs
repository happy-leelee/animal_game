using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
internal static class WildlifeSlicePlayModeSetup
{
    private const string LabScenePath = "Assets/Scenes/Game/Lab.unity";

    static WildlifeSlicePlayModeSetup()
    {
        EditorApplication.delayCall += ConfigurePlayModeStartScene;
        EditorApplication.projectChanged += ConfigurePlayModeStartScene;
    }

    private static void ConfigurePlayModeStartScene()
    {
        SceneAsset labScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(LabScenePath);
        if (labScene == null)
            return;

        SceneAsset currentStartScene = EditorSceneManager.playModeStartScene;
        if (currentStartScene == null || currentStartScene.name == "SampleScene")
            EditorSceneManager.playModeStartScene = labScene;
    }
}
