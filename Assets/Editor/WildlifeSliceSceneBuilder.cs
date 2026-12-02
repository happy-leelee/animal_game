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
    private const string LabScenePath = SceneFolder + "/Lab.unity";
    private const string ForestScenePath = SceneFolder + "/Forest.unity";
    private const string RevealBirdAssetPath = "Assets/Models/Nuthatcher/Nuthatcher_Reveal.fbx";
    private const string WoodenBoxPrefabPath = "Assets/Wooden Boxes/Prefabs/Box1.prefab";
    private const string MaterialFolder = "Assets/Materials/WildlifeSlice";

    private static readonly string[] RequiredPrefabs =
    {
        "Assets/ScifiOfficeLite/Prefabs/Carpets and Floors/20m Epoxy Ground.prefab",
        "Assets/ScifiOfficeLite/Prefabs/Tables/Table Set 1 Grey Wood Variant.prefab",
        "Assets/ScifiOfficeLite/Prefabs/TVs/Tv 32 Inch.prefab",
        "Assets/ScifiOfficeLite/Prefabs/Tech Accessories/PC 2.prefab",
        "Assets/ScifiOfficeLite/Prefabs/Chairs and Stools/Office Chair.prefab",
        "Assets/ScifiOfficeLite/Prefabs/Lighting/Ceiling Lights/2D/Ceiling Light Bright.prefab",
        "Assets/ScifiOfficeLite/Prefabs/Wall/Wall Window Set 10.prefab",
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
        GameObject woodenBoxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WoodenBoxPrefabPath);
        if (woodenBoxPrefab == null)
        {
            Debug.LogError("Wildlife scene build stopped; wooden toolbox prefab is missing: " + WoodenBoxPrefabPath);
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
        Material wall = GetOrCreateMaterial("LabWall", new Color(0.055f, 0.11f, 0.15f), false);
        Material floor = GetOrCreateMaterial("LabFloor", new Color(0.09f, 0.15f, 0.17f), false);
        Material trim = GetOrCreateMaterial("CyanTrim", new Color(0.12f, 0.55f, 0.68f), true);
        Material bookCover = GetOrCreateMaterial("BookCover", new Color(0.24f, 0.12f, 0.07f), false);
        Material paper = GetOrCreateMaterial("BookPages", new Color(0.82f, 0.77f, 0.62f), false);
        Material forestPath = GetOrCreateMaterial("ForestPath", new Color(0.22f, 0.18f, 0.12f), false);
        Material forestGround = GetOrCreateTextureMaterial("ForestGround", sourceMaterials[RequiredMaterials[0]], false);
        Material forestBark = GetOrCreateTextureMaterial("ForestBark", sourceMaterials[RequiredMaterials[1]], false);
        Material forestBranches = GetOrCreateTextureMaterial("ForestBranches", sourceMaterials[RequiredMaterials[2]], true);
        Material forestGrass = GetOrCreateTextureMaterial("ForestGrass", sourceMaterials[RequiredMaterials[3]], true);

        if (!BuildLaboratory(prefabs, wall, floor, trim, bookCover, paper, woodenBoxPrefab))
            return;
        if (!BuildForest(prefabs, forestPath, forestGround, forestBark, forestBranches, forestGrass, nuthatcherModel))
            return;

        SceneAsset labSceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(LabScenePath);
        if (labSceneAsset == null)
        {
            Debug.LogError("Wildlife scene build stopped; Lab scene asset could not be loaded: " + LabScenePath);
            return;
        }
        EditorSceneManager.playModeStartScene = labSceneAsset;
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(LabScenePath, true),
            new EditorBuildSettingsScene(ForestScenePath, true)
        };
        EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Wildlife slice scenes built. Lab is the startup scene; Forest is the active destination.");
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

    private static bool BuildLaboratory(Dictionary<string, GameObject> prefabs, Material wall, Material floor,
        Material trim, Material bookCover, Material paper, GameObject woodenBoxPrefab)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject room = new GameObject("Laboratory");
        CreateCube("Epoxy Floor Base", new Vector3(0f, -0.28f, 0f), new Vector3(14f, 0.45f, 12f), floor, room.transform);
        UpgradePrefabMaterialsForUrp(CreatePrefab(prefabs[RequiredPrefabs[0]], "Office Epoxy Surface", new Vector3(0f, -0.04f, 0f), Vector3.zero, Vector3.one * 0.7f, room.transform));

        for (int i = -1; i <= 1; i++)
        {
            GameObject windowWall = CreatePrefab(prefabs[RequiredPrefabs[6]], "Forest View Window Wall " + (i + 2),
                new Vector3(i * 4.8f, 0f, 5.8f), Vector3.zero, new Vector3(0.48f, 0.8f, 0.4f), room.transform);
            UpgradePrefabMaterialsForUrp(windowWall);
        }
        CreateCube("Left Wall", new Vector3(-7f, 1.65f, 0f), new Vector3(0.35f, 3.4f, 12f), wall, room.transform);
        CreateCube("Right Wall", new Vector3(7f, 1.65f, 0f), new Vector3(0.35f, 3.4f, 12f), wall, room.transform);
        CreateCube("Front Wall", new Vector3(0f, 1.65f, -6f), new Vector3(14f, 3.4f, 0.35f), wall, room.transform);
        CreateBoundary("Solid Window Barrier", new Vector3(0f, 1.65f, 5.58f), new Vector3(14f, 3.4f, 0.3f), room.transform, wall);
        CreateCube("Ceiling", new Vector3(0f, 3.45f, 0f), new Vector3(14f, 0.3f, 12f), wall, room.transform);
        CreateCube("Back Wall Light Strip", new Vector3(0f, 2.8f, 5.78f), new Vector3(10f, 0.06f, 0.035f), trim, room.transform);
        CreateCube("Left Wall Light Strip", new Vector3(-6.77f, 2.8f, 0f), new Vector3(0.035f, 0.06f, 8f), trim, room.transform);
        CreateCube("Right Wall Light Strip", new Vector3(6.77f, 2.8f, 0f), new Vector3(0.035f, 0.06f, 8f), trim, room.transform);

        UpgradePrefabMaterialsForUrp(CreatePrefab(prefabs[RequiredPrefabs[5]], "Ceiling Light", new Vector3(0f, 3.25f, 1f), Vector3.zero, Vector3.one * 1.25f, room.transform));
        UpgradePrefabMaterialsForUrp(CreatePrefab(prefabs[RequiredPrefabs[1]], "Research Desk", new Vector3(0f, 0f, 3.5f), Vector3.zero, Vector3.one, room.transform));
        UpgradePrefabMaterialsForUrp(CreatePrefab(prefabs[RequiredPrefabs[3]], "Desk Computer", new Vector3(1.05f, 0.92f, 4.42f), new Vector3(0f, 180f, 0f), Vector3.one * 0.85f, room.transform));

        GameObject book = CreateCube("Field Encyclopedia", new Vector3(-0.75f, 1.04f, 3.5f), new Vector3(0.48f, 0.12f, 0.58f), bookCover, room.transform);
        GameObject pages = CreateCube("Book Pages", new Vector3(-0.75f, 1.11f, 3.5f), new Vector3(0.43f, 0.025f, 0.52f), paper, room.transform);
        Collider pageCollider = pages.GetComponent<Collider>();
        if (pageCollider != null)
            UnityEngine.Object.DestroyImmediate(pageCollider);
        book.AddComponent<LabBookInteraction>();

        GameObject screenTarget = CreateCube("Computer Screen Click Target", new Vector3(1.05f, 1.72f, 4.42f), new Vector3(1.75f, 1.25f, 0.5f), trim, room.transform);
        screenTarget.GetComponent<Renderer>().enabled = false;
        screenTarget.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        screenTarget.AddComponent<LabComputerInteraction>();

        GameObject toolbox = CreatePrefab(woodenBoxPrefab, "Observation Toolbox", new Vector3(2.55f, 0f, 3.78f),
            Vector3.zero, Vector3.one * 0.3f, room.transform);
        UpgradePrefabMaterialsForUrp(toolbox);
        PlaceObjectOnFloor(toolbox, -0.055f);
        AddBoundsBoxCollider(toolbox);
        toolbox.AddComponent<ToolboxInteraction>();

        GameObject systems = new GameObject("Computer System");
        systems.AddComponent<LabComputerPanel>();
        systems.AddComponent<ObservationClock>();
        systems.AddComponent<DeviceInventoryPanel>();
        GameObject dayOne = new GameObject("Day One Flow Service");
        SceneManager.MoveGameObjectToScene(dayOne, scene);
        dayOne.AddComponent<DayOneFlowController>();
        AddWindowForestView(prefabs[RequiredPrefabs[7]], room.transform);
        CreateEventSystem();
        CreatePlayer("Lab Player", new Vector3(0f, 0f, -2.4f), 0f, scene);
        CreateLighting("Laboratory Lighting", new Color(0.73f, 0.82f, 0.9f), 1.05f);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, LabScenePath))
        {
            Debug.LogError("Wildlife scene build stopped; could not save Lab scene: " + LabScenePath);
            return false;
        }
        return true;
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
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        ground.GetComponent<Renderer>().sharedMaterial = forestGround;

        Vector3[] pathSegments =
        {
            new Vector3(0f, 0.012f, -12f), new Vector3(0f, 0.012f, -6f),
            new Vector3(0.4f, 0.012f, 0f), new Vector3(1.2f, 0.012f, 6f),
            new Vector3(1.8f, 0.012f, 12f)
        };
        foreach (Vector3 position in pathSegments)
            CreateCube("Soft Earth Trail", position, new Vector3(2.2f, 0.025f, 5.5f), forestPath, clearing.transform);

        CreateBoundary("Forest West Boundary", new Vector3(-19.8f, 2.5f, 0f), new Vector3(0.4f, 5f, 40f), clearing.transform, forestPath);
        CreateBoundary("Forest East Boundary", new Vector3(19.8f, 2.5f, 0f), new Vector3(0.4f, 5f, 40f), clearing.transform, forestPath);
        CreateBoundary("Forest North Boundary", new Vector3(0f, 2.5f, 19.8f), new Vector3(40f, 5f, 0.4f), clearing.transform, forestPath);
        CreateBoundary("Forest South Boundary", new Vector3(0f, 2.5f, -19.8f), new Vector3(40f, 5f, 0.4f), clearing.transform, forestPath);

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
            GameObject tree = CreatePrefab(prefabs[RequiredPrefabs[7]], "Forest Tree " + (i + 1), treePositions[i],
                new Vector3(0f, i * 17f, 0f), Vector3.one * scale, clearing.transform);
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
            GameObject grass = CreatePrefab(prefabs[RequiredPrefabs[8]], "Forest Grass " + (i + 1), grassPositions[i], Vector3.zero,
                Vector3.one * (0.8f + (i % 4) * 0.12f), clearing.transform);
            ApplySingleMaterialOverride(grass, forestGrass);
        }

        GameObject flyingBird = CreatePrefab(nuthatcherModel, "Nuthatcher Test Flight", new Vector3(0f, 3.4f, -4.5f),
            Vector3.zero, Vector3.one, clearing.transform);
        flyingBird.AddComponent<ForestBirdFlight>();

        GameObject forestSystems = new GameObject("Forest Observation Systems");
        SceneManager.MoveGameObjectToScene(forestSystems, scene);
        forestSystems.AddComponent<ForestAnimalEncounterController>();
        forestSystems.AddComponent<ForestDeviceSelector>();
        forestSystems.AddComponent<ForestReturnButton>();
        forestSystems.AddComponent<RecordingPlaybackPanel>();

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
                new Vector3(0f, i * 29f, 0f), Vector3.one * scale, parent);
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

    private static void UpgradePrefabMaterialsForUrp(GameObject instance)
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

    private static Material GetOrCreateUrpMaterial(Material source)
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
