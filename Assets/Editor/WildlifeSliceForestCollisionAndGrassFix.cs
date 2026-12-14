using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class WildlifeSliceForestCollisionAndGrassFix
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string MainSourcePath = "Assets/NatureStarterKit2/Scene/New Terrain.asset";
    private const string OuterSourcePath = "Assets/NatureStarterKit2/Scene/SecondaryTerrain.asset";
    private const string MainTerrainName = "Nature Starter Kit2 Main Ground";
    private const string OuterTerrainName = "Nature Starter Kit2 Outer Ground";
    private const string CompletionKeyPrefix = "WildlifeSlice_ForestCollisionAndGrassFix_v1_";
    private const string ColliderPrefix = "Forest Tree Collision - ";
    private static bool scheduled;

    static WildlifeSliceForestCollisionAndGrassFix()
    {
        EditorApplication.delayCall += QueueInstall;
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
            EditorApplication.delayCall += QueueInstall;
            return;
        }

        string key = CompletionKeyPrefix + Application.dataPath;
        if (EditorPrefs.GetInt(key, 0) != 0) return;

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !scene.IsValid() || !scene.isLoaded;
        if (openedAdditively)
        {
            try { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
            catch (Exception e) { Debug.LogError("Forest collision update could not open Forest.unity: " + e.Message); return; }
        }

        try
        {
            TerrainData mainSource = AssetDatabase.LoadAssetAtPath<TerrainData>(MainSourcePath);
            TerrainData outerSource = AssetDatabase.LoadAssetAtPath<TerrainData>(OuterSourcePath);
            foreach (Terrain terrain in FindTerrains(scene))
            {
                if (terrain == null || terrain.terrainData == null) continue;
                bool isMain = terrain.gameObject.name == MainTerrainName;
                if (!isMain && terrain.gameObject.name != OuterTerrainName) continue;

                TerrainData source = isMain ? mainSource : outerSource;
                if (source != null) MakeGrassThicker(terrain.terrainData, source);
                RebuildTerrainTreeColliders(terrain);
                EditorUtility.SetDirty(terrain.terrainData);
            }

            ThickenPlacedGrass(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unity could not save the forest collision update.");
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(key, 1);
            Debug.Log("Forest collision and grass update complete: terrain trees now have trunk colliders, and grass blades are visibly thicker.");
        }
        catch (Exception e) { Debug.LogException(e); }
        finally
        {
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Terrain[] FindTerrains(Scene scene)
    {
        Terrain[] all = Resources.FindObjectsOfTypeAll<Terrain>();
        System.Collections.Generic.List<Terrain> result = new System.Collections.Generic.List<Terrain>();
        foreach (Terrain terrain in all)
            if (terrain != null && terrain.gameObject.scene == scene) result.Add(terrain);
        return result.ToArray();
    }

    private static void MakeGrassThicker(TerrainData target, TerrainData source)
    {
        DetailPrototype[] sourceDetails = source.detailPrototypes;
        DetailPrototype[] targetDetails = target.detailPrototypes;
        int count = Mathf.Min(sourceDetails.Length, targetDetails.Length);
        for (int i = 0; i < count; i++)
        {
            // Set from the original package data so repeated imports cannot compound this value.
            targetDetails[i].minWidth = sourceDetails[i].minWidth * 2.35f;
            targetDetails[i].maxWidth = sourceDetails[i].maxWidth * 2.35f;
            targetDetails[i].minHeight = sourceDetails[i].minHeight;
            targetDetails[i].maxHeight = sourceDetails[i].maxHeight;
        }
        target.detailPrototypes = targetDetails;
    }

    private static void RebuildTerrainTreeColliders(Terrain terrain)
    {
        Transform root = terrain.transform;
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform child = root.GetChild(i);
            if (child.name.StartsWith(ColliderPrefix, StringComparison.Ordinal))
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        TerrainData data = terrain.terrainData;
        TreePrototype[] prototypes = data.treePrototypes;
        TreeInstance[] instances = data.treeInstances;
        for (int i = 0; i < instances.Length; i++)
        {
            TreeInstance instance = instances[i];
            if (instance.prototypeIndex < 0 || instance.prototypeIndex >= prototypes.Length) continue;
            GameObject prefab = prototypes[instance.prototypeIndex].prefab;
            string species = prefab != null ? prefab.name : "Tree";
            if (species.IndexOf("bush", StringComparison.OrdinalIgnoreCase) >= 0) continue;

            Vector3 normalized = instance.position;
            Vector3 localPosition = new Vector3(normalized.x * data.size.x, normalized.y * data.size.y, normalized.z * data.size.z);
            Vector3 worldPosition = terrain.transform.TransformPoint(localPosition);
            float height = Mathf.Max(3.5f, 7.5f * instance.heightScale);
            float radius = Mathf.Clamp(0.38f * instance.widthScale, 0.28f, 0.72f);

            GameObject blocker = new GameObject(ColliderPrefix + species + " " + i.ToString("0000"));
            blocker.transform.SetParent(terrain.transform, true);
            blocker.transform.position = worldPosition;
            blocker.transform.rotation = Quaternion.identity;
            blocker.layer = terrain.gameObject.layer;
            blocker.isStatic = true;
            CapsuleCollider capsule = blocker.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = Mathf.Max(height, radius * 2f);
            capsule.center = Vector3.up * (capsule.height * 0.5f);
            capsule.isTrigger = false;
        }
    }

    private static void ThickenPlacedGrass(Scene scene)
    {
        foreach (Transform item in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (item == null || item.gameObject.scene != scene || !IsGrass(item.name)) continue;
            bool nestedInGrass = false;
            for (Transform parent = item.parent; parent != null; parent = parent.parent)
                if (IsGrass(parent.name)) { nestedInGrass = true; break; }
            if (nestedInGrass) continue;

            Vector3 scale = item.localScale;
            item.localScale = new Vector3(scale.x * 1.4f, scale.y, scale.z * 1.4f);
            EditorUtility.SetDirty(item);
        }
    }

    private static bool IsGrass(string name)
    {
        return name.StartsWith("Fantasy Forest Grass Patch ", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("Forest Grass ", StringComparison.OrdinalIgnoreCase);
    }
}
