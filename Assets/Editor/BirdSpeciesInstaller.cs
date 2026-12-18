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
    private const string DonggoModelPath = "Assets/Models/nuthatch/nuthatch.fbx";
    private const string WoodpeckerModelPath = "Assets/Models/Woodpecker/Woodpecker_Animated.fbx";
    private const string VariedTitModelPath = "Assets/Models/VariedTit/Varied Tit-v4.fbx";
    private const string DonggoControllerPath = "Assets/Animations/NuthatchTrunk.controller";
    private const string WoodpeckerControllerPath = "Assets/Animations/Woodpecker.controller";
    private const string VariedTitControllerPath = "Assets/Animations/VariedTit.controller";
    private const string DonggoPrefabPath = "Assets/Resolution/Models/AnimalPreviews/NuthatchTrunkPreview.prefab";
    private const string WoodpeckerPrefabPath = "Assets/Resolution/Models/AnimalPreviews/WoodpeckerPreview.prefab";
    private const string CompletionKey = "WildlifeSlice.BirdSpecies.Setup.20261218.v14";
    private const string NuthatchTextureFolder = "Assets/Models/nuthatch/Textures";
    private const string NuthatchBaseColorPath = NuthatchTextureFolder + "/Nuthatch_BaseColor.png";
    private const string NuthatchNormalPath = NuthatchTextureFolder + "/Nuthatch_Normal.png";
    private const string NuthatchMetallicPath = NuthatchTextureFolder + "/Nuthatch_Metallic.png";
    private const string NuthatchRoughnessPath = NuthatchTextureFolder + "/Nuthatch_Roughness.png";
    private const string NuthatchMetallicSmoothnessPath = NuthatchTextureFolder + "/Nuthatch_MetallicSmoothness.png";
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
        if (!PrepareImporter(DonggoModelPath) || !PrepareImporter(WoodpeckerModelPath) || !PrepareImporter(VariedTitModelPath)) return;

        GameObject donggoModel = AssetDatabase.LoadAssetAtPath<GameObject>(DonggoModelPath);
        GameObject woodpeckerModel = AssetDatabase.LoadAssetAtPath<GameObject>(WoodpeckerModelPath);
        if (donggoModel == null || woodpeckerModel == null || AssetDatabase.LoadAssetAtPath<GameObject>(VariedTitModelPath) == null) return;

        if (!EnsureNuthatchTextureAssets()) return;
        EnsureNuthatchMaterialAssets();

        RuntimeAnimatorController donggoController = BuildController(DonggoModelPath, DonggoControllerPath, out string donggoRest, out string[] donggoActivities);
        RuntimeAnimatorController woodpeckerController = BuildController(WoodpeckerModelPath, WoodpeckerControllerPath, out string woodpeckerRest, out string[] woodpeckerActivities);
        RuntimeAnimatorController variedTitController = BuildController(VariedTitModelPath, VariedTitControllerPath, out string variedTitRest, out _);
        if (donggoController == null || woodpeckerController == null || variedTitController == null) return;

        EnsureFolder("Assets/Resolution/Models/AnimalPreviews");
        GameObject donggoPrefab = BuildPresentationPrefab("동고비", "nuthatch_01", donggoModel, donggoController, donggoRest, donggoActivities, DonggoPrefabPath);
        GameObject woodpeckerPrefab = BuildPresentationPrefab("청딱다구리", "woodpecker_01", woodpeckerModel, woodpeckerController, woodpeckerRest, woodpeckerActivities, WoodpeckerPrefabPath);
        if (donggoPrefab == null || woodpeckerPrefab == null) return;

        UpdateRegistry(donggoPrefab, woodpeckerPrefab);
        UpdateForest(donggoPrefab, woodpeckerPrefab, variedTitController, variedTitRest);
        EditorPrefs.SetInt(CompletionKey, 1);
        AssetDatabase.SaveAssets();
    }

    private static bool PrepareImporter(string path)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return false;
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        ModelImporterClipAnimation[] configured = importer.clipAnimations;
        bool loopingConfigured = configured.Length == clips.Length && configured.All(clip => clip.loopTime == ShouldLoopClip(clip.name));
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
        foreach (ModelImporterClipAnimation clip in clips) clip.loopTime = ShouldLoopClip(clip.name);
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        QueueInstall();
        return false;
    }

    private static bool ShouldLoopClip(string clipName)
    {
        string normalized = (clipName ?? string.Empty).ToLowerInvariant();
        return !normalized.Contains("takeoff") && !normalized.Contains("landing") && !normalized.Contains("land and settle");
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

    private static readonly Dictionary<string, Material> nuthatchMaterialMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
    private static Material nuthatchFallbackMaterial;

    private static void EnsureNuthatchMaterialAssets()
    {
        nuthatchMaterialMap.Clear();
        EnsureFolder("Assets/Models/nuthatch/Materials");
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        Material[] imported = AssetDatabase.LoadAllAssetsAtPath(DonggoModelPath).OfType<Material>().ToArray();
        foreach (Material source in imported)
        {
            if (source == null || nuthatchMaterialMap.ContainsKey(source.name)) continue;
            string safeName = new string(source.name.Select(character => char.IsLetterOrDigit(character) ? character : '_').ToArray());
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "Imported";
            string assetPath = "Assets/Models/nuthatch/Materials/M_NuthatchTrunk_" + safeName + ".mat";
            Material output = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (output == null)
            {
                output = new Material(urpLit != null ? urpLit : source.shader);
                AssetDatabase.CreateAsset(output, assetPath);
            }
            CopyNuthatchMaterialProperties(source, output);
            output.name = "M_NuthatchTrunk_" + safeName;
            EditorUtility.SetDirty(output);
            nuthatchMaterialMap[source.name] = output;
        }

        const string fallbackPath = "Assets/Models/nuthatch/Materials/M_NuthatchTrunk_Body.mat";
        nuthatchFallbackMaterial = AssetDatabase.LoadAssetAtPath<Material>(fallbackPath);
        if (nuthatchFallbackMaterial == null && urpLit != null)
        {
            nuthatchFallbackMaterial = new Material(urpLit);
            nuthatchFallbackMaterial.name = "M_NuthatchTrunk_Body";
            AssetDatabase.CreateAsset(nuthatchFallbackMaterial, fallbackPath);
        }
        if (nuthatchFallbackMaterial != null)
        {
            if (nuthatchFallbackMaterial.HasProperty("_BaseColor"))
                nuthatchFallbackMaterial.SetColor("_BaseColor", new Color(.76f, .68f, .53f, 1f));
            if (nuthatchFallbackMaterial.HasProperty("_Smoothness")) nuthatchFallbackMaterial.SetFloat("_Smoothness", .24f);
            EditorUtility.SetDirty(nuthatchFallbackMaterial);
        }
        ApplySuppliedNuthatchTextures(nuthatchMaterialMap.Values);
        if (nuthatchFallbackMaterial != null) ApplySuppliedNuthatchTextures(new[] { nuthatchFallbackMaterial });
        AssetDatabase.SaveAssets();
    }

    private static bool EnsureNuthatchTextureAssets()
    {
        EnsureFolder(NuthatchTextureFolder);
        var importSettings = new[]
        {
            (path: NuthatchBaseColorPath, type: TextureImporterType.Default, sRGB: true, readable: false),
            (path: NuthatchNormalPath, type: TextureImporterType.NormalMap, sRGB: false, readable: false),
            (path: NuthatchMetallicPath, type: TextureImporterType.Default, sRGB: false, readable: true),
            (path: NuthatchRoughnessPath, type: TextureImporterType.Default, sRGB: false, readable: true)
        };
        var allImportSettings = System.IO.File.Exists(NuthatchMetallicSmoothnessPath)
            ? importSettings.Concat(new[] { (path: NuthatchMetallicSmoothnessPath, type: TextureImporterType.Default, sRGB: false, readable: false) })
            : importSettings;
        foreach (var setting in allImportSettings)
        {
            TextureImporter importer = AssetImporter.GetAtPath(setting.path) as TextureImporter;
            if (importer == null) return false;
            if (importer.textureType == setting.type && importer.sRGBTexture == setting.sRGB && importer.isReadable == setting.readable)
                continue;
            importer.textureType = setting.type;
            importer.sRGBTexture = setting.sRGB;
            importer.isReadable = setting.readable;
            importer.SaveAndReimport();
            QueueInstall();
            return false;
        }

        if (!System.IO.File.Exists(NuthatchMetallicSmoothnessPath))
        {
            Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>(NuthatchMetallicPath);
            Texture2D roughness = AssetDatabase.LoadAssetAtPath<Texture2D>(NuthatchRoughnessPath);
            if (metallic == null || roughness == null || metallic.width != roughness.width || metallic.height != roughness.height)
                return false;
            Color32[] metalPixels = metallic.GetPixels32();
            Color32[] roughPixels = roughness.GetPixels32();
            Color32[] packedPixels = new Color32[metalPixels.Length];
            for (int i = 0; i < packedPixels.Length; i++)
                packedPixels[i] = new Color32(metalPixels[i].r, 0, 0, (byte)(255 - roughPixels[i].r));
            Texture2D packed = new Texture2D(metallic.width, metallic.height, TextureFormat.RGBA32, false, true);
            packed.SetPixels32(packedPixels);
            packed.Apply(false, false);
            System.IO.File.WriteAllBytes(NuthatchMetallicSmoothnessPath, packed.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(packed);
            AssetDatabase.Refresh();
            return false;
        }
        return true;
    }

    private static void ApplySuppliedNuthatchTextures(IEnumerable<Material> materials)
    {
        Texture2D baseColor = AssetDatabase.LoadAssetAtPath<Texture2D>(NuthatchBaseColorPath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NuthatchNormalPath);
        Texture2D metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>(NuthatchMetallicSmoothnessPath);
        foreach (Material material in materials)
        {
            if (material == null) continue;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", baseColor);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", baseColor);
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
            if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", metallicSmoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 1f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 1f);
            if (normal != null) material.EnableKeyword("_NORMALMAP");
            if (metallicSmoothness != null) material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
        }
    }

    private static void CopyNuthatchMaterialProperties(Material source, Material destination)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit != null && destination.shader != urpLit) destination.shader = urpLit;
        Texture baseMap = GetTexture(source, "_BaseMap", "_MainTex");
        Texture normalMap = GetTexture(source, "_BumpMap", "_NormalMap");
        Texture metallicMap = GetTexture(source, "_MetallicGlossMap", "_SpecGlossMap");
        Color tint = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") :
            source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
        if (destination.HasProperty("_BaseMap")) destination.SetTexture("_BaseMap", baseMap);
        if (destination.HasProperty("_BaseColor")) destination.SetColor("_BaseColor", tint);
        if (destination.HasProperty("_BumpMap")) destination.SetTexture("_BumpMap", normalMap);
        if (destination.HasProperty("_MetallicGlossMap")) destination.SetTexture("_MetallicGlossMap", metallicMap);
        if (destination.HasProperty("_Metallic"))
            destination.SetFloat("_Metallic", source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f);
        if (destination.HasProperty("_Smoothness"))
            destination.SetFloat("_Smoothness", source.HasProperty("_Smoothness") ? source.GetFloat("_Smoothness") :
                source.HasProperty("_Glossiness") ? source.GetFloat("_Glossiness") : .24f);
        if (normalMap != null) destination.EnableKeyword("_NORMALMAP");
        if (metallicMap != null) destination.EnableKeyword("_METALLICSPECGLOSSMAP");
    }

    private static Texture GetTexture(Material material, string primary, string fallback)
    {
        if (material.HasProperty(primary)) return material.GetTexture(primary);
        return material.HasProperty(fallback) ? material.GetTexture(fallback) : null;
    }

    private static void ApplyNuthatchMaterials(GameObject root)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] current = renderer.sharedMaterials;
            if (current == null || current.Length == 0)
            {
                if (nuthatchFallbackMaterial != null) renderer.sharedMaterial = nuthatchFallbackMaterial;
                continue;
            }
            Material[] assigned = new Material[current.Length];
            for (int i = 0; i < current.Length; i++)
            {
                Material source = current[i];
                if (source != null && nuthatchMaterialMap.TryGetValue(source.name, out Material external))
                    assigned[i] = external;
                else assigned[i] = nuthatchFallbackMaterial != null ? nuthatchFallbackMaterial : source;
            }
            renderer.sharedMaterials = assigned;
        }
    }

    private static GameObject BuildPresentationPrefab(string koreanName, string speciesId, GameObject model,
        RuntimeAnimatorController controller, string restState, string[] activities, string prefabPath)
    {
        GameObject root = new GameObject("Animal • " + koreanName, typeof(Revealable));
        BirdActivityAnimator activityAnimator = speciesId == "nuthatch_01" ? null : root.AddComponent<BirdActivityAnimator>();
        BirdController flightController = speciesId == "nuthatch_01"
            ? (BirdController)root.AddComponent<NuthatchController>()
            : root.AddComponent<BirdController>();
        SerializedObject flightData = new SerializedObject(flightController);
        flightData.FindProperty("modelScale").floatValue = 1.2f;
        flightData.FindProperty("treeNameContains").stringValue = "tree";
        flightData.FindProperty("useAnimatorFlightStates").boolValue = speciesId == "nuthatch_01" || speciesId == "woodpecker_01";
        if (speciesId == "woodpecker_01")
        {
            flightData.FindProperty("perchedAnimationState").stringValue = "Idle_Loop";
            flightData.FindProperty("takeoffAnimationState").stringValue = "Takeoff_and_Flight";
            flightData.FindProperty("flightAnimationState").stringValue = "Flight_Loop";
            flightData.FindProperty("landingAnimationState").stringValue = "Land";
            flightData.FindProperty("foragingAnimationState").stringValue = "Climb";
        }
        flightData.ApplyModifiedPropertiesWithoutUndo();
        GameObject visual = UnityEngine.Object.Instantiate(model);
        visual.name = koreanName + " • Animated Model";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;
        if (speciesId == "nuthatch_01") ApplyNuthatchMaterials(visual);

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
        revealData.FindProperty("startUnpixelated").boolValue = false;
        revealData.FindProperty("canUseBurrows").boolValue = false;
        revealData.ApplyModifiedPropertiesWithoutUndo();

        if (activityAnimator != null)
        {
            SerializedObject activityData = new SerializedObject(activityAnimator);
            activityData.FindProperty("animator").objectReferenceValue = animator;
            activityData.FindProperty("restingStateName").stringValue = restState;
            SerializedProperty states = activityData.FindProperty("activityStateNames");
            states.arraySize = activities.Length;
            for (int i = 0; i < activities.Length; i++) states.GetArrayElementAtIndex(i).stringValue = activities[i];
            activityData.FindProperty("minimumActivitySeconds").floatValue = 5f;
            activityData.FindProperty("maximumActivitySeconds").floatValue = 15f;
            activityData.FindProperty("restDurationSeconds").floatValue = 10f;
            activityData.ApplyModifiedPropertiesWithoutUndo();
        }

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

    private static void UpdateForest(GameObject donggoPrefab, GameObject woodpeckerPrefab,
        RuntimeAnimatorController variedTitController, string variedTitRest)
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            ReplaceOrEnsureBird(scene, "nuthatch_01", null, donggoPrefab, "동고비");
            ReplaceOrEnsureBird(scene, "woodpecker_01", "robin_01", woodpeckerPrefab, "청딱다구리");
            ConfigureVariedTit(scene, variedTitController, variedTitRest);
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
            revealData.FindProperty("startUnpixelated").boolValue = false;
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

    private static void ConfigureVariedTit(Scene scene, RuntimeAnimatorController controller, string restingState)
    {
        Transform model = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(transform => string.Equals(transform.name, "Varied Tit-v4", StringComparison.OrdinalIgnoreCase));
        if (model == null)
        {
            Debug.LogWarning("Could not find the Varied Tit model in the Forest scene to assign its flight clips.");
            return;
        }

        Revealable revealable = model.GetComponent<Revealable>();
        if (revealable == null) revealable = model.gameObject.AddComponent<Revealable>();
        SerializedObject revealData = new SerializedObject(revealable);
        revealData.FindProperty("revealId").stringValue = "variedtit_01";
        revealData.FindProperty("pixelateAsAnimal").boolValue = true;
        revealData.FindProperty("startUnpixelated").boolValue = false;
        revealData.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(revealable);

        Animator animator = model.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = model.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(VariedTitModelPath).OfType<Avatar>().FirstOrDefault();
        animator.applyRootMotion = false;
        EditorUtility.SetDirty(animator);

        BirdController flight = model.GetComponent<BirdController>();
        if (flight != null)
        {
            SerializedObject flightData = new SerializedObject(flight);
            flightData.FindProperty("useAnimatorFlightStates").boolValue = true;
            flightData.FindProperty("perchedAnimationState").stringValue = restingState;
            flightData.FindProperty("takeoffAnimationState").stringValue = "Takeoff";
            flightData.FindProperty("flightAnimationState").stringValue = "Flight - Loop In Place";
            flightData.FindProperty("landingAnimationState").stringValue = "Land and Settle";
            flightData.FindProperty("foragingAnimationState").stringValue = restingState;
            flightData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(flight);
        }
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
        flightData.FindProperty("useAnimatorFlightStates").boolValue = speciesId == "nuthatch_01" || speciesId == "woodpecker_01";
        if (speciesId == "woodpecker_01")
        {
            flightData.FindProperty("perchedAnimationState").stringValue = "Idle_Loop";
            flightData.FindProperty("takeoffAnimationState").stringValue = "Takeoff_and_Flight";
            flightData.FindProperty("flightAnimationState").stringValue = "Flight_Loop";
            flightData.FindProperty("landingAnimationState").stringValue = "Land";
            flightData.FindProperty("foragingAnimationState").stringValue = "Climb";
        }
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

