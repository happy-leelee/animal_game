using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WildlifeSlice;

public static class WildlifeSliceSceneBuilder
{
    private const string SceneFolder = "Assets/Scenes/Game";
    private const string ForestScenePath = SceneFolder + "/Forest.unity";
    private const string RevealBirdAssetPath = "Assets/Models/Nuthatcher/Nuthatcher_Reveal.fbx";
    private const string MaterialFolder = "Assets/Materials/WildlifeSlice";

    private static readonly string[] RequiredPrefabs =
    {
        "Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/tree_1.prefab",
        "Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/grass01.prefab"
    };

    private static readonly string[] RequiredMaterials =
    {
        "Assets/Fantasy Forest Environment Free Sample/Materials/dirt01.mat",
        "Assets/Fantasy Forest Environment Free Sample/Materials/bark01_bottom.mat",
        "Assets/Fantasy Forest Environment Free Sample/Materials/tree_branches.mat",
        "Assets/Fantasy Forest Environment Free Sample/Materials/grassmesh.mat"
    };

    [MenuItem("Tools/Wildlife Slice/Build Scenes")]
    public static void BuildScenes()
    {
        Dictionary<string, GameObject> prefabs = LoadRequiredPrefabs();
        if (prefabs == null)
            return;
        Dictionary<string, Material> sourceMaterials = LoadRequiredMaterials();
        if (sourceMaterials == null)
            return;
        GameObject nuthatcherModel = AssetDatabase.LoadAssetAtPath<GameObject>(RevealBirdAssetPath);
        if (nuthatcherModel == null)
        {
            Debug.LogError("Wildlife scene build stopped; nuthatcher model is missing: " + RevealBirdAssetPath);
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("Wildlife scene build cancelled before replacing any generated scene.");
            return;
        }

        EnsureFolder("Assets/Scenes", "Game");
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets/Materials", "WildlifeSlice");
        Material forestPath = GetOrCreateMaterial("ForestPath", new Color(0.22f, 0.18f, 0.12f), false);
        Material forestGround = GetOrCreateTextureMaterial("ForestGround", sourceMaterials[RequiredMaterials[0]], false);
        Material forestBark = GetOrCreateTextureMaterial("ForestBark", sourceMaterials[RequiredMaterials[1]], false);
        Material forestBranches = GetOrCreateTextureMaterial("ForestBranches", sourceMaterials[RequiredMaterials[2]], true);
        Material forestGrass = GetOrCreateTextureMaterial("ForestGrass", sourceMaterials[RequiredMaterials[3]], true);

        if (!BuildForest(prefabs, forestPath, forestGround, forestBark, forestBranches, forestGrass, nuthatcherModel))
            return;

        SceneAsset forestSceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ForestScenePath);
        if (forestSceneAsset == null)
        {
            Debug.LogError("Wildlife scene build stopped; Forest scene asset could not be loaded: " + ForestScenePath);
            return;
        }
        EditorSceneManager.playModeStartScene = forestSceneAsset;
        var playableScenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(ForestScenePath, true)
        };
        foreach (string sceneName in new[] { "CheckMatch", "Results_correct", "Results_failed", "Ending" })
        {
            string scenePath = SceneFolder + "/" + sceneName + ".unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
                playableScenes.Add(new EditorBuildSettingsScene(scenePath, true));
        }
        EditorBuildSettings.scenes = playableScenes.ToArray();
        EditorSceneManager.OpenScene(ForestScenePath, OpenSceneMode.Single);
        WildlifeSliceFantasyForestExpansion.ApplyFantasyTerrainToForest();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Forest observation scene built and set as the only playable scene.");
    }

    private static Dictionary<string, GameObject> LoadRequiredPrefabs()
    {
        var loaded = new Dictionary<string, GameObject>();
        var missing = new List<string>();
        foreach (string path in RequiredPrefabs)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                missing.Add(path);
            else
                loaded[path] = prefab;
        }

        if (missing.Count == 0)
            return loaded;

        foreach (string path in missing)
            Debug.LogError("Wildlife scene build stopped; required prefab is missing: " + path);
        return null;
    }

    private static Dictionary<string, Material> LoadRequiredMaterials()
    {
        var loaded = new Dictionary<string, Material>();
        var missing = new List<string>();
        foreach (string path in RequiredMaterials)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
                missing.Add(path);
            else
                loaded[path] = material;
        }

        if (missing.Count == 0)
            return loaded;

        foreach (string path in missing)
            Debug.LogError("Wildlife scene build stopped; required source material is missing: " + path);
        return null;
    }

    private static bool BuildForest(Dictionary<string, GameObject> prefabs, Material forestPath, Material forestGround,
        Material forestBark, Material forestBranches, Material forestGrass, GameObject nuthatcherModel)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject clearing = new GameObject("Forest Clearing");
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Forest Ground";
        ground.transform.SetParent(clearing.transform, false);
        ground.transform.position = Vector3.zero;
        ground.transform.localScale = new Vector3(12f, 1f, 12f);
        ground.GetComponent<Renderer>().sharedMaterial = forestGround;

        for (int i = 0; i < 18; i++)
        {
            float z = -48f + i * 6f;
            float x = 0.75f + Mathf.Sin(z * 0.035f) * 1.8f;
            CreateCube("Soft Earth Trail", new Vector3(x, 0.012f, z),
                new Vector3(2.2f, 0.025f, 6.1f), forestPath, clearing.transform);
        }

        CreateBoundary("Forest West Boundary", new Vector3(-59.8f, 2.5f, 0f), new Vector3(0.4f, 5f, 120f), clearing.transform, forestPath);
        CreateBoundary("Forest East Boundary", new Vector3(59.8f, 2.5f, 0f), new Vector3(0.4f, 5f, 120f), clearing.transform, forestPath);
        CreateBoundary("Forest North Boundary", new Vector3(0f, 2.5f, 59.8f), new Vector3(120f, 5f, 0.4f), clearing.transform, forestPath);
        CreateBoundary("Forest South Boundary", new Vector3(0f, 2.5f, -59.8f), new Vector3(120f, 5f, 0.4f), clearing.transform, forestPath);

        Vector3[] treePositions =
        {
            new Vector3(-12f, 0f, -8f), new Vector3(-8f, 0f, -1f), new Vector3(-13f, 0f, 7f),
            new Vector3(-8f, 0f, 14f), new Vector3(-3f, 0f, 17f), new Vector3(5f, 0f, 18f),
            new Vector3(11f, 0f, 15f), new Vector3(14f, 0f, 7f), new Vector3(12f, 0f, -3f),
            new Vector3(10f, 0f, -12f), new Vector3(3f, 0f, -17f), new Vector3(-7f, 0f, -16f),
            new Vector3(-4f, 0f, 8f), new Vector3(7f, 0f, 6f)
        };
        for (int i = 0; i < treePositions.Length; i++)
        {
            float scale = i % 3 == 0 ? 1.25f : 1f;
            GameObject tree = CreatePrefab(prefabs[RequiredPrefabs[0]], "Forest Tree " + (i + 1), treePositions[i],
                new Vector3(0f, i * 17f, 0f), new Vector3(scale * 0.58f, scale * 1.35f, scale * 0.58f), clearing.transform);
            ApplyTreeMaterialOverrides(tree, forestBranches, forestBark);
            if (tree.GetComponentInChildren<Collider>() == null)
            {
                CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
                trunk.radius = 0.42f;
                trunk.height = 5.5f;
                trunk.center = new Vector3(0f, 2.75f, 0f);
            }
            ForestTreeDeviceMount mount = tree.AddComponent<ForestTreeDeviceMount>();
            mount.stableTreeId = "forest-tree-" + (i + 1).ToString("00");
        }

        AddExpandedTrees(prefabs[RequiredPrefabs[0]], forestBranches, forestBark, clearing.transform, treePositions);

        Vector3[] grassPositions =
        {
            new Vector3(-5f, 0.02f, -10f), new Vector3(-3f, 0.02f, -8f), new Vector3(4f, 0.02f, -10f),
            new Vector3(6f, 0.02f, -7f), new Vector3(-6f, 0.02f, -3f), new Vector3(5f, 0.02f, -1f),
            new Vector3(-5f, 0.02f, 3f), new Vector3(6f, 0.02f, 3f), new Vector3(-6f, 0.02f, 9f),
            new Vector3(7f, 0.02f, 10f), new Vector3(-2f, 0.02f, 12f), new Vector3(4f, 0.02f, 14f),
            new Vector3(-10f, 0.02f, 12f), new Vector3(10f, 0.02f, 6f), new Vector3(-10f, 0.02f, -11f),
            new Vector3(9f, 0.02f, -15f), new Vector3(-2f, 0.02f, -16f), new Vector3(1f, 0.02f, 7f)
        };
        for (int i = 0; i < grassPositions.Length; i++)
        {
            GameObject grass = CreatePrefab(prefabs[RequiredPrefabs[1]], "Forest Grass " + (i + 1), grassPositions[i], Vector3.zero,
                Vector3.one * (0.8f + (i % 4) * 0.12f), clearing.transform);
            ApplySingleMaterialOverride(grass, forestGrass);
        }

        AddExpandedGrass(prefabs[RequiredPrefabs[1]], forestGrass, clearing.transform);

        GameObject flyingBird = CreatePrefab(nuthatcherModel, "Nuthatcher Test Flight", new Vector3(0f, 3.4f, -4.5f),
            Vector3.zero, Vector3.one, clearing.transform);
        flyingBird.AddComponent<ForestBirdFlight>();
        flyingBird.AddComponent<NuthatchController>();

        GameObject forestSystems = new GameObject("Forest Observation Systems");
        SceneManager.MoveGameObjectToScene(forestSystems, scene);
        forestSystems.AddComponent<ForestAnimalEncounterController>();

        CreatePlayer("Forest Player", new Vector3(0f, 0f, -14f), 0f, scene);
        CreateLighting("Forest Canopy Light", new Color(0.82f, 0.9f, 0.78f), 1.15f);
        RenderSettings.ambientLight = new Color(0.32f, 0.42f, 0.34f);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ForestScenePath))
        {
            Debug.LogError("Wildlife scene build stopped; could not save Forest scene: " + ForestScenePath);
            return false;
        }
        return true;
    }

    private static void AddExpandedTrees(GameObject treePrefab, Material branches, Material bark, Transform parent, Vector3[] existingPositions)
    {
        var placed = new List<Vector3>(existingPositions);
        var random = new System.Random(71394);
        int added = 0;
        int attempts = 0;
        while (added < 110 && attempts++ < 6000)
        {
            float x = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            float z = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            float pathX = 0.75f + Mathf.Sin(z * 0.035f) * 1.8f;
            if (Mathf.Abs(x - pathX) < 5.5f || (new Vector2(x, z)).magnitude < 10f)
                continue;

            bool tooClose = false;
            foreach (Vector3 p in placed)
                if (Vector2.Distance(new Vector2(x, z), new Vector2(p.x, p.z)) < 5.2f) { tooClose = true; break; }
            if (tooClose) continue;

            int index = added + 15;
            float heightScale = Mathf.Lerp(0.92f, 1.34f, (float)random.NextDouble());
            GameObject tree = CreatePrefab(treePrefab, "Forest Tree " + index, new Vector3(x, 0f, z),
                new Vector3(0f, (float)random.NextDouble() * 360f, 0f),
                new Vector3(heightScale * 0.58f, heightScale * 1.35f, heightScale * 0.58f), parent);
            ApplyTreeMaterialOverrides(tree, branches, bark);
            if (tree.GetComponentInChildren<Collider>() == null)
            {
                CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
                trunk.radius = 0.42f;
                trunk.height = 5.5f;
                trunk.center = new Vector3(0f, 2.75f, 0f);
            }
            ForestTreeDeviceMount mount = tree.AddComponent<ForestTreeDeviceMount>();
            mount.stableTreeId = "forest-tree-" + index.ToString("00");
            placed.Add(tree.transform.position);
            added++;
        }
    }

    private static void AddExpandedGrass(GameObject grassPrefab, Material grassMaterial, Transform parent)
    {
        var random = new System.Random(19273);
        for (int i = 0; i < 150; i++)
        {
            float x = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            float z = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            if (Mathf.Abs(x - (0.75f + Mathf.Sin(z * 0.035f) * 1.8f)) < 3.2f)
                continue;
            float scale = Mathf.Lerp(0.72f, 1.3f, (float)random.NextDouble());
            GameObject grass = CreatePrefab(grassPrefab, "Forest Grass Patch " + (i + 19), new Vector3(x, 0.02f, z),
                new Vector3(0f, (float)random.NextDouble() * 360f, 0f), Vector3.one * scale, parent);
            ApplySingleMaterialOverride(grass, grassMaterial);
        }
    }

    private static GameObject CreatePlayer(string name, Vector3 position, float yaw, Scene scene)
    {
        GameObject player = new GameObject(name);
        SceneManager.MoveGameObjectToScene(player, scene);
        player.transform.position = position;
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        CharacterController character = player.AddComponent<CharacterController>();
        character.height = 1.8f;
        character.radius = 0.32f;
        character.center = new Vector3(0f, 0.9f, 0f);
        character.stepOffset = 0.3f;
        character.slopeLimit = 45f;
        player.AddComponent<ArrowKeyFirstPersonController>();
        player.AddComponent<MouseClickInteractor>();

        GameObject cameraObject = new GameObject("Player View", typeof(Camera), typeof(AudioListener));
        cameraObject.transform.SetParent(player.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 1.58f, 0f);
        cameraObject.transform.localRotation = Quaternion.identity;
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.fieldOfView = 68f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 220f;
        return player;
    }

    private static void AddWindowForestView(GameObject treePrefab, Transform parent)
    {
        Vector3[] viewTrees =
        {
            new Vector3(-6.4f, 0f, 11.5f), new Vector3(-4.1f, 0f, 9.5f),
            new Vector3(-1.8f, 0f, 12.5f), new Vector3(0.7f, 0f, 10.2f),
            new Vector3(3.1f, 0f, 12.8f), new Vector3(5.4f, 0f, 10.3f),
            new Vector3(7.2f, 0f, 14.5f)
        };
        for (int i = 0; i < viewTrees.Length; i++)
        {
            float scale = i % 3 == 0 ? 0.9f : 0.72f;
            GameObject tree = CreatePrefab(treePrefab, "Forest Beyond Windows " + (i + 1), viewTrees[i],
                new Vector3(0f, i * 29f, 0f), new Vector3(scale * 0.58f, scale * 1.35f, scale * 0.58f), parent);
            UpgradePrefabMaterialsForUrp(tree);
        }
    }

    private static GameObject CreateCube(string name, Vector3 position, Vector3 scale, Material material, Transform parent)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.position = position;
        cube.transform.localScale = scale;
        Renderer renderer = cube.GetComponent<Renderer>();
        if (renderer != null && material != null)
            renderer.sharedMaterial = material;
        return cube;
    }

    private static GameObject CreatePrefab(GameObject prefab, string name, Vector3 position, Vector3 euler, Vector3 scale, Transform parent)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = name;
        instance.transform.SetParent(parent, true);
        instance.transform.position = position;
        instance.transform.rotation = Quaternion.Euler(euler);
        instance.transform.localScale = scale;
        return instance;
    }

    private static void CreateLighting(string name, Color color, float intensity)
    {
        GameObject lightObject = new GameObject(name, typeof(Light));
        Light light = lightObject.GetComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.Soft;
        lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.48f, 0.52f);
    }

    private static void CreateEventSystem()
    {
        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystem.GetComponent<EventSystem>().sendNavigationEvents = false;
        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        inputModule.AssignDefaultActions();
    }

    private static void CreateBoundary(string name, Vector3 position, Vector3 scale, Transform parent, Material material)
    {
        GameObject boundary = CreateCube(name, position, scale, material, parent);
        Renderer renderer = boundary.GetComponent<Renderer>();
        if (renderer != null)
            renderer.enabled = false;
    }

    private static void PlaceObjectOnFloor(GameObject instance, float floorY)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        instance.transform.position += Vector3.up * (floorY - bounds.min.y);
    }

    private static void AddBoundsBoxCollider(GameObject instance)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        Vector3 scale = instance.transform.lossyScale;
        BoxCollider collider = instance.AddComponent<BoxCollider>();
        collider.center = instance.transform.InverseTransformPoint(bounds.center);
        collider.size = new Vector3(bounds.size.x / Mathf.Abs(scale.x), bounds.size.y / Mathf.Abs(scale.y),
            bounds.size.z / Mathf.Abs(scale.z));
    }

    private static void CreateComputerScreenInteraction(Transform screen, Transform parent)
    {
        Renderer[] renderers = screen.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Debug.LogError("Wildlife scene build stopped; the table screen has no renderer to size its click target.");
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        GameObject target = new GameObject("Computer Screen Interaction", typeof(BoxCollider));
        target.transform.SetParent(parent, true);
        target.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
        BoxCollider collider = target.GetComponent<BoxCollider>();
        collider.size = new Vector3(bounds.size.x * 0.96f, bounds.size.y * 0.96f, Mathf.Max(bounds.size.z, 0.12f));
        collider.isTrigger = true;
        target.AddComponent<LabComputerInteraction>();
    }

    private static Transform FindChildByName(Transform parent, string nameFragment)
    {
        foreach (Transform child in parent)
        {
            if (child.name.IndexOf(nameFragment, StringComparison.OrdinalIgnoreCase) >= 0)
                return child;
            Transform found = FindChildByName(child, nameFragment);
            if (found != null)
                return found;
        }
        return null;
    }

    private static void ApplyTreeMaterialOverrides(GameObject tree, Material branches, Material bark)
    {
        foreach (Renderer renderer in tree.GetComponentsInChildren<Renderer>())
        {
            Material[] sourceMaterials = renderer.sharedMaterials;
            var overrides = new Material[sourceMaterials.Length];
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                string materialName = sourceMaterials[i] != null ? sourceMaterials[i].name.ToLowerInvariant() : string.Empty;
                overrides[i] = materialName.Contains("branch") ? branches : materialName.Contains("bark") ? bark : sourceMaterials[i];
            }
            renderer.sharedMaterials = overrides;
        }
    }

    private static void ApplySingleMaterialOverride(GameObject instance, Material material)
    {
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
        {
            var overrides = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < overrides.Length; i++)
                overrides[i] = material;
            renderer.sharedMaterials = overrides;
        }
    }

    internal static void UpgradePrefabMaterialsForUrp(GameObject instance)
    {
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
        {
            Material[] sourceMaterials = renderer.sharedMaterials;
            var upgradedMaterials = new Material[sourceMaterials.Length];
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                Material source = sourceMaterials[i];
                upgradedMaterials[i] = source == null || (source.shader != null && source.shader.name.StartsWith("Universal Render Pipeline/"))
                    ? source
                    : GetOrCreateUrpMaterial(source);
            }
            renderer.sharedMaterials = upgradedMaterials;
        }
    }

    internal static Material GetOrCreateUrpMaterial(Material source)
    {
        string sourcePath = AssetDatabase.GetAssetPath(source);
        string guid = AssetDatabase.AssetPathToGUID(sourcePath);
        string safeName = source.name.Replace(" ", "_").Replace("/", "_").Replace("(", "").Replace(")", "");
        string suffix = guid.Length >= 8 ? guid.Substring(0, 8) : safeName;
        string path = MaterialFolder + "/Office_" + safeName + "_" + suffix + ".mat";
        Material target = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (target == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("Cannot create URP office material override; Universal Render Pipeline/Lit was not found.");
                return source;
            }
            target = new Material(shader) { name = "Office_" + safeName };
            AssetDatabase.CreateAsset(target, path);
        }

        Texture mainTexture = source.mainTexture;
        if (mainTexture != null && target.HasProperty("_BaseMap"))
        {
            target.SetTexture("_BaseMap", mainTexture);
            if (source.HasProperty("_MainTex"))
            {
                target.SetTextureScale("_BaseMap", source.GetTextureScale("_MainTex"));
                target.SetTextureOffset("_BaseMap", source.GetTextureOffset("_MainTex"));
            }
        }
        if (target.HasProperty("_BaseColor"))
            target.SetColor("_BaseColor", source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
        if (target.HasProperty("_Metallic") && source.HasProperty("_Metallic"))
            target.SetFloat("_Metallic", source.GetFloat("_Metallic"));
        if (target.HasProperty("_Smoothness") && source.HasProperty("_Glossiness"))
            target.SetFloat("_Smoothness", source.GetFloat("_Glossiness"));

        Texture emissionTexture = source.HasProperty("_EmissionMap") ? source.GetTexture("_EmissionMap") : null;
        Color emissionColor = source.HasProperty("_EmissionColor") ? source.GetColor("_EmissionColor") : Color.black;
        if (emissionTexture != null && target.HasProperty("_EmissionMap"))
            target.SetTexture("_EmissionMap", emissionTexture);
        if (emissionColor.maxColorComponent > 0.001f && target.HasProperty("_EmissionColor"))
        {
            target.EnableKeyword("_EMISSION");
            target.SetColor("_EmissionColor", emissionColor);
        }

        int sourceMode = source.HasProperty("_Mode") ? Mathf.RoundToInt(source.GetFloat("_Mode")) : 0;
        bool cutout = sourceMode == 1;
        bool transparent = sourceMode == 2 || sourceMode == 3 || source.renderQueue >= 3000;
        if (cutout)
        {
            if (target.HasProperty("_AlphaClip")) target.SetFloat("_AlphaClip", 1f);
            if (target.HasProperty("_Cutoff")) target.SetFloat("_Cutoff", source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : 0.5f);
            target.EnableKeyword("_ALPHATEST_ON");
            target.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        else if (transparent)
        {
            if (target.HasProperty("_Surface")) target.SetFloat("_Surface", 1f);
            if (target.HasProperty("_Blend")) target.SetFloat("_Blend", 0f);
            if (target.HasProperty("_SrcBlend")) target.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (target.HasProperty("_DstBlend")) target.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (target.HasProperty("_SrcBlendAlpha")) target.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (target.HasProperty("_DstBlendAlpha")) target.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (target.HasProperty("_ZWrite")) target.SetFloat("_ZWrite", 0f);
            target.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            target.SetOverrideTag("RenderType", "Transparent");
            target.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        target.enableInstancing = true;
        EditorUtility.SetDirty(target);
        return target;
    }

    private static Material GetOrCreateMaterial(string name, Color color, bool emissive)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        material = new Material(shader) { name = name, color = color };
        if (emissive && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.4f);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material GetOrCreateTextureMaterial(string name, Material source, bool alphaClip)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        Texture texture = source != null ? source.mainTexture : null;
        if (texture != null)
        {
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        if (alphaClip)
        {
            float cutoff = source != null && source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : 0.35f;
            if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
            if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", cutoff);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureFolder(string parent, string name)
    {
        string path = parent + "/" + name;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, name);
    }
}
