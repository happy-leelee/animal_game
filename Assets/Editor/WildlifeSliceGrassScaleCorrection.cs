using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class WildlifeSliceGrassScaleCorrection
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string MainSourcePath = "Assets/NatureStarterKit2/Scene/New Terrain.asset";
    private const string OuterSourcePath = "Assets/NatureStarterKit2/Scene/SecondaryTerrain.asset";
    private const string CompletionKeyPrefix = "WildlifeSlice_GrassScaleCorrection_v1_";
    private static bool scheduled;

    static WildlifeSliceGrassScaleCorrection() { EditorApplication.delayCall += QueueInstall; }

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
            EditorApplication.update += WaitForEditor;
            return;
        }
        string key = CompletionKeyPrefix + Application.dataPath;
        if (EditorPrefs.GetInt(key, 0) != 0) return;

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedAdditively = !scene.IsValid() || !scene.isLoaded;
        if (openedAdditively)
        {
            try { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
            catch (Exception e) { Debug.LogError("Grass size correction could not open Forest.unity: " + e.Message); return; }
        }
        try
        {
            TerrainData mainSource = AssetDatabase.LoadAssetAtPath<TerrainData>(MainSourcePath);
            TerrainData outerSource = AssetDatabase.LoadAssetAtPath<TerrainData>(OuterSourcePath);
            foreach (Terrain terrain in FindTerrains(scene))
            {
                bool isMain = terrain.gameObject.name == "Nature Starter Kit2 Main Ground";
                bool isOuter = terrain.gameObject.name == "Nature Starter Kit2 Outer Ground";
                if (!isMain && !isOuter) continue;
                TerrainData source = isMain ? mainSource : outerSource;
                if (source == null || terrain.terrainData == null) continue;
                DetailPrototype[] originals = source.detailPrototypes;
                DetailPrototype[] details = terrain.terrainData.detailPrototypes;
                for (int i = 0; i < Mathf.Min(originals.Length, details.Length); i++)
                {
                    details[i].minWidth = originals[i].minWidth * 1.45f;
                    details[i].maxWidth = originals[i].maxWidth * 1.45f;
                }
                terrain.terrainData.detailPrototypes = details;
                EditorUtility.SetDirty(terrain.terrainData);
            }
            ReducePlacedGrass(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Unity could not save the corrected grass scale.");
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(key, 1);
            Debug.Log("Grass size corrected: terrain detail grass is now 1.45x the package width, and placed clumps have been scaled back.");
        }
        catch (Exception e) { Debug.LogException(e); }
        finally { if (openedAdditively && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
    }

    private static void WaitForEditor()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= WaitForEditor;
        QueueInstall();
    }

    private static Terrain[] FindTerrains(Scene scene)
    {
        List<Terrain> result = new List<Terrain>();
        foreach (Terrain terrain in Resources.FindObjectsOfTypeAll<Terrain>())
            if (terrain != null && terrain.gameObject.scene == scene) result.Add(terrain);
        return result.ToArray();
    }

    private static void ReducePlacedGrass(Scene scene)
    {
        foreach (Transform item in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (item == null || item.gameObject.scene != scene || !IsGrass(item.name)) continue;
            bool nested = false;
            for (Transform parent = item.parent; parent != null; parent = parent.parent)
                if (IsGrass(parent.name)) { nested = true; break; }
            if (nested) continue;

            Vector3 scale = item.localScale;
            GameObject prefab = PrefabUtility.GetCorrespondingObjectFromSource(item.gameObject) as GameObject;
            if (prefab != null)
                item.localScale = new Vector3(prefab.transform.localScale.x * 1.45f, scale.y, prefab.transform.localScale.z * 1.45f);
            else
                item.localScale = new Vector3(scale.x * 0.65f, scale.y, scale.z * 0.65f);
            EditorUtility.SetDirty(item);
        }
    }

    private static bool IsGrass(string name)
    {
        return name.StartsWith("Fantasy Forest Grass Patch ", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("Forest Grass ", StringComparison.OrdinalIgnoreCase);
    }
}
