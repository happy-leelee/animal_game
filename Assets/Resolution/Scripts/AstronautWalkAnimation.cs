using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class AstronautWalkAnimation : MonoBehaviour
{
    [SerializeField, Range(5f, 40f)] private float legSwingDegrees = 23f;
    [SerializeField, Min(0.1f)] private float strideLength = 2.65f;
    [SerializeField, Min(0f)] private float bootSwingMultiplier = 0.45f;
    [SerializeField, Range(0f, 1f)] private float armSwingMultiplier = 0.62f;
    [SerializeField, Min(0f)] private float bodyBobHeight = 0.025f;

    private CharacterController controller;
    private Transform leftLeg, rightLeg, leftBoot, rightBoot, leftArm, rightArm, suit;
    private Quaternion leftLegRest, rightLegRest, leftBootRest, rightBootRest, leftArmRest, rightArmRest;
    private Vector3 suitRestPosition;
    private float phase, movementBlend;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        suit = transform.Find("Astronaut Suit");
        if (suit == null) suit = transform;
        leftLeg = FindChild("Left leg"); rightLeg = FindChild("Right leg");
        leftBoot = FindChild("Left boot"); rightBoot = FindChild("Right boot");
        leftArm = FindChild("Left upper arm"); rightArm = FindChild("Right upper arm");
        if (leftLeg != null) leftLegRest = leftLeg.localRotation;
        if (rightLeg != null) rightLegRest = rightLeg.localRotation;
        if (leftBoot != null) leftBootRest = leftBoot.localRotation;
        if (rightBoot != null) rightBootRest = rightBoot.localRotation;
        if (leftArm != null) leftArmRest = leftArm.localRotation;
        if (rightArm != null) rightArmRest = rightArm.localRotation;
        if (suit != null) suitRestPosition = suit.localPosition;
    }

    private Transform FindChild(string targetName)
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
            if (child.name == targetName) return child;
        return null;
    }

    private void Update()
    {
        Vector3 velocity = controller != null ? controller.velocity : Vector3.zero;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        float targetBlend = Mathf.Clamp01(speed / 2.8f);
        movementBlend = Mathf.MoveTowards(movementBlend, targetBlend, Time.deltaTime * (targetBlend > movementBlend ? 5f : 3.5f));
        if (speed > 0.05f) phase += (speed / strideLength) * Mathf.PI * 2f * Time.deltaTime;

        float stride = Mathf.Sin(phase) * legSwingDegrees * movementBlend;
        SetRotation(leftLeg, leftLegRest, stride);
        SetRotation(rightLeg, rightLegRest, -stride);
        SetRotation(leftBoot, leftBootRest, -stride * bootSwingMultiplier);
        SetRotation(rightBoot, rightBootRest, stride * bootSwingMultiplier);
        SetRotation(leftArm, leftArmRest, -stride * armSwingMultiplier);
        SetRotation(rightArm, rightArmRest, stride * armSwingMultiplier);
        if (suit != null)
            suit.localPosition = suitRestPosition + Vector3.up * (Mathf.Abs(Mathf.Sin(phase * 2f)) * bodyBobHeight * movementBlend);
    }

    private static void SetRotation(Transform part, Quaternion rest, float angle)
    {
        if (part != null) part.localRotation = rest * Quaternion.Euler(angle, 0f, 0f);
    }
}