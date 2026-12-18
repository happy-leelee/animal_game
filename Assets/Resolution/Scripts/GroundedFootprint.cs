using UnityEngine;

/// <summary>Aligns a flattened paw mark to the walkable surface under it.</summary>
public sealed class GroundedFootprint : MonoBehaviour
{
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField, Min(0f)] private float surfaceOffset = 0.01f;
    [SerializeField, Min(1f)] private float castHeight = 60f;
    [SerializeField, Min(1f)] private float castDistance = 120f;

    private void Start() => PlaceOnGround();

    public bool PlaceOnGround()
    {
        Vector3 origin = transform.position + Vector3.up * castHeight;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, castDistance, groundLayers, QueryTriggerInteraction.Ignore);
        bool found = false;
        RaycastHit groundHit = default;
        float nearest = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            if (!IsGroundSurface(hit.collider)) continue;
            if (hit.distance >= nearest) continue;
            nearest = hit.distance;
            groundHit = hit;
            found = true;
        }

        if (!found) return false;

        transform.position = groundHit.point + groundHit.normal.normalized * surfaceOffset;
        Vector3 forward = transform.parent != null ? transform.parent.forward : Vector3.forward;
        forward = Vector3.ProjectOnPlane(forward, groundHit.normal).normalized;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.ProjectOnPlane(Vector3.forward, groundHit.normal).normalized;
        transform.rotation = Quaternion.LookRotation(forward, groundHit.normal);
        return true;
    }

    private static bool IsGroundSurface(Collider surface)
    {
        if (surface == null) return false;
        if (surface is TerrainCollider) return true;
        string objectName = surface.transform.name;
        return objectName == "Meadow ground" || objectName == "Meandering trail" || objectName.Contains("Terrain • hidden surface");
    }
}
