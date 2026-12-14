using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Moves the robin between forest perches and procedurally flaps its rigged wings.</summary>
public sealed class RobinFlightController : MonoBehaviour
{
    private enum FlightState { Perched, Takeoff, Flying, Landing }
    [SerializeField, Min(1f)] private float flightSpeed = 4.8f;
    [SerializeField, Min(0f)] private float flightArcHeight = 2f;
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
    private string flyingParameter;
    private FlightState state = FlightState.Perched;
    private int currentPerch = -1, targetPerch = -1;
    private Vector3 p0, p1, p2, p3;
    private float stateTimer, flightDuration, flightElapsed, flapBlend, nextFlightAt;

    private void Awake()
    {
        Transform[] transforms = GetComponentsInChildren<Transform>(true);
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
                AddPerch(point.position);
        if (perches.Count > 1) return;

        foreach (Transform tree in all)
        {
            if (!IsTreeRoot(tree)) continue;
            Renderer[] renderers = tree.GetComponentsInChildren<Renderer>(true)
                .Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy).ToArray();
            if (renderers.Length == 0) continue;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            AddPerch(new Vector3(bounds.center.x, bounds.max.y - 0.45f, bounds.center.z));
        }
    }

    private void AddPerch(Vector3 point)
    {
        if (!perches.Any(p => Vector3.Distance(p, point) < 2f)) perches.Add(point);
    }

    private static bool IsTreeRoot(Transform tree)
    {
        string name = tree.name.ToLowerInvariant();
        return name.StartsWith("pine •") || name.StartsWith("soft-focus background oak") ||
               name.StartsWith("faceted pine") || name.StartsWith("canopy pine •") || name.StartsWith("broadleaf •") ||
               name.Contains("tree") || name.Contains("oak") || name.Contains("pine") || name.Contains("broadleaf");
    }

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
        targetPerch = Random.Range(0, perches.Count - 1);
        if (targetPerch >= currentPerch) targetPerch++;
        p0 = transform.position;
        Vector2 offset = Random.insideUnitCircle * 0.45f;
        p3 = perches[targetPerch] + new Vector3(offset.x, 0f, offset.y);
        Vector3 direction = (p3 - p0).normalized;
        Vector3 side = Vector3.Cross(direction, Vector3.up).normalized * Random.Range(-1.5f, 1.5f);
        float distance = Vector3.Distance(p0, p3);
        float controlHeight = Mathf.Max(flightArcHeight, distance * 0.16f);
        p1 = p0 + direction * distance * 0.28f + Vector3.up * controlHeight + side;
        p2 = p3 - direction * distance * 0.28f + Vector3.up * controlHeight + side;
        flightDuration = Mathf.Clamp(distance / flightSpeed + takeoffDuration + landingDuration, 1.2f, 5.5f);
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
