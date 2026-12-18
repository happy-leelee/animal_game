using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Finds the centered animal whose projected bounds are mostly inside a photo frame.</summary>
public static class AnimalPhotoCoverage
{
    // A tight 70% viewport-bound requirement rejected smaller, moving animals
    // even when the player was aiming at them. Accept a clearly centered subject
    // with a little edge clipping, while keeping empty/background shots unmatched.
    public const float QualificationThreshold = 0.25f;

    public static List<string> FindQualifyingAnimalIds(Camera camera)
    {
        var ids = new List<string>();
        if (camera == null) return ids;

        // Prefer the exact subject under the viewfinder when it has a collider.
        // This makes small animals such as the weasel photographable without
        // requiring their projected renderer bounds to fill most of the frame.
        Ray centerRay = camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        if (Physics.Raycast(centerRay, out RaycastHit hit, 250f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Revealable aimedAnimal = hit.collider.GetComponentInParent<Revealable>();
            if (aimedAnimal != null && aimedAnimal.isActiveAndEnabled && aimedAnimal.gameObject.activeInHierarchy &&
                !string.IsNullOrWhiteSpace(aimedAnimal.RevealId))
            {
                ids.Add(aimedAnimal.RevealId);
                return ids;
            }
        }

        Revealable bestAnimal = null;
        float bestScore = float.PositiveInfinity;
        foreach (Revealable animal in UnityEngine.Object.FindObjectsByType<Revealable>(FindObjectsSortMode.None))
        {
            if (animal == null || !animal.isActiveAndEnabled || !animal.gameObject.activeInHierarchy)
                continue;
            if (!TryGetFrameMetrics(camera, animal, out float coverage, out float centerDistanceSquared, out float screenArea) ||
                coverage < QualificationThreshold)
                continue;

            // Prefer the animal the player aimed at. Screen area breaks close ties
            // in favor of the more prominent subject.
            float score = centerDistanceSquared - Mathf.Min(screenArea, 1f) * .001f;
            if (score < bestScore)
            {
                bestScore = score;
                bestAnimal = animal;
            }
        }

        if (bestAnimal != null && !string.IsNullOrWhiteSpace(bestAnimal.RevealId))
            ids.Add(bestAnimal.RevealId);
        return ids;
    }

    public static bool TryGetFrameCoverage(Camera camera, Revealable animal, out float coverage)
    {
        return TryGetFrameMetrics(camera, animal, out coverage, out _, out _);
    }

    private static bool TryGetFrameMetrics(Camera camera, Revealable animal, out float coverage,
        out float centerDistanceSquared, out float screenArea)
    {
        coverage = 0f;
        centerDistanceSquared = float.PositiveInfinity;
        screenArea = 0f;
        if (camera == null || animal == null) return false;

        Renderer[] renderers = animal.GetComponentsInChildren<Renderer>();
        Bounds bounds = default;
        bool hasBounds = false;
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!hasBounds) return false;

        Vector3 center = bounds.center;
        Vector3 extents = bounds.extents;
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 point = center + new Vector3(
                (corner & 1) == 0 ? -extents.x : extents.x,
                (corner & 2) == 0 ? -extents.y : extents.y,
                (corner & 4) == 0 ? -extents.z : extents.z);
            Vector3 viewport = camera.WorldToViewportPoint(point);
            if (viewport.z <= 0f) continue;
            minX = Mathf.Min(minX, viewport.x); maxX = Mathf.Max(maxX, viewport.x);
            minY = Mathf.Min(minY, viewport.y); maxY = Mathf.Max(maxY, viewport.y);
        }
        if (float.IsInfinity(minX) || float.IsInfinity(minY)) return false;

        float totalArea = Mathf.Max(0f, maxX - minX) * Mathf.Max(0f, maxY - minY);
        if (totalArea <= Mathf.Epsilon) return false;
        Vector2 projectedCenter = new Vector2((minX + maxX) * .5f, (minY + maxY) * .5f);
        centerDistanceSquared = (projectedCenter - new Vector2(.5f, .5f)).sqrMagnitude;
        screenArea = totalArea;
        float insideWidth = Mathf.Max(0f, Mathf.Min(1f, maxX) - Mathf.Max(0f, minX));
        float insideHeight = Mathf.Max(0f, Mathf.Min(1f, maxY) - Mathf.Max(0f, minY));
        coverage = Mathf.Clamp01((insideWidth * insideHeight) / totalArea);
        return true;
    }
}
