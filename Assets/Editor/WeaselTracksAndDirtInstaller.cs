using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class WeaselTracksAndDirtInstaller
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string CompletionKey = "WildlifeSlice.BadgerTracksAndMarker.20261215.v8";
    private const string ModelFolder = "Assets/Resolution/Models/Weasel";
    private const string BadgerModelFolder = "Assets/Resolution/Models/Badger";
    private const string PrefabFolder = "Assets/Resolution/Prefabs";
    private const string TrackMeshPath = ModelFolder + "/WeaselFootprints.asset";
    private const string TrackMaterialPath = ModelFolder + "/M_WeaselFootprint.mat";
    private const string TrackTexturePath = ModelFolder + "/WeaselFootprintsTrail.png";
    private const string FlagMaterialPath = ModelFolder + "/M_WeaselFlagGreen.mat";
    private const string BadgerFlagMaterialPath = BadgerModelFolder + "/M_BadgerFlagYellow.mat";
    private const string BadgerTrailTexturePath = BadgerModelFolder + "/BadgerFootprintsTrail.png";
    private const string BadgerTrackMeshPath = BadgerModelFolder + "/BadgerFootprints.asset";
    private const string BadgerTrackMaterialPath = BadgerModelFolder + "/M_BadgerFootprint.mat";
    private const string BadgerTrackPrefabPath = PrefabFolder + "/BadgerFootprints.prefab";
    private const string DirtLayerPath = "Assets/Materials/WildlifeSlice/NatureStarterKit2_Dirt.terrainlayer";
    private const string DirtAltLayerPath = "Assets/Materials/WildlifeSlice/NatureStarterKit2_DirtAlt.terrainlayer";
    private const string PrefabPath = PrefabFolder + "/WeaselFootprints.prefab";
    private static bool queued;

    static WeaselTracksAndDirtInstaller()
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
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.delayCall += Install;
            queued = true;
            return;
        }
        if (EditorPrefs.GetInt(CompletionKey, 0) != 0) return;

        Scene forest = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !forest.IsValid() || !forest.isLoaded;
        if (openedAdditively)
        {
            try { forest = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
            catch (Exception exception)
            {
                Debug.LogError("Weasel footprints could not open the Forest scene: " + exception.Message);
                return;
            }
        }

        try
        {
            Transform raccoonTracks = FindAllTransforms(forest).FirstOrDefault(item => item.name == "Tracks • Raccoon Dog");
            Transform badgerTracks = FindAllTransforms(forest).FirstOrDefault(item => item.name == "Tracks • Badger");
            Transform expansion = FindAllTransforms(forest).FirstOrDefault(item => item.name == "Fantasy Forest Expansion");
            Terrain mainGround = FindAllTransforms(forest).Select(item => item.GetComponent<Terrain>())
                .FirstOrDefault(item => item != null && item.name == "Nature Starter Kit2 Main Ground");
            if (raccoonTracks == null || badgerTracks == null || expansion == null || mainGround == null)
            {
                Debug.LogWarning("Badger footprints are waiting for the badger track anchor and main terrain to be present.");
                return;
            }

            EnsureFolders();
            RemoveOldMeshPatches(forest);
            PaintTerrainDirt(mainGround.terrainData, mainGround.transform, raccoonTracks.position);
            RemoveSceneObject(forest, "Weasel Track Evidence");
            RemoveSceneObject(forest, "Badger Track Evidence");
            Transform badgerMarker = EnsureBadgerTestMarker(forest, expansion, badgerTracks);
            PaintBadgerDirt(mainGround.terrainData, mainGround.transform, badgerMarker.position);
            ClearTerrainGrassAround(mainGround.terrainData, mainGround.transform, badgerMarker.position, 3.2f, 3.8f);
            Texture2D badgerTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BadgerTrailTexturePath);
            Mesh badgerMesh = EnsureBadgerTrackMesh();
            Material badgerMaterial = EnsureBadgerTrackMaterial(badgerTexture);
            if (badgerTexture == null || badgerMesh == null || badgerMaterial == null)
                throw new InvalidOperationException("The approved badger footprint image or its render assets could not be loaded.");
            EnsureBadgerTrackVisual(badgerTracks, badgerMesh, badgerMaterial);
            WildlifeEvidence evidence = badgerTracks.GetComponent<WildlifeEvidence>();
            if (evidence != null)
            {
                SerializedObject clue = new SerializedObject(evidence);
                SerializedProperty fieldClue = clue.FindProperty("fieldClue");
                if (fieldClue != null) fieldClue.stringValue = "오소리 발자국: 넓은 발바닥과 다섯 발가락 자국이 이어집니다.";
                clue.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(evidence);
            }
            AssetDatabase.DeleteAsset(ModelFolder + "/ForestDirtPatch.asset");

            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(forest)) throw new InvalidOperationException("Unity could not save the Forest scene.");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = badgerTexture;
            EditorGUIUtility.PingObject(badgerTexture);
            EditorPrefs.SetInt(CompletionKey, 1);
            Debug.Log("Placed the badger footprint PNG on the existing badger evidence, added a large yellow test flag, and cleared grass from its Nature Starter Kit 2 dirt patch.");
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

    private static System.Collections.Generic.IEnumerable<Transform> FindAllTransforms(Scene scene)
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true));
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(ModelFolder)) AssetDatabase.CreateFolder("Assets/Resolution/Models", "Weasel");
        if (!AssetDatabase.IsValidFolder(BadgerModelFolder)) AssetDatabase.CreateFolder("Assets/Resolution/Models", "Badger");
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Resolution", "Prefabs");
    }

    private static Mesh EnsureTrackMesh()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(TrackMeshPath);
        bool create = mesh == null;
        if (create) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "Weasel Narrow Five-Toe Bounding Trail Decal";
        mesh.vertices = new[]
        {
            new Vector3(-0.58f, 0.02f, -0.14f), new Vector3(0.58f, 0.02f, -0.14f),
            new Vector3(0.58f, 0.02f, 2.14f), new Vector3(-0.58f, 0.02f, 2.14f)
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, TrackMeshPath);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void AddEllipse(System.Collections.Generic.List<Vector3> vertices,
        System.Collections.Generic.List<Vector2> uvs, System.Collections.Generic.List<int> triangles,
        Vector3 center, float radiusX, float radiusZ, float angle)
    {
        const int segments = 12;
        int centerIndex = vertices.Count;
        vertices.Add(center + Vector3.up * 0.018f);
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < segments; i++)
        {
            float a = (i / (float)segments) * Mathf.PI * 2f;
            float x = Mathf.Cos(a) * radiusX;
            float z = Mathf.Sin(a) * radiusZ;
            float rx = x * Mathf.Cos(angle) - z * Mathf.Sin(angle);
            float rz = x * Mathf.Sin(angle) + z * Mathf.Cos(angle);
            vertices.Add(center + new Vector3(rx, 0.018f, rz));
            uvs.Add(new Vector2(0.5f + x / (radiusX * 2f), 0.5f + z / (radiusZ * 2f)));
        }
        for (int i = 0; i < segments; i++)
        {
            int current = centerIndex + 1 + i;
            int next = centerIndex + 1 + (i + 1) % segments;
            triangles.Add(centerIndex); triangles.Add(next); triangles.Add(current);
        }
    }

    private static void RemoveOldMeshPatches(Scene forest)
    {
        foreach (Transform item in FindAllTransforms(forest).Where(item => item.name.StartsWith("Forest Dirt Patch", StringComparison.Ordinal)).ToArray())
        {
            if (item != null && item.gameObject.scene == forest)
                UnityEngine.Object.DestroyImmediate(item.gameObject);
        }
    }

    private static void PaintTerrainDirt(TerrainData data, Transform terrainTransform, Vector3 worldCenter)
    {
        if (data == null) return;
        TerrainLayer[] dirtLayers =
        {
            EnsureDirtLayer(DirtLayerPath, "Nature Starter Kit 2 • Brown Ground 02", "ground02.tga"),
            EnsureDirtLayer(DirtAltLayerPath, "Nature Starter Kit 2 • Brown Ground 03", "ground03.tga")
        };
        if (dirtLayers.Any(layer => layer == null)) return;

        TerrainLayer[] currentLayers = data.terrainLayers ?? Array.Empty<TerrainLayer>();
        var dirtIndices = new int[dirtLayers.Length];
        for (int i = 0; i < dirtLayers.Length; i++)
        {
            int index = Array.IndexOf(currentLayers, dirtLayers[i]);
            if (index < 0)
            {
                TerrainLayer[] expanded = new TerrainLayer[currentLayers.Length + 1];
                Array.Copy(currentLayers, expanded, currentLayers.Length);
                expanded[currentLayers.Length] = dirtLayers[i];
                currentLayers = expanded;
                data.terrainLayers = currentLayers;
                index = currentLayers.Length - 1;
            }
            dirtIndices[i] = index;
        }

        int resolution = data.alphamapResolution;
        float[,,] alpha = data.GetAlphamaps(0, 0, resolution, resolution);
        int layers = alpha.GetLength(2);
        Vector3 center = terrainTransform.InverseTransformPoint(worldCenter);
        Vector2[] offsets =
        {
            new Vector2(-25f, -17f), new Vector2(-18f, -8f), new Vector2(-27f, 5f),
            new Vector2(-19f, 17f), new Vector2(-9f, -21f), new Vector2(-8f, -10f),
            new Vector2(-7f, 9f), new Vector2(-9f, 22f), new Vector2(4f, -24f),
            new Vector2(5f, -12f), new Vector2(6f, 1f), new Vector2(5f, 15f),
            new Vector2(17f, -19f), new Vector2(18f, -5f), new Vector2(19f, 9f),
            new Vector2(26f, 20f), new Vector2(-30f, -2f), new Vector2(29f, 0f)
        };
        float[] radii = { 4.2f, 3.0f, 3.7f, 4.5f, 3.3f, 4.1f, 3.1f, 3.8f, 4.7f,
            3.4f, 4.0f, 3.2f, 4.4f, 3.5f, 4.6f, 3.6f, 3.2f, 4.0f };
        float pixelsPerMeterX = resolution / data.size.x;
        float pixelsPerMeterZ = resolution / data.size.z;
        for (int patch = 0; patch < offsets.Length; patch++)
        {
            int dirtIndex = dirtIndices[patch % dirtIndices.Length];
            float radius = radii[patch];
            float centerX = (center.x + offsets[patch].x) * pixelsPerMeterX;
            float centerZ = (center.z + offsets[patch].y) * pixelsPerMeterZ;
            int rangeX = Mathf.CeilToInt(radius * pixelsPerMeterX * 1.2f);
            int rangeZ = Mathf.CeilToInt(radius * pixelsPerMeterZ * 1.2f);
            for (int z = Mathf.Max(0, Mathf.FloorToInt(centerZ) - rangeZ); z <= Mathf.Min(resolution - 1, Mathf.CeilToInt(centerZ) + rangeZ); z++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(centerX) - rangeX); x <= Mathf.Min(resolution - 1, Mathf.CeilToInt(centerX) + rangeX); x++)
            {
                float wx = (x / pixelsPerMeterX - (center.x + offsets[patch].x)) / radius;
                float wz = (z / pixelsPerMeterZ - (center.z + offsets[patch].y)) / (radius * (0.72f + patch % 3 * 0.09f));
                float ripple = 1f + 0.065f * Mathf.Sin(Mathf.Atan2(wz, wx) * 4f + patch * 0.71f)
                                     + 0.035f * Mathf.Cos(Mathf.Atan2(wz, wx) * 7f + patch * 0.37f);
                float distance = Mathf.Sqrt(wx * wx + wz * wz) / ripple;
                float t = Mathf.Clamp01((1.08f - distance) / 0.28f);
                float dirt = t * t * (3f - 2f * t);
                if (dirt <= alpha[z, x, dirtIndex]) continue;

                float previousDirt = alpha[z, x, dirtIndex];
                float blend = Mathf.Max(dirt, previousDirt);
                float otherTotal = 0f;
                for (int layer = 0; layer < layers; layer++)
                    if (layer != dirtIndex) otherTotal += alpha[z, x, layer];
                if (otherTotal < 0.0001f)
                {
                    int baseLayer = dirtIndex == 0 ? (layers > 1 ? 1 : -1) : 0;
                    for (int layer = 0; layer < layers; layer++) alpha[z, x, layer] = 0f;
                    if (baseLayer >= 0) alpha[z, x, baseLayer] = 1f - blend;
                }
                else
                {
                    float remaining = 1f - blend;
                    for (int layer = 0; layer < layers; layer++)
                        if (layer != dirtIndex) alpha[z, x, layer] = alpha[z, x, layer] / otherTotal * remaining;
                }
                alpha[z, x, dirtIndex] = blend;
            }
        }
        data.SetAlphamaps(0, 0, alpha);
        EditorUtility.SetDirty(data);
    }

    private static Transform EnsureBadgerTestMarker(Scene forest, Transform expansion, Transform weaselTracks)
    {
        const string markerName = "Badger Footprints Test Marker";
        Transform marker = FindAllTransforms(forest).FirstOrDefault(item => item.name == markerName);
        if (marker == null)
        {
            GameObject root = new GameObject(markerName);
            SceneManager.MoveGameObjectToScene(root, forest);
            root.transform.SetParent(expansion, true);
            marker = root.transform;
        }

        marker.position = weaselTracks.position;
        SetTerrainHeight(forest, marker);
        Material purple = EnsureBadgerFlagMaterial();
        if (purple != null) AddYellowFlag(marker, purple);
        return marker;
    }

    private static void RemoveSceneObject(Scene forest, string objectName)
    {
        foreach (Transform item in FindAllTransforms(forest).Where(item => item.name == objectName).ToArray())
            if (item != null && item.gameObject.scene == forest)
                UnityEngine.Object.DestroyImmediate(item.gameObject);
    }

    private static Material EnsureBadgerFlagMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(BadgerFlagMaterialPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;
        if (material == null)
        {
            material = new Material(shader) { name = "M_BadgerFlagYellow" };
            AssetDatabase.CreateAsset(material, BadgerFlagMaterialPath);
        }
        else if (material.shader != shader) material.shader = shader;
        material.color = new Color32(255, 226, 0, 255);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", material.color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void AddYellowFlag(Transform parent, Material material)
    {
        Transform oldPurple = parent.Find("Purple Badger Test Flag");
        if (oldPurple != null) UnityEngine.Object.DestroyImmediate(oldPurple.gameObject);
        Transform oldYellow = parent.Find("Large Yellow Badger Test Flag");
        if (oldYellow != null) UnityEngine.Object.DestroyImmediate(oldYellow.gameObject);
        GameObject root = new GameObject("Large Yellow Badger Test Flag");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(2.1f, 0f, 0f);
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "Yellow Flag Pole";
        pole.transform.SetParent(root.transform, false);
        pole.transform.localPosition = new Vector3(0f, 2f, 0f);
        pole.transform.localScale = new Vector3(.075f, 2f, .075f);
        pole.GetComponent<MeshRenderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
        GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.name = "Large Yellow Flag Cloth";
        cloth.transform.SetParent(root.transform, false);
        cloth.transform.localPosition = new Vector3(.9f, 3.65f, 0f);
        cloth.transform.localScale = new Vector3(1.8f, 1.2f, .08f);
        cloth.GetComponent<MeshRenderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(cloth.GetComponent<Collider>());
    }

    private static void EnsureBadgerTrackVisual(Transform badgerTracks, Mesh mesh, Material material)
    {
        const string visualName = "Badger Footprints Visible Trail";
        Transform visual = badgerTracks.Find(visualName);
        if (visual == null)
        {
            GameObject visualObject = new GameObject(visualName, typeof(MeshFilter), typeof(MeshRenderer));
            visualObject.transform.SetParent(badgerTracks, false);
            visual = visualObject.transform;
        }

        visual.localPosition = new Vector3(0f, .035f, 0f);
        visual.localRotation = Quaternion.Euler(0f, 26f, 0f);
        visual.localScale = Vector3.one;
        MeshFilter filter = visual.GetComponent<MeshFilter>();
        if (filter == null) filter = visual.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
        if (renderer == null) renderer = visual.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        EditorUtility.SetDirty(visual.gameObject);
    }

    private static Mesh EnsureBadgerTrackMesh()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BadgerTrackMeshPath);
        bool create = mesh == null;
        if (create) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "Badger Five-Toe Print Trail";
        mesh.vertices = new[]
        {
            new Vector3(-1.55f, .025f, -2.7f), new Vector3(1.55f, .025f, -2.7f),
            new Vector3(1.55f, .025f, 2.7f), new Vector3(-1.55f, .025f, 2.7f)
        };
        mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, BadgerTrackMeshPath);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Material EnsureBadgerTrackMaterial(Texture2D texture)
    {
        if (texture == null) return null;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(BadgerTrackMaterialPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        if (material == null)
        {
            material = new Material(shader) { name = "M_BadgerFootprint" };
            AssetDatabase.CreateAsset(material, BadgerTrackMaterialPath);
        }
        else if (material.shader != shader) material.shader = shader;
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject EnsureBadgerTrackPrefab(Mesh mesh, Material material)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BadgerTrackPrefabPath);
        if (prefab == null)
        {
            GameObject root = new GameObject("Badger Footprint Evidence", typeof(MeshFilter), typeof(MeshRenderer), typeof(WildlifeEvidence));
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterial = material;
            SerializedObject evidence = new SerializedObject(root.GetComponent<WildlifeEvidence>());
            evidence.FindProperty("speciesId").stringValue = "badger_01";
            evidence.FindProperty("evidenceType").enumValueIndex = (int)WildlifeEvidenceType.Tracks;
            evidence.FindProperty("fieldClue").stringValue = "오소리 발자국: 넓은 발바닥과 다섯 발가락 흔적이 이어집니다.";
            evidence.ApplyModifiedPropertiesWithoutUndo();
            root.GetComponent<SphereCollider>().radius = 2.8f;
            Rigidbody body = root.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll;
            prefab = PrefabUtility.SaveAsPrefabAsset(root, BadgerTrackPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(BadgerTrackPrefabPath);
        try
        {
            MeshFilter filter = contents.GetComponent<MeshFilter>();
            MeshRenderer renderer = contents.GetComponent<MeshRenderer>();
            if (filter != null) filter.sharedMesh = mesh;
            if (renderer != null) renderer.sharedMaterial = material;
            SerializedObject evidence = new SerializedObject(contents.GetComponent<WildlifeEvidence>());
            evidence.FindProperty("speciesId").stringValue = "badger_01";
            evidence.FindProperty("evidenceType").enumValueIndex = (int)WildlifeEvidenceType.Tracks;
            evidence.FindProperty("fieldClue").stringValue = "오소리 발자국: 넓은 발바닥과 다섯 발가락 흔적이 이어집니다.";
            evidence.ApplyModifiedPropertiesWithoutUndo();
            SphereCollider trigger = contents.GetComponent<SphereCollider>();
            if (trigger != null) { trigger.isTrigger = true; trigger.radius = 2.8f; }
            Rigidbody body = contents.GetComponent<Rigidbody>();
            if (body != null) { body.isKinematic = true; body.useGravity = false; body.constraints = RigidbodyConstraints.FreezeAll; }
            prefab = PrefabUtility.SaveAsPrefabAsset(contents, BadgerTrackPrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return prefab;
    }

    private static void EnsureBadgerTrackInstance(Scene forest, Transform expansion, Transform marker, GameObject prefab)
    {
        Transform tracks = FindAllTransforms(forest).FirstOrDefault(item => item.name == "Badger Track Evidence");
        if (tracks == null)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, forest) as GameObject;
            if (instance == null) return;
            instance.name = "Badger Track Evidence";
            instance.transform.SetParent(expansion, true);
            tracks = instance.transform;
        }
        tracks.position = marker.position + Vector3.up * .015f;
        tracks.rotation = Quaternion.Euler(0f, 26f, 0f);
    }

    private static void PaintBadgerDirt(TerrainData data, Transform terrainTransform, Vector3 worldCenter)
    {
        if (data == null) return;
        TerrainLayer dirt = EnsureDirtLayer(DirtLayerPath, "Nature Starter Kit 2 • Brown Ground 02", "ground02.tga");
        TerrainLayer alternate = EnsureDirtLayer(DirtAltLayerPath, "Nature Starter Kit 2 • Brown Ground 03", "ground03.tga");
        if (dirt == null || alternate == null) return;
        TerrainLayer[] layers = data.terrainLayers ?? Array.Empty<TerrainLayer>();
        int dirtIndex = Array.IndexOf(layers, dirt);
        if (dirtIndex < 0)
        {
            Array.Resize(ref layers, layers.Length + 1);
            layers[layers.Length - 1] = dirt;
            data.terrainLayers = layers;
            dirtIndex = layers.Length - 1;
        }
        int altIndex = Array.IndexOf(layers, alternate);
        if (altIndex < 0)
        {
            Array.Resize(ref layers, layers.Length + 1);
            layers[layers.Length - 1] = alternate;
            data.terrainLayers = layers;
        }
        int resolution = data.alphamapResolution;
        float[,,] maps = data.GetAlphamaps(0, 0, resolution, resolution);
        Vector3 center = terrainTransform.InverseTransformPoint(worldCenter);
        float px = resolution / data.size.x, pz = resolution / data.size.z;
        const float radiusX = 4.2f, radiusZ = 4.8f;
        int minX = Mathf.Clamp(Mathf.FloorToInt((center.x - radiusX) * px), 0, resolution - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt((center.x + radiusX) * px), 0, resolution - 1);
        int minZ = Mathf.Clamp(Mathf.FloorToInt((center.z - radiusZ) * pz), 0, resolution - 1);
        int maxZ = Mathf.Clamp(Mathf.CeilToInt((center.z + radiusZ) * pz), 0, resolution - 1);
        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            float nx = (x / px - center.x) / radiusX, nz = (z / pz - center.z) / radiusZ;
            float distance = Mathf.Sqrt(nx * nx + nz * nz);
            if (distance >= 1f) continue;
            float weight = 1f - Mathf.SmoothStep(.76f, 1f, distance);
            int selectedDirt = (x + z) % 7 == 0 ? altIndex : dirtIndex;
            float remaining = 1f - weight;
            float otherTotal = 0f;
            for (int layer = 0; layer < maps.GetLength(2); layer++)
                if (layer != dirtIndex && layer != altIndex) otherTotal += maps[z, x, layer];
            for (int layer = 0; layer < maps.GetLength(2); layer++)
            {
                if (layer == dirtIndex || layer == altIndex) maps[z, x, layer] = layer == selectedDirt ? weight : 0f;
                else maps[z, x, layer] = otherTotal > .0001f ? maps[z, x, layer] / otherTotal * remaining : 0f;
            }
        }
        data.SetAlphamaps(0, 0, maps);
        EditorUtility.SetDirty(data);
    }

    private static void ClearTerrainGrassAround(TerrainData data, Transform terrainTransform, Vector3 worldCenter,
        float radiusX, float radiusZ)
    {
        if (data == null || data.detailPrototypes == null || data.detailResolution <= 0) return;
        int resolution = data.detailResolution;
        Vector3 center = terrainTransform.InverseTransformPoint(worldCenter);
        float px = resolution / data.size.x, pz = resolution / data.size.z;
        int minX = Mathf.Clamp(Mathf.FloorToInt((center.x - radiusX) * px), 0, resolution - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt((center.x + radiusX) * px), 0, resolution - 1);
        int minZ = Mathf.Clamp(Mathf.FloorToInt((center.z - radiusZ) * pz), 0, resolution - 1);
        int maxZ = Mathf.Clamp(Mathf.CeilToInt((center.z + radiusZ) * pz), 0, resolution - 1);
        int width = maxX - minX + 1, height = maxZ - minZ + 1;
        if (width <= 0 || height <= 0) return;
        for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
        {
            int[,] details = data.GetDetailLayer(minX, minZ, width, height, layer);
            for (int z = 0; z < height; z++)
            for (int x = 0; x < width; x++)
            {
                float localX = (minX + x + .5f) / px - center.x;
                float localZ = (minZ + z + .5f) / pz - center.z;
                if (localX * localX / (radiusX * radiusX) + localZ * localZ / (radiusZ * radiusZ) <= 1f)
                    details[z, x] = 0;
            }
            data.SetDetailLayer(minX, minZ, layer, details);
        }
        EditorUtility.SetDirty(data);
    }

    private static TerrainLayer EnsureDirtLayer(string layerPath, string layerName, string textureFileName)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/NatureStarterKit2/Textures/" + textureFileName);
        if (texture == null) return null;

        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
        if (layer == null)
        {
            layer = new TerrainLayer { name = layerName };
            AssetDatabase.CreateAsset(layer, layerPath);
        }
        layer.diffuseTexture = texture;
        layer.tileSize = new Vector2(7f, 7f);
        EditorUtility.SetDirty(layer);
        return layer;
    }

    private static void ClearTerrainGrassAtFootprints(TerrainData data, Transform terrainTransform, Transform tracks)
    {
        if (data == null || terrainTransform == null || tracks == null || data.detailPrototypes == null) return;
        int resolution = data.detailResolution;
        if (resolution <= 0) return;

        Vector3 center = terrainTransform.InverseTransformPoint(tracks.position);
        float pixelsPerMeterX = resolution / data.size.x;
        float pixelsPerMeterZ = resolution / data.size.z;
        const float radiusX = 0.72f;
        const float radiusZ = 1.55f;
        const float centerZ = 0.84f;
        int minX = Mathf.Clamp(Mathf.FloorToInt((center.x - radiusX) * pixelsPerMeterX), 0, resolution - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt((center.x + radiusX) * pixelsPerMeterX), 0, resolution - 1);
        int minZ = Mathf.Clamp(Mathf.FloorToInt((center.z + centerZ - radiusZ) * pixelsPerMeterZ), 0, resolution - 1);
        int maxZ = Mathf.Clamp(Mathf.CeilToInt((center.z + centerZ + radiusZ) * pixelsPerMeterZ), 0, resolution - 1);
        int width = maxX - minX + 1;
        int height = maxZ - minZ + 1;
        if (width <= 0 || height <= 0) return;

        for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
        {
            int[,] details = data.GetDetailLayer(minX, minZ, width, height, layer);
            bool changed = false;
            for (int z = 0; z < height; z++)
            for (int x = 0; x < width; x++)
            {
                float localX = (minX + x + 0.5f) / pixelsPerMeterX - center.x;
                float localZ = (minZ + z + 0.5f) / pixelsPerMeterZ - center.z - centerZ;
                float ellipse = localX * localX / (radiusX * radiusX) + localZ * localZ / (radiusZ * radiusZ);
                Vector3 terrainLocal = new Vector3((minX + x + 0.5f) / pixelsPerMeterX, 0f,
                    (minZ + z + 0.5f) / pixelsPerMeterZ);
                Vector3 trackLocal = tracks.InverseTransformPoint(terrainTransform.TransformPoint(terrainLocal));
                if (ellipse <= 1f && trackLocal.z >= -0.22f && trackLocal.z <= 1.95f && details[z, x] != 0)
                {
                    details[z, x] = 0;
                    changed = true;
                }
            }
            if (changed) data.SetDetailLayer(minX, minZ, layer, details);
        }
        EditorUtility.SetDirty(data);
    }

    private static Material EnsureTrackMaterial(Texture2D texture)
    {
        if (texture == null) return null;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(TrackMaterialPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        if (material == null)
        {
            material = new Material(shader) { name = "M_WeaselFootprint" };
            AssetDatabase.CreateAsset(material, TrackMaterialPath);
        }
        else if (shader != null && material.shader != shader) material.shader = shader;

        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material EnsureFlagMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(FlagMaterialPath);
        if (material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) return null;
        material = new Material(shader) { name = "M_WeaselFlagGreen", color = new Color32(40, 210, 92, 255) };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.color);
        AssetDatabase.CreateAsset(material, FlagMaterialPath);
        return material;
    }

    private static GameObject EnsureTrackPrefab(Mesh mesh, Material pawMaterial, Material flagMaterial)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            GameObject root = new GameObject("Weasel Track Evidence", typeof(MeshFilter), typeof(MeshRenderer), typeof(WildlifeEvidence));
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterial = pawMaterial;
            SerializedObject evidence = new SerializedObject(root.GetComponent<WildlifeEvidence>());
            evidence.FindProperty("speciesId").stringValue = "weasel_01";
            evidence.FindProperty("evidenceType").enumValueIndex = (int)WildlifeEvidenceType.Tracks;
            evidence.FindProperty("fieldClue").stringValue = "족제비 발자국: 네 발가락 자국이 이어집니다.";
            evidence.ApplyModifiedPropertiesWithoutUndo();
            SphereCollider trigger = root.GetComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.8f;
            Rigidbody body = root.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll;
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            MeshFilter filter = contents.GetComponent<MeshFilter>();
            MeshRenderer renderer = contents.GetComponent<MeshRenderer>();
            if (filter != null) filter.sharedMesh = mesh;
            if (renderer != null) renderer.sharedMaterial = pawMaterial;
            Transform oldFlag = contents.transform.Find("Green Footprint Flag");
            if (oldFlag != null) UnityEngine.Object.DestroyImmediate(oldFlag.gameObject);
            AddGreenFlag(contents.transform, flagMaterial);
            prefab = PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return prefab;
    }

    private static void AddGreenFlag(Transform parent, Material material)
    {
        GameObject flagRoot = new GameObject("Green Footprint Flag");
        flagRoot.transform.SetParent(parent, false);
        flagRoot.transform.localPosition = new Vector3(0.36f, 0f, 0.72f);

        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "Green Flag Pole";
        pole.transform.SetParent(flagRoot.transform, false);
        pole.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        pole.transform.localScale = new Vector3(0.018f, 0.48f, 0.018f);
        pole.GetComponent<MeshRenderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());

        GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.name = "Green Flag Cloth";
        cloth.transform.SetParent(flagRoot.transform, false);
        cloth.transform.localPosition = new Vector3(0.13f, 0.82f, 0f);
        cloth.transform.localScale = new Vector3(0.25f, 0.17f, 0.018f);
        cloth.GetComponent<MeshRenderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(cloth.GetComponent<Collider>());
    }

    private static void SetTerrainHeight(Scene scene, Transform target)
    {
        foreach (Terrain terrain in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Terrain>(true)))
        {
            if (terrain == null || terrain.terrainData == null || !terrain.enabled) continue;
            Vector3 local = terrain.transform.InverseTransformPoint(target.position);
            if (local.x < 0f || local.z < 0f || local.x > terrain.terrainData.size.x || local.z > terrain.terrainData.size.z) continue;
            target.position = new Vector3(target.position.x,
                terrain.transform.position.y + terrain.SampleHeight(target.position) + 0.025f,
                target.position.z);
            return;
        }
        target.position += Vector3.up * 0.08f;
    }
}
