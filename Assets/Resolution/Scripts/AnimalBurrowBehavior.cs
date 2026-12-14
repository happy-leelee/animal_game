using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AnimalBurrowBehavior : MonoBehaviour
{
    private bool usingBurrow;
    private float nextEntryTime;
    private Renderer[] hiddenRenderers;
    private bool[] rendererStates;
    private Collider[] hiddenColliders;
    private bool[] colliderStates;
    public bool IsUsingBurrow => usingBurrow;

    public void TryEnter(AnimalBurrowEntrance entrance)
    {
        if (!usingBurrow && Time.time >= nextEntryTime && entrance != null && isActiveAndEnabled)
            StartCoroutine(EnterAndEmerge(entrance));
    }

    private void OnDisable() => RestoreAnimal();
    private void OnDestroy() => RestoreAnimal();

    private IEnumerator EnterAndEmerge(AnimalBurrowEntrance entrance)
    {
        usingBurrow = true;
        hiddenRenderers = GetComponentsInChildren<Renderer>(true);
        hiddenColliders = GetComponentsInChildren<Collider>(true);
        rendererStates = new bool[hiddenRenderers.Length];
        colliderStates = new bool[hiddenColliders.Length];
        for (int i = 0; i < hiddenRenderers.Length; i++)
        {
            rendererStates[i] = hiddenRenderers[i].enabled;
            hiddenRenderers[i].enabled = false;
        }
        for (int i = 0; i < hiddenColliders.Length; i++)
        {
            colliderStates[i] = hiddenColliders[i].enabled;
            hiddenColliders[i].enabled = false;
        }
        yield return new WaitForSecondsRealtime(Mathf.Clamp(entrance.UseDuration, .1f, 10f));
        if (entrance == null || entrance.ExitPoint == null)
        {
            RestoreAnimal();
            yield break;
        }
        Vector3 emergencePosition = entrance.ExitPoint.position;
        Terrain[] terrains = FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 local = terrain.transform.InverseTransformPoint(emergencePosition);
            if (local.x < 0f || local.z < 0f || local.x > terrain.terrainData.size.x || local.z > terrain.terrainData.size.z) continue;
            emergencePosition.y = terrain.SampleHeight(emergencePosition) + terrain.transform.position.y;
            break;
        }
        transform.position = emergencePosition;
        transform.rotation = entrance.ExitPoint.rotation;
        RestoreAnimal();
        nextEntryTime = Time.time + 2f;
    }

    private void RestoreAnimal()
    {
        if (hiddenRenderers != null)
            for (int i = 0; i < hiddenRenderers.Length; i++)
                if (hiddenRenderers[i] != null && rendererStates != null && i < rendererStates.Length)
                    hiddenRenderers[i].enabled = rendererStates[i];
        if (hiddenColliders != null)
            for (int i = 0; i < hiddenColliders.Length; i++)
                if (hiddenColliders[i] != null && colliderStates != null && i < colliderStates.Length)
                    hiddenColliders[i].enabled = colliderStates[i];
        hiddenRenderers = null;
        rendererStates = null;
        hiddenColliders = null;
        colliderStates = null;
        usingBurrow = false;
    }
}
