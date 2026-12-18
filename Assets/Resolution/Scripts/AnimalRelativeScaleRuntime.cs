using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Normalizes bird sizes against the raccoon dog model after scene objects and spawned animals appear.</summary>
public sealed class AnimalRelativeScaleRuntime : MonoBehaviour
{
    private static readonly Dictionary<string, float> RelativeHeights = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
    {
        // The earlier one-third setting made the woodpecker hard to see in play.
        { "woodpecker_01", 1f / 2f },
        { "variedtit_01", 1f / 3f },
        { "varied_tit_01", 1f / 3f },
        { "variedtit", 1f / 3f },
        { "nuthatch_01", 1f / 2f }
    };

    private readonly HashSet<Revealable> scaledInstances = new HashSet<Revealable>();
    private readonly HashSet<Revealable> materializedInstances = new HashSet<Revealable>();
    private readonly HashSet<Revealable> configuredCallInstances = new HashSet<Revealable>();
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureRunner()
    {
        if (FindAnyObjectByType<AnimalRelativeScaleRuntime>() != null) return;
        new GameObject("Animal Relative Scale Runtime").AddComponent<AnimalRelativeScaleRuntime>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + .5f;

        EnsureWoodpeckerIsInForest();

        Revealable raccoonDog = FindRaccoonDog();
        float raccoonHeight = GetHeight(raccoonDog);
        if (raccoonHeight <= .001f) return;

        EnsureVariedTitIdentity();

        foreach (Revealable animal in FindObjectsByType<Revealable>())
        {
            if (animal == null) continue;
            ConfigureSpeciesCall(animal);
            if (TryGetBodyMaterial(animal.RevealId, out Material bodyMaterial) && materializedInstances.Add(animal))
                ApplyBodyMaterial(animal.transform, bodyMaterial);
            if (scaledInstances.Contains(animal) || !RelativeHeights.TryGetValue(animal.RevealId, out float ratio)) continue;
            float currentHeight = GetHeight(animal);
            if (currentHeight <= .001f) continue;

            float scale = raccoonHeight * ratio / currentHeight;
            animal.transform.localScale *= scale;
            scaledInstances.Add(animal);
        }

    }

    private void ConfigureSpeciesCall(Revealable animal)
    {
        if (configuredCallInstances.Contains(animal)) return;

        string resourcePath = animal.RevealId == "variedtit_01" ? "AnimalCalls/variedtit_call" :
            animal.RevealId == "woodpecker_01" ? "AnimalCalls/woodpecker_call" : null;
        if (string.IsNullOrEmpty(resourcePath)) return;

        AudioClip clip = Resources.Load<AudioClip>(resourcePath);
        if (clip == null)
        {
            Debug.LogWarning("Could not load species call audio at Resources/" + resourcePath, animal);
            return;
        }

        AnimalProximityCall call = animal.GetComponent<AnimalProximityCall>();
        if (call == null) call = animal.gameObject.AddComponent<AnimalProximityCall>();
        call.Configure(clip);
        configuredCallInstances.Add(animal);
    }

    private static void EnsureVariedTitIdentity()
    {
        GameObject variedTit = GameObject.Find("Varied Tit-v4");
        if (variedTit == null) return;

        Revealable revealable = variedTit.GetComponent<Revealable>();
        if (revealable == null) revealable = variedTit.AddComponent<Revealable>();
        if (!string.Equals(revealable.RevealId, "variedtit_01", StringComparison.OrdinalIgnoreCase) ||
            !revealable.PixelatesAsAnimal || revealable.StartsUnpixelated)
            revealable.ConfigureRuntimeIdentity("variedtit_01", true, false);
        WildlifeSlice.BirdController birdController = variedTit.GetComponent<WildlifeSlice.BirdController>();
        if (birdController == null) birdController = variedTit.AddComponent<WildlifeSlice.BirdController>();
        birdController.ConfigureFlightAnimationStates("Perch Scan - Loop", "Takeoff", "Flight - Loop In Place", "Land and Settle", "Perch Scan - Loop");
        birdController.ConfigurePerchBehavior(10f, true, "Perch Scan - Loop", "Branch Peck");
    }

    private static void EnsureWoodpeckerIsInForest()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Forest") return;
        foreach (Revealable animal in FindObjectsByType<Revealable>())
            if (animal != null && string.Equals(animal.RevealId, "woodpecker_01", StringComparison.OrdinalIgnoreCase)) return;

        AnimalPresentationRegistry registry = Resources.Load<AnimalPresentationRegistry>("AnimalPresentationRegistry");
        AnimalPresentationRegistry.Presentation presentation = registry != null ? registry.Find("woodpecker_01") : null;
        if (presentation == null || presentation.modelPrefab == null) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        Vector3 spawnPosition = player != null
            ? player.transform.position + player.transform.forward * 8f + player.transform.right * 5f + Vector3.up * 4f
            : new Vector3(0f, 5f, 0f);
        GameObject bird = Instantiate(presentation.modelPrefab, spawnPosition, Quaternion.identity);
        bird.name = "Woodpecker · Forest Wildlife";
        Revealable revealable = bird.GetComponent<Revealable>();
        if (revealable == null) revealable = bird.AddComponent<Revealable>();
        revealable.ConfigureRuntimeIdentity("woodpecker_01", true, false);
    }

    private static bool TryGetBodyMaterial(string id, out Material material)
    {
        string resourceName = id == "woodpecker_01" ? "M_Woodpecker_Body" :
            id == "variedtit_01" ? "M_VariedTit_Body" : null;
        material = string.IsNullOrEmpty(resourceName) ? null : Resources.Load<Material>(resourceName);
        return material != null;
    }

    private static void ApplyBodyMaterial(Transform root, Material material)
    {
        if (root == null || material == null) return;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            string meshName = renderer.gameObject.name.ToLowerInvariant();
            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length == 0) materials = new[] { material };
            else for (int i = 0; i < materials.Length; i++)
            {
                string slotName = materials[i] != null ? materials[i].name.ToLowerInvariant() : string.Empty;
                bool isEye = meshName.Contains("eye") || meshName.Contains("eyelid") || meshName.Contains("pupil") ||
                    slotName.Contains("eye") || slotName.Contains("eyelid") || slotName.Contains("pupil");
                if (!isEye) materials[i] = material;
            }
            renderer.sharedMaterials = materials;
        }
    }

    private static Revealable FindRaccoonDog()
    {
        foreach (Revealable animal in FindObjectsByType<Revealable>())
            if (animal != null && string.Equals(animal.RevealId, "raccoon_dog_01", StringComparison.OrdinalIgnoreCase))
                return animal;
        return null;
    }

    private static float GetHeight(Revealable animal)
    {
        if (animal == null) return 0f;
        Renderer[] renderers = animal.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 0f;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds.size.y;
    }

}
