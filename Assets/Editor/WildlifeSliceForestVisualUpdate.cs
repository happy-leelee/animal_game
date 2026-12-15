using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class WildlifeSliceForestVisualUpdate
{
    private const string ForestScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string RacoonDogModelPath = "Assets/Models/RaccoonDogImported/RaccoonDog_AllAnimation.fbx";
    private const string RacoonDogControllerPath = "Assets/Animations/RaccoonDog.controller";
    private const string MainGroundSourcePath = "Assets/NatureStarterKit2/Scene/New Terrain.asset";
    private const string OuterGroundSourcePath = "Assets/NatureStarterKit2/Scene/SecondaryTerrain.asset";
    private const string MainGroundCopyPath = "Assets/Scenes/Game/NatureStarterKit2_MainGround.asset";
    private const string OuterGroundCopyPath = "Assets/Scenes/Game/NatureStarterKit2_OuterGround.asset";
    private const string CompletionKeyPrefix = "WildlifeSlice_ForestVisualUpdate_v11_";
    private static bool scheduled;
    private static bool waiting;

    static WildlifeSliceForestVisualUpdate()
    {
        QueueInstall();
        EditorApplication.projectChanged += QueueInstall;
    }

    private static void QueueInstall()
    {
        if (scheduled) return;
        scheduled = true;
        EditorApplication.delayCall += Install;
    }

    private static void Install()
    {
        scheduled = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!waiting)
            {
                waiting = true;
                EditorApplication.update += WaitForEditor;
            }
            return;
        }

        string key = CompletionKeyPrefix + Application.dataPath;
        if (EditorPrefs.GetInt(key, 0) != 0) return;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(RacoonDogModelPath) == null ||
            AssetDatabase.LoadAssetAtPath<TerrainData>(MainGroundSourcePath) == null ||
            AssetDatabase.LoadAssetAtPath<TerrainData>(OuterGroundSourcePath) == null)
            return;

        ConfigureRaccoonModelImporter();
        EnsureRaccoonDogAnimatorController();

        Scene scene = SceneManager.GetSceneByPath(ForestScenePath);
        bool openedAdditively = !scene.IsValid() || !scene.isLoaded;
        if (openedAdditively)
        {
            try { scene = EditorSceneManager.OpenScene(ForestScenePath, OpenSceneMode.Additive); }
            catch (Exception exception)
            {
                Debug.LogError("Forest visual update could not open Forest.unity: " + exception.Message);
                return;
            }
        }

        try
        {
            EnableEnvironmentPixelation();
            ConfigureForest(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unity could not save the updated Forest scene.");
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(key, 1);
            Debug.Log("Forest update complete: the Nature Starter Kit 2 terrain environment, Starter Kit rocks, lighter foliage, clearer nuthatch, and imported raccoon dog are in Forest.unity.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void WaitForEditor()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= WaitForEditor;
        waiting = false;
        QueueInstall();
    }

    private static void EnableEnvironmentPixelation()
    {
        EnableFeature("Assets/Settings/PC_Renderer.asset", "Pixelate Hidden");
        EnableFeature("Assets/Settings/Mobile_Renderer.asset", "Pixelate Hidden");
    }

    private static void EnableFeature(string path, string featureName)
    {
        ScriptableRendererData renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
        if (renderer == null) return;
        foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
        {
            if (feature == null || feature.name != featureName) continue;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }
    }

    private static void ConfigureForest(Scene scene)
    {
        RemoveFloatingSoftEarthTrails(scene);
        RestoreGroundTrailSegments(scene);
        Terrain terrain = ConfigureStarterKit2Ground(scene);
        EnsureTerrainTreeColliders(scene);
        ThickenTerrainGrass(scene);
        ReduceTrees(scene);
        BrightenFoliage();
        ConfigureNuthatch(scene);
        ReplaceRaccoonDog(scene);
        SnapForestObjectsToGround(scene, terrain);
        AddRocks(scene, terrain);
        SnapForestObjectsToGround(scene, terrain);
        AddVisibleRaccoonFootprintPatch(scene, terrain);
        EnsureAnimalPixelationController(scene);
    }

    private static void RemoveFloatingSoftEarthTrails(Scene scene)
    {
        foreach (Transform transform in FindComponents<Transform>(scene))
        {
            if (transform == null || transform.name != "Soft Earth Trail") continue;
            UnityEngine.Object.DestroyImmediate(transform.gameObject);
        }
    }

    private static void RestoreGroundTrailSegments(Scene scene)
    {
        Transform parent = FindGameObject(scene, "Fantasy Forest Expansion")?.transform;
        if (parent == null) return;
        Material path = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WildlifeSlice/ForestPath.mat");
        for (int i = 0; i < 10; i++)
        {
            string name = "Forest Trail Extension " + (i + 1).ToString("00");
            if (FindGameObject(scene, name) != null) continue;
            float z = -48f + i * 10.5f;
            float x = 0.75f + Mathf.Sin(z * 0.035f) * 1.8f;
            GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            segment.name = name;
            segment.transform.SetParent(parent, false);
            segment.transform.localPosition = new Vector3(x, 0.012f, z);
            segment.transform.localScale = new Vector3(2.2f, 0.025f, 10.8f);
            if (path != null) segment.GetComponent<Renderer>().sharedMaterial = path;
        }
    }

    private static Terrain ConfigureStarterKit2Ground(Scene scene)
    {
        Terrain target = null;
        foreach (Terrain terrain in FindComponents<Terrain>(scene))
        {
            if (terrain == null || terrain.terrainData == null) continue;
            if (terrain.gameObject.name != "Fantasy Forest Terrain with Ground Cover" &&
                terrain.gameObject.name != "Nature Starter Kit2 Main Ground") continue;
            target = terrain;
            break;
        }
        if (target == null) return null;

        TerrainData mainData = GetOrCopyTerrainData(MainGroundSourcePath, MainGroundCopyPath);
        TerrainData outerData = GetOrCopyTerrainData(OuterGroundSourcePath, OuterGroundCopyPath);
        if (mainData == null || outerData == null)
            throw new InvalidOperationException("Nature Starter Kit 2 terrain data could not be copied into the project.");

        target.gameObject.name = "Nature Starter Kit2 Main Ground";
        target.terrainData = mainData;
        target.transform.position = new Vector3(-125f, 0f, -125f);
        target.transform.localScale = Vector3.one;
        target.drawTreesAndFoliage = true;
        target.drawInstanced = true;
        target.heightmapPixelError = 5f;
        target.detailObjectDensity = 0.85f;
        TerrainCollider mainCollider = target.GetComponent<TerrainCollider>();
        if (mainCollider == null) mainCollider = target.gameObject.AddComponent<TerrainCollider>();
        mainCollider.terrainData = mainData;
        target.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WildlifeSlice/FantasyForestTerrain.mat");
        EditorUtility.SetDirty(target);

        const string outerName = "Nature Starter Kit2 Outer Ground";
        GameObject outerObject = FindGameObject(scene, outerName);
        if (outerObject == null)
        {
            outerObject = new GameObject(outerName, typeof(Terrain), typeof(TerrainCollider));
            SceneManager.MoveGameObjectToScene(outerObject, scene);
            Transform expansion = FindGameObject(scene, "Fantasy Forest Expansion")?.transform;
            if (expansion != null) outerObject.transform.SetParent(expansion, true);
        }

        Terrain outer = outerObject.GetComponent<Terrain>();
        outer.terrainData = outerData;
        outer.transform.SetPositionAndRotation(new Vector3(-500f, -3f, -500f), Quaternion.identity);
        outer.transform.localScale = Vector3.one * 2.8255877f;
        outer.drawTreesAndFoliage = true;
        outer.drawInstanced = true;
        outer.heightmapPixelError = 12f;
        outer.detailObjectDensity = 0.75f;
        outer.materialTemplate = target.materialTemplate;
        TerrainCollider outerCollider = outer.GetComponent<TerrainCollider>();
        if (outerCollider == null) outerCollider = outerObject.AddComponent<TerrainCollider>();
        outerCollider.terrainData = outerData;
        // This distant terrain is a visual extension. Its terrain collider overlaps the
        // playable terrain in places and can trap the CharacterController between floors.
        outerCollider.enabled = false;
        EditorUtility.SetDirty(outer);
        EditorUtility.SetDirty(outerCollider);
        return target;
    }

    private static TerrainData GetOrCopyTerrainData(string sourcePath, string projectCopyPath)
    {
        TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(projectCopyPath);
        if (data != null) return data;
        if (!AssetDatabase.CopyAsset(sourcePath, projectCopyPath)) return null;
        AssetDatabase.ImportAsset(projectCopyPath, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<TerrainData>(projectCopyPath);
    }

    private static void SnapForestObjectsToGround(Scene scene, Terrain terrain)
    {
        if (terrain == null) return;
        Vector3 origin = terrain.transform.position;
        foreach (WildlifeSlice.ForestTreeDeviceMount mount in FindComponents<WildlifeSlice.ForestTreeDeviceMount>(scene))
        {
            if (mount == null || !mount.gameObject.name.StartsWith("Fantasy Forest Tree ", StringComparison.Ordinal)) continue;
            Vector3 position = mount.transform.position;
            float groundY = terrain.SampleHeight(position) + origin.y;
            Renderer[] renderers = mount.GetComponentsInChildren<Renderer>(true);
            float lowestMeshY = float.PositiveInfinity;
            foreach (Renderer renderer in renderers)
                if (renderer != null && renderer.enabled) lowestMeshY = Mathf.Min(lowestMeshY, renderer.bounds.min.y);
            position.y += float.IsInfinity(lowestMeshY) ? groundY - position.y : groundY - lowestMeshY;
            mount.transform.position = position;
        }

        foreach (CharacterController controller in FindComponents<CharacterController>(scene))
        {
            if (controller == null || FindComponentInChildren<WildlifeSlice.ForestBirdFlight>(controller.gameObject) != null) continue;
            Vector3 position = controller.transform.position;
            position.y = terrain.SampleHeight(position) + origin.y;
            if (controller.gameObject.name == "Forest Player")
                position.y += 0.03f;
            controller.transform.position = position;
        }

        SnapRaccoonDogFeetToGround(scene, terrain);

        PlacePlayerAtClearGround(scene, terrain);

        foreach (WildlifeEvidence evidence in FindComponents<WildlifeEvidence>(scene))
        {
            if (evidence == null || evidence.EvidenceType != WildlifeEvidenceType.Tracks) continue;
            Vector3 position = evidence.transform.position;
            position.y = terrain.SampleHeight(position) + origin.y + 0.2f;
            evidence.transform.position = position;
        }

        // Rocks are individual model roots; align their visible mesh bounds after creation.
        GameObject rockRoot = FindGameObject(scene, "Nature Starter Kit1 Rocks");
        if (rockRoot != null)
            foreach (Transform rock in rockRoot.transform)
                SnapRendererBottomToTerrain(rock, terrain);

        // Snap every placed grass prefab to the terrain, including patches parented
        // under the forest expansion root (the old root-only pass missed these).
        foreach (Transform candidate in FindComponents<Transform>(scene))
        {
            if (candidate == null || !IsPlacedGrassObject(candidate.name)) continue;
            bool nestedInAnotherGrassObject = false;
            for (Transform parent = candidate.parent; parent != null; parent = parent.parent)
            {
                if (!IsPlacedGrassObject(parent.name)) continue;
                nestedInAnotherGrassObject = true;
                break;
            }
            if (nestedInAnotherGrassObject) continue;
            Vector3 scale = candidate.localScale;
            candidate.localScale = new Vector3(scale.x * 1.55f, scale.y, scale.z * 1.55f);
            SnapRendererBottomToTerrain(candidate, terrain);
        }

        // Ensure all manually placed tree trunks block the player and ground animals.
        foreach (WildlifeSlice.ForestTreeDeviceMount mount in FindComponents<WildlifeSlice.ForestTreeDeviceMount>(scene))
        {
            if (mount == null) continue;
            CapsuleCollider trunk = mount.GetComponent<CapsuleCollider>();
            if (trunk == null) trunk = mount.gameObject.AddComponent<CapsuleCollider>();
            trunk.direction = 1;
            trunk.radius = 1.15f;
            trunk.height = 5.5f;
            trunk.center = new Vector3(0f, 2.75f, 0f);
            trunk.isTrigger = false;
            SerializedObject serialized = new SerializedObject(mount);
            SerializedProperty radius = serialized.FindProperty("trunkColliderRadius");
            if (radius != null)
            {
                radius.floatValue = 1.15f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(trunk);
        }
    }

    private static bool IsPlacedGrassObject(string objectName)
    {
        return objectName.StartsWith("Fantasy Forest Grass Patch ", StringComparison.OrdinalIgnoreCase) ||
               objectName.StartsWith("Forest Grass ", StringComparison.OrdinalIgnoreCase);
    }

    private static void ThickenTerrainGrass(Scene scene)
    {
        foreach (Terrain terrain in FindComponents<Terrain>(scene))
        {
            if (terrain == null || terrain.terrainData == null ||
                (terrain.gameObject.name != "Nature Starter Kit2 Main Ground" &&
                 terrain.gameObject.name != "Nature Starter Kit2 Outer Ground")) continue;
            TerrainData data = terrain.terrainData;
            DetailPrototype[] details = data.detailPrototypes;
            for (int i = 0; i < details.Length; i++)
            {
                DetailPrototype detail = details[i];
                detail.minWidth *= 1.6f;
                detail.maxWidth *= 1.6f;
                details[i] = detail;
            }
            data.detailPrototypes = details;
            EditorUtility.SetDirty(data);
        }
    }

    private static void EnsureTerrainTreeColliders(Scene scene)
    {
        const string folder = "Assets/Models/FantasyForest/Collision";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Models/FantasyForest", "Collision");

        foreach (Terrain terrain in FindComponents<Terrain>(scene))
        {
            if (terrain == null || terrain.terrainData == null ||
                (terrain.gameObject.name != "Nature Starter Kit2 Main Ground" &&
                 terrain.gameObject.name != "Nature Starter Kit2 Outer Ground")) continue;

            TerrainData data = terrain.terrainData;
            TreePrototype[] prototypes = data.treePrototypes;
            bool changed = false;
            for (int i = 0; i < prototypes.Length; i++)
            {
                GameObject source = prototypes[i].prefab;
                if (source == null) continue;
                string safeName = source.name.Replace(' ', '_').Replace('/', '_');
                string sourceGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
                string suffix = sourceGuid.Length >= 8 ? sourceGuid.Substring(0, 8) : i.ToString("00");
                string outputPath = folder + "/TreeCollider_" + safeName + "_" + suffix + ".prefab";
                GameObject colliderPrefab = BuildTreeColliderPrefab(source, outputPath);
                if (colliderPrefab == null || prototypes[i].prefab == colliderPrefab) continue;
                prototypes[i].prefab = colliderPrefab;
                changed = true;
            }

            if (!changed) continue;
            data.treePrototypes = prototypes;
            EditorUtility.SetDirty(data);
        }
        AssetDatabase.SaveAssets();
    }

    private static GameObject BuildTreeColliderPrefab(GameObject source, string outputPath)
    {
        GameObject contents = null;
        Scene previewScene = default;
        bool loadedPrefabContents = false;
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(outputPath);
        if (existing != null)
        {
            contents = PrefabUtility.LoadPrefabContents(outputPath);
            loadedPrefabContents = contents != null;
        }
        else
        {
            previewScene = EditorSceneManager.NewPreviewScene();
            contents = PrefabUtility.InstantiatePrefab(source, previewScene) as GameObject;
            if (contents == null)
            {
                UnityEngine.Object.DestroyImmediate(contents);
                if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
                return null;
            }
        }

        try
        {
            Renderer[] renderers = contents.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? CombinedBounds(renderers) : new Bounds(Vector3.up * 4f, new Vector3(2f, 8f, 2f));
            Vector3 localBottom = contents.transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            Vector3 localTop = contents.transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
            float height = Mathf.Max(5.5f, localTop.y - localBottom.y);
            CapsuleCollider trunk = contents.GetComponent<CapsuleCollider>();
            if (trunk == null) trunk = contents.AddComponent<CapsuleCollider>();
            trunk.direction = 1;
            trunk.radius = 1.15f;
            trunk.height = height;
            trunk.center = new Vector3(localBottom.x, localBottom.y + height * 0.5f, localBottom.z);
            trunk.isTrigger = false;

            return PrefabUtility.SaveAsPrefabAsset(contents, outputPath);
        }
        finally
        {
            if (loadedPrefabContents)
                PrefabUtility.UnloadPrefabContents(contents);
            else
            {
                if (contents != null) UnityEngine.Object.DestroyImmediate(contents);
                if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }
    }

    private static void SnapRaccoonDogFeetToGround(Scene scene, Terrain terrain)
    {
        if (terrain == null) return;
        foreach (RaccoonDogRoamer dog in FindComponents<RaccoonDogRoamer>(scene))
        {
            if (dog == null) continue;
            Transform model = dog.transform.Find("Raccoon Dog • Imported Meshy Model");
            if (model == null) continue;
            Vector3 rootPosition = dog.transform.position;
            float groundY = terrain.SampleHeight(rootPosition) + terrain.transform.position.y;
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            float lowestFootY = float.PositiveInfinity;
            foreach (Renderer renderer in renderers)
                if (renderer != null && renderer.enabled) lowestFootY = Mathf.Min(lowestFootY, renderer.bounds.min.y);
            if (float.IsInfinity(lowestFootY)) continue;
            model.position += Vector3.up * (groundY + 0.015f - lowestFootY);
            EditorUtility.SetDirty(model);
        }
    }

    private static void SnapRendererBottomToTerrain(Transform root, Terrain terrain)
    {
        if (root == null || terrain == null) return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        float lowest = float.PositiveInfinity;
        foreach (Renderer renderer in renderers)
            if (renderer != null && renderer.enabled) lowest = Mathf.Min(lowest, renderer.bounds.min.y);
        if (float.IsInfinity(lowest)) return;
        float ground = terrain.SampleHeight(root.position) + terrain.transform.position.y;
        root.position += Vector3.up * (ground - lowest);
    }

    private static void AddVisibleRaccoonFootprintPatch(Scene scene, Terrain terrain)
    {
        WildlifeEvidence tracks = null;
        foreach (WildlifeEvidence candidate in FindComponents<WildlifeEvidence>(scene))
            if (candidate != null && candidate.EvidenceType == WildlifeEvidenceType.Tracks && candidate.SpeciesId == "raccoon_dog_01") { tracks = candidate; break; }
        if (tracks == null || terrain == null) return;

        // Keep the evidence on the terrain itself. Remove the temporary artificial dirt tile
        // from earlier versions, wherever it ended up in the scene hierarchy.
        GameObject oldPatch = FindGameObject(scene, "Visible Raccoon Footprint Patch");
        if (oldPatch != null) UnityEngine.Object.DestroyImmediate(oldPatch);

        Vector3 preferredPosition = tracks.transform.position;
        Vector3 sparsePosition = FindNearbySparseGrassPatch(terrain, preferredPosition, scene);
        tracks.transform.position = sparsePosition;

        Material print = GetOrCreateFlatMaterial("Assets/Materials/WildlifeSlice/RaccoonPawPrint.mat", new Color(0.12f, 0.085f, 0.055f));
        bool hasPrints = false;
        foreach (Transform child in tracks.transform)
            if (child.name.StartsWith("Raccoon paw print ", StringComparison.Ordinal)) { hasPrints = true; break; }
        if (!hasPrints)
        {
            for (int step = 0; step < 5; step++)
            {
                float side = step % 2 == 0 ? -0.28f : 0.28f;
                float z = -0.64f + step * 0.32f;
                CreatePawMark(tracks.transform, print, new Vector3(side, -0.181f, z), step);
            }
        }
        else
        {
            foreach (Transform child in tracks.transform)
            {
                if (!child.name.StartsWith("Raccoon paw print ", StringComparison.Ordinal)) continue;
                int step = 0;
                int.TryParse(child.name.Substring("Raccoon paw print ".Length), out step);
                Vector3 position = child.localPosition;
                position.x = step % 2 == 1 ? -0.28f : 0.28f;
                position.y = -0.181f;
                position.z = -0.64f + (step - 1) * 0.32f;
                child.localPosition = position;
                child.localScale = new Vector3(2.25f, 1f, 1.875f);
            }
        }

        if (FindGameObject(scene, "Footprint Test Flag") == null)
        {
            Material red = GetOrCreateFlatMaterial("Assets/Materials/WildlifeSlice/FootprintTestFlag.mat", new Color(0.95f, 0.035f, 0.025f));
            GameObject flag = new GameObject("Footprint Test Flag");
            SceneManager.MoveGameObjectToScene(flag, scene);
            flag.transform.SetParent(tracks.transform, false);
            flag.transform.localPosition = Vector3.zero;
            CreateFlagPart(flag.transform, PrimitiveType.Cylinder, "Bright red test pole", new Vector3(0.92f, 0.55f, 0f), new Vector3(0.035f, 0.72f, 0.035f), red);
            CreateFlagPart(flag.transform, PrimitiveType.Cube, "Red footprint marker flag", new Vector3(1.16f, 0.98f, 0f), new Vector3(0.48f, 0.28f, 0.045f), red);
        }
    }

    private static Vector3 FindNearbySparseGrassPatch(Terrain terrain, Vector3 preferred, Scene scene)
    {
        TerrainData data = terrain.terrainData;
        if (data == null || data.detailWidth <= 0 || data.detailHeight <= 0) return SnapEvidenceToTerrain(terrain, preferred);

        int detailWidth = data.detailWidth;
        int detailHeight = data.detailHeight;
        int layerCount = data.detailPrototypes != null ? data.detailPrototypes.Length : 0;
        var layers = new List<int[,]>(layerCount);
        for (int layer = 0; layer < layerCount; layer++)
        {
            try { layers.Add(data.GetDetailLayer(0, 0, detailWidth, detailHeight, layer)); }
            catch (Exception) { layers.Add(null); }
        }

        Vector3 origin = terrain.transform.position;
        Vector3 size = data.size;
        preferred.x = Mathf.Clamp(preferred.x, origin.x + 2f, origin.x + size.x - 2f);
        preferred.z = Mathf.Clamp(preferred.z, origin.z + 2f, origin.z + size.z - 2f);
        var treePositions = new List<Vector3>();
        foreach (WildlifeSlice.ForestTreeDeviceMount tree in FindComponents<WildlifeSlice.ForestTreeDeviceMount>(scene))
            if (tree != null && tree.gameObject.name.StartsWith("Fantasy Forest Tree ", StringComparison.Ordinal))
                treePositions.Add(tree.transform.position);

        const float searchRadius = 18f;
        const float scanStep = 1.5f;
        const float avoidTreeRadius = 1.8f;
        Vector3 best = preferred;
        float bestScore = float.PositiveInfinity;
        int samples = Mathf.CeilToInt(searchRadius / scanStep);
        for (int dx = -samples; dx <= samples; dx++)
        for (int dz = -samples; dz <= samples; dz++)
        {
            Vector3 candidate = preferred + new Vector3(dx * scanStep, 0f, dz * scanStep);
            if (new Vector2(candidate.x - preferred.x, candidate.z - preferred.z).sqrMagnitude > searchRadius * searchRadius) continue;
            if (candidate.x < origin.x + 2f || candidate.x > origin.x + size.x - 2f || candidate.z < origin.z + 2f || candidate.z > origin.z + size.z - 2f) continue;

            bool tooCloseToTree = false;
            foreach (Vector3 treePosition in treePositions)
                if ((new Vector2(candidate.x - treePosition.x, candidate.z - treePosition.z)).sqrMagnitude < avoidTreeRadius * avoidTreeRadius) { tooCloseToTree = true; break; }
            if (tooCloseToTree) continue;

            float nx = (candidate.x - origin.x) / size.x;
            float nz = (candidate.z - origin.z) / size.z;
            if (data.GetSteepness(nx, nz) > 18f) continue;

            float grass = CountGrassInFootprintArea(layers, detailWidth, detailHeight, size, candidate, 1.25f, 0.9f, origin);
            float distancePenalty = new Vector2(candidate.x - preferred.x, candidate.z - preferred.z).magnitude * 0.025f;
            float score = grass + distancePenalty;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return SnapEvidenceToTerrain(terrain, best);
    }

    private static float CountGrassInFootprintArea(List<int[,]> layers, int detailWidth, int detailHeight, Vector3 terrainSize, Vector3 center, float halfWidth, float halfDepth, Vector3 terrainOrigin)
    {
        int xMin = Mathf.Clamp(Mathf.FloorToInt((center.x - halfWidth - terrainOrigin.x) / terrainSize.x * detailWidth), 0, detailWidth - 1);
        int xMax = Mathf.Clamp(Mathf.CeilToInt((center.x + halfWidth - terrainOrigin.x) / terrainSize.x * detailWidth), 0, detailWidth - 1);
        int zMin = Mathf.Clamp(Mathf.FloorToInt((center.z - halfDepth - terrainOrigin.z) / terrainSize.z * detailHeight), 0, detailHeight - 1);
        int zMax = Mathf.Clamp(Mathf.CeilToInt((center.z + halfDepth - terrainOrigin.z) / terrainSize.z * detailHeight), 0, detailHeight - 1);
        float count = 0f;
        foreach (int[,] layer in layers)
        {
            if (layer == null) continue;
            for (int x = xMin; x <= xMax; x += 1)
            for (int z = zMin; z <= zMax; z += 1)
                count += layer[z, x];
        }
        return count;
    }

    private static Vector3 SnapEvidenceToTerrain(Terrain terrain, Vector3 position)
    {
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 0.2f;
        return position;
    }

    private static void CreateFlagPart(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
    }

    private static void CreatePawMark(Transform parent, Material material, Vector3 center, int index)
    {
        GameObject group = new GameObject("Raccoon paw print " + (index + 1));
        group.transform.SetParent(parent, false);
        group.transform.localPosition = center;
        group.transform.localScale = new Vector3(2.25f, 1f, 1.875f);
        for (int toe = 0; toe < 4; toe++)
        {
            float x = (toe - 1.5f) * 0.045f;
            float z = 0.045f + (Mathf.Abs(toe - 1.5f) * 0.009f);
            CreatePrintOval(group.transform, material, "Toe mark", new Vector3(x, 0f, z), new Vector3(0.037f, 0.012f, 0.047f));
        }
        CreatePrintOval(group.transform, material, "Paw pad", new Vector3(0f, 0f, -0.027f), new Vector3(0.105f, 0.014f, 0.085f));
    }

    private static void CreatePrintOval(Transform parent, Material material, string name, Vector3 position, Vector3 scale)
    {
        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        mark.name = name;
        mark.transform.SetParent(parent, false);
        mark.transform.localPosition = position;
        mark.transform.localScale = scale;
        mark.GetComponent<Renderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(mark.GetComponent<Collider>());
    }

    private static Material GetOrCreateFlatMaterial(string path, Color color)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureAnimalPixelationController(Scene scene)
    {
        Material animalPixelation = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resolution/Materials/M_RevealBlur_Animals.mat");
        if (animalPixelation != null)
        {
            animalPixelation.SetFloat("_BlurRadius", 24f);
            EditorUtility.SetDirty(animalPixelation);
        }
        GameObject systems = FindGameObject(scene, "Resolution Gameplay Systems");
        if (systems == null) return;
        WildlifeSlice.AnimalPixelationController controller = systems.GetComponent<WildlifeSlice.AnimalPixelationController>();
        if (controller == null) controller = systems.AddComponent<WildlifeSlice.AnimalPixelationController>();
        EditorUtility.SetDirty(controller);

        ExplorerHud hud = FindComponent<ExplorerHud>(scene);
        if (hud != null && hud.GetComponent<FieldEvidenceBook>() == null)
            hud.gameObject.AddComponent<FieldEvidenceBook>();
    }

    private static void PlacePlayerAtClearGround(Scene scene, Terrain terrain)
    {
        CharacterController player = null;
        foreach (CharacterController candidate in FindComponents<CharacterController>(scene))
            if (candidate != null && candidate.gameObject.name == "Forest Player") { player = candidate; break; }
        if (player == null) return;

        Physics.SyncTransforms();
        Vector3 start = player.transform.position;
        Vector3[] offsets = {
            Vector3.zero, new Vector3(2f, 0f, 0f), new Vector3(-2f, 0f, 0f),
            new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, -2f),
            new Vector3(3f, 0f, 3f), new Vector3(-3f, 0f, 3f),
            new Vector3(3f, 0f, -3f), new Vector3(-3f, 0f, -3f),
            new Vector3(5f, 0f, 0f), new Vector3(-5f, 0f, 0f),
            new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, -5f)
        };

        foreach (Vector3 offset in offsets)
        {
            Vector3 candidate = start + offset;
            candidate.y = terrain.SampleHeight(candidate) + terrain.transform.position.y + 0.03f;
            float radius = Mathf.Max(0.2f, player.radius * 0.8f);
            float height = Mathf.Max(player.height, radius * 2f);
            Vector3 bottom = candidate + Vector3.up * radius;
            Vector3 top = candidate + Vector3.up * (height - radius);
            bool blocked = false;
            foreach (Collider obstacle in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (obstacle == null || obstacle.transform.IsChildOf(player.transform) || obstacle == player) continue;
                if (obstacle is TerrainCollider) continue;
                blocked = true;
                break;
            }
            if (blocked) continue;
            player.transform.position = candidate;
            return;
        }
    }

    private static void ReduceTrees(Scene scene)
    {
        foreach (WildlifeSlice.ForestTreeDeviceMount mount in FindComponents<WildlifeSlice.ForestTreeDeviceMount>(scene))
        {
            if (mount == null || !mount.gameObject.name.StartsWith("Fantasy Forest Tree ", StringComparison.Ordinal)) continue;
            string suffix = mount.gameObject.name.Substring("Fantasy Forest Tree ".Length);
            if (int.TryParse(suffix, out int number) && number % 7 == 0)
                UnityEngine.Object.DestroyImmediate(mount.gameObject);
        }

        foreach (Terrain terrain in FindComponents<Terrain>(scene))
        {
            TerrainData data = terrain != null ? terrain.terrainData : null;
            if (data == null) continue;
            string terrainPath = AssetDatabase.GetAssetPath(data);
            if (!terrainPath.EndsWith("NatureStarterKit2_MainGround.asset", StringComparison.Ordinal) &&
                !terrainPath.EndsWith("NatureStarterKit2_OuterGround.asset", StringComparison.Ordinal)) continue;
            TreeInstance[] source = data.treeInstances;
            List<TreeInstance> kept = new List<TreeInstance>(source.Length);
            foreach (TreeInstance tree in source)
            {
                int x = Mathf.RoundToInt(tree.position.x * 100000f);
                int z = Mathf.RoundToInt(tree.position.z * 100000f);
                int hash = unchecked(x * 73856093 ^ z * 19349663);
                if (hash % 7 != 0) kept.Add(tree);
            }
            if (kept.Count == source.Length) continue;
            data.treeInstances = kept.ToArray();
            EditorUtility.SetDirty(data);
        }
    }

    private static void BrightenFoliage()
    {
        Material branches = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WildlifeSlice/ForestBranches.mat");
        if (branches == null) return;
        Color lighterGreen = new Color(1.22f, 1.38f, 1.08f, 1f);
        if (branches.HasProperty("_BaseColor")) branches.SetColor("_BaseColor", lighterGreen);
        if (branches.HasProperty("_Color")) branches.SetColor("_Color", lighterGreen);
        EditorUtility.SetDirty(branches);
    }

    private static void ConfigureNuthatch(Scene scene)
    {
        WildlifeSlice.ForestBirdFlight bird = FindComponent<WildlifeSlice.ForestBirdFlight>(scene);
        if (bird == null) return;
        Revealable revealable = bird.GetComponent<Revealable>();
        if (revealable == null) revealable = bird.gameObject.AddComponent<Revealable>();
        SerializedObject state = new SerializedObject(revealable);
        SerializedProperty id = state.FindProperty("revealId");
        SerializedProperty testVisible = state.FindProperty("startUnpixelated");
        SerializedProperty animal = state.FindProperty("pixelateAsAnimal");
        SerializedProperty startRevealed = state.FindProperty("startRevealed");
        if (id != null) id.stringValue = "nuthatch_01";
        if (testVisible != null) testVisible.boolValue = true;
        if (animal != null) animal.boolValue = true;
        if (startRevealed != null) startRevealed.boolValue = false;
        state.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject flight = new SerializedObject(bird);
        SerializedProperty clearTest = flight.FindProperty("clearBirdTestMode");
        if (clearTest != null) clearTest.boolValue = true;
        flight.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ReplaceRaccoonDog(Scene scene)
    {
        const string objectName = "Resolution • Raccoon Dog";
        GameObject old = FindGameObject(scene, objectName);
        Vector3 spawn = old != null ? old.transform.position : new Vector3(-7f, 0f, 2f);
        Transform parent = old != null ? old.transform.parent : FindGameObject(scene, "Resolution Wildlife")?.transform;
        if (old != null) UnityEngine.Object.DestroyImmediate(old);

        GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RacoonDogModelPath);
        if (modelPrefab == null) return;
        GameObject root = new GameObject(objectName);
        SceneManager.MoveGameObjectToScene(root, scene);
        if (parent != null) root.transform.SetParent(parent, true);
        root.transform.position = spawn;

        GameObject model = PrefabUtility.InstantiatePrefab(modelPrefab, scene) as GameObject;
        if (model == null) return;
        model.name = "Raccoon Dog • Imported Meshy Model";
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = CombinedBounds(renderers);
        float scale = bounds.size.y > 0.001f ? 1.05f / bounds.size.y : 1f;
        Vector3 localCenter = root.transform.InverseTransformPoint(bounds.center);
        float localBottom = root.transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)).y;
        model.transform.localScale = Vector3.one * scale;
        model.transform.localPosition = new Vector3(-localCenter.x * scale, -localBottom * scale, -localCenter.z * scale);

        Material coat = CreateRaccoonDogMaterial();
        foreach (Renderer renderer in renderers)
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = coat;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
        Animator modelAnimator = model.GetComponent<Animator>();
        if (modelAnimator == null) modelAnimator = model.AddComponent<Animator>();
        modelAnimator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(RacoonDogControllerPath);
        modelAnimator.avatar = AssetDatabase.LoadAssetAtPath<Avatar>(RacoonDogModelPath);
        modelAnimator.applyRootMotion = false;
        modelAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        CharacterController controller = root.AddComponent<CharacterController>();
        controller.height = 1.05f;
        controller.radius = 0.37f;
        controller.center = new Vector3(0f, 0.525f, 0f);
        controller.stepOffset = 0.18f;

        Revealable revealable = root.AddComponent<Revealable>();
        SerializedObject revealState = new SerializedObject(revealable);
        revealState.FindProperty("revealId").stringValue = "raccoon_dog_01";
        revealState.FindProperty("pixelateAsAnimal").boolValue = true;
        revealState.ApplyModifiedPropertiesWithoutUndo();

        RaccoonDogRoamer roamer = root.AddComponent<RaccoonDogRoamer>();
        SerializedObject roamerState = new SerializedObject(roamer);
        roamerState.FindProperty("animator").objectReferenceValue = modelAnimator;
        roamerState.FindProperty("roamCenter").vector2Value = new Vector2(spawn.x, spawn.z);
        roamerState.FindProperty("roamHalfSize").vector2Value = new Vector2(30f, 30f);
        roamerState.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material CreateRaccoonDogMaterial()
    {
        const string path = "Assets/Models/RaccoonDogImported/M_RaccoonDog_URP.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = "M_RaccoonDog_URP" };
            AssetDatabase.CreateAsset(material, path);
        }

        ConfigureTextureImport("Assets/Models/RaccoonDogImported/RaccoonDogNormal.png", TextureImporterType.NormalMap);
        ConfigureLinearTextureImport("Assets/Models/RaccoonDogImported/RaccoonDogMetallic.png");
        ConfigureLinearTextureImport("Assets/Models/RaccoonDogImported/RaccoonDogRoughness.png");
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/RaccoonDogImported/RaccoonDogAlbedo.png");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/RaccoonDogImported/RaccoonDogNormal.png");
        Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/RaccoonDogImported/RaccoonDogMetallic.png");
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedo);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", albedo);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
        if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 0.8f);
        if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", metallic);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.05f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void ConfigureTextureImport(string path, TextureImporterType type)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null || importer.textureType == type) return;
        importer.textureType = type;
        importer.SaveAndReimport();
    }

    private static void ConfigureLinearTextureImport(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null || !importer.sRGBTexture) return;
        importer.sRGBTexture = false;
        importer.SaveAndReimport();
    }

    private static void ConfigureRaccoonModelImporter()
    {
        ModelImporter importer = AssetImporter.GetAtPath(RacoonDogModelPath) as ModelImporter;
        if (importer == null) return;
        bool changed = false;
        if (!importer.importAnimation) { importer.importAnimation = true; changed = true; }
        if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; changed = true; }
        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; changed = true; }
        ModelImporterClipAnimation[] clipSettings = importer.clipAnimations;
        if (clipSettings == null || clipSettings.Length == 0)
        {
            clipSettings = importer.defaultClipAnimations;
            if (clipSettings != null && clipSettings.Length > 0)
            {
                for (int i = 0; i < clipSettings.Length; i++) clipSettings[i].loopTime = true;
                importer.clipAnimations = clipSettings;
                changed = true;
            }
        }
        else
        {
            for (int i = 0; i < clipSettings.Length; i++)
            {
                if (!clipSettings[i].loopTime) { clipSettings[i].loopTime = true; changed = true; }
            }
            if (changed) importer.clipAnimations = clipSettings;
        }
        if (changed) importer.SaveAndReimport();
    }

    private static void EnsureRaccoonDogAnimatorController()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Animations"))
            AssetDatabase.CreateFolder("Assets", "Animations");
        AnimationClip[] clips = Array.ConvertAll(AssetDatabase.LoadAllAssetsAtPath(RacoonDogModelPath), asset => asset as AnimationClip);
        AnimationClip idle = Array.Find(clips, clip => clip != null && clip.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0);
        AnimationClip walk = Array.Find(clips, clip => clip != null && clip.name.Equals("dog_walk", StringComparison.OrdinalIgnoreCase));
        AnimationClip run = Array.Find(clips, clip => clip != null && clip.name.IndexOf("run", StringComparison.OrdinalIgnoreCase) >= 0);
        if (idle == null || walk == null)
        {
            Debug.LogError("Raccoon animation setup needs imported idle and dog_walk clips. Imported clips: " + string.Join(", ", Array.ConvertAll(clips, clip => clip != null ? clip.name : "<null>")));
            return;
        }

        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(RacoonDogControllerPath);
        if (existing != null) AssetDatabase.DeleteAsset(RacoonDogControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(RacoonDogControllerPath);
        controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Fleeing", AnimatorControllerParameterType.Bool);

        BlendTree locomotion = new BlendTree
        {
            name = "Raccoon Locomotion",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "MoveSpeed",
            useAutomaticThresholds = false
        };
        locomotion.AddChild(idle, 0f);
        locomotion.AddChild(walk, 1f);
        locomotion.AddChild(run != null ? run : walk, 2f);
        AssetDatabase.AddObjectToAsset(locomotion, controller);
        AnimatorState state = controller.layers[0].stateMachine.AddState("Idle Walk Run");
        state.motion = locomotion;
        controller.layers[0].stateMachine.defaultState = state;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void AddRocks(Scene scene, Terrain terrain)
    {
        const string rootName = "Nature Starter Kit1 Rocks";
        GameObject old = FindGameObject(scene, rootName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        if (terrain == null) return;

        GameObject root = new GameObject(rootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Vector2[] normalizedPoints =
        {
            new Vector2(0.12f, 0.18f), new Vector2(0.28f, 0.12f), new Vector2(0.82f, 0.16f),
            new Vector2(0.88f, 0.36f), new Vector2(0.18f, 0.48f), new Vector2(0.78f, 0.54f),
            new Vector2(0.13f, 0.78f), new Vector2(0.36f, 0.88f), new Vector2(0.86f, 0.83f)
        };
        for (int i = 0; i < normalizedPoints.Length; i++)
        {
            int variant = i % 4 + 1;
            string modelPath = "Assets/NatureStarterKit/Models/rock0" + variant + ".fbx";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (prefab == null) continue;
            GameObject rock = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (rock == null) continue;
            rock.name = "Rock " + (i + 1).ToString("00") + " • Starter Kit1";
            rock.transform.SetParent(root.transform, true);
            TerrainData data = terrain.terrainData;
            Vector3 origin = terrain.transform.position;
            Vector3 size = data.size;
            float x = origin.x + normalizedPoints[i].x * size.x;
            float z = origin.z + normalizedPoints[i].y * size.z;
            float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y;
            rock.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, i * 37f, 0f));

            Renderer[] renderers = rock.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = CombinedBounds(renderers);
            float horizontalSize = Mathf.Max(bounds.size.x, bounds.size.z);
            float targetSize = 0.75f + (i % 3) * 0.22f;
            float scale = horizontalSize > 0.001f ? targetSize / horizontalSize : 1f;
            rock.transform.localScale = Vector3.one * scale;
            bounds = CombinedBounds(renderers);
            rock.transform.position += new Vector3(x - bounds.center.x, y - bounds.min.y, z - bounds.center.z);

            Material material = CreateRockMaterial(variant);
            foreach (Renderer renderer in renderers)
            {
                Material[] slots = renderer.sharedMaterials;
                for (int j = 0; j < slots.Length; j++) slots[j] = material;
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            foreach (MeshFilter meshFilter in rock.GetComponentsInChildren<MeshFilter>(true))
            {
                if (meshFilter.sharedMesh == null || meshFilter.GetComponent<Collider>() != null) continue;
                MeshCollider collider = meshFilter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = meshFilter.sharedMesh;
            }
        }
    }

    private static Material CreateRockMaterial(int variant)
    {
        string path = "Assets/Materials/WildlifeSlice/StarterKit1_Rock0" + variant + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = "StarterKit1_Rock0" + variant };
            AssetDatabase.CreateAsset(material, path);
        }

        string prefix = "Assets/NatureStarterKit/Textures/rock0" + variant;
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "N.tga");
        Texture2D ao = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "AO.tga");
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.47f + variant * 0.025f, 0.45f + variant * 0.02f, 0.40f + variant * 0.018f, 1f));
        if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(0.47f + variant * 0.025f, 0.45f + variant * 0.02f, 0.40f + variant * 0.018f, 1f));
        if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
        if (material.HasProperty("_OcclusionMap")) material.SetTexture("_OcclusionMap", ao);
        if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 0.7f);
        if (material.HasProperty("_OcclusionStrength")) material.SetFloat("_OcclusionStrength", 0.75f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.12f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Bounds CombinedBounds(Renderer[] renderers)
    {
        if (renderers == null || renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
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

    private static T FindComponentInChildren<T>(GameObject root) where T : Component
    {
        return root != null ? root.GetComponentInChildren<T>(true) : null;
    }

    private static List<T> FindComponents<T>(Scene scene) where T : Component
    {
        List<T> components = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            components.AddRange(root.GetComponentsInChildren<T>(true));
        return components;
    }
}
