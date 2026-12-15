using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using WildlifeSlice;

[InitializeOnLoad]
internal static class BirdSpeciesInstaller
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string RegistryPath = "Assets/Resources/AnimalPresentationRegistry.asset";
    private const string DonggoModelPath = "Assets/Models/Donggo/Donggo_Animated.fbx";
    private const string WoodpeckerModelPath = "Assets/Models/Woodpecker/Woodpecker_Animated.fbx";
    private const string DonggoControllerPath = "Assets/Animations/Donggo.controller";
    private const string WoodpeckerControllerPath = "Assets/Animations/Woodpecker.controller";
    private const string DonggoPrefabPath = "Assets/Resolution/Models/AnimalPreviews/DonggoPreview.prefab";
    private const string WoodpeckerPrefabPath = "Assets/Resolution/Models/AnimalPreviews/WoodpeckerPreview.prefab";
    private const string CompletionKey = "WildlifeSlice.BirdSpecies.Setup.20261216.v5";
    private static bool queued;

    static BirdSpeciesInstaller()
    {
        QueueInstall();
        EditorApplication.projectChanged += QueueInstall;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) QueueInstall();
        };
    }

    private static void QueueInstall()
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += Install;
    }

    private static void Install()
    {
        queued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            QueueInstall();
            return;
        }
        if (EditorPrefs.GetInt(CompletionKey, 0) != 0) return;
        if (!PrepareImporter(DonggoModelPath) || !PrepareImporter(WoodpeckerModelPath)) return;

        GameObject donggoModel = AssetDatabase.LoadAssetAtPath<GameObject>(DonggoModelPath);
        GameObject woodpeckerModel = AssetDatabase.LoadAssetAtPath<GameObject>(WoodpeckerModelPath);
        if (donggoModel == null || woodpeckerModel == null) return;

        RuntimeAnimatorController donggoController = BuildController(DonggoModelPath, DonggoControllerPath, out string donggoRest, out string[] donggoActivities);
        RuntimeAnimatorController woodpeckerController = BuildController(WoodpeckerModelPath, WoodpeckerControllerPath, out string woodpeckerRest, out string[] woodpeckerActivities);
        if (donggoController == null || woodpeckerController == null) return;

        EnsureFolder("Assets/Resolution/Models/AnimalPreviews");
        GameObject donggoPrefab = BuildPresentationPrefab("동고비", "nuthatch_01", donggoModel, donggoController, donggoRest, donggoActivities, DonggoPrefabPath);
        GameObject woodpeckerPrefab = BuildPresentationPrefab("청딱다구리", "woodpecker_01", woodpeckerModel, woodpeckerController, woodpeckerRest, woodpeckerActivities, WoodpeckerPrefabPath);
        if (donggoPrefab == null || woodpeckerPrefab == null) return;

        UpdateRegistry(donggoPrefab, woodpeckerPrefab);
        UpdateForest(donggoPrefab, woodpeckerPrefab);
        EditorPrefs.SetInt(CompletionKey, 1);
        AssetDatabase.SaveAssets();
    }

    private static bool PrepareImporter(string path)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return false;
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        ModelImporterClipAnimation[] configured = importer.clipAnimations;
        bool loopingConfigured = configured.Length == clips.Length && configured.All(clip => clip.loopTime);
        bool changed = !importer.importAnimation || importer.animationType != ModelImporterAnimationType.Generic ||
                       importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || importer.animationWrapMode != WrapMode.Loop ||
                       importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard ||
                       importer.materialLocation != ModelImporterMaterialLocation.InPrefab || !loopingConfigured;
        if (!changed) return true;
        importer.importAnimation = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.animationWrapMode = WrapMode.Loop;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        foreach (ModelImporterClipAnimation clip in clips) clip.loopTime = true;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        QueueInstall();
        return false;
    }

    private static RuntimeAnimatorController BuildController(string modelPath, string controllerPath,
        out string restState, out string[] activityStates)
    {
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
            .Where(clip => clip != null && clip.length > .01f && !clip.name.StartsWith("__", StringComparison.Ordinal))
            .GroupBy(clip => clip.name, StringComparer.OrdinalIgnoreCase).Select(group => group.First()).ToArray();
        if (clips.Length == 0)
        {
            Debug.LogError("No animation clips were imported from " + modelPath + ". Check the FBX animation import settings.");
            restState = null;
            activityStates = Array.Empty<string>();
            return null;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState old in machine.states) machine.RemoveState(old.state);

        var stateNames = new List<string>();
        var restCandidates = new List<string>();
        foreach (AnimationClip clip in clips)
        {
            string stateName = MakeUniqueStateName(clip.name, stateNames);
            AnimatorState state = machine.AddState(stateName);
            state.motion = clip;
            stateNames.Add(stateName);
            string name = clip.name.ToLowerInvariant();
            if (name.Contains("idle") || name.Contains("rest") || name.Contains("perch") || name.Contains("stand") || name.Contains("sit"))
                restCandidates.Add(stateName);
        }
        string chosenRestState = restCandidates.Count > 0 ? restCandidates[0] : stateNames[0];
        restState = chosenRestState;
        activityStates = stateNames.Where(name => !string.Equals(name, chosenRestState, StringComparison.Ordinal)).ToArray();
        if (activityStates.Length == 0) activityStates = stateNames.ToArray();
        machine.defaultState = machine.states.First(state => state.state.name == chosenRestState).state;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static string MakeUniqueStateName(string requested, List<string> used)
    {
        string baseName = string.IsNullOrWhiteSpace(requested) ? "Bird Motion" : requested.Trim();
        string result = baseName;
        int suffix = 2;
        while (used.Contains(result, StringComparer.OrdinalIgnoreCase)) result = baseName + " " + suffix++;
        return result;
    }

    private static GameObject BuildPresentationPrefab(string koreanName, string speciesId, GameObject model,
        RuntimeAnimatorController controller, string restState, string[] activities, string prefabPath)
    {
        GameObject root = new GameObject("Animal • " + koreanName, typeof(Revealable), typeof(BirdActivityAnimator));
        BirdController flightController = speciesId == "nuthatch_01"
            ? (BirdController)root.AddComponent<NuthatchController>()
            : root.AddComponent<BirdController>();
        SerializedObject flightData = new SerializedObject(flightController);
        flightData.FindProperty("modelScale").floatValue = 1.2f;
        flightData.FindProperty("treeNameContains").stringValue = "tree";
        flightData.ApplyModifiedPropertiesWithoutUndo();
        GameObject visual = UnityEngine.Object.Instantiate(model);
        visual.name = koreanName + " • Animated Model";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        Animator animator = visual.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = visual.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(model)).OfType<Avatar>().FirstOrDefault();
        animator.applyRootMotion = false;

        Bounds bounds;
        if (TryGetBounds(visual, out bounds) && bounds.size.y > .01f)
        {
            float targetHeight = .62f;
            visual.transform.localScale = Vector3.one * (targetHeight / bounds.size.y);
            if (TryGetBounds(visual, out bounds)) visual.transform.localPosition = Vector3.up * -bounds.min.y;
        }

        SerializedObject revealData = new SerializedObject(root.GetComponent<Revealable>());
        revealData.FindProperty("revealId").stringValue = speciesId;
        revealData.FindProperty("startRevealed").boolValue = false;
        revealData.FindProperty("pixelateAsAnimal").boolValue = true;
        revealData.FindProperty("startUnpixelated").boolValue = true;
        revealData.FindProperty("canUseBurrows").boolValue = false;
        revealData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject activityData = new SerializedObject(root.GetComponent<BirdActivityAnimator>());
        activityData.FindProperty("animator").objectReferenceValue = animator;
        activityData.FindProperty("restingStateName").stringValue = restState;
        SerializedProperty states = activityData.FindProperty("activityStateNames");
        states.arraySize = activities.Length;
        for (int i = 0; i < activities.Length; i++) states.GetArrayElementAtIndex(i).stringValue = activities[i];
        activityData.FindProperty("minimumActivitySeconds").floatValue = 5f;
        activityData.FindProperty("maximumActivitySeconds").floatValue = 15f;
        activityData.FindProperty("restDurationSeconds").floatValue = 10f;
        activityData.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static bool TryGetBounds(GameObject root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true).Where(renderer => renderer != null && renderer.enabled).ToArray();
        bounds = default;
        if (renderers.Length == 0) return false;
        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return true;
    }

    private static void UpdateRegistry(GameObject donggo, GameObject woodpecker)
    {
        AnimalPresentationRegistry registry = AssetDatabase.LoadAssetAtPath<AnimalPresentationRegistry>(RegistryPath);
        if (registry == null)
        {
            registry = ScriptableObject.CreateInstance<AnimalPresentationRegistry>();
            AssetDatabase.CreateAsset(registry, RegistryPath);
        }
        var entries = registry.GetPresentations().Where(item => item != null).ToList();
        SetPresentation(entries, new AnimalPresentationRegistry.Presentation
        {
            speciesId = "nuthatch_01", koreanName = "동고비", modelPrefab = donggo,
            idleController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DonggoControllerPath)
        });
        SetPresentation(entries, new AnimalPresentationRegistry.Presentation
        {
            speciesId = "woodpecker_01", koreanName = "청딱다구리", modelPrefab = woodpecker,
            idleController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(WoodpeckerControllerPath)
        });
        registry.SetPresentations(entries.ToArray());
        EditorUtility.SetDirty(registry);
    }

    private static void SetPresentation(List<AnimalPresentationRegistry.Presentation> entries,
        AnimalPresentationRegistry.Presentation value)
    {
        int index = entries.FindIndex(item => string.Equals(item.speciesId, value.speciesId, StringComparison.OrdinalIgnoreCase));
        if (index < 0) entries.Add(value); else entries[index] = value;
    }

    private static void UpdateForest(GameObject donggoPrefab, GameObject woodpeckerPrefab)
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            ReplaceOrEnsureBird(scene, "nuthatch_01", null, donggoPrefab, "동고비");
            ReplaceOrEnsureBird(scene, "woodpecker_01", "robin_01", woodpeckerPrefab, "청딱다구리");
            foreach (Revealable reveal in FindRevealables(scene).Where(item => item.RevealId == "badger_01"))
            {
                if (!reveal.gameObject.activeSelf) continue;
                reveal.gameObject.SetActive(false);
                Debug.Log("Disabled the Forest badger animal instance; its evidence and database entries were left intact.");
            }
            UpdateForestObjectives(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void ReplaceOrEnsureBird(Scene scene, string speciesId, string legacyId, GameObject prefab, string displayName)
    {
        List<Revealable> matches = FindRevealables(scene).Where(item => item.RevealId == speciesId).ToList();
        Revealable existing = matches.FirstOrDefault(item => item.gameObject.activeInHierarchy &&
            item.GetComponent<BirdActivityAnimator>() != null &&
            item.GetComponentInChildren<Animator>(true) != null &&
            item.GetComponentsInChildren<Renderer>(true).Any(renderer => renderer != null));
        if (existing != null)
        {
            EnsureFlightBehaviour(existing.gameObject, speciesId);
            SerializedObject revealData = new SerializedObject(existing);
            revealData.FindProperty("pixelateAsAnimal").boolValue = true;
            revealData.FindProperty("startUnpixelated").boolValue = true;
            revealData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(existing);
            return;
        }

        Revealable old = matches.FirstOrDefault(item => item.gameObject.activeInHierarchy) ?? matches.FirstOrDefault();
        if (old == null && !string.IsNullOrEmpty(legacyId))
        {
            List<Revealable> legacyMatches = FindRevealables(scene).Where(item => item.RevealId == legacyId).ToList();
            old = legacyMatches.FirstOrDefault(item => item.gameObject.activeInHierarchy) ?? legacyMatches.FirstOrDefault();
        }
        if (old == null)
        {
            Debug.LogWarning("No existing Forest bird slot was found for " + displayName + ". The reusable preview prefab is ready, but no scene animal was added.");
            return;
        }

        Transform parent = old.transform.parent;
        Vector3 position = old.transform.position;
        Quaternion rotation = old.transform.rotation;
        int sibling = old.transform.GetSiblingIndex();
        old.gameObject.SetActive(false);
        old.gameObject.name = "Legacy bird disabled - " + old.RevealId;
        GameObject instance = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
        if (instance == null) instance = UnityEngine.Object.Instantiate(prefab);
        instance.name = "Resolution • " + displayName;
        if (parent != null) instance.transform.SetParent(parent, true);
        instance.transform.SetPositionAndRotation(position, rotation);
        if (parent != null) instance.transform.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
        Debug.Log("Installed the animated " + displayName + " forest animal.");
    }

    private static void EnsureFlightBehaviour(GameObject animal, string speciesId)
    {
        Type requiredType = speciesId == "nuthatch_01" ? typeof(NuthatchController) : typeof(BirdController);
        BirdController flight = animal.GetComponent(requiredType) as BirdController;
        if (flight == null)
            flight = animal.AddComponent(requiredType) as BirdController;
        if (flight == null) return;
        SerializedObject flightData = new SerializedObject(flight);
        flightData.FindProperty("modelScale").floatValue = 1.2f;
        flightData.FindProperty("treeNameContains").stringValue = "tree";
        flightData.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(flight);
    }

    private static List<Revealable> FindRevealables(Scene scene)
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Revealable>(true)).ToList();
    }

    private static void UpdateForestObjectives(Scene scene)
    {
        foreach (ExplorerHud hud in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ExplorerHud>(true)))
        {
            SerializedObject data = new SerializedObject(hud);
            SerializedProperty ids = data.FindProperty("objectiveIds");
            if (ids == null) continue;
            List<string> values = new List<string>();
            for (int i = 0; i < ids.arraySize; i++)
            {
                string value = ids.GetArrayElementAtIndex(i).stringValue;
                if (value == "badger_01") continue;
                if (value == "robin_01") value = "woodpecker_01";
                if (!values.Contains(value)) values.Add(value);
            }
            ids.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) ids.GetArrayElementAtIndex(i).stringValue = values[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        string name = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
