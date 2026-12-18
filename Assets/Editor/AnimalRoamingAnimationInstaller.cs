using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class AnimalRoamingAnimationInstaller
{
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string RaccoonModelPath = "Assets/Models/RaccoonDogImported/RaccoonDog_AllAnimation.fbx";
    private const string RaccoonControllerPath = "Assets/Animations/RaccoonDog.controller";
    private const string CompletionKey = "WildlifeSlice.AnimalRoamingAnimation.Setup.20261215.v1";
    private static bool queued;

    static AnimalRoamingAnimationInstaller()
    {
        QueueInstall();
        EditorApplication.projectChanged += QueueInstall;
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

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(RaccoonModelPath).OfType<AnimationClip>()
            .Where(clip => clip != null && clip.length > 0f).ToArray();
        if (!ConfigureRaccoonController(clips)) return;

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            bool foundAnyAnimal = false;
            foreach (RaccoonDogRoamer roamer in scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RaccoonDogRoamer>(true)))
            {
                SerializedObject data = new SerializedObject(roamer);
                SetVector2(data, "roamHalfSize", new Vector2(30f, 30f));
                SetFloat(data, "specialAnimationMinInterval", 5f);
                SetFloat(data, "specialAnimationMaxInterval", 20f);
                SetFloat(data, "specialAnimationMinDuration", 5f);
                SetFloat(data, "specialAnimationMaxDuration", 10f);
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(roamer);
                foundAnyAnimal = true;
            }

            foreach (WildlifeAnimalRoamer roamer in scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<WildlifeAnimalRoamer>(true)))
            {
                SerializedObject data = new SerializedObject(roamer);
                SetVector2(data, "roamHalfSize", new Vector2(30f, 30f));
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(roamer);
                foundAnyAnimal = true;
            }

            if (!foundAnyAnimal) return;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) return;
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(CompletionKey, 1);
            Debug.Log("Forest animal roaming updated: both roaming areas are wider and the raccoon dog has timed special animations.");
        }
        finally
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static bool ConfigureRaccoonController(AnimationClip[] clips)
    {
        AnimationClip idle = clips.FirstOrDefault(clip => clip.name.Equals("fox_mon_xiaohuli_01_idle", StringComparison.OrdinalIgnoreCase));
        AnimationClip walk = clips.FirstOrDefault(clip => clip.name.Equals("dog_walk", StringComparison.OrdinalIgnoreCase));
        AnimationClip run = clips.FirstOrDefault(clip => clip.name.Equals("fox_mon_xiaohuli_01_run", StringComparison.OrdinalIgnoreCase));
        AnimationClip[] specials = clips.Where(clip =>
            clip.name.EndsWith("_sit", StringComparison.OrdinalIgnoreCase) ||
            clip.name.IndexOf("xiuwen", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        if (idle == null || walk == null || specials.Length == 0) return false;

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(RaccoonControllerPath);
        if (controller == null) return false;
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState oldState in machine.states) machine.RemoveState(oldState.state);
        foreach (BlendTree oldTree in AssetDatabase.LoadAllAssetsAtPath(RaccoonControllerPath).OfType<BlendTree>())
            UnityEngine.Object.DestroyImmediate(oldTree, true);

        if (!controller.parameters.Any(parameter => parameter.name == "MoveSpeed"))
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
        if (!controller.parameters.Any(parameter => parameter.name == "Fleeing"))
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
        AnimatorState locomotionState = machine.AddState("Idle Walk Run");
        locomotionState.motion = locomotion;
        machine.defaultState = locomotionState;
        foreach (AnimationClip clip in specials)
        {
            AnimatorState specialState = machine.AddState(clip.name);
            specialState.motion = clip;
            EditorUtility.SetDirty(specialState);
        }

        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
        Debug.Log("Raccoon dog special animation states added: " + string.Join(", ", specials.Select(clip => clip.name)));
        return true;
    }

    private static void SetVector2(SerializedObject data, string propertyName, Vector2 value)
    {
        SerializedProperty property = data.FindProperty(propertyName);
        if (property != null) property.vector2Value = value;
    }

    private static void SetFloat(SerializedObject data, string propertyName, float value)
    {
        SerializedProperty property = data.FindProperty(propertyName);
        if (property != null) property.floatValue = value;
    }
}
