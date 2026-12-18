using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class ReplaceNuthatchSceneOnce
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string PrefabPath = "Assets/Resolution/Models/AnimalPreviews/NuthatchTrunkPreview.prefab";
    private const string CompletionKey = "WildlifeSlice.Nuthatch.SceneReplacement.20261218.v1";
    private static bool queued;

    static ReplaceNuthatchSceneOnce() => Queue();

    private static void Queue()
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += Replace;
    }

    private static void Replace()
    {
        queued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            Queue();
            return;
        }
        if (EditorPrefs.GetInt(CompletionKey, 0) != 0) return;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("Nuthatch replacement stopped: new FBX prefab is missing at " + PrefabPath);
            return;
        }

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var revealables = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Revealable>(true))
                .Where(item => item != null && item.RevealId == "nuthatch_01").ToList();
            Revealable replacement = revealables.FirstOrDefault(item =>
                item.gameObject.activeInHierarchy &&
                PrefabUtility.GetCorrespondingObjectFromSource(item.gameObject) == prefab);
            if (replacement != null)
            {
                EditorPrefs.SetInt(CompletionKey, 1);
                return;
            }

            Revealable old = revealables.FirstOrDefault(item => item.gameObject.activeInHierarchy)
                ?? revealables.FirstOrDefault();
            if (old == null)
            {
                Debug.LogError("Nuthatch replacement stopped: Forest has no existing nuthatch slot to replace.");
                return;
            }

            Transform oldTransform = old.transform;
            Transform parent = oldTransform.parent;
            Vector3 position = oldTransform.position;
            Quaternion rotation = oldTransform.rotation;
            int sibling = oldTransform.GetSiblingIndex();
            string oldId = old.RevealId;
            old.gameObject.SetActive(false);
            old.gameObject.name = "Legacy bird disabled - " + oldId;

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (instance == null)
            {
                Debug.LogError("Nuthatch replacement stopped: Unity could not instantiate the prefab.");
                return;
            }
            instance.name = "Resolution • 동고비";
            if (parent != null) instance.transform.SetParent(parent, true);
            instance.transform.SetPositionAndRotation(position, rotation);
            if (parent != null) instance.transform.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
            instance.SetActive(true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorPrefs.SetInt(CompletionKey, 1);
            Debug.Log("Replaced the disabled Forest nuthatch with the animated nuthatch FBX prefab.", instance);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
