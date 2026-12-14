using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class GameCompletionSceneInstaller
{
    private const string ScenePath = "Assets/Scenes/Game/Ending.unity";
    private static bool queued;

    static GameCompletionSceneInstaller()
    {
        if (!queued) { queued = true; EditorApplication.delayCall += Install; }
    }

    private static void Install()
    {
        queued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(ScenePath)) CreateScene();
        else EnsureSceneContents();
        AddToBuildSettings();
        AssetDatabase.SaveAssets();
    }

    private static void CreateScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject root = new GameObject("Game Completion Scene");
        root.AddComponent<GameCompletionScene>();
        EnsureCamera(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorSceneManager.CloseScene(scene, true);
    }

    private static void EnsureSceneContents()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        bool changed = false;
        bool hasController = false;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponent<GameCompletionScene>() != null) hasController = true;
        if (!hasController)
        {
            GameObject root = new GameObject("Game Completion Scene");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<GameCompletionScene>();
            changed = true;
        }
        changed |= EnsureCamera(scene);
        if (changed) EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
    }

    private static bool EnsureCamera(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<Camera>(true) != null) return false;
        GameObject cameraObject = new GameObject("Ending Scene Camera");
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        return true;
    }

    private static void AddToBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        int index = scenes.FindIndex(scene => scene.path == ScenePath);
        var ending = new EditorBuildSettingsScene(ScenePath, true);
        if (index >= 0) scenes[index] = ending;
        else scenes.Add(ending);
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
