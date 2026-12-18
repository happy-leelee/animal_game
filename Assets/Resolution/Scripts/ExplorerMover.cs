using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class ExplorerMover : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 3.15f;
    [SerializeField] private float turnSpeed = 12f;
    [SerializeField] private float gravity = -22f;
    private CharacterController controller;
    private float verticalVelocity;

    public float MoveSpeed { get => moveSpeed; set => moveSpeed = Mathf.Max(0f, value); }

    private void Awake() { controller = GetComponent<CharacterController>(); }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        Vector2 input = Vector2.zero;
        bool controlsBlocked = FieldEvidenceBook.IsOpen || ExplorerHud.IsExpanded || ObservationUI.IsOpen ||
            FieldObservationUI.IsOpen || OpeningCutscene.IsPlaying || BinocularObservation.IsActive ||
            BinocularObservation.IsCapturePaused || FieldGuideExperienceUI.IsOpen || FieldGuidePresentation.IsGuideOpen;
        if (!controlsBlocked)
        {
            if (keyboard.wKey.isPressed) input.y += 1f;
            if (keyboard.sKey.isPressed) input.y -= 1f;
            if (keyboard.dKey.isPressed) input.x += 1f;
            if (keyboard.aKey.isPressed) input.x -= 1f;
        }

        input = Vector2.ClampMagnitude(input, 1f);
        Camera cam = Camera.main;
        Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 right = cam != null ? cam.transform.right : transform.right;
        right.y = 0f;
        right.Normalize();
        Vector3 direction = forward * input.y + right * input.x;

        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        Vector3 motion = direction * moveSpeed;
        motion.y = verticalVelocity;
        Vector3 movement = WildlifeSlice.ForestTreeCollisionGuard.ConstrainCharacterMotion(controller, motion * Time.deltaTime);
        controller.Move(movement);
    }
}
