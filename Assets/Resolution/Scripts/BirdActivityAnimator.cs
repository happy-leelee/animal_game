using System;
using UnityEngine;
using WildlifeSlice;

/// <summary>Cycles a bird's imported animation states and pauses to rest at random intervals.</summary>
[DisallowMultipleComponent]
public sealed class BirdActivityAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private BirdController flightController;
    [SerializeField] private string restingStateName;
    [SerializeField] private string[] activityStateNames = Array.Empty<string>();
    [SerializeField, Min(1f)] private float minimumActivitySeconds = 5f;
    [SerializeField, Min(1f)] private float maximumActivitySeconds = 15f;
    [SerializeField, Min(1f)] private float restDurationSeconds = 10f;
    [SerializeField, Min(0f)] private float crossFadeSeconds = .18f;

    private float nextRestAt;
    private float restUntil;
    private int lastActivityIndex = -1;
    private bool resting;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (flightController == null) flightController = GetComponent<BirdController>();
    }

    private void OnEnable()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.speed = 1f;
        resting = false;
        PlayNextActivity();
        ScheduleRest();
    }

    private void Update()
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            return;

        if (flightController != null && (flightController.State == BirdController.BirdState.Takeoff ||
            flightController.State == BirdController.BirdState.Flying || flightController.State == BirdController.BirdState.Landing))
        {
            resting = false;
            return;
        }

        if (!resting && Time.time >= nextRestAt)
        {
            resting = true;
            restUntil = Time.time + restDurationSeconds;
            bool sameActivityAndRest = activityStateNames != null && activityStateNames.Length == 1 &&
                                       string.Equals(activityStateNames[0], restingStateName, StringComparison.Ordinal);
            if (!sameActivityAndRest && !string.IsNullOrWhiteSpace(restingStateName) && HasState(restingStateName))
                animator.CrossFadeInFixedTime("Base Layer." + restingStateName, crossFadeSeconds, 0, 0f);
            else
                animator.speed = 0f;
            return;
        }

        if (resting && Time.time >= restUntil)
        {
            resting = false;
            animator.speed = 1f;
            PlayNextActivity();
            ScheduleRest();
        }
    }

    private void PlayNextActivity()
    {
        if (animator == null || activityStateNames == null || activityStateNames.Length == 0)
            return;

        int index = UnityEngine.Random.Range(0, activityStateNames.Length);
        if (activityStateNames.Length > 1 && index == lastActivityIndex)
            index = (index + UnityEngine.Random.Range(1, activityStateNames.Length)) % activityStateNames.Length;
        lastActivityIndex = index;
        string stateName = activityStateNames[index];
        if (!string.IsNullOrWhiteSpace(stateName) && HasState(stateName))
            animator.CrossFadeInFixedTime("Base Layer." + stateName, crossFadeSeconds, 0, 0f);
    }

    private void ScheduleRest()
    {
        nextRestAt = Time.time + UnityEngine.Random.Range(
            Mathf.Min(minimumActivitySeconds, maximumActivitySeconds),
            Mathf.Max(minimumActivitySeconds, maximumActivitySeconds));
    }

    private bool HasState(string stateName)
    {
        return animator != null && animator.HasState(0, Animator.StringToHash("Base Layer." + stateName));
    }
}
