using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Burrow entrances and their blue test flags were temporary scene markers.
// Keep a one-time cleanup in the editor so they do not return on a fresh checkout.
[InitializeOnLoad]
internal static class AnimalBurrowForestInstaller
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string CompletionKey = "WildlifeSlice.AnimalBurrows.Removed.20261215.v1";
    private static bool queued;

    static AnimalBurrowForestInstaller() => QueueInstall();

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
            QueueInstall();
            return;
        }
        if (EditorPrefs.GetInt(CompletionKey, 0) != 0) return;

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        try
        {
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            foreach (Transform item in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray())
            {
                if (item == null || item.gameObject.scene != scene) continue;
                if (item.name.StartsWith("Animal Burrow Entrance", StringComparison.Ordinal) ||
                    item.name == "Blue Burrow Marker" || item.name == "Blue Flag")
                    UnityEngine.Object.DestroyImmediate(item.gameObject);
            }

            foreach (Revealable animal in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Revealable>(true)))
            {
                SerializedObject serialized = new SerializedObject(animal);
                SerializedProperty canBurrow = serialized.FindProperty("canUseBurrows");
                if (canBurrow == null || !canBurrow.boolValue) continue;
                canBurrow.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(animal);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Forest scene after removing burrows.");
            EditorPrefs.SetInt(CompletionKey, 1);
            Debug.Log("Removed forest burrow entrances and blue flags; burrow spawning is disabled.");
        }
        catch (Exception exception) { Debug.LogException(exception); }
        finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
    }
}
