using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WildlifeSlice;

[InitializeOnLoad]
internal static class WildlifeSliceResolutionIntegration
{
    private const string ForestScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string ShaderPath = "Assets/Resolution/Shaders/RevealFullscreenBlur.shader";
    private const string RobinModelPath = "Assets/Resolution/Models/EurasianRobin/eurasian robin_free.fbx";
    private const string RobinMaterialPath = "Assets/Resolution/Models/EurasianRobin/M_EurasianRobin_URP.mat";
    private const string CompletionKeyPrefix = "WildlifeSlice_ResolutionIntegration_v4_";
    private static bool waitingForEditor;
    private static bool scheduled;

    static WildlifeSliceResolutionIntegration()
    {
        QueueInstall();
        EditorApplication.projectChanged += QueueInstall;
    }

    private static void QueueInstall()
    {
        if (scheduled) return;
        scheduled = true;
        EditorApplication.delayCall += TryInstall;
    }

    private static void TryInstall()
    {
        scheduled = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!waitingForEditor)
            {
                waitingForEditor = true;
                EditorApplication.update += WaitForEditor;
            }
            return;
        }

        string completionKey = CompletionKeyPrefix + Application.dataPath;
        if (EditorPrefs.GetInt(completionKey, 0) != 0)
            return;

        if (AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(RobinModelPath) == null ||
            AssetDatabase.LoadAssetAtPath<Material>(RobinMaterialPath) == null ||
            AssetDatabase.LoadAssetAtPath<ObservationDefinition>("Assets/Resolution/Resources/Observations/sound_nuthatch_01.asset") == null)
            return;

        Scene forest = SceneManager.GetSceneByPath(ForestScenePath);
        bool openedAdditively = !forest.IsValid() || !forest.isLoaded;
        if (openedAdditively)
        {
            try { forest = EditorSceneManager.OpenScene(ForestScenePath, OpenSceneMode.Additive); }
            catch (Exception exception)
            {
                Debug.LogError("Resolution integration could not open the existing Forest scene: " + exception.Message);
                return;
            }
        }

        try
        {
            if (!ConfigurePixelation())
                return;

            ConfigureForest(forest);
            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(forest))
                throw new InvalidOperationException("Unity could not save the integrated Forest scene.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorPrefs.SetInt(completionKey, 1);
            Debug.Log("Resolution field journal, wildlife, observation flow, and pixelation were added to the existing Forest scene.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedAdditively && forest.IsValid() && forest.isLoaded)
                EditorSceneManager.CloseScene(forest, true);
        }
    }

    private static void WaitForEditor()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        EditorApplication.update -= WaitForEditor;
        waitingForEditor = false;
        QueueInstall();
    }

    private static bool ConfigurePixelation()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null)
        {
            Debug.LogError("Resolution pixelation shader is missing: " + ShaderPath);
            return false;
        }

        if (!ConfigureRevealLayers()) return false;
        Material hidden = GetOrCreatePixelationMaterial("Assets/Resolution/Materials/M_RevealBlur_Hidden.mat", shader, 0, 12f);
        Material revealing = GetOrCreatePixelationMaterial("Assets/Resolution/Materials/M_RevealBlur_Revealing.mat", shader, 2, 8f);
        Material animals = GetOrCreatePixelationMaterial("Assets/Resolution/Materials/M_RevealBlur_Animals.mat", shader, 3, 8f);
        ConfigureRenderer("Assets/Settings/PC_Renderer.asset", hidden, revealing, animals);
        ConfigureRenderer("Assets/Settings/Mobile_Renderer.asset", hidden, revealing, animals);
        return true;
    }

    private static bool ConfigureRevealLayers()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0)
        {
            Debug.LogError("Resolution pixelation could not read ProjectSettings/TagManager.asset.");
            return false;
        }

        SerializedObject settings = new SerializedObject(assets[0]);
        SerializedProperty layers = settings.FindProperty("layers");
        if (layers == null || layers.arraySize <= 10)
        {
            Debug.LogError("Resolution pixelation could not find the Unity user layer slots.");
            return false;
        }

        if (!SetEmptyLayerOrConfirm(layers, 8, "Revealing") ||
            !SetEmptyLayerOrConfirm(layers, 9, "Revealed") ||
            !SetEmptyLayerOrConfirm(layers, 10, "UnrevealedAnimal"))
        {
            Debug.LogError("Resolution needs user layers 8 and 9 for reveal states and layer 10 for unrevealed animals.");
            return false;
        }

        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(assets[0]);
        return true;
    }

    private static bool SetEmptyLayerOrConfirm(SerializedProperty layers, int index, string name)
    {
        SerializedProperty layer = layers.GetArrayElementAtIndex(index);
        if (string.IsNullOrEmpty(layer.stringValue))
        {
            layer.stringValue = name;
            return true;
        }
        return string.Equals(layer.stringValue, name, StringComparison.Ordinal);
    }

    private static Material GetOrCreatePixelationMaterial(string path, Shader shader, int stencilReference, float blockSize)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetFloat("_StencilRef", stencilReference);
        material.SetFloat("_BlurRadius", blockSize);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void ConfigureRenderer(string path, Material hidden, Material revealing, Material animals)
    {
        ScriptableRendererData renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
        if (renderer == null)
        {
            Debug.LogWarning("Resolution pixelation skipped a renderer asset that is not present: " + path);
            return;
        }

        SerializedObject rendererSettings = new SerializedObject(renderer);
        SerializedProperty mode = rendererSettings.FindProperty("m_RenderingMode");
        if (mode != null) mode.intValue = 0;
        rendererSettings.ApplyModifiedPropertiesWithoutUndo();

        if (!HasFeature(renderer, "Mark Revealed"))
            AddFeature(renderer, MakeMaskFeature("Mark Revealed", 9, 1));
        if (!HasFeature(renderer, "Mark Revealing"))
            AddFeature(renderer, MakeMaskFeature("Mark Revealing", 8, 2));
        if (!HasFeature(renderer, "Mark Unrevealed Animals"))
            AddFeature(renderer, MakeMaskFeature("Mark Unrevealed Animals", 10, 3));
        if (!HasFeature(renderer, "Pixelate Hidden"))
            AddFeature(renderer, MakePixelationFeature("Pixelate Hidden", hidden));
        if (!HasFeature(renderer, "Pixelate Revealing"))
            AddFeature(renderer, MakePixelationFeature("Pixelate Revealing", revealing));
        if (!HasFeature(renderer, "Pixelate Animals"))
            AddFeature(renderer, MakePixelationFeature("Pixelate Animals", animals));

        renderer.SetDirty();
        EditorUtility.SetDirty(renderer);
    }

    private static bool HasFeature(ScriptableRendererData renderer, string featureName)
    {
        foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
            if (feature != null && feature.name == featureName) return true;
        return false;
    }

    private static void AddFeature(ScriptableRendererData renderer, ScriptableRendererFeature feature)
    {
        feature.hideFlags = HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(feature, renderer);
        renderer.rendererFeatures.Add(feature);
        feature.Create();
        EditorUtility.SetDirty(feature);
    }

    private static RenderObjects MakeMaskFeature(string name, int layer, int stencilReference)
    {
        RenderObjects feature = ScriptableObject.CreateInstance<RenderObjects>();
        feature.name = name;
        RenderObjects.RenderObjectsSettings settings = feature.settings;
        settings.passTag = name;
        settings.Event = RenderPassEvent.AfterRenderingOpaques;
        settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
        settings.filterSettings.LayerMask = 1 << layer;
        settings.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None;
        settings.overrideDepthState = true;
        settings.enableWrite = false;
        settings.depthCompareFunction = CompareFunction.Equal;
        settings.stencilSettings.overrideStencilState = true;
        settings.stencilSettings.stencilReference = stencilReference;
        settings.stencilSettings.stencilCompareFunction = CompareFunction.Always;
        settings.stencilSettings.passOperation = StencilOp.Replace;
        settings.stencilSettings.failOperation = StencilOp.Keep;
        settings.stencilSettings.zFailOperation = StencilOp.Keep;
        return feature;
    }

    private static FullScreenPassRendererFeature MakePixelationFeature(string name, Material material)
    {
        FullScreenPassRendererFeature feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
        feature.name = name;
        feature.passMaterial = material;
        feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
        feature.requirements = ScriptableRenderPassInput.None;
        feature.fetchColorBuffer = true;
        feature.bindDepthStencilAttachment = true;
        feature.passIndex = 0;
        return feature;
    }

    private static void ConfigureForest(Scene scene)
    {
        GameObject clearing = FindGameObject(scene, "Forest Clearing");
        if (clearing == null)
            throw new InvalidOperationException("The Forest scene has no 'Forest Clearing' root. It was left unchanged.");

        ReduceForestTreeDensity(scene);

        GameObject wildlifeRoot = FindGameObject(scene, "Resolution Wildlife");
        if (wildlifeRoot == null)
        {
            wildlifeRoot = new GameObject("Resolution Wildlife");
            SceneManager.MoveGameObjectToScene(wildlifeRoot, scene);
            wildlifeRoot.transform.SetParent(clearing.transform, false);
        }

        GameObject systems = FindGameObject(scene, "Resolution Gameplay Systems");
        if (systems == null)
        {
            systems = new GameObject("Resolution Gameplay Systems");
            SceneManager.MoveGameObjectToScene(systems, scene);
        }
        EnsureComponent<RevealManager>(systems);
        EnsureComponent<ObservationDatabase>(systems);

        GameObject player = FindGameObject(scene, "Forest Player");
        if (player == null)
            throw new InvalidOperationException("The Forest scene has no 'Forest Player'. It was left unchanged.");
        EnsureComponent<ObservationInteractor>(player);

        Camera playerCamera = player.GetComponentInChildren<Camera>(true);
        if (playerCamera == null)
            throw new InvalidOperationException("The existing Forest Player has no camera child.");
        EnsureComponent<BinocularObservation>(playerCamera.gameObject);

        ConfigureJournalCanvas(scene);
        ConfigureExistingNuthatch(scene);
        CreateRobin(scene, wildlifeRoot);
        CreateRaccoonDog(scene, wildlifeRoot);
        CreateBadger(scene, wildlifeRoot);
        CreateForestEvidence(scene, wildlifeRoot);
    }

    private static void ReduceForestTreeDensity(Scene scene)
    {
        int removedPlacedTrees = 0;
        foreach (ForestTreeDeviceMount mount in FindComponents<ForestTreeDeviceMount>(scene))
        {
            if (mount == null || !mount.gameObject.name.StartsWith("Fantasy Forest Tree ", StringComparison.Ordinal))
                continue;

            string suffix = mount.gameObject.name.Substring("Fantasy Forest Tree ".Length);
            if (int.TryParse(suffix, out int treeNumber) && treeNumber % 5 == 0)
            {
                UnityEngine.Object.DestroyImmediate(mount.gameObject);
                removedPlacedTrees++;
            }
        }

        int removedTerrainTrees = 0;
        foreach (Terrain terrain in FindComponents<Terrain>(scene))
        {
            TerrainData data = terrain != null ? terrain.terrainData : null;
            if (data == null || !AssetDatabase.GetAssetPath(data).EndsWith("FantasyForestTerrainData_URP.asset", StringComparison.Ordinal))
                continue;

            TreeInstance[] source = data.treeInstances;
            List<TreeInstance> kept = new List<TreeInstance>(source.Length);
            foreach (TreeInstance tree in source)
            {
                int x = Mathf.RoundToInt(tree.position.x * 100000f);
                int z = Mathf.RoundToInt(tree.position.z * 100000f);
                int hash = unchecked(x * 73856093 ^ z * 19349663);
                if (hash % 5 == 0)
                {
                    removedTerrainTrees++;
                    continue;
                }
                kept.Add(tree);
            }

            if (kept.Count != source.Length)
            {
                data.treeInstances = kept.ToArray();
                EditorUtility.SetDirty(data);
            }
        }

        if (removedPlacedTrees > 0 || removedTerrainTrees > 0)
            Debug.Log("Thinned the Fantasy Forest slightly: removed " + removedPlacedTrees + " placed trees and " + removedTerrainTrees + " terrain trees.");
    }

    private static void ConfigureJournalCanvas(Scene scene)
    {
        GameObject canvasObject = FindGameObject(scene, "Field notes HUD");
        if (canvasObject == null)
        {
            canvasObject = new GameObject("Field notes HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
        }

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        if (canvas == null) canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;
        if (canvasObject.GetComponent<GraphicRaycaster>() == null) canvasObject.AddComponent<GraphicRaycaster>();

        Transform panelTransform = canvasObject.transform.Find("Field notes panel");
        if (panelTransform == null)
        {
            GameObject panelObject = new GameObject("Field notes panel", typeof(RectTransform), typeof(Image));
            panelTransform = panelObject.transform;
            panelTransform.SetParent(canvasObject.transform, false);
            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(28f, -28f);
            panelRect.sizeDelta = new Vector2(470f, 142f);
            panelObject.GetComponent<Image>().color = new Color(0.09f, 0.16f, 0.13f, 0.86f);
        }

        EnsureJournalSearchInput(panelTransform);

        Text objective = GetOrCreateHudText(panelTransform, "Objective", new Vector2(20f, -16f), new Vector2(430f, 66f), 22);
        Text discoveries = GetOrCreateHudText(panelTransform, "Discoveries", new Vector2(20f, -88f), new Vector2(430f, 43f), 16);
        ExplorerHud hud = EnsureComponent<ExplorerHud>(canvasObject);
        SerializedObject hudData = new SerializedObject(hud);
        hudData.FindProperty("objectiveText").objectReferenceValue = objective;
        hudData.FindProperty("discoveriesText").objectReferenceValue = discoveries;
        SetStringArray(hudData.FindProperty("objectiveIds"), "robin_01", "raccoon_dog_01", "nuthatch_01", "badger_01");
        hudData.ApplyModifiedPropertiesWithoutUndo();

        EnsureComponent<FieldGuidePresentation>(canvasObject);
        EnsureComponent<FieldGuideExperienceUI>(canvasObject);
        EnsureComponent<ObservationUI>(canvasObject);
        EnsureComponent<FieldObservationUI>(canvasObject);
    }

    private static void EnsureJournalSearchInput(Transform panel)
    {
        Transform existing = panel.Find("Search Background");
        GameObject background = existing != null ? existing.gameObject : new GameObject("Search Background", typeof(RectTransform));
        if (existing == null) background.transform.SetParent(panel, false);
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.anchorMin = new Vector2(0f, 1f);
        backgroundRect.anchorMax = new Vector2(0f, 1f);
        backgroundRect.pivot = new Vector2(0f, 1f);
        backgroundRect.anchoredPosition = new Vector2(18f, -66f);
        backgroundRect.sizeDelta = new Vector2(430f, 42f);

        Image image = background.GetComponent<Image>();
        if (image == null) image = background.AddComponent<Image>();
        image.color = new Color(0.94f, 0.92f, 0.84f, 0.96f);

        InputField input = background.GetComponent<InputField>();
        if (input == null) input = background.AddComponent<InputField>();
        input.targetGraphic = image;
        input.lineType = InputField.LineType.SingleLine;
        input.characterLimit = 180;

        Text text = GetOrCreateHudText(background.transform, "Search Text", new Vector2(12f, -4f), new Vector2(400f, 28f), 16);
        text.color = new Color(0.14f, 0.17f, 0.15f, 1f);
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;

        Text placeholder = GetOrCreateHudText(background.transform, "Placeholder", new Vector2(12f, -4f), new Vector2(400f, 28f), 16);
        placeholder.text = "관찰한 단서를 입력하세요";
        placeholder.color = new Color(0.45f, 0.47f, 0.44f, 0.7f);
        placeholder.alignment = TextAnchor.MiddleLeft;

        input.textComponent = text;
        input.placeholder = placeholder;
    }

    private static Text GetOrCreateHudText(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
    {
        Transform existing = parent.Find(name);
        Text text = existing != null ? existing.GetComponent<Text>() : null;
        if (text == null)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(parent, false);
            text = textObject.GetComponent<Text>();
        }
        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.color = fontSize > 18 ? new Color(0.95f, 0.81f, 0.46f) : new Color(0.92f, 0.9f, 0.83f);
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private static void SetStringArray(SerializedProperty property, params string[] values)
    {
        if (property == null) return;
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).stringValue = values[i];
    }

    private static void ConfigureExistingNuthatch(Scene scene)
    {
        ForestBirdFlight birdFlight = FindComponent<ForestBirdFlight>(scene);
        if (birdFlight == null) return;

        Revealable revealable = EnsureComponent<Revealable>(birdFlight.gameObject);
        SetRevealIdentity(revealable, "nuthatch_01");

        SerializedObject flightData = new SerializedObject(birdFlight);
        SerializedProperty clearTest = flightData.FindProperty("clearBirdTestMode");
        if (clearTest != null) clearTest.boolValue = true;
        flightData.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateRobin(Scene scene, GameObject parent)
    {
        if (FindGameObject(scene, "Resolution • Eurasian Robin") != null) return;
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(RobinModelPath);
        if (model == null) return;
        GameObject robin = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
        if (robin == null) return;
        robin.name = "Resolution • Eurasian Robin";
        robin.transform.SetParent(parent.transform, true);

        Renderer[] renderers = robin.GetComponentsInChildren<Renderer>(true);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(RobinMaterialPath);
        if (material != null)
            foreach (Renderer renderer in renderers)
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = material;
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }

        Bounds bounds = CombinedBounds(renderers);
        float scale = bounds.size.y > 0.001f ? 0.82f / bounds.size.y : 1f;
        robin.transform.localScale = Vector3.one * scale;
        Vector3 perchPosition = new Vector3(5f, 0f, 8f);
        robin.transform.position = perchPosition - bounds.center * scale;

        Revealable revealable = EnsureComponent<Revealable>(robin);
        SetRevealIdentity(revealable, "robin_01");
        EnsureComponent<RobinFlightController>(robin);
        AddRobinLandingPoints(scene, parent.transform);
    }

    private static Bounds CombinedBounds(Renderer[] renderers)
    {
        if (renderers == null || renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static void AddRobinLandingPoints(Scene scene, Transform parent)
    {
        List<Transform> trees = FindComponents<ForestTreeDeviceMount>(scene)
            .Select(mount => mount.transform)
            .OrderBy(tree => Vector3.Distance(tree.position, new Vector3(5f, 0f, 8f)))
            .Take(5)
            .ToList();

        for (int i = 0; i < trees.Count; i++)
        {
            string name = "Robin Landing Point " + (i + 1);
            if (FindGameObject(scene, name) != null) continue;
            Renderer[] renderers = trees[i].GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) continue;
            Bounds bounds = CombinedBounds(renderers);
            GameObject point = new GameObject(name);
            SceneManager.MoveGameObjectToScene(point, scene);
            point.transform.SetParent(parent, true);
            point.transform.position = new Vector3(bounds.center.x, bounds.max.y - 0.35f, bounds.center.z);
        }
    }

    private static void CreateRaccoonDog(Scene scene, GameObject parent)
    {
        const string objectName = "Resolution • Raccoon Dog";
        if (FindGameObject(scene, objectName) != null) return;
        Transform root = CreateAnimalRoot(scene, parent.transform, objectName, new Vector3(-7f, 0f, 2f));
        Material fur = AnimalMaterial("M_RaccoonDogFur", new Color(0.39f, 0.35f, 0.29f));
        Material dark = AnimalMaterial("M_RaccoonDogMask", new Color(0.12f, 0.12f, 0.105f));
        Material cream = AnimalMaterial("M_RaccoonDogCream", new Color(0.78f, 0.72f, 0.61f));
        Material paws = AnimalMaterial("M_RaccoonDogPaws", new Color(0.24f, 0.22f, 0.19f));
        Material tailMaterial = AnimalMaterial("M_RaccoonDogTailSolid", new Color(0.27f, 0.24f, 0.20f));
        Material nose = AnimalMaterial("M_RaccoonDogNose", new Color(0.055f, 0.05f, 0.045f));
        Material eye = AnimalMaterial("M_RaccoonDogEyes", new Color(0.018f, 0.017f, 0.015f));
        Material shine = AnimalMaterial("M_RaccoonDogEyeShine", new Color(0.95f, 0.9f, 0.76f));

        Part(root, "Soft rounded body", PrimitiveType.Sphere, new Vector3(0f, 0.64f, 0f), new Vector3(1.16f, 0.78f, 0.82f), fur);
        Part(root, "Shoulder ruff", PrimitiveType.Sphere, new Vector3(0f, 0.76f, 0.38f), new Vector3(0.84f, 0.66f, 0.62f), cream);
        Transform head = Child(root, "Head and scenting nose", new Vector3(0f, 0.94f, 0.56f));
        Part(head, "Head", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.73f, 0.68f, 0.67f), fur);
        Part(head, "Dark eye mask", PrimitiveType.Sphere, new Vector3(0f, 0.045f, 0.275f), new Vector3(0.62f, 0.31f, 0.26f), dark);
        Part(head, "Cream muzzle", PrimitiveType.Sphere, new Vector3(0f, -0.22f, 0.46f), new Vector3(0.37f, 0.22f, 0.28f), cream);
        Part(head, "Nose", PrimitiveType.Sphere, new Vector3(0f, -0.12f, 0.66f), new Vector3(0.13f, 0.085f, 0.10f), nose);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 0.22f;
            Part(head, side < 0 ? "Left eye" : "Right eye", PrimitiveType.Sphere, new Vector3(x, 0.065f, 0.48f), new Vector3(0.083f, 0.105f, 0.065f), eye);
            Part(head, side < 0 ? "Left eye glint" : "Right eye glint", PrimitiveType.Sphere, new Vector3(x + 0.018f, 0.095f, 0.532f), Vector3.one * 0.025f, shine);
            Part(head, side < 0 ? "Left round ear" : "Right round ear", PrimitiveType.Sphere, new Vector3(side * 0.43f, 0.34f, 0.02f), new Vector3(0.27f, 0.29f, 0.22f), dark);
            Part(head, side < 0 ? "Left ear fur" : "Right ear fur", PrimitiveType.Sphere, new Vector3(side * 0.43f, 0.33f, 0.105f), new Vector3(0.16f, 0.18f, 0.13f), cream);
        }

        Transform tail = Child(root, "Single-color bushy tail", new Vector3(0f, 0.76f, -0.46f));
        Part(tail, "Tail base", PrimitiveType.Sphere, new Vector3(0f, -0.02f, -0.30f), new Vector3(0.44f, 0.40f, 0.64f), tailMaterial);
        Part(tail, "Tail middle", PrimitiveType.Sphere, new Vector3(0f, -0.15f, -0.66f), new Vector3(0.40f, 0.37f, 0.62f), tailMaterial);
        Part(tail, "Tail rounded tip", PrimitiveType.Sphere, new Vector3(0f, -0.26f, -0.96f), new Vector3(0.36f, 0.33f, 0.42f), tailMaterial);

        Transform[] legs = CreateQuadrupedLegs(root, fur, paws);
        CharacterController controller = EnsureComponent<CharacterController>(root.gameObject);
        controller.height = 1.12f;
        controller.radius = 0.43f;
        controller.center = new Vector3(0f, 0.56f, 0.02f);
        controller.stepOffset = 0.18f;
        Revealable revealable = EnsureComponent<Revealable>(root.gameObject);
        SetRevealIdentity(revealable, "raccoon_dog_01");
        ConfigureRoamer(root.gameObject, head, tail, root.Find("Soft rounded body"), legs, new Vector2(-7f, 2f));
    }

    private static void CreateBadger(Scene scene, GameObject parent)
    {
        const string objectName = "Resolution • Eurasian Badger";
        if (FindGameObject(scene, objectName) != null) return;
        Transform root = CreateAnimalRoot(scene, parent.transform, objectName, new Vector3(9f, 0f, 8f));
        Material grey = AnimalMaterial("M_BadgerGrey", new Color(0.34f, 0.34f, 0.32f));
        Material cream = AnimalMaterial("M_BadgerCream", new Color(0.88f, 0.86f, 0.78f));
        Material black = AnimalMaterial("M_BadgerBlack", new Color(0.08f, 0.085f, 0.08f));
        Material nose = AnimalMaterial("M_BadgerNose", new Color(0.1f, 0.09f, 0.085f));
        Part(root, "Low broad body", PrimitiveType.Sphere, new Vector3(0f, 0.46f, 0f), new Vector3(1.25f, 0.58f, 0.76f), grey);
        Part(root, "Cream shoulder", PrimitiveType.Sphere, new Vector3(0f, 0.54f, 0.35f), new Vector3(0.88f, 0.53f, 0.6f), cream);
        Transform head = Child(root, "Striped badger head", new Vector3(0f, 0.68f, 0.59f));
        Part(head, "Head", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.66f, 0.54f, 0.62f), cream);
        Part(head, "Central dark stripe", PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0.245f), new Vector3(0.20f, 0.46f, 0.25f), black);
        for (int side = -1; side <= 1; side += 2)
        {
            Part(head, "Eye stripe " + side, PrimitiveType.Sphere, new Vector3(side * 0.20f, 0.07f, 0.24f), new Vector3(0.14f, 0.34f, 0.20f), black);
            Part(head, "Eye " + side, PrimitiveType.Sphere, new Vector3(side * 0.19f, 0.10f, 0.40f), Vector3.one * 0.07f, nose);
            Part(root, "Short dark leg " + side, PrimitiveType.Capsule, new Vector3(side * 0.39f, 0.19f, 0.32f), new Vector3(0.22f, 0.28f, 0.22f), black);
            Part(root, "Short dark rear leg " + side, PrimitiveType.Capsule, new Vector3(side * 0.39f, 0.19f, -0.30f), new Vector3(0.22f, 0.28f, 0.22f), black);
        }
        Part(head, "Nose", PrimitiveType.Sphere, new Vector3(0f, -0.16f, 0.48f), new Vector3(0.13f, 0.10f, 0.13f), nose);
        Part(root, "Short tail", PrimitiveType.Sphere, new Vector3(0f, 0.54f, -0.72f), new Vector3(0.34f, 0.27f, 0.40f), grey);
        Revealable revealable = EnsureComponent<Revealable>(root.gameObject);
        SetRevealIdentity(revealable, "badger_01");
    }

    private static Transform CreateAnimalRoot(Scene scene, Transform parent, string name, Vector3 position)
    {
        GameObject root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.SetParent(parent, false);
        root.transform.position = position;
        return root.transform;
    }

    private static Transform[] CreateQuadrupedLegs(Transform root, Material fur, Material paws)
    {
        Transform[] legs = new Transform[4];
        int index = 0;
        for (int z = 0; z < 2; z++)
        for (int x = 0; x < 2; x++)
        {
            Transform leg = Child(root, (x == 0 ? "Left" : "Right") + (z == 0 ? " foreleg" : " hindleg"),
                new Vector3(x == 0 ? -0.39f : 0.39f, 0.38f, z == 0 ? 0.34f : -0.36f));
            legs[index++] = leg;
            Part(leg, "Fur leg", PrimitiveType.Capsule, new Vector3(0f, -0.11f, 0f), new Vector3(0.21f, 0.23f, 0.21f), fur);
            Part(leg, "Dark paw", PrimitiveType.Sphere, new Vector3(0f, -0.34f, 0.06f), new Vector3(0.23f, 0.12f, 0.25f), paws);
        }
        return legs;
    }

    private static void ConfigureRoamer(GameObject animal, Transform head, Transform tail, Transform body,
        Transform[] legs, Vector2 center)
    {
        RaccoonDogRoamer roamer = EnsureComponent<RaccoonDogRoamer>(animal);
        SerializedObject data = new SerializedObject(roamer);
        data.FindProperty("head").objectReferenceValue = head;
        data.FindProperty("tail").objectReferenceValue = tail;
        data.FindProperty("body").objectReferenceValue = body;
        SerializedProperty legArray = data.FindProperty("legs");
        legArray.arraySize = legs.Length;
        for (int i = 0; i < legs.Length; i++) legArray.GetArrayElementAtIndex(i).objectReferenceValue = legs[i];
        data.FindProperty("roamCenter").vector2Value = center;
        data.FindProperty("roamHalfSize").vector2Value = new Vector2(30f, 30f);
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateForestEvidence(Scene scene, GameObject parent)
    {
        WildlifeEvidenceExistsOrCreate(scene, parent, "Tracks • Nuthatch", "nuthatch_01", WildlifeEvidenceType.Tracks,
            "동고비 흔적: 나무껍질에 남은 작고 가는 발톱 자국입니다.", new Vector3(-1f, 0f, -6f));
        WildlifeEvidenceExistsOrCreate(scene, parent, "Call • Nuthatch", "nuthatch_01", WildlifeEvidenceType.Call,
            "동고비 울음소리: 나무 위에서 짧고 맑은 소리가 들립니다.", new Vector3(1f, 2.5f, -5f));
        WildlifeEvidenceExistsOrCreate(scene, parent, "Tracks • Raccoon Dog", "raccoon_dog_01", WildlifeEvidenceType.Tracks,
            "너구리 발자국: 넓고 둥근 발자국이 덤불 사이로 이어집니다.", new Vector3(-6f, 0f, 3f));
        WildlifeEvidenceExistsOrCreate(scene, parent, "Call • Raccoon Dog", "raccoon_dog_01", WildlifeEvidenceType.Call,
            "너구리 소리: 덤불 속에서 낮고 거친 숨소리가 들립니다.", new Vector3(-4f, 0.7f, 4f));
        WildlifeEvidenceExistsOrCreate(scene, parent, "Tracks • Robin", "robin_01", WildlifeEvidenceType.Tracks,
            "울새 발자국: 관목 아래 흙에 작고 가벼운 발자국이 있습니다.", new Vector3(5f, 0f, 7f));
        WildlifeEvidenceExistsOrCreate(scene, parent, "Call • Robin", "robin_01", WildlifeEvidenceType.Call,
            "울새 소리: 나뭇가지 가까이에서 또렷한 작은 새소리가 들립니다.", new Vector3(6f, 2f, 7f));
        WildlifeEvidenceExistsOrCreate(scene, parent, "Tracks • Badger", "badger_01", WildlifeEvidenceType.Tracks,
            "오소리 발자국: 땅에 길게 난 발톱 자국이 이어집니다.", new Vector3(9f, 0f, 8f));
        WildlifeEvidenceExistsOrCreate(scene, parent, "Call • Badger", "badger_01", WildlifeEvidenceType.Call,
            "오소리 소리: 낙엽 아래에서 낮은 바스락거림이 납니다.", new Vector3(11f, 0.8f, 9f));
    }

    private static void WildlifeEvidenceExistsOrCreate(Scene scene, GameObject parent, string name, string speciesId,
        WildlifeEvidenceType type, string clue, Vector3 position)
    {
        if (FindGameObject(scene, name) != null) return;
        GameObject evidence = new GameObject(name, typeof(SphereCollider), typeof(Rigidbody));
        SceneManager.MoveGameObjectToScene(evidence, scene);
        evidence.transform.SetParent(parent.transform, false);
        evidence.transform.position = position;
        SphereCollider trigger = evidence.GetComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = type == WildlifeEvidenceType.Tracks ? 1.7f : 2.5f;
        Rigidbody body = evidence.GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeAll;
        WildlifeEvidence item = evidence.AddComponent<WildlifeEvidence>();
        SerializedObject data = new SerializedObject(item);
        data.FindProperty("speciesId").stringValue = speciesId;
        data.FindProperty("evidenceType").enumValueIndex = (int)type;
        data.FindProperty("fieldClue").stringValue = clue;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material AnimalMaterial(string name, Color color)
    {
        string path = "Assets/Resolution/Materials/Generated/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Transform Child(Transform parent, string name, Vector3 localPosition)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = localPosition;
        return child.transform;
    }

    private static GameObject Part(Transform parent, string name, PrimitiveType type,
        Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
        return part;
    }

    private static void SetRevealIdentity(Revealable revealable, string id)
    {
        SerializedObject data = new SerializedObject(revealable);
        data.FindProperty("revealId").stringValue = id;
        data.FindProperty("startRevealed").boolValue = false;
        SerializedProperty animalPixelation = data.FindProperty("pixelateAsAnimal");
        if (animalPixelation != null) animalPixelation.boolValue = true;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static T EnsureComponent<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }

    private static GameObject FindGameObject(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child.gameObject;
        }
        return null;
    }

    private static T FindComponent<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null) return component;
        }
        return null;
    }

    private static List<T> FindComponents<T>(Scene scene) where T : Component
    {
        List<T> result = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            result.AddRange(root.GetComponentsInChildren<T>(true));
        return result;
    }
}
