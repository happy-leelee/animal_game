using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class AnimalIdentificationSceneInstaller
{
    private const string SceneFolder = "Assets/Scenes/Game";
    private const string RegistryPath = "Assets/Resources/AnimalPresentationRegistry.asset";
    private const string BadgerPreviewFolder = "Assets/Resolution/Models/AnimalPreviews";
    private const string BadgerPreviewPath = BadgerPreviewFolder + "/BadgerPreview.prefab";
    private static bool queued;

    static AnimalIdentificationSceneInstaller()
    {
        if (!queued) { queued = true; EditorApplication.delayCall += Install; }
    }

    private static void Install()
    {
        queued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EnsureRegistry();
        foreach (string name in new[] { "CheckMatch", "Results_correct", "Results_failed" })
        {
            string path = SceneFolder + "/" + name + ".unity";
            if (!File.Exists(path)) CreateScene(path);
            else EnsureSceneCamera(path);
        }
        AddScenesToBuildSettings();
        AssetDatabase.SaveAssets();
    }

    private static void CreateScene(string path)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject root = new GameObject("Animal Identification Scene");
        root.AddComponent<AnimalIdentificationSceneFlow>();
        EnsureCamera(scene);
        EditorSceneManager.SaveScene(scene, path);
        EditorSceneManager.CloseScene(scene, true);
    }

    private static void EnsureSceneCamera(string path)
    {
        Scene scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        if (EnsureCamera(scene)) EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
    }

    private static bool EnsureCamera(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<Camera>(true) != null) return false;
        GameObject cameraObject = new GameObject("Identification Scene Camera");
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.nearClipPlane = .3f;
        camera.farClipPlane = 1000f;
        return true;
    }

    private static void EnsureRegistry()
    {
        AnimalPresentationRegistry registry = AssetDatabase.LoadAssetAtPath<AnimalPresentationRegistry>(RegistryPath);
        if (registry == null)
        {
            registry = ScriptableObject.CreateInstance<AnimalPresentationRegistry>();
            AssetDatabase.CreateAsset(registry, RegistryPath);
        }

        var presentations = new List<AnimalPresentationRegistry.Presentation>(registry.GetPresentations());
        AddOrUpdatePresentation(presentations, "raccoon_dog_01", "너구리", "Assets/Models/RaccoonDogImported/RaccoonDog_AllAnimation.fbx", "Assets/Animations/RaccoonDog.controller");
        AddOrUpdatePresentation(presentations, "nuthatch_01", "동고비", "Assets/Models/Nuthatcher/Nuthatcher_Reveal.fbx", null);
        AddOrUpdatePresentation(presentations, "robin_01", "울새", "Assets/Resolution/Models/EurasianRobin/eurasian robin_free.fbx", null);
        EnsureBadgerPreviewPrefab();
        AddOrUpdatePresentation(presentations, "badger_01", "오소리", BadgerPreviewPath, null);
        registry.SetPresentations(presentations.ToArray());
        EditorUtility.SetDirty(registry);
    }

    private static void AddOrUpdatePresentation(List<AnimalPresentationRegistry.Presentation> list, string id, string name, string modelPath, string controllerPath)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null) return;
        var presentation = new AnimalPresentationRegistry.Presentation
        {
            speciesId = id,
            koreanName = name,
            modelPrefab = model,
            idleController = string.IsNullOrEmpty(controllerPath) ? null : AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath),
            displayMaterial = id == "raccoon_dog_01"
                ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/RaccoonDogImported/M_RaccoonDog_URP.mat")
                : null
        };
        int index = list.FindIndex(item => item != null && string.Equals(item.speciesId, id, System.StringComparison.OrdinalIgnoreCase));
        if (index >= 0) list[index] = presentation;
        else list.Add(presentation);
    }

    private static GameObject EnsureBadgerPreviewPrefab()
    {
        GameObject savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BadgerPreviewPath);
        if (savedPrefab != null) return savedPrefab;
        if (!File.Exists("Assets/Scenes/Game/Forest.unity")) return null;

        Scene forest = SceneManager.GetSceneByPath("Assets/Scenes/Game/Forest.unity");
        bool opened = !forest.IsValid() || !forest.isLoaded;
        if (opened) forest = EditorSceneManager.OpenScene("Assets/Scenes/Game/Forest.unity", OpenSceneMode.Additive);
        try
        {
            Revealable badger = forest.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Revealable>(true))
                .FirstOrDefault(item => item != null && item.RevealId == "badger_01");
            if (badger == null)
            {
                Debug.LogWarning("Could not create a badger preview prefab because badger_01 is missing from Forest.unity.");
                return null;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Resolution/Models"))
                AssetDatabase.CreateFolder("Assets/Resolution", "Models");
            if (!AssetDatabase.IsValidFolder(BadgerPreviewFolder))
                AssetDatabase.CreateFolder("Assets/Resolution/Models", "AnimalPreviews");

            GameObject preview = UnityEngine.Object.Instantiate(badger.gameObject);
            preview.name = "Badger Preview";
            preview.transform.SetParent(null, true);
            preview.transform.position = Vector3.zero;
            preview.transform.rotation = Quaternion.identity;
            preview.transform.localScale = Vector3.one;
            try
            {
                foreach (Component component in preview.GetComponentsInChildren<Component>(true))
                {
                    if (component == null || component is Transform || component is MeshFilter || component is MeshRenderer || component is SkinnedMeshRenderer)
                        continue;
                    UnityEngine.Object.DestroyImmediate(component);
                }
                GameObject result = PrefabUtility.SaveAsPrefabAsset(preview, BadgerPreviewPath);
                if (result == null) Debug.LogError("Failed to save the badger preview prefab at " + BadgerPreviewPath);
                return result;
            }
            finally
            {
                if (preview != null) UnityEngine.Object.DestroyImmediate(preview);
            }
        }
        finally
        {
            if (opened && forest.IsValid() && forest.isLoaded) EditorSceneManager.CloseScene(forest, true);
        }
    }

    private static void AddScenesToBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (string name in new[] { "Forest", "CheckMatch", "Results_correct", "Results_failed", "Ending" })
        {
            string path = SceneFolder + "/" + name + ".unity";
            if (!File.Exists(path)) continue;
            int index = scenes.FindIndex(scene => scene.path == path);
            if (index < 0) scenes.Add(new EditorBuildSettingsScene(path, true));
            else scenes[index] = new EditorBuildSettingsScene(path, true);
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
