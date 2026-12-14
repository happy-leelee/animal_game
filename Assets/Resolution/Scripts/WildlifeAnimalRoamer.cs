using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public sealed class WildlifeAnimalRoamer : MonoBehaviour
{
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Animator animator;
    [SerializeField] private string movementParameter;
    [SerializeField] private Vector2 roamCenter;
    [SerializeField] private Vector2 roamHalfSize = new Vector2(30f, 30f);
    [SerializeField] private float walkSpeed = 1.15f;
    [SerializeField] private float fleeSpeed = 2.4f;
    [SerializeField] private float alertDistance = 6f;
    [SerializeField] private float specialAnimationMinInterval = 5f;
    [SerializeField] private float specialAnimationMaxInterval = 20f;
    [SerializeField] private float specialAnimationMinDuration = 5f;
    [SerializeField] private float specialAnimationMaxDuration = 10f;

    private CharacterController controller;
    private AnimalBurrowBehavior burrow;
    private Terrain terrain;
    private Transform player;
    private Vector3 destination;
    private float verticalSpeed;
    private float blockedFor;
    private AnimationClip[] specialClips = System.Array.Empty<AnimationClip>();
    private float nextSpecialAnimationTime;
    private float specialAnimationEndTime;
    private bool playingSpecialAnimation;
    private Vector3 previousTravelDirection;
    private bool hasChosenDestination;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        burrow = GetComponent<AnimalBurrowBehavior>();
        if (visualRoot == null && transform.childCount > 0) visualRoot = transform.GetChild(0);
        if (animator == null && visualRoot != null) animator = visualRoot.GetComponentInChildren<Animator>();
        foreach (Terrain candidate in FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            if (candidate == null) continue;
            if (terrain == null || candidate.gameObject.name == "Nature Starter Kit2 Main Ground") terrain = candidate;
            if (candidate.gameObject.name == "Nature Starter Kit2 Main Ground") break;
        }
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null) player = playerObject.transform;
        CacheSpecialAnimations();
        ScheduleNextSpecialAnimation();
        roamCenter = new Vector2(transform.position.x, transform.position.z);
        ChooseDestination();
    }

    private void Update()
    {
        if (burrow != null && burrow.IsUsingBurrow) return;
        float playerDistance = player != null ? FlatDistance(transform.position, player.position) : float.MaxValue;
        bool fleeing = playerDistance < alertDistance;
        if (playingSpecialAnimation)
        {
            if (fleeing || Time.time >= specialAnimationEndTime) EndSpecialAnimation();
            else
            {
                HoldPositionOnGround();
                return;
            }
        }
        if (!fleeing && specialClips.Length > 0 && Time.time >= nextSpecialAnimationTime && BeginSpecialAnimation())
        {
            HoldPositionOnGround();
            return;
        }

        Vector3 direction = destination - transform.position;
        direction.y = 0f;
        if (fleeing)
        {
            direction = transform.position - player.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < .01f) direction = -transform.forward;
            destination = ClampToRoamArea(transform.position + direction.normalized * 5f);
        }
        else if (direction.magnitude < .5f)
        {
            ChooseDestination();
            direction = destination - transform.position;
            direction.y = 0f;
        }

        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction.normalized), 4f * Time.deltaTime);
        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
        Vector3 motion = direction.normalized * (fleeing ? fleeSpeed : walkSpeed);
        motion.y = verticalSpeed;
        Vector3 before = transform.position;
        Vector3 displacement = WildlifeSlice.ForestTreeCollisionGuard.ConstrainCharacterMotion(controller, motion * Time.deltaTime, 0.5f);
        controller.Move(displacement);
        float requested = new Vector2(displacement.x, displacement.z).magnitude;
        float travelled = Vector2.Distance(new Vector2(before.x, before.z), new Vector2(transform.position.x, transform.position.z));
        if (requested > .015f && travelled < requested * .2f)
        {
            blockedFor += Time.deltaTime;
            if (blockedFor > .45f) { blockedFor = 0f; ChooseDestination(); }
        }
        else blockedFor = 0f;

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.speed = 1f;
            if (!string.IsNullOrEmpty(movementParameter))
                animator.SetFloat(movementParameter, fleeing ? 1f : motion.sqrMagnitude > .15f ? .65f : .15f);
        }
    }

    private void LateUpdate()
    {
        if (visualRoot == null || terrain == null || (burrow != null && burrow.IsUsingBurrow)) return;
        Vector3 local = terrain.transform.InverseTransformPoint(visualRoot.position);
        Vector3 terrainSize = terrain.terrainData.size;
        float terrainHeight = terrain.terrainData.GetInterpolatedHeight(
            Mathf.Clamp01(local.x / terrainSize.x), Mathf.Clamp01(local.z / terrainSize.z));
        float groundY = terrain.transform.TransformPoint(new Vector3(local.x, terrainHeight, local.z)).y;
        float lowestY = float.PositiveInfinity;
        foreach (Renderer renderer in visualRoot.GetComponentsInChildren<Renderer>())
            if (renderer != null && renderer.enabled) lowestY = Mathf.Min(lowestY, renderer.bounds.min.y);
        if (!float.IsInfinity(lowestY))
            visualRoot.position += Vector3.up * Mathf.Clamp(groundY + .008f - lowestY, -.12f, .12f);
    }

    private void ChooseDestination()
    {
        Vector3 current = transform.position;
        if (hasChosenDestination)
        {
            Vector3 oldDirection = destination - current;
            oldDirection.y = 0f;
            if (oldDirection.sqrMagnitude > .01f) previousTravelDirection = oldDirection.normalized;
        }

        for (int attempt = 0; attempt < 16; attempt++)
        {
            Vector2 randomDirection = Random.insideUnitCircle.normalized;
            Vector3 candidate = ClampToRoamArea(current + new Vector3(randomDirection.x, 0f, randomDirection.y) * Random.Range(8f, 24f));
            Vector3 newDirection = candidate - current;
            newDirection.y = 0f;
            if (newDirection.magnitude < 6f) continue;
            if (previousTravelDirection.sqrMagnitude > .01f && Vector3.Dot(newDirection.normalized, previousTravelDirection) < -.35f) continue;
            destination = candidate;
            previousTravelDirection = newDirection.normalized;
            hasChosenDestination = true;
            return;
        }

        destination = ClampToRoamArea(new Vector3(
            Random.Range(roamCenter.x - roamHalfSize.x, roamCenter.x + roamHalfSize.x),
            current.y,
            Random.Range(roamCenter.y - roamHalfSize.y, roamCenter.y + roamHalfSize.y)));
        Vector3 fallbackDirection = destination - current;
        fallbackDirection.y = 0f;
        if (fallbackDirection.sqrMagnitude > .01f) previousTravelDirection = fallbackDirection.normalized;
        hasChosenDestination = true;
    }

    private Vector3 ClampToRoamArea(Vector3 point)
    {
        point.x = Mathf.Clamp(point.x, roamCenter.x - roamHalfSize.x, roamCenter.x + roamHalfSize.x);
        point.z = Mathf.Clamp(point.z, roamCenter.y - roamHalfSize.y, roamCenter.y + roamHalfSize.y);
        point.y = transform.position.y;
        return point;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    private void CacheSpecialAnimations()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        specialClips = System.Array.FindAll(animator.runtimeAnimatorController.animationClips, clip => clip != null &&
            (clip.name.IndexOf("rabbit", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
             clip.name.IndexOf("fox", System.StringComparison.OrdinalIgnoreCase) >= 0));
    }

    private bool BeginSpecialAnimation()
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return false;
        AnimationClip clip = specialClips[Random.Range(0, specialClips.Length)];
        float duration = Random.Range(specialAnimationMinDuration, specialAnimationMaxDuration);
        float clipSpeed = Mathf.Max(.01f, clip.length / duration);
        animator.speed = clipSpeed;
        animator.CrossFadeInFixedTime("Base Layer." + clip.name, .12f, 0, 0f);
        Debug.Log($"Weasel animation: {clip.name} for {duration:F1} seconds.", this);
        playingSpecialAnimation = true;
        specialAnimationEndTime = Time.time + duration;
        return true;
    }

    private void EndSpecialAnimation()
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.speed = 1f;
            animator.CrossFadeInFixedTime("Base Layer.Weasel Motion", .15f, 0, 0f);
        }
        Debug.Log("Weasel animation: returning to walk.", this);
        playingSpecialAnimation = false;
        ScheduleNextSpecialAnimation();
    }

    private void ScheduleNextSpecialAnimation()
    {
        nextSpecialAnimationTime = Time.time + Random.Range(specialAnimationMinInterval, specialAnimationMaxInterval);
    }

    private void HoldPositionOnGround()
    {
        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
        controller.Move(Vector3.up * verticalSpeed * Time.deltaTime);
    }
}
