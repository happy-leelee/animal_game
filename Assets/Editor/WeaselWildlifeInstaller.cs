using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class WeaselWildlifeInstaller
{
    private const string FbxPath = "Assets/Models/Weasel/Weasel_Animated.fbx";
    private const string MaterialPath = "Assets/Models/Weasel/M_Weasel_URP.mat";
    private const string ControllerPath = "Assets/Animations/Weasel.controller";
    private const string RegistryPath = "Assets/Resources/AnimalPresentationRegistry.asset";
    private const string ScenePath = "Assets/Scenes/Game/Forest.unity";
    private const string CompletionKey = "WildlifeSlice.Weasel.Setup.20261215.v11";
    private static bool queued;

    static WeaselWildlifeInstaller()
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
        ModelImporter importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (importer == null) return;
        ModelImporterClipAnimation[] importedClips = importer.defaultClipAnimations;
        ModelImporterClipAnimation[] configuredClips = importer.clipAnimations;
        bool clipsAreLooping = configuredClips.Length == importedClips.Length && configuredClips.All(clip => clip.loopTime);
        if (!importer.importAnimation || importer.animationType != ModelImporterAnimationType.Generic ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || importer.animationWrapMode != WrapMode.Loop || !clipsAreLooping)
        {
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.animationWrapMode = WrapMode.Loop;
            foreach (ModelImporterClipAnimation clip in importedClips) clip.loopTime = true;
            importer.clipAnimations = importedClips;
            importer.SaveAndReimport();
            return;
        }

        ConfigureTexture(FbxPath.Replace("Weasel_Animated.fbx", "Weasel_Albedo.png"), TextureImporterType.Default, true);
        ConfigureTexture(FbxPath.Replace("Weasel_Animated.fbx", "Weasel_Normal.png"), TextureImporterType.NormalMap, false);
        ConfigureTexture(FbxPath.Replace("Weasel_Animated.fbx", "Weasel_Metallic.png"), TextureImporterType.Default, false);
        Material material = EnsureMaterial();
        RuntimeAnimatorController controller = EnsureController();
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (model == null || controller == null) return;
        EnsureRegistry(model, material, controller);
        if (EditorPrefs.GetInt(CompletionKey, 0) == 0)
        {
            if (!InstallForestAnimal(model, material, controller, avatar)) return;
            EditorPrefs.SetInt(CompletionKey, 1);
        }
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureTexture(string path, TextureImporterType type, bool srgb)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        bool changed = importer.textureType != type || importer.sRGBTexture != srgb;
        if (!changed) return;
        importer.textureType = type;
        importer.sRGBTexture = srgb;
        importer.SaveAndReimport();
    }

    private static Material EnsureMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;
            material = new Material(shader) { name = "M_Weasel_URP" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/Weasel/Weasel_Albedo.png");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/Weasel/Weasel_Normal.png");
        Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/Weasel/Weasel_Metallic.png");
        if (albedo != null && material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedo);
        if (albedo != null && material.HasProperty("_MainTex")) material.SetTexture("_MainTex", albedo);
        if (normal != null && material.HasProperty("_BumpMap")) { material.SetTexture("_BumpMap", normal); material.EnableKeyword("_NORMALMAP"); }
        if (metallic != null && material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", metallic);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", .12f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .22f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static RuntimeAnimatorController EnsureController()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>()
            .Where(clip => clip != null && clip.length > 0f && !clip.name.StartsWith("__")).ToArray();
        Debug.Log("[Weasel animation diagnostic] Imported clips: " + string.Join(", ", clips.Select(clip => clip.name + " (" + clip.length.ToString("F2") + "s)")));
        AnimationClip locomotion = clips.FirstOrDefault(clip => string.Equals(clip.name, "cat_walk", StringComparison.OrdinalIgnoreCase))
            ?? clips.FirstOrDefault(clip => clip.name.IndexOf("walk", StringComparison.OrdinalIgnoreCase) >= 0);
        if (locomotion == null) return null;
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState oldState in machine.states) machine.RemoveState(oldState.state);
        foreach (BlendTree oldTree in AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>())
            UnityEngine.Object.DestroyImmediate(oldTree, true);
        if (!controller.parameters.Any(parameter => parameter.name == "Motion"))
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "Motion",
                type = AnimatorControllerParameterType.Float
            });
        AnimatorState state = machine.AddState("Weasel Motion");
        state.motion = locomotion;
        machine.defaultState = state;
        AnimationClip[] specials = clips.Where(clip =>
            clip.name.IndexOf("rabbit", StringComparison.OrdinalIgnoreCase) >= 0 ||
            clip.name.IndexOf("fox", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        foreach (AnimationClip clip in specials)
        {
            AnimatorState specialState = machine.AddState(clip.name);
            specialState.motion = clip;
            EditorUtility.SetDirty(specialState);
        }
        EditorUtility.SetDirty(machine);
        Debug.Log("[Weasel animation diagnostic] Added special states: " + string.Join(", ", specials.Select(clip => clip.name)));
        Debug.Log("[Weasel animation diagnostic] Using looping locomotion clip: " + locomotion.name);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void EnsureRegistry(GameObject model, Material material, RuntimeAnimatorController controller)
    {
        AnimalPresentationRegistry registry = AssetDatabase.LoadAssetAtPath<AnimalPresentationRegistry>(RegistryPath);
        if (registry == null)
        {
            registry = ScriptableObject.CreateInstance<AnimalPresentationRegistry>();
            AssetDatabase.CreateAsset(registry, RegistryPath);
        }
        var entries = registry.GetPresentations().Where(item => item != null).ToList();
        var weasel = new AnimalPresentationRegistry.Presentation
        {
            speciesId = "weasel_01", koreanName = "족제비", modelPrefab = model,
            idleController = controller, displayMaterial = material
        };
        int index = entries.FindIndex(item => item.speciesId == "weasel_01");
        if (index < 0) entries.Add(weasel); else entries[index] = weasel;
        registry.SetPresentations(entries.ToArray());
        EditorUtility.SetDirty(registry);
    }

    private static bool InstallForestAnimal(GameObject model, Material material, RuntimeAnimatorController controller, Avatar avatar)
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            Transform wildlife = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(item => item.name == "Resolution Wildlife");
            Terrain terrain = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Terrain>(true))
                .OrderByDescending(item => item.terrainData != null ? item.terrainData.size.x * item.terrainData.size.z : 0f).FirstOrDefault();
            if (wildlife == null || terrain == null) return false;
            GameObject forestPlayer = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(item => item.name == "Forest Player")?.gameObject;
            GameObject raccoon = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Revealable>(true))
                .FirstOrDefault(item => item.RevealId == "raccoon_dog_01")?.gameObject;
            Vector3 spawn = forestPlayer != null ? forestPlayer.transform.position + forestPlayer.transform.forward * 5f + forestPlayer.transform.right :
                raccoon != null ? raccoon.transform.position + new Vector3(5f, 0f, 4f) :
                terrain.transform.TransformPoint(new Vector3(terrain.terrainData.size.x * .48f, 0f, terrain.terrainData.size.z * .48f));
            Vector3 localSpawn = terrain.transform.InverseTransformPoint(spawn);
            localSpawn.x = Mathf.Clamp(localSpawn.x, 2f, terrain.terrainData.size.x - 2f);
            localSpawn.z = Mathf.Clamp(localSpawn.z, 2f, terrain.terrainData.size.z - 2f);
            spawn = terrain.transform.TransformPoint(localSpawn);
            spawn.y = forestPlayer != null ? forestPlayer.transform.position.y :
                raccoon != null ? raccoon.transform.position.y : TerrainSurfaceY(terrain, spawn);

            Transform existing = wildlife.Find("Resolution • Weasel");
            if (existing != null)
            {
                existing.gameObject.SetActive(true);
                existing.position = spawn;
                Transform existingVisual = existing.Find("Weasel • Animated Model");
                Animator existingAnimator = existingVisual != null ? existingVisual.GetComponent<Animator>() : null;
                if (existingAnimator == null && existingVisual != null)
                    existingAnimator = existingVisual.gameObject.AddComponent<Animator>();
                if (existingAnimator != null) { existingAnimator.avatar = avatar; existingAnimator.runtimeAnimatorController = controller; }
                Revealable existingReveal = existing.GetComponent<Revealable>();
                if (existingReveal != null)
                {
                    SerializedObject repairRevealData = new SerializedObject(existingReveal);
                    repairRevealData.FindProperty("startRevealed").boolValue = false;
                    repairRevealData.FindProperty("pixelateAsAnimal").boolValue = true;
                    repairRevealData.FindProperty("startUnpixelated").boolValue = false;
                    repairRevealData.FindProperty("canUseBurrows").boolValue = false;
                    repairRevealData.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(existingReveal);
                }
                AnimalBurrowBehavior oldBurrow = existing.GetComponent<AnimalBurrowBehavior>();
                if (oldBurrow != null) UnityEngine.Object.DestroyImmediate(oldBurrow);
                WildlifeAnimalRoamer existingRoamer = existing.GetComponent<WildlifeAnimalRoamer>();
                if (existingRoamer != null)
                {
                    SerializedObject repairRoamerData = new SerializedObject(existingRoamer);
                    if (existingVisual != null) repairRoamerData.FindProperty("visualRoot").objectReferenceValue = existingVisual;
                    repairRoamerData.FindProperty("animator").objectReferenceValue = existingAnimator;
                    repairRoamerData.FindProperty("movementParameter").stringValue = "Motion";
                    repairRoamerData.FindProperty("roamHalfSize").vector2Value = new Vector2(30f, 30f);
                    repairRoamerData.FindProperty("walkSpeed").floatValue = .45f;
                    repairRoamerData.FindProperty("fleeSpeed").floatValue = 1f;
                    repairRoamerData.FindProperty("alertDistance").floatValue = 3f;
                    repairRoamerData.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(existingRoamer);
                }
                if (existingVisual != null)
                {
                    Renderer[] repairedRenderers = existingVisual.GetComponentsInChildren<Renderer>(true);
                    Bounds repairedBounds = default;
                    bool hasRepairedBounds = false;
                    foreach (Renderer renderer in repairedRenderers)
                    {
                        if (renderer == null || !renderer.enabled) continue;
                        if (!hasRepairedBounds) { repairedBounds = renderer.bounds; hasRepairedBounds = true; }
                        else repairedBounds.Encapsulate(renderer.bounds);
                    }
                    if (hasRepairedBounds)
                        existingVisual.position += Vector3.up * (spawn.y - repairedBounds.min.y + .01f);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                return EditorSceneManager.SaveScene(scene);
            }

            GameObject animal = new GameObject("Resolution • Weasel");
            SceneManager.MoveGameObjectToScene(animal, scene);
            animal.transform.SetParent(wildlife, true);
            animal.transform.position = spawn;
            animal.transform.rotation = Quaternion.Euler(0f, 30f, 0f);

            GameObject visual = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
            if (visual == null) visual = UnityEngine.Object.Instantiate(model);
            visual.name = "Weasel • Animated Model";
            visual.transform.SetParent(animal.transform, false);
            visual.transform.localScale = Vector3.one * .35f;
            Animator animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = visual.AddComponent<Animator>();
            if (animator != null) { animator.avatar = avatar; animator.runtimeAnimatorController = controller; }
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
            }
            Bounds bounds = new Bounds(visual.transform.position, Vector3.zero);
            bool haveBounds = false;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;
                if (!haveBounds) { bounds = renderer.bounds; haveBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (haveBounds)
            {
                float height = Mathf.Max(.01f, bounds.size.y);
                visual.transform.localScale *= Mathf.Clamp(.52f / height, .1f, 3f);
                bounds = new Bounds(visual.transform.position, Vector3.zero);
                haveBounds = false;
                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null) continue;
                    if (!haveBounds) { bounds = renderer.bounds; haveBounds = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                if (haveBounds) visual.transform.localPosition += Vector3.up * (animal.transform.position.y - bounds.min.y + .008f);
            }

            CharacterController character = animal.AddComponent<CharacterController>();
            float modelHeight = haveBounds ? Mathf.Max(.25f, bounds.size.y) : .52f;
            character.height = modelHeight; character.radius = Mathf.Clamp(modelHeight * .22f, .08f, .22f);
            character.center = new Vector3(0f, modelHeight * .5f, 0f);
            character.stepOffset = Mathf.Min(.2f, modelHeight * .25f);
            character.skinWidth = .015f;
            var reveal = animal.AddComponent<Revealable>();
            SerializedObject revealData = new SerializedObject(reveal);
            revealData.FindProperty("revealId").stringValue = "weasel_01";
            revealData.FindProperty("pixelateAsAnimal").boolValue = true;
            revealData.FindProperty("canUseBurrows").boolValue = false;
            revealData.ApplyModifiedPropertiesWithoutUndo();
            WildlifeAnimalRoamer roamer = animal.AddComponent<WildlifeAnimalRoamer>();
            SerializedObject roamerData = new SerializedObject(roamer);
            roamerData.FindProperty("visualRoot").objectReferenceValue = visual.transform;
            roamerData.FindProperty("animator").objectReferenceValue = animator;
            roamerData.FindProperty("movementParameter").stringValue = "Motion";
            roamerData.FindProperty("walkSpeed").floatValue = .45f;
            roamerData.FindProperty("fleeSpeed").floatValue = 1f;
            roamerData.FindProperty("alertDistance").floatValue = 3f;
            roamerData.FindProperty("roamHalfSize").vector2Value = new Vector2(30f, 30f);
            roamerData.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }
        finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
    }

    private static float TerrainSurfaceY(Terrain terrain, Vector3 worldPosition)
    {
        Vector3 local = terrain.transform.InverseTransformPoint(worldPosition);
        Vector3 size = terrain.terrainData.size;
        float normalizedX = Mathf.Clamp01(local.x / size.x);
        float normalizedZ = Mathf.Clamp01(local.z / size.z);
        float localHeight = terrain.terrainData.GetInterpolatedHeight(normalizedX, normalizedZ);
        return terrain.transform.TransformPoint(new Vector3(local.x, localHeight, local.z)).y;
    }
}
