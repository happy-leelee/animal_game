using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Moves the robin between forest perches and procedurally flaps its rigged wings.</summary>
public sealed class RobinFlightController : MonoBehaviour
{
    private enum FlightState { Perched, Takeoff, Flying, Landing }
    [SerializeField, Min(1f)] private float flightSpeed = 1.4f;
    [SerializeField, Min(5f)] private float playerRoamRadius = 16f;
    [SerializeField, Min(0f)] private float flightArcHeight = 0.9f;
    [SerializeField, Min(2f)] private float perchPauseMin = 2f;
    [SerializeField, Min(2f)] private float perchPauseMax = 5f;
    [SerializeField, Range(5f, 70f)] private float wingFlapDegrees = 38f;
    [SerializeField, Min(1f)] private float wingFlapsPerSecond = 3.2f;
    [SerializeField, Min(0.05f)] private float takeoffDuration = 0.38f;
    [SerializeField, Min(0.05f)] private float landingDuration = 0.4f;

    private readonly List<Vector3> perches = new List<Vector3>();
    private Transform leftWing, rightWing;
    private Quaternion leftWingRest, rightWingRest, facingOffset;
    private Animator animator;
    private Transform player;
    private readonly List<float> perchHeightCaps = new List<float>();
    private string flyingParameter;
    private FlightState state = FlightState.Perched;
    private int currentPerch = -1, targetPerch = -1;
    private Vector3 p0, p1, p2, p3;
    private float stateTimer, flightDuration, flightElapsed, flapBlend, nextFlightAt;

    private void Awake()
    {
        Transform[] transforms = GetComponentsInChildren<Transform>(true);
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null) player = playerObject.transform;
        flightSpeed = Mathf.Min(flightSpeed, 1.4f);
        leftWing = transforms.FirstOrDefault(t => t.name == "wing.L.000");
        rightWing = transforms.FirstOrDefault(t => t.name == "wing.R.000");
        if (leftWing != null) leftWingRest = leftWing.localRotation;
        if (rightWing != null) rightWingRest = rightWing.localRotation;
        animator = GetComponentInChildren<Animator>();
        if (animator != null)
            foreach (var parameter in animator.parameters)
                if (parameter.name == "Flying" || parameter.name == "IsFlying") { flyingParameter = parameter.name; break; }
        facingOffset = Quaternion.Inverse(Quaternion.LookRotation(Vector3.forward, Vector3.up)) * transform.rotation;
    }

    private void Start()
    {
        CachePerches();
        if (perches.Count > 0)
        {
            currentPerch = FindNearestPerch(transform.position);
            if (!float.IsInfinity(perchHeightCaps[currentPerch])) transform.position = new Vector3(transform.position.x, Mathf.Min(transform.position.y, perchHeightCaps[currentPerch]), transform.position.z);
            nextFlightAt = Time.time + Random.Range(perchPauseMin, perchPauseMax);
        }
    }

    private void Update()
    {
        if (state == FlightState.Perched)
        {
            flapBlend = Mathf.MoveTowards(flapBlend, 0f, Time.deltaTime * 8f);
            AnimateWings();
            if (perches.Count > 1 && Time.time >= nextFlightAt) BeginFlight();
            return;
        }

        stateTimer += Time.deltaTime;
        flightElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(flightElapsed / flightDuration);
        transform.position = Bezier(p0, p1, p2, p3, t);
        Vector3 tangent = BezierTangent(p0, p1, p2, p3, t).normalized;
        if (tangent.sqrMagnitude > 0.001f)
        {
            float bank = Mathf.Sin(t * Mathf.PI) * 8f;
            transform.rotation = Quaternion.LookRotation(tangent, Vector3.up) * facingOffset * Quaternion.Euler(0f, 0f, bank);
        }
        flapBlend = Mathf.MoveTowards(flapBlend, 1f, Time.deltaTime * 6f);
        AnimateWings();

        if (state == FlightState.Takeoff && stateTimer >= takeoffDuration) { state = FlightState.Flying; stateTimer = 0f; }
        else if (state == FlightState.Flying && t >= 1f - landingDuration / flightDuration) { state = FlightState.Landing; stateTimer = 0f; }
        if (t >= 1f)
        {
            state = FlightState.Perched;
            currentPerch = targetPerch;
            transform.position = p3;
            stateTimer = 0f;
            nextFlightAt = Time.time + Random.Range(perchPauseMin, perchPauseMax);
            SetAnimatorFlying(false);
        }
    }

    private void CachePerches()
    {
        perches.Clear();
        GameObject world = GameObject.Find("NatureRevealWorld");
        Transform[] all = world != null
            ? world.GetComponentsInChildren<Transform>(true)
            : FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform point in all)
            if (point.name.ToLowerInvariant().Contains("perch") || point.name.ToLowerInvariant().Contains("landing point"))
                AddPerch(point.position, FindTreeHalfHeight(point, all));
        if (perches.Count > 1) return;

        foreach (Transform tree in all)
        {
            if (!IsTreeRoot(tree)) continue;
            Renderer[] renderers = tree.GetComponentsInChildren<Renderer>(true)
                .Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy).ToArray();
            if (renderers.Length == 0) continue;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            AddPerch(new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.35f, bounds.center.z), bounds.min.y + bounds.size.y * 0.35f);
        }
    }

    private float FindTreeHalfHeight(Transform point, Transform[] all)
    {
        Transform bestTree = null;
        float bestDistance = float.PositiveInfinity;
        bool ancestorFound = false;
        foreach (Transform candidate in all)
        {
            if (!IsTreeRoot(candidate)) continue;
            bool isAncestor = point.IsChildOf(candidate);
            float distance = isAncestor ? 0f : FlatDistance(candidate.position, point.position);
            if ((isAncestor && !ancestorFound) || (isAncestor == ancestorFound && distance < bestDistance))
            { bestTree = candidate; bestDistance = distance; ancestorFound = isAncestor; }
        }
        if (bestTree == null) return point.position.y;
        Renderer[] renderers = bestTree.GetComponentsInChildren<Renderer>(true).Where(r => r != null && r.enabled).ToArray();
        if (renderers.Length == 0) return point.position.y;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds.min.y + bounds.size.y * .35f;
    }

    private void AddPerch(Vector3 point, float heightCap = float.PositiveInfinity)
    {
        if (!perches.Any(p => Vector3.Distance(p, point) < 2f)) { perches.Add(point); perchHeightCaps.Add(heightCap); }
    }

    private static bool IsTreeRoot(Transform tree)
    {
        string name = tree.name.ToLowerInvariant();
        return name.StartsWith("pine •") || name.StartsWith("soft-focus background oak") ||
               name.StartsWith("faceted pine") || name.StartsWith("canopy pine •") || name.StartsWith("broadleaf •") ||
               name.Contains("tree") || name.Contains("oak") || name.Contains("pine") || name.Contains("broadleaf");
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    private int FindNearestPerch(Vector3 position)
    {
        int index = 0; float distance = float.MaxValue;
        for (int i = 0; i < perches.Count; i++)
        {
            float candidate = (perches[i] - position).sqrMagnitude;
            if (candidate < distance) { distance = candidate; index = i; }
        }
        return index;
    }

    private void BeginFlight()
    {
        List<int> nearby = new List<int>();
        List<int> available = new List<int>();
        for (int i = 0; i < perches.Count; i++)
        {
            if (i == currentPerch) continue;
            available.Add(i);
            if (player == null || FlatDistance(perches[i], player.position) <= playerRoamRadius) nearby.Add(i);
        }
        if (available.Count == 0) return;
        float progress = FieldGuideExperienceUI.OverallProgress;
        List<int> choices = progress >= .5f && nearby.Count > 0 ? nearby : available;
        targetPerch = choices[Random.Range(0, choices.Count)];
        p0 = transform.position;
        Vector2 offset = Random.insideUnitCircle * 0.45f;
        p3 = perches[targetPerch] + new Vector3(offset.x, 0f, offset.y);
        float heightCap = Mathf.Min(perchHeightCaps[currentPerch], perchHeightCaps[targetPerch]);
        if (!float.IsInfinity(heightCap)) p3.y = Mathf.Min(p3.y, heightCap);
        Vector3 direction = (p3 - p0).normalized;
        Vector3 side = Vector3.Cross(direction, Vector3.up).normalized * Random.Range(-1.5f, 1.5f);
        float distance = Vector3.Distance(p0, p3);
        float controlHeight = Mathf.Max(flightArcHeight, distance * 0.08f);
        p1 = p0 + direction * distance * 0.28f + Vector3.up * controlHeight + side;
        p2 = p3 - direction * distance * 0.28f + Vector3.up * controlHeight + side;
        if (!float.IsInfinity(heightCap)) { p1.y = Mathf.Min(p1.y, heightCap); p2.y = Mathf.Min(p2.y, heightCap); }
        flightDuration = Mathf.Max(1.2f, distance / flightSpeed + takeoffDuration + landingDuration);
        flightElapsed = 0f; stateTimer = 0f; state = FlightState.Takeoff;
        SetAnimatorFlying(true);
    }

    private void SetAnimatorFlying(bool value)
    {
        if (animator != null && !string.IsNullOrEmpty(flyingParameter))
            animator.SetBool(flyingParameter, value);
    }

    private void AnimateWings()
    {
        float flap = Mathf.Sin(Time.time * wingFlapsPerSecond * Mathf.PI * 2f) * wingFlapDegrees * flapBlend;
        if (leftWing != null) leftWing.localRotation = Quaternion.Slerp(leftWing.localRotation, leftWingRest * Quaternion.AngleAxis(flap, Vector3.forward), Time.deltaTime * 24f);
        if (rightWing != null) rightWing.localRotation = Quaternion.Slerp(rightWing.localRotation, rightWingRest * Quaternion.AngleAxis(-flap, Vector3.forward), Time.deltaTime * 24f);
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    private static Vector3 BezierTangent(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return 3f * u * u * (b - a) + 6f * u * t * (c - b) + 3f * t * t * (d - c);
    }
}
