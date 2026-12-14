using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class AnimalBurrowForestInstaller
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string DirtLayerPath = "Assets/_TerrainAutoUpgrade/layer_dirt01b3407d0e55802f81.terrainlayer";
    private const string DirtMaterialPath = "Assets/Materials/WildlifeSlice/ForestGround.mat";
    private const string CompletionKey = "WildlifeSlice.AnimalBurrows.20261215.v8";
    private static bool queued;

    static AnimalBurrowForestInstaller()
    {
        QueueInstall();
        EditorApplication.projectChanged += QueueInstall;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode) QueueInstall();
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
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorPrefs.GetInt(CompletionKey, 0) != 0) return;
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            Terrain terrain = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Terrain>(true))
                .OrderByDescending(item => item.terrainData != null ? item.terrainData.size.x * item.terrainData.size.z : 0f).FirstOrDefault();
            if (terrain == null || terrain.terrainData == null) return;
            EnsureDirtTerrain(terrain, scene);
            EnsureBurrows(scene, terrain);
            SetBurrowEligibility(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save burrow entrances to Forest.unity.");
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(CompletionKey, 1);
        }
        catch (Exception exception) { Debug.LogException(exception); }
        finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
    }

    private static void EnsureDirtTerrain(Terrain terrain, Scene scene)
    {
        TerrainData data = terrain.terrainData;
        string dataPath = AssetDatabase.GetAssetPath(data);
        const string copiedPath = "Assets/Scenes/Game/AnimalBurrowTerrain.asset";
        if (!AssetDatabase.LoadAssetAtPath<TerrainData>(copiedPath) && !string.IsNullOrEmpty(dataPath) && !AssetDatabase.CopyAsset(dataPath, copiedPath))
            throw new InvalidOperationException("Could not make an editable copy of the forest TerrainData.");
        if (!string.IsNullOrEmpty(dataPath)) data = AssetDatabase.LoadAssetAtPath<TerrainData>(copiedPath);
        else
        {
            data = UnityEngine.Object.Instantiate(data);
            AssetDatabase.CreateAsset(data, copiedPath);
        }
        terrain.terrainData = data;
        DetailPrototype[] details = data.detailPrototypes;
        foreach (DetailPrototype detail in details)
        {
            detail.minHeight *= .75f;
            detail.maxHeight *= .75f;
        }
        data.detailPrototypes = details;

        TerrainLayer dirt = AssetDatabase.LoadAssetAtPath<TerrainLayer>(DirtLayerPath);
        if (dirt == null) throw new InvalidOperationException("The dirt01 terrain layer was not found: " + DirtLayerPath);
        TerrainLayer[] layers = data.terrainLayers ?? Array.Empty<TerrainLayer>();
        int dirtIndex = Array.IndexOf(layers, dirt);
        if (dirtIndex < 0)
        {
            dirtIndex = layers.Length;
            Array.Resize(ref layers, layers.Length + 1);
            layers[dirtIndex] = dirt;
            data.terrainLayers = layers;
        }

        Vector2[] patches = PatchCenters();
        Vector2 accessibleBurrow = AccessibleBurrowCenter(terrain, scene);
        patches[0] = accessibleBurrow;
        int alphaWidth = data.alphamapWidth, alphaHeight = data.alphamapHeight;
        float[,,] maps = data.GetAlphamaps(0, 0, alphaWidth, alphaHeight);
        for (int y = 0; y < alphaHeight; y++)
        for (int x = 0; x < alphaWidth; x++)
        {
            float u = (float)x / (alphaWidth - 1), v = (float)y / (alphaHeight - 1);
            float dirtWeight = 0f;
            foreach (Vector2 center in patches)
            {
                float distance = Vector2.Distance(new Vector2(u, v), center) / .035f;
                if (distance >= 1f) continue;
                float weight = 1f - distance * distance * (3f - 2f * distance);
                dirtWeight = Mathf.Max(dirtWeight, weight * .82f);
            }
            if (dirtWeight <= 0f) continue;
            for (int layer = 0; layer < layers.Length; layer++) maps[y, x, layer] *= 1f - dirtWeight;
            maps[y, x, dirtIndex] += dirtWeight;
        }
        data.SetAlphamaps(0, 0, maps);
        CarveEntranceDepressions(data, accessibleBurrow);
        EditorUtility.SetDirty(data);
        terrain.Flush();
    }

    private static Vector2[] PatchCenters()
    {
        var centers = new List<Vector2>
        {
            new Vector2(.23f, .28f), new Vector2(.69f, .24f), new Vector2(.27f, .70f),
            new Vector2(.75f, .69f), new Vector2(.55f, .64f), new Vector2(.45f, .19f),
            new Vector2(.84f, .44f), new Vector2(.16f, .53f), new Vector2(.57f, .82f),
            new Vector2(.36f, .84f), new Vector2(.86f, .82f), new Vector2(.12f, .16f),
            new Vector2(.62f, .58f), new Vector2(.39f, .40f), new Vector2(.81f, .17f),
            new Vector2(.31f, .16f), new Vector2(.48f, .31f), new Vector2(.91f, .61f),
            new Vector2(.09f, .73f), new Vector2(.68f, .91f), new Vector2(.48f, .53f),
            new Vector2(.19f, .39f), new Vector2(.73f, .52f), new Vector2(.31f, .59f),
            new Vector2(.91f, .28f), new Vector2(.52f, .12f), new Vector2(.13f, .89f)
        };
        return centers.ToArray();
    }

    private static void CarveEntranceDepressions(TerrainData data, Vector2 accessibleBurrow)
    {
        int resolution = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, resolution, resolution);
        Vector2[] centers = { accessibleBurrow, new Vector2(.69f, .24f), new Vector2(.27f, .70f), new Vector2(.75f, .69f), new Vector2(.55f, .64f) };
        float radius = 2.4f / Mathf.Min(data.size.x, data.size.z);
        for (int z = 0; z < resolution; z++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 point = new Vector2((float)x / (resolution - 1), (float)z / (resolution - 1));
            float depression = 0f;
            foreach (Vector2 center in centers)
            {
                float t = Vector2.Distance(point, center) / radius;
                if (t < 1f) depression = Mathf.Max(depression, (1f - t * t) * .003f);
            }
            heights[z, x] = Mathf.Max(0f, heights[z, x] - depression);
        }
        data.SetHeights(0, 0, heights);
    }

    private static void EnsureBurrows(Scene scene, Terrain terrain)
    {
        Material dirt = AssetDatabase.LoadAssetAtPath<Material>(DirtMaterialPath);
        if (dirt == null) throw new InvalidOperationException("The ForestGround dirt01 material was not found.");
        Vector2[] centers = { AccessibleBurrowCenter(terrain, scene), new Vector2(.69f, .24f), new Vector2(.27f, .70f), new Vector2(.75f, .69f), new Vector2(.55f, .64f) };
        for (int i = 0; i < centers.Length; i++)
        {
            string name = "Animal Burrow Entrance " + (i + 1);
            GameObject existing = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(item => item.gameObject).FirstOrDefault(item => item.name == name);
            GameObject burrow = existing;
            Vector3 position = terrain.transform.TransformPoint(new Vector3(centers[i].x * terrain.terrainData.size.x, 0f, centers[i].y * terrain.terrainData.size.z));
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
            if (burrow == null)
            {
                burrow = new GameObject(name); SceneManager.MoveGameObjectToScene(burrow, scene); burrow.transform.position = position;
                Mesh mesh = CreateEntranceMesh();
                string meshPath = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/Game/AnimalBurrowEntrance_" + (i + 1) + ".asset");
                AssetDatabase.CreateAsset(mesh, meshPath);
                MeshFilter filter = burrow.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
                MeshRenderer renderer = burrow.AddComponent<MeshRenderer>(); renderer.sharedMaterial = dirt;
                MeshCollider surface = burrow.AddComponent<MeshCollider>(); surface.sharedMesh = mesh;
                GameObject exit = new GameObject("Animal Emergence Point"); exit.transform.SetParent(burrow.transform, false); exit.transform.localPosition = new Vector3(0f, .25f, 3.4f);
                AnimalBurrowEntrance entrance = burrow.AddComponent<AnimalBurrowEntrance>(); entrance.Configure(exit.transform, 10f);
                SphereCollider trigger = burrow.AddComponent<SphereCollider>(); trigger.isTrigger = true; trigger.radius = 2.1f; trigger.center = new Vector3(0f, .4f, 0f);
            }
            burrow.transform.position = position;
            Transform exitPoint = burrow.transform.Find("Animal Emergence Point");
            if (exitPoint == null)
            {
                GameObject exit = new GameObject("Animal Emergence Point"); exit.transform.SetParent(burrow.transform, false);
                exitPoint = exit.transform;
            }
            exitPoint.localPosition = new Vector3(0f, .25f, 3.4f);
            AnimalBurrowEntrance entranceComponent = burrow.GetComponent<AnimalBurrowEntrance>();
            if (entranceComponent == null) entranceComponent = burrow.AddComponent<AnimalBurrowEntrance>();
            entranceComponent.Configure(exitPoint, 10f);
            EnsureBlueFlag(burrow.transform);
        }
    }

    private static Vector2 AccessibleBurrowCenter(Terrain terrain, Scene scene)
    {
        Revealable raccoon = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Revealable>(true))
            .FirstOrDefault(animal => animal.RevealId == "raccoon_dog_01");
        if (raccoon == null) return new Vector2(.23f, .28f);
        Vector3 local = terrain.transform.InverseTransformPoint(raccoon.transform.position + new Vector3(2f, 0f, 2f));
        return new Vector2(
            Mathf.Clamp(local.x / terrain.terrainData.size.x, .03f, .97f),
            Mathf.Clamp(local.z / terrain.terrainData.size.z, .03f, .97f));
    }

    private static void EnsureBlueFlag(Transform burrow)
    {
        const string materialPath = "Assets/Materials/WildlifeSlice/BurrowFlagBlue.mat";
        Material blue = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (blue == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader was not found for the burrow flags.");
            blue = new Material(shader) { name = "BurrowFlagBlue" };
            blue.SetColor("_BaseColor", new Color(.035f, .32f, .96f, 1f));
            AssetDatabase.CreateAsset(blue, materialPath);
        }

        Transform existing = burrow.Find("Blue Burrow Marker");
        GameObject marker = existing != null ? existing.gameObject : new GameObject("Blue Burrow Marker");
        marker.transform.SetParent(burrow, false);
        marker.transform.localScale = Vector3.one * 1.5f;
        Transform oldPole = marker.transform.Find("Flag Pole"), oldFlag = marker.transform.Find("Blue Flag");
        GameObject pole = oldPole != null ? oldPole.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "Flag Pole"; pole.transform.SetParent(marker.transform, false);
        pole.transform.localPosition = new Vector3(0f, 1.25f, 0f); pole.transform.localScale = new Vector3(.055f, 1.25f, .055f);
        MeshRenderer poleRenderer = pole.GetComponent<MeshRenderer>(); if (poleRenderer != null) poleRenderer.sharedMaterial = blue;
        Collider poleCollider = pole.GetComponent<Collider>(); if (poleCollider != null) GameObject.DestroyImmediate(poleCollider);
        GameObject flag = oldFlag != null ? oldFlag.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
        flag.name = "Blue Flag"; flag.transform.SetParent(marker.transform, false);
        flag.transform.localPosition = new Vector3(.33f, 2.18f, 0f); flag.transform.localScale = new Vector3(.66f, .38f, .05f);
        MeshRenderer flagRenderer = flag.GetComponent<MeshRenderer>(); if (flagRenderer != null) flagRenderer.sharedMaterial = blue;
        Collider flagCollider = flag.GetComponent<Collider>(); if (flagCollider != null) GameObject.DestroyImmediate(flagCollider);
    }

    private static Mesh CreateEntranceMesh()
    {
        const int segments = 32;
        const float outerRadius = 1.35f, innerRadius = .52f, depth = .62f;
        var vertices = new Vector3[segments * 4 + segments];
        var triangles = new int[segments * 6];
        int t = 0;
        for (int i = 0; i < segments; i++)
        {
            float angle = (float)i / segments * Mathf.PI * 2f;
            float next = (float)(i + 1) / segments * Mathf.PI * 2f;
            vertices[i * 4] = new Vector3(Mathf.Cos(angle) * outerRadius, .15f, Mathf.Sin(angle) * outerRadius);
            vertices[i * 4 + 1] = new Vector3(Mathf.Cos(next) * outerRadius, .15f, Mathf.Sin(next) * outerRadius);
            vertices[i * 4 + 2] = new Vector3(Mathf.Cos(angle) * innerRadius, -.12f, Mathf.Sin(angle) * innerRadius);
            vertices[i * 4 + 3] = new Vector3(Mathf.Cos(next) * innerRadius, -.12f, Mathf.Sin(next) * innerRadius);
            triangles[t++] = i * 4; triangles[t++] = i * 4 + 2; triangles[t++] = i * 4 + 1;
            triangles[t++] = i * 4 + 1; triangles[t++] = i * 4 + 2; triangles[t++] = i * 4 + 3;
        }
        int floorStart = segments * 4;
        for (int i = 0; i < segments; i++)
        {
            float angle = (float)i / segments * Mathf.PI * 2f;
            vertices[floorStart + i] = new Vector3(Mathf.Cos(angle) * innerRadius, -depth, Mathf.Sin(angle) * innerRadius);
        }
        int[] expanded = new int[triangles.Length + segments * 6];
        Array.Copy(triangles, expanded, triangles.Length); t = triangles.Length;
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            int upperA = i * 4 + 2, upperB = i * 4 + 3;
            expanded[t++] = upperA; expanded[t++] = floorStart + i; expanded[t++] = upperB;
            expanded[t++] = upperB; expanded[t++] = floorStart + i; expanded[t++] = floorStart + next;
        }
        Mesh mesh = new Mesh { name = "Dirt Burrow Rim and Interior" }; mesh.vertices = vertices; mesh.triangles = expanded; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }

    private static void SetBurrowEligibility(Scene scene)
    {
        foreach (Revealable animal in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Revealable>(true)))
        {
            bool allowed = animal.RevealId == "badger_01";
            if (animal.CanUseBurrows == allowed) continue;
            SerializedObject serialized = new SerializedObject(animal);
            SerializedProperty canBurrow = serialized.FindProperty("canUseBurrows");
            if (canBurrow == null) continue;
            canBurrow.boolValue = allowed;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animal);
        }
    }
}
