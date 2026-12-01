using UnityEngine;
using UnityEngine.InputSystem;

namespace WildlifeSlice
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ArrowKeyFirstPersonController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 3.5f;
        [SerializeField] private float turnSpeed = 90f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float recoveryHeight = -12f;

        private CharacterController characterController;
        private float verticalVelocity;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private static bool controlsPaused;

        public static void SetControlsPaused(bool paused)
        {
            controlsPaused = paused;
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            controlsPaused = false;
        }

        private void Update()
        {
            if (transform.position.y < recoveryHeight)
            {
                characterController.enabled = false;
                transform.SetPositionAndRotation(spawnPosition, spawnRotation);
                characterController.enabled = true;
                verticalVelocity = 0f;
            }

            if (controlsPaused || Keyboard.current == null)
                return;

            Keyboard keyboard = Keyboard.current;
            float forward = 0f;
            if (keyboard.upArrowKey.isPressed) forward += 1f;
            if (keyboard.downArrowKey.isPressed) forward -= 1f;

            float turn = 0f;
            if (keyboard.rightArrowKey.isPressed) turn += 1f;
            if (keyboard.leftArrowKey.isPressed) turn -= 1f;

            transform.Rotate(0f, turn * turnSpeed * Time.deltaTime, 0f, Space.Self);

            if (characterController.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = transform.forward * (forward * moveSpeed);
            velocity.y = verticalVelocity;
            characterController.Move(velocity * Time.deltaTime);
        }
    }
}
