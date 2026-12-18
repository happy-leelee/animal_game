using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using WildlifeSlice;

/// <summary>Expands the existing forest once with editable instances from the installed Fantasy Forest pack.</summary>
[InitializeOnLoad]
public static class WildlifeSliceFantasyForestExpansion
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string TreePrefabPath = "Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/tree_1.prefab";
    private const string GrassPrefabPath = "Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/grass01.prefab";
    private const string BranchMaterialPath = "Assets/Materials/WildlifeSlice/ForestBranches.mat";
    private const string BarkMaterialPath = "Assets/Materials/WildlifeSlice/ForestBark.mat";
    private const string GrassMaterialPath = "Assets/Materials/WildlifeSlice/ForestGrass.mat";
    private const string DemoTerrainPath = "Assets/Fantasy Forest Environment Free Sample/Scenes/New Terrain.asset";
    private const string UrpTerrainDataPath = "Assets/Scenes/Game/FantasyForestTerrainData_URP.asset";
    private const string TerrainPrototypeFolder = "Assets/Models/FantasyForest/URP";
    private const string TerrainMaterialPath = "Assets/Materials/WildlifeSlice/FantasyForestTerrain.mat";
    private const string CompletionKey = "WildlifeSlice.FantasyForestExpansion.20261212";
    private const string TerrainCompletionKey = "WildlifeSlice.FantasyForestTerrain.20261212";
    private const string TerrainMaterialFixKey = "WildlifeSlice.FantasyForestTerrain.URPMaterials.20261212";
    private const string TreeShapeKey = "WildlifeSlice.ForestTrees.TallSlim.20261212";
    private const string TreeShorterKey = "WildlifeSlice.ForestTrees.Shorter.20261214";

    static WildlifeSliceFantasyForestExpansion()
    {
        EditorApplication.delayCall += ExpandWhenEditorIsReady;
        EditorApplication.delayCall += AddFantasyTerrainWhenReady;
        EditorApplication.delayCall += FixFantasyTerrainMaterialsWhenReady;
        EditorApplication.delayCall += ShapeForestTreesWhenReady;
        EditorApplication.delayCall += ShortenForestTreesWhenReady;
    }

    private static void ExpandWhenEditorIsReady()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            return;
        }
        ExpandCurrentForestOnce();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.delayCall += ExpandCurrentForestOnce;
    }

    private static void AddFantasyTerrainWhenReady()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnTerrainPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnTerrainPlayModeStateChanged;
            return;
        }
        AddFantasyTerrainDetails();
    }

    private static void OnTerrainPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnTerrainPlayModeStateChanged;
        EditorApplication.delayCall += AddFantasyTerrainDetails;
    }

    private static void FixFantasyTerrainMaterialsWhenReady()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnMaterialFixPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnMaterialFixPlayModeStateChanged;
            return;
        }
        FixFantasyTerrainMaterials();
    }

    private static void OnMaterialFixPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnMaterialFixPlayModeStateChanged;
        EditorApplication.delayCall += FixFantasyTerrainMaterials;
    }

    private static void ShapeForestTreesWhenReady()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnTreeShapePlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnTreeShapePlayModeStateChanged;
            return;
        }
        MakeForestTreesTallerAndSlimmer();
    }

    private static void OnTreeShapePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnTreeShapePlayModeStateChanged;
        EditorApplication.delayCall += MakeForestTreesTallerAndSlimmer;
    }

    private static void ShortenForestTreesWhenReady()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnTreeShortenPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnTreeShortenPlayModeStateChanged;
            return;
        }
        MakeForestTreesShorter();
    }

    private static void OnTreeShortenPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnTreeShortenPlayModeStateChanged;
        EditorApplication.delayCall += MakeForestTreesShorter;
    }

    [MenuItem("Tools/Wildlife Slice/Make Forest Trees Shorter")]
    public static void MakeForestTreesShorter()
    {
        if (EditorPrefs.GetBool(TreeShorterKey, false)) return;

        Scene forest = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !forest.IsValid() || !forest.isLoaded;
        Scene previousActiveScene = SceneManager.GetActiveScene();
        if (openedAdditively)
            forest = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        try
        {
            int sceneTreeCount = 0;
            foreach (GameObject root in forest.GetRootGameObjects())
            {
                foreach (ForestTreeDeviceMount mount in root.GetComponentsInChildren<ForestTreeDeviceMount>(true))
                {
                    Transform tree = mount.transform;
                    Vector3 scale = tree.localScale;
                    tree.localScale = new Vector3(scale.x, scale.y * 0.75f, scale.z);
                    sceneTreeCount++;
                }
            }

            int terrainTreeCount = 0;
            Terrain terrain = FindRootOrChild(forest, "Fantasy Forest Terrain with Ground Cover")?.GetComponent<Terrain>();
            if (terrain != null && terrain.terrainData != null)
            {
                TerrainData data = terrain.terrainData;
                TreeInstance[] instances = data.treeInstances;
                for (int i = 0; i < instances.Length; i++)
                    instances[i].heightScale *= 0.75f;
                data.treeInstances = instances;
                EditorUtility.SetDirty(data);
                terrainTreeCount = instances.Length;
            }

            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(forest))
                throw new InvalidOperationException("Unity could not save the shorter Forest trees.");
            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(TreeShorterKey, true);
            Debug.Log("Shortened " + sceneTreeCount + " Forest scene trees and " + terrainTreeCount + " terrain-painted trees by 25%.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(forest, true);
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                    SceneManager.SetActiveScene(previousActiveScene);
            }
        }
    }

    [MenuItem("Tools/Wildlife Slice/Make Forest Trees Taller and Slimmer")]
    public static void MakeForestTreesTallerAndSlimmer()
    {
        if (EditorPrefs.GetBool(TreeShapeKey, false)) return;

        Scene forest = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !forest.IsValid() || !forest.isLoaded;
        Scene previousActiveScene = SceneManager.GetActiveScene();
        if (openedAdditively)
            forest = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        try
        {
            int sceneTreeCount = 0;
            foreach (GameObject root in forest.GetRootGameObjects())
            {
                foreach (ForestTreeDeviceMount mount in root.GetComponentsInChildren<ForestTreeDeviceMount>(true))
                {
                    Transform tree = mount.transform;
                    Vector3 scale = tree.localScale;
                    tree.localScale = new Vector3(scale.x * 0.8f, scale.y * 1.35f, scale.z * 0.8f);
                    sceneTreeCount++;
                }
            }

            int terrainTreeCount = 0;
            Terrain terrain = FindRootOrChild(forest, "Fantasy Forest Terrain with Ground Cover")?.GetComponent<Terrain>();
            if (terrain != null && terrain.terrainData != null)
            {
                TerrainData data = terrain.terrainData;
                TreeInstance[] instances = data.treeInstances;
                for (int i = 0; i < instances.Length; i++)
                {
                    instances[i].widthScale *= 0.8f;
                    instances[i].heightScale *= 1.35f;
                }
                data.treeInstances = instances;
                EditorUtility.SetDirty(data);
                terrainTreeCount = instances.Length;
            }

            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(forest))
                throw new InvalidOperationException("Unity could not save the taller, slimmer Forest trees.");
            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(TreeShapeKey, true);
            Debug.Log("Made " + sceneTreeCount + " Forest scene trees and " + terrainTreeCount + " terrain-painted trees taller and slimmer.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(forest, true);
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                    SceneManager.SetActiveScene(previousActiveScene);
            }
        }
    }

    [MenuItem("Tools/Wildlife Slice/Fix Pink Fantasy Forest Assets")]
    public static void FixFantasyTerrainMaterials()
    {
        if (EditorPrefs.GetBool(TerrainMaterialFixKey, false)) return;

        TerrainData data = CreateUrpCompatibleTerrainData();
        if (data == null) return;

        Scene forest = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !forest.IsValid() || !forest.isLoaded;
        Scene previousActiveScene = SceneManager.GetActiveScene();
        if (openedAdditively)
            forest = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        try
        {
            Terrain terrain = FindRootOrChild(forest, "Fantasy Forest Terrain with Ground Cover")?.GetComponent<Terrain>();
            if (terrain == null)
            {
                Debug.LogWarning("The Fantasy Forest terrain is not in Forest.unity yet. Add it first, then run Fix Pink Fantasy Forest Assets.");
                return;
            }

            terrain.terrainData = data;
            terrain.materialTemplate = GetOrCreateTerrainMaterial();
            terrain.drawTreesAndFoliage = true;
            terrain.drawInstanced = true;
            TerrainCollider collider = terrain.GetComponent<TerrainCollider>();
            if (collider != null) collider.terrainData = data;

            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(forest))
                throw new InvalidOperationException("Unity could not save the URP-compatible Fantasy Forest terrain.");

            EditorPrefs.SetBool(TerrainMaterialFixKey, true);
            Debug.Log("Fixed Fantasy Forest terrain materials for URP. Painted detail prototypes: " + data.detailPrototypes.Length + "; terrain tree prototypes: " + data.treePrototypes.Length + ".");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(forest, true);
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                    SceneManager.SetActiveScene(previousActiveScene);
            }
        }
    }

    private static TerrainData CreateUrpCompatibleTerrainData()
    {
        if (!AssetDatabase.LoadAssetAtPath<TerrainData>(UrpTerrainDataPath)
            && !AssetDatabase.CopyAsset(DemoTerrainPath, UrpTerrainDataPath))
        {
            Debug.LogError("Could not make a project-owned copy of the Fantasy Forest TerrainData.");
            return null;
        }

        TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(UrpTerrainDataPath);
        if (data == null)
        {
            Debug.LogError("Could not load the URP-compatible Fantasy Forest TerrainData copy.");
            return null;
        }

        Material branches = AssetDatabase.LoadAssetAtPath<Material>(BranchMaterialPath);
        Material bark = AssetDatabase.LoadAssetAtPath<Material>(BarkMaterialPath);
        Material grass = AssetDatabase.LoadAssetAtPath<Material>(GrassMaterialPath);
        EnsureFolder("Assets/Models", "FantasyForest");
        EnsureFolder("Assets/Models/FantasyForest", "URP");

        TreePrototype[] trees = data.treePrototypes;
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i].prefab == null) continue;
            trees[i].prefab = CreateUrpPrototypePrefab(trees[i].prefab, "TerrainTree_" + i.ToString("00"), false, branches, bark, grass);
        }
        data.treePrototypes = trees;

        DetailPrototype[] details = data.detailPrototypes;
        for (int i = 0; i < details.Length; i++)
        {
            if (details[i].prototype == null) continue;
            details[i].prototype = CreateUrpPrototypePrefab(details[i].prototype, "TerrainDetail_" + i.ToString("00"), true, branches, bark, grass);
        }
        data.detailPrototypes = details;
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        return data;
    }

    private static GameObject CreateUrpPrototypePrefab(GameObject source, string assetName, bool grassDetail,
        Material branches, Material bark, Material grass)
    {
        string assetPath = TerrainPrototypeFolder + "/" + assetName + ".prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (existing != null) return existing;

        string sourcePath = AssetDatabase.GetAssetPath(source);
        GameObject contents = null;
        Scene previewScene = default;
        bool loadedPrefabContents = sourcePath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
        if (loadedPrefabContents)
            contents = PrefabUtility.LoadPrefabContents(sourcePath);
        else
        {
            previewScene = EditorSceneManager.NewPreviewScene();
            contents = (GameObject)PrefabUtility.InstantiatePrefab(source, previewScene);
        }

        if (contents == null)
        {
            if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
            throw new InvalidOperationException("Could not load Fantasy Forest prototype prefab: " + sourcePath);
        }

        try
        {
            WildlifeSliceSceneBuilder.UpgradePrefabMaterialsForUrp(contents);
            foreach (Renderer renderer in contents.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : string.Empty;
                    if (grassDetail) materials[i] = grass;
                    else if (name.Contains("branch")) materials[i] = branches;
                    else if (name.Contains("bark")) materials[i] = bark;
                }
                renderer.sharedMaterials = materials;
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, assetPath);
            if (saved == null) throw new InvalidOperationException("Could not save URP prototype prefab: " + assetPath);
            return saved;
        }
        finally
        {
            if (loadedPrefabContents)
                PrefabUtility.UnloadPrefabContents(contents);
            else
            {
                UnityEngine.Object.DestroyImmediate(contents);
                if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }
    }

    [MenuItem("Tools/Wildlife Slice/Add Fantasy Forest Terrain Details")]
    public static void AddFantasyTerrainDetails()
    {
        if (EditorPrefs.GetBool(TerrainCompletionKey, false)) return;

        TerrainData sourceData = AssetDatabase.LoadAssetAtPath<TerrainData>(DemoTerrainPath);
        if (sourceData == null)
        {
            Debug.LogError("Fantasy Forest terrain was not found at: " + DemoTerrainPath);
            return;
        }

        Scene forest = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !forest.IsValid() || !forest.isLoaded;
        Scene previousActiveScene = SceneManager.GetActiveScene();
        if (openedAdditively)
            forest = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        try
        {
            GameObject clearing = FindRootOrChild(forest, "Forest Clearing");
            if (clearing == null)
                throw new InvalidOperationException("Forest Clearing was not found in Forest.unity.");

            Transform expansion = clearing.transform.Find("Fantasy Forest Expansion");
            if (expansion == null)
                expansion = clearing.transform;

            Terrain terrain = expansion.GetComponentInChildren<Terrain>(true);
            if (terrain == null)
            {
                GameObject terrainObject = Terrain.CreateTerrainGameObject(sourceData);
                terrainObject.name = "Fantasy Forest Terrain with Ground Cover";
                terrainObject.transform.SetParent(expansion, false);
                terrainObject.transform.localPosition = new Vector3(-sourceData.size.x * 0.5f, 0f, -sourceData.size.z * 0.5f);
                terrain = terrainObject.GetComponent<Terrain>();
            }

            terrain.drawTreesAndFoliage = true;
            terrain.drawInstanced = true;
            terrain.detailObjectDistance = Mathf.Max(terrain.detailObjectDistance, 80f);
            terrain.detailObjectDensity = 1f;
            terrain.heightmapPixelError = 12f;
            terrain.materialTemplate = GetOrCreateTerrainMaterial();
            TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
            if (terrainCollider != null) terrainCollider.terrainData = sourceData;

            GameObject ground = FindRootOrChild(forest, "Forest Ground");
            if (ground != null)
            {
                Renderer renderer = ground.GetComponent<Renderer>();
                if (renderer != null) renderer.enabled = false;
                Collider collider = ground.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
            }

            float width = Mathf.Max(sourceData.size.x, 120f);
            float depth = Mathf.Max(sourceData.size.z, 120f);
            float wallHeight = Mathf.Max(sourceData.size.y + 10f, 30f);
            SetBoundary(forest, "Forest West Boundary", new Vector3(-width * 0.5f + 0.2f, wallHeight * 0.5f, 0f), new Vector3(0.4f, wallHeight, depth));
            SetBoundary(forest, "Forest East Boundary", new Vector3(width * 0.5f - 0.2f, wallHeight * 0.5f, 0f), new Vector3(0.4f, wallHeight, depth));
            SetBoundary(forest, "Forest North Boundary", new Vector3(0f, wallHeight * 0.5f, depth * 0.5f - 0.2f), new Vector3(width, wallHeight, 0.4f));
            SetBoundary(forest, "Forest South Boundary", new Vector3(0f, wallHeight * 0.5f, -depth * 0.5f + 0.2f), new Vector3(width, wallHeight, 0.4f));

            AlignForestObjectsToTerrain(forest, terrain);
            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(forest))
                throw new InvalidOperationException("Unity could not save Fantasy Forest terrain into Forest.unity.");

            EditorPrefs.SetBool(TerrainCompletionKey, true);
            Debug.Log("Fantasy Forest terrain added to Forest.unity. Terrain detail prototypes: " + sourceData.detailPrototypes.Length + "; tree prototypes: " + sourceData.treePrototypes.Length + ".");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(forest, true);
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                    SceneManager.SetActiveScene(previousActiveScene);
            }
        }
    }

    public static void ApplyFantasyTerrainToForest()
    {
        EditorPrefs.DeleteKey(TerrainCompletionKey);
        AddFantasyTerrainDetails();
    }

    private static Material GetOrCreateTerrainMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(TerrainMaterialPath);
        if (material != null) return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        if (shader == null) return null;
        material = new Material(shader) { name = "FantasyForestTerrain" };
        AssetDatabase.CreateAsset(material, TerrainMaterialPath);
        return material;
    }

    private static void AlignForestObjectsToTerrain(Scene scene, Terrain terrain)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (ForestTreeDeviceMount tree in root.GetComponentsInChildren<ForestTreeDeviceMount>(true))
            {
                Vector3 position = tree.transform.position;
                position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
                tree.transform.position = position;
            }

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (!child.name.StartsWith("Fantasy Forest Grass Patch", StringComparison.OrdinalIgnoreCase)
                    && !child.name.StartsWith("Forest Grass ", StringComparison.OrdinalIgnoreCase)
                    && !child.name.StartsWith("Forest Trail Extension", StringComparison.OrdinalIgnoreCase)
                    && !child.name.StartsWith("Soft Earth Trail", StringComparison.OrdinalIgnoreCase))
                    continue;
                Vector3 position = child.position;
                position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 0.02f;
                child.position = position;
            }
        }

        GameObject player = FindRootOrChild(scene, "Forest Player");
        if (player != null)
        {
            Vector3 position = player.transform.position;
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
            player.transform.position = position;
        }

        GameObject bird = FindRootOrChild(scene, "Nuthatcher Test Flight");
        if (bird != null)
        {
            Vector3 position = bird.transform.position;
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 3.4f;
            bird.transform.position = position;
        }
    }

    [MenuItem("Tools/Wildlife Slice/Expand Forest with Fantasy Forest Assets")]
    public static void ExpandCurrentForestOnce()
    {
        if (EditorPrefs.GetBool(CompletionKey, false))
            return;

        GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreePrefabPath);
        GameObject grassPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassPrefabPath);
        Material branches = AssetDatabase.LoadAssetAtPath<Material>(BranchMaterialPath);
        Material bark = AssetDatabase.LoadAssetAtPath<Material>(BarkMaterialPath);
        Material grassMaterial = AssetDatabase.LoadAssetAtPath<Material>(GrassMaterialPath);
        if (treePrefab == null || grassPrefab == null || branches == null || bark == null || grassMaterial == null)
        {
            Debug.LogError("Fantasy Forest expansion stopped because one or more installed tree, grass, or forest materials could not be loaded.");
            return;
        }

        Scene forest = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !forest.IsValid() || !forest.isLoaded;
        Scene previousActiveScene = SceneManager.GetActiveScene();
        if (openedAdditively)
            forest = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        try
        {
            GameObject clearing = FindRootOrChild(forest, "Forest Clearing");
            if (clearing == null)
                throw new InvalidOperationException("Forest Clearing was not found in Forest.unity.");

            GameObject marker = FindRootOrChild(forest, "Fantasy Forest Expansion");
            if (marker != null)
            {
                EditorPrefs.SetBool(CompletionKey, true);
                return;
            }

            GameObject expansion = new GameObject("Fantasy Forest Expansion");
            SceneManager.MoveGameObjectToScene(expansion, forest);
            expansion.transform.SetParent(clearing.transform, false);
            ResizeExistingGroundAndBounds(forest);
            ExtendTrail(expansion.transform);

            var existingTreePositions = new List<Vector3>();
            foreach (GameObject root in forest.GetRootGameObjects())
            {
                foreach (ForestTreeDeviceMount mount in root.GetComponentsInChildren<ForestTreeDeviceMount>(true))
                    existingTreePositions.Add(mount.transform.position);
            }
            AddTrees(treePrefab, branches, bark, expansion.transform, existingTreePositions);
            AddGrass(grassPrefab, grassMaterial, expansion.transform);

            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(forest))
                throw new InvalidOperationException("Unity could not save the expanded Forest scene.");

            EditorPrefs.SetBool(CompletionKey, true);
            Debug.Log("Fantasy Forest expansion complete: enlarged the forest and added editable tree and grass prefab instances.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(forest, true);
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                    SceneManager.SetActiveScene(previousActiveScene);
            }
        }
    }

    private static void ResizeExistingGroundAndBounds(Scene scene)
    {
        GameObject ground = FindRootOrChild(scene, "Forest Ground");
        if (ground != null)
            ground.transform.localScale = new Vector3(12f, 1f, 12f);

        SetBoundary(scene, "Forest West Boundary", new Vector3(-59.8f, 2.5f, 0f), new Vector3(0.4f, 5f, 120f));
        SetBoundary(scene, "Forest East Boundary", new Vector3(59.8f, 2.5f, 0f), new Vector3(0.4f, 5f, 120f));
        SetBoundary(scene, "Forest North Boundary", new Vector3(0f, 2.5f, 59.8f), new Vector3(120f, 5f, 0.4f));
        SetBoundary(scene, "Forest South Boundary", new Vector3(0f, 2.5f, -59.8f), new Vector3(120f, 5f, 0.4f));
    }

    private static void SetBoundary(Scene scene, string name, Vector3 position, Vector3 size)
    {
        GameObject boundary = FindRootOrChild(scene, name);
        if (boundary == null) return;
        boundary.transform.position = position;
        boundary.transform.localScale = size;
    }

    private static void ExtendTrail(Transform parent)
    {
        Material path = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WildlifeSlice/ForestPath.mat");
        for (int i = 0; i < 10; i++)
        {
            float z = -48f + i * 10.5f;
            float x = 0.75f + Mathf.Sin(z * 0.035f) * 1.8f;
            GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            segment.name = "Forest Trail Extension " + (i + 1).ToString("00");
            segment.transform.SetParent(parent, false);
            segment.transform.localPosition = new Vector3(x, 0.012f, z);
            segment.transform.localScale = new Vector3(2.2f, 0.025f, 10.8f);
            if (path != null) segment.GetComponent<Renderer>().sharedMaterial = path;
        }
    }

    private static void AddTrees(GameObject prefab, Material branches, Material bark, Transform parent, List<Vector3> placed)
    {
        var random = new System.Random(71394);
        int added = 0;
        int attempts = 0;
        while (added < 90 && attempts++ < 8000)
        {
            float x = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            float z = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            float pathX = 0.75f + Mathf.Sin(z * 0.035f) * 1.8f;
            if (Mathf.Abs(x - pathX) < 5.5f || new Vector2(x, z).magnitude < 10f)
                continue;

            bool overlaps = false;
            foreach (Vector3 p in placed)
                if (Vector2.Distance(new Vector2(x, z), new Vector2(p.x, p.z)) < 5.2f) { overlaps = true; break; }
            if (overlaps) continue;

            int index = added + 15;
            float scale = Mathf.Lerp(0.92f, 1.34f, (float)random.NextDouble());
            GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            tree.name = "Fantasy Forest Tree " + index.ToString("000");
            tree.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
            tree.transform.localScale = new Vector3(scale * 0.58f, scale * 1.35f, scale * 0.58f);
            ApplyTreeMaterials(tree, branches, bark);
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

    private static void AddGrass(GameObject prefab, Material material, Transform parent)
    {
        var random = new System.Random(19273);
        for (int i = 0; i < 150; i++)
        {
            float x = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            float z = Mathf.Lerp(-55f, 55f, (float)random.NextDouble());
            if (Mathf.Abs(x - (0.75f + Mathf.Sin(z * 0.035f) * 1.8f)) < 3.2f)
                continue;
            float scale = Mathf.Lerp(0.72f, 1.3f, (float)random.NextDouble());
            GameObject tuft = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            tuft.name = "Fantasy Forest Grass Patch " + (i + 1).ToString("000");
            tuft.transform.SetPositionAndRotation(new Vector3(x, 0.02f, z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
            tuft.transform.localScale = Vector3.one * scale;
            foreach (Renderer renderer in tuft.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int m = 0; m < materials.Length; m++) materials[m] = material;
                renderer.sharedMaterials = materials;
            }
        }
    }

    private static void ApplyTreeMaterials(GameObject tree, Material branches, Material bark)
    {
        foreach (Renderer renderer in tree.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : string.Empty;
                if (name.Contains("branch")) materials[i] = branches;
                else if (name.Contains("bark")) materials[i] = bark;
            }
            renderer.sharedMaterials = materials;
        }
    }

    private static GameObject FindRootOrChild(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindChild(root.transform, name);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }

    private static Transform FindChild(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        foreach (Transform child in parent)
        {
            Transform found = FindChild(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
