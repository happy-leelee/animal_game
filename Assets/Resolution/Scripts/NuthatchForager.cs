using UnityEngine;

public sealed class NuthatchForager : MonoBehaviour
{
    private enum Activity { ClimbingDown, Pecking, Flying, Fleeing }

    [SerializeField] private Transform[] treeTrunks;
    [SerializeField] private Transform head;
    [SerializeField] private Transform leftWing;
    [SerializeField] private Transform rightWing;
    [SerializeField] private Transform[] feet;
    [SerializeField] private float fleeDistance = 7.5f;

    private Transform player;
    private Activity activity;
    private int currentTree;
    private int targetTree;
    private float currentAngle;
    private float targetAngle;
    private float climbY;
    private float climbBottom;
    private float nextStepAt;
    private float lastStepAt;
    private float stepInterval = 0.38f;
    private float peckUntil;
    private Vector3 flightStart;
    private Vector3 flightEnd;
    private float flightElapsed;
    private float flightDuration;

    private void Awake()
    {
        var playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null) player = playerObject.transform;
    }

    private void Start()
    {
        if (treeTrunks == null || treeTrunks.Length == 0)
        {
            enabled = false;
            return;
        }
        currentTree = 0;
        currentAngle = Random.Range(0f, Mathf.PI * 2f);
        BeginClimb(currentTree, currentAngle);
        nextStepAt = Time.time + 0.65f;
        lastStepAt = Time.time;
    }

    private void Update()
    {
        float playerDistance = player != null ? FlatDistance(transform.position, player.position) : float.MaxValue;
if (playerDistance <= fleeDistance && activity != Activity.Fleeing)
            BeginFlight(true);

        switch (activity)
        {
            case Activity.ClimbingDown: UpdateClimbing(); break;
            case Activity.Pecking: UpdatePecking(); break;
            case Activity.Flying:
            case Activity.Fleeing: UpdateFlight(); break;
        }
        AnimateWings();
    }

    private void UpdateClimbing()
    {
        if (Time.time >= nextStepAt)
        {
            climbY = Mathf.Max(climbBottom, climbY - Random.Range(0.25f, 0.38f));
            lastStepAt = Time.time;
            stepInterval = Random.Range(0.30f, 0.43f);
            nextStepAt = Time.time + stepInterval;
            if (climbY <= climbBottom + 0.02f)
            {
                activity = Activity.Pecking;
                peckUntil = Time.time + Random.Range(1.2f, 2.2f);
            }
        }
        float phase = Mathf.Clamp01((Time.time - lastStepAt) / Mathf.Max(0.01f, stepInterval));
        float hop = Mathf.Sin(phase * Mathf.PI) * 0.075f;
        transform.position = ClingPoint(currentTree, currentAngle, climbY) + Vector3.up * hop;
        SetInvertedPose(currentTree, currentAngle);
        if (head != null)
            head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 11f) * 5f, 0f, 0f);
    }

    private void UpdatePecking()
    {
        transform.position = ClingPoint(currentTree, currentAngle, climbBottom);
        SetInvertedPose(currentTree, currentAngle);
        if (head != null)
            head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 15f) * 20f, 0f, 0f);
        if (Time.time >= peckUntil)
            BeginFlight(false);
    }

    private void BeginFlight(bool flee)
    {
        if (treeTrunks == null || treeTrunks.Length == 0) return;
        flightStart = transform.position;
        targetTree = ChooseNextTree(flee);
        targetAngle = Random.Range(0f, Mathf.PI * 2f);
        Bounds bounds = GetTrunkBounds(treeTrunks[targetTree]);
        float top = Mathf.Max(bounds.min.y + 0.55f, bounds.max.y - 0.3f);
        flightEnd = ClingPoint(targetTree, targetAngle, top);
        flightElapsed = 0f;
        float distance = Vector3.Distance(flightStart, flightEnd);
        flightDuration = Mathf.Clamp(distance / (flee ? 7f : 4.8f), 0.65f, 3.4f);
        activity = flee ? Activity.Fleeing : Activity.Flying;
        if (head != null) head.localRotation = Quaternion.identity;
    }

    private void UpdateFlight()
    {
        flightElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(flightElapsed / flightDuration);
        float eased = t * t * (3f - 2f * t);
        float arc = Mathf.Sin(t * Mathf.PI) * (1.7f + Vector3.Distance(flightStart, flightEnd) * 0.055f);
        Vector3 next = Vector3.Lerp(flightStart, flightEnd, eased) + Vector3.up * arc;
        Vector3 heading = next - transform.position;
        if (heading.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(heading.normalized, Vector3.up), 9f * Time.deltaTime);
        transform.position = next;
        if (t < 1f) return;

        currentTree = targetTree;
        currentAngle = targetAngle;
        if (activity == Activity.Fleeing && player != null && FlatDistance(transform.position, player.position) <= fleeDistance)
        {
            BeginFlight(true);
            return;
        }
        Bounds landedBounds = GetTrunkBounds(treeTrunks[currentTree]);
        float topY = Mathf.Max(landedBounds.min.y + 0.55f, landedBounds.max.y - 0.3f);
        BeginClimb(currentTree, currentAngle, topY);
        lastStepAt = Time.time;
        nextStepAt = Time.time + Random.Range(0.3f, 0.7f);
    }

    private void BeginClimb(int tree, float angle, float startY = float.NaN)
    {
        currentTree = tree;
        currentAngle = angle;
        Bounds bounds = GetTrunkBounds(treeTrunks[tree]);
        climbBottom = bounds.min.y + 0.48f;
        climbY = float.IsNaN(startY) ? Mathf.Max(climbBottom + 0.3f, bounds.max.y - 0.3f) : Mathf.Max(climbBottom, startY);
        transform.position = ClingPoint(tree, angle, climbY);
        SetInvertedPose(tree, angle);
        activity = Activity.ClimbingDown;
        if (head != null) head.localRotation = Quaternion.identity;
    }

    private void SetInvertedPose(int tree, float angle)
    {
        Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        transform.rotation = Quaternion.LookRotation(-outward, Vector3.down);
    }

    private Vector3 ClingPoint(int tree, float angle, float height)
    {
        Bounds bounds = GetTrunkBounds(treeTrunks[tree]);
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + 0.13f;
        var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        return new Vector3(bounds.center.x, height, bounds.center.z) + outward * radius;
    }

    private int ChooseNextTree(bool flee)
    {
        if (treeTrunks.Length == 1) return 0;
        int best = -1;
        float bestScore = flee ? float.NegativeInfinity : float.PositiveInfinity;
        for (int i = 0; i < treeTrunks.Length; i++)
        {
            if (i == currentTree || treeTrunks[i] == null) continue;
            Bounds bounds = GetTrunkBounds(treeTrunks[i]);
            float score = player != null ? FlatDistance(bounds.center, player.position) : Random.value * 10f;
            score += Random.Range(-1.2f, 1.2f);
            if ((flee && score > bestScore) || (!flee && score < bestScore))
            {
                best = i;
                bestScore = score;
            }
        }
        if (best >= 0) return best;
        return (currentTree + Random.Range(1, treeTrunks.Length)) % treeTrunks.Length;
    }

    private void AnimateWings()
    {
        bool flying = activity == Activity.Flying || activity == Activity.Fleeing;
        float flap = flying ? Mathf.Sin(Time.time * (activity == Activity.Fleeing ? 34f : 27f)) * 50f : 0f;
        if (leftWing != null) leftWing.localRotation = Quaternion.Euler(flap, 0f, -8f);
        if (rightWing != null) rightWing.localRotation = Quaternion.Euler(-flap, 0f, 8f);
        if (feet != null)
            for (int i = 0; i < feet.Length; i++)
                if (feet[i] != null) feet[i].localRotation = Quaternion.Euler(flying ? Mathf.Sin(Time.time * 25f + i) * 18f : 0f, 0f, 0f);
    }

    private static Bounds GetTrunkBounds(Transform trunk)
    {
        var renderer = trunk.GetComponent<Renderer>();
        if (renderer == null) renderer = trunk.GetComponentInChildren<Renderer>();
        return renderer != null ? renderer.bounds : new Bounds(trunk.position, new Vector3(0.7f, 3f, 0.7f));
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}

