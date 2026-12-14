using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class RaccoonDogRoamer : MonoBehaviour
{
    [SerializeField] private Transform head;
    [SerializeField] private Transform tail;
    [SerializeField] private Transform body;
    [SerializeField] private Animator animator;
    [SerializeField] private Vector2 roamCenter = new Vector2(8f, -3f);
    [SerializeField] private Vector2 roamHalfSize = new Vector2(5.5f, 6.5f);
    [SerializeField] private float slowWalkSpeed = 0.65f;
    [SerializeField] private float briskWalkSpeed = 1.45f;
    [SerializeField] private float fleeSpeed = 3.2f;
    [SerializeField] private float alertDistance = 8.5f;
    [SerializeField] private float specialAnimationMinInterval = 5f;
    [SerializeField] private float specialAnimationMaxInterval = 20f;
    [SerializeField] private float specialAnimationMinDuration = 5f;
    [SerializeField] private float specialAnimationMaxDuration = 10f;

    private CharacterController controller;
    private Transform player;
    private Vector3 destination;
    private float speed;
    private float nextPaceChange;
    private float sniffUntil;
    private float verticalSpeed;
    private bool sniffing;
    private bool fleeing;
    private Vector3 bodyStart;
    private Vector3 headStart;
    private Transform visualRoot;
    private Terrain groundTerrain;
    private AnimalBurrowBehavior burrowBehavior;
    private float blockedDuration;
    private AnimationClip[] specialClips = System.Array.Empty<AnimationClip>();
    private float nextSpecialAnimationTime;
    private float specialAnimationEndTime;
    private bool playingSpecialAnimation;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        visualRoot = transform.Find("Raccoon Dog • Imported Meshy Model");
        burrowBehavior = GetComponent<AnimalBurrowBehavior>();
        foreach (Terrain terrain in FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            if (terrain == null) continue;
            if (groundTerrain == null || terrain.gameObject.name == "Nature Starter Kit2 Main Ground") groundTerrain = terrain;
            if (terrain.gameObject.name == "Nature Starter Kit2 Main Ground") break;
        }
        var playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null) player = playerObject.transform;
        if (body != null) bodyStart = body.localPosition;
        if (head != null) headStart = head.localPosition;
        CacheSpecialAnimations();
        ScheduleNextSpecialAnimation();
        ChooseDestination();
        ChoosePace();
    }

    private void Update()
    {
        if (burrowBehavior != null && burrowBehavior.IsUsingBurrow) return;
        float playerDistance = player != null ? FlatDistance(transform.position, player.position) : float.MaxValue;
if (playerDistance <= alertDistance)
        {
            fleeing = true;
            sniffing = false;
            var away = transform.position - player.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            destination = ClampToRoamArea(transform.position + away.normalized * 7f);
        }
        else if (fleeing && playerDistance > alertDistance + 3f)
        {
            fleeing = false;
            ChooseDestination();
            sniffUntil = Time.time + Random.Range(0.8f, 1.8f);
            sniffing = true;
        }

        if (playingSpecialAnimation)
        {
            if (fleeing || Time.time >= specialAnimationEndTime) EndSpecialAnimation();
            else
            {
                Animate(0f, false);
                HoldPositionOnGround();
                return;
            }
        }
        if (!fleeing && specialClips.Length > 0 && Time.time >= nextSpecialAnimationTime && BeginSpecialAnimation())
        {
            Animate(0f, false);
            HoldPositionOnGround();
            return;
        }

        if (sniffing && !fleeing)
        {
            Animate(0f, false);
            if (Time.time >= sniffUntil)
            {
                sniffing = false;
                ChooseDestination();
                ChoosePace();
            }
            return;
        }

        Vector3 direction = destination - transform.position;
        direction.y = 0f;
        if (!fleeing && direction.magnitude < 0.42f)
        {
            sniffing = true;
            sniffUntil = Time.time + Random.Range(1.6f, 3.5f);
            Animate(0f, false);
            return;
        }

        if (!fleeing && Time.time >= nextPaceChange)
            ChoosePace();

        if (direction.sqrMagnitude > 0.001f)
        {
            direction.Normalize();
            var wanted = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, wanted, (fleeing ? 8f : 3.5f) * Time.deltaTime);
        }

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
        float currentSpeed = fleeing ? fleeSpeed : speed;
        Vector3 motion = (direction.normalized * currentSpeed) + Vector3.up * verticalSpeed;
        Vector3 movement = WildlifeSlice.ForestTreeCollisionGuard.ConstrainCharacterMotion(controller, motion * Time.deltaTime, 0.5f);
        Vector3 beforeMove = transform.position;
        controller.Move(movement);
        float requestedDistance = new Vector2(movement.x, movement.z).magnitude;
        float travelledDistance = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(beforeMove.x, beforeMove.z));
        if (requestedDistance > 0.015f && travelledDistance < requestedDistance * 0.2f)
        {
            blockedDuration += Time.deltaTime;
            if (blockedDuration >= 0.45f)
            {
                blockedDuration = 0f;
                if (!fleeing) ChooseDestination();
                else destination = ClampToRoamArea(transform.position - direction * 5f);
            }
        }
        else blockedDuration = 0f;
        Animate(currentSpeed, fleeing);
    }

    private void LateUpdate()
    {
        if (visualRoot == null || groundTerrain == null || (burrowBehavior != null && burrowBehavior.IsUsingBurrow)) return;
        float groundY = groundTerrain.SampleHeight(visualRoot.position) + groundTerrain.transform.position.y;
        float lowestY = float.PositiveInfinity;
        foreach (Renderer renderer in visualRoot.GetComponentsInChildren<Renderer>())
            if (renderer != null && renderer.enabled) lowestY = Mathf.Min(lowestY, renderer.bounds.min.y);
        if (!float.IsInfinity(lowestY))
            visualRoot.position += Vector3.up * Mathf.Clamp(groundY + 0.008f - lowestY, -0.12f, 0.12f);
    }

    private void ChooseDestination()
    {
        destination = ClampToRoamArea(new Vector3(
            Random.Range(roamCenter.x - roamHalfSize.x, roamCenter.x + roamHalfSize.x),
            transform.position.y,
            Random.Range(roamCenter.y - roamHalfSize.y, roamCenter.y + roamHalfSize.y)));
    }

    private void ChoosePace()
    {
        speed = Random.value < 0.48f ? slowWalkSpeed : briskWalkSpeed;
        nextPaceChange = Time.time + Random.Range(2.2f, 4.8f);
    }

    private Vector3 ClampToRoamArea(Vector3 point)
    {
        point.x = Mathf.Clamp(point.x, roamCenter.x - roamHalfSize.x, roamCenter.x + roamHalfSize.x);
        point.z = Mathf.Clamp(point.z, roamCenter.y - roamHalfSize.y, roamCenter.y + roamHalfSize.y);
        point.y = transform.position.y;
        return point;
    }

    private void Animate(float moveSpeed, bool scared)
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            // The Animator blend tree uses 0 = idle, 1 = walk, and 2 = flee/run.
            float locomotion = moveSpeed <= 0.05f ? 0f : scared ? 2f : 1f;
            animator.SetFloat("MoveSpeed", locomotion, 0.12f, Time.deltaTime);
            animator.SetBool("Fleeing", scared);
        }

        float step = moveSpeed > 0.05f ? Mathf.Sin(Time.time * (scared ? 17f : 10f)) : 0f;
        if (body != null)
        {
            var bob = moveSpeed > 0.05f ? Mathf.Abs(step) * 0.035f : 0f;
            body.localPosition = bodyStart + Vector3.up * bob;
        }
        if (head != null)
        {
            float sniffDip = !scared && moveSpeed < 0.05f ? Mathf.Abs(Mathf.Sin(Time.time * 4.2f)) * 0.13f : 0f;
            head.localPosition = headStart + Vector3.down * sniffDip + Vector3.up * (moveSpeed > 0.05f ? Mathf.Sin(Time.time * 5f) * 0.018f : 0f);
            if (scared && player != null)
            {
                Vector3 toPlayer = player.position - head.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                {
                    float angle = Vector3.SignedAngle(transform.forward, toPlayer.normalized, Vector3.up);
                    head.localRotation = Quaternion.Slerp(head.localRotation,
                        Quaternion.Euler(0f, Mathf.Clamp(angle, -42f, 42f), 0f), 5f * Time.deltaTime);
                }
            }
            else head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.identity, 5f * Time.deltaTime);
        }
        if (tail != null)
        {
            float sway = Mathf.Sin(Time.time * (scared ? 9f : 3.2f)) * (scared ? 16f : 9f);
            tail.localRotation = Quaternion.Euler(scared ? 22f : 8f, sway, 0f);
        }
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void CacheSpecialAnimations()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        specialClips = System.Array.FindAll(animator.runtimeAnimatorController.animationClips, clip => clip != null &&
            (clip.name.IndexOf("_sit", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
             clip.name.IndexOf("xiuwen", System.StringComparison.OrdinalIgnoreCase) >= 0));
    }

    private bool BeginSpecialAnimation()
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return false;
        AnimationClip clip = specialClips[Random.Range(0, specialClips.Length)];
        float duration = Random.Range(specialAnimationMinDuration, specialAnimationMaxDuration);
        animator.speed = Mathf.Max(.01f, clip.length / duration);
        animator.CrossFadeInFixedTime("Base Layer." + clip.name, .12f, 0, 0f);
        Debug.Log($"Raccoon dog animation: {clip.name} for {duration:F1} seconds.", this);
        playingSpecialAnimation = true;
        specialAnimationEndTime = Time.time + duration;
        return true;
    }

    private void EndSpecialAnimation()
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.speed = 1f;
            animator.CrossFadeInFixedTime("Base Layer.Idle Walk Run", .15f, 0, 0f);
        }
        Debug.Log("Raccoon dog animation: returning to roaming.", this);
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

