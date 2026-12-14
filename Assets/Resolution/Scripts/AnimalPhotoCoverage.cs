using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Finds the centered animal whose projected bounds are mostly inside a photo frame.</summary>
public static class AnimalPhotoCoverage
{
    public const float QualificationThreshold = 0.70f;

    public static List<string> FindQualifyingAnimalIds(Camera camera)
    {
        var ids = new List<string>();
        if (camera == null) return ids;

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
            float score = centerDistanceSquared - Mathf.Min(screenArea, 1f) * .01f;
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
