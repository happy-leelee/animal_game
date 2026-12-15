using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WildlifeSlice
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ArrowKeyFirstPersonController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 3.5f;
        [SerializeField] private float mouseLookSensitivity = 0.12f;
        [SerializeField] private float minimumLookPitch = -75f;
        [SerializeField] private float maximumLookPitch = 75f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float recoveryHeight = -12f;

        private CharacterController characterController;
        private float verticalVelocity;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private Transform viewTransform;
        private float lookPitch;
        private static bool controlsPaused;

        public static void SetControlsPaused(bool paused)
        {
            controlsPaused = paused;
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            Camera playerCamera = GetComponentInChildren<Camera>();
            if (playerCamera != null)
            {
                viewTransform = playerCamera.transform;
                float initialPitch = viewTransform.localEulerAngles.x;
                lookPitch = initialPitch > 180f ? initialPitch - 360f : initialPitch;
            }
            CreateViewControlHint();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            controlsPaused = false;
        }

        private void Start()
        {
            PlaceAtClearGround();
        }

        private void PlaceAtClearGround()
        {
            Terrain ground = null;
            foreach (Terrain candidate in FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.gameObject.name == "Nature Starter Kit2 Main Ground")
                {
                    ground = candidate;
                    break;
                }
                if (ground == null) ground = candidate;
            }
            if (ground == null) return;

            Physics.SyncTransforms();
            Vector3 start = transform.position;
            Vector3[] offsets = {
                Vector3.zero, new Vector3(2f, 0f, 0f), new Vector3(-2f, 0f, 0f),
                new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, -2f),
                new Vector3(3f, 0f, 3f), new Vector3(-3f, 0f, 3f),
                new Vector3(3f, 0f, -3f), new Vector3(-3f, 0f, -3f),
                new Vector3(5f, 0f, 0f), new Vector3(-5f, 0f, 0f),
                new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, -5f)
            };

            foreach (Vector3 offset in offsets)
            {
                Vector3 candidate = start + offset;
                candidate.y = ground.SampleHeight(candidate) + ground.transform.position.y + 0.03f;
                float radius = Mathf.Max(0.2f, characterController.radius * 0.8f);
                float height = Mathf.Max(characterController.height, radius * 2f);
                Vector3 bottom = candidate + Vector3.up * radius;
                Vector3 top = candidate + Vector3.up * (height - radius);
                bool blocked = false;
                foreach (Collider obstacle in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (obstacle == null || obstacle == characterController || obstacle.transform.IsChildOf(transform)) continue;
                    if (obstacle is TerrainCollider) continue;
                    blocked = true;
                    break;
                }
                if (blocked) continue;

                characterController.enabled = false;
                transform.position = candidate;
                characterController.enabled = true;
                spawnPosition = candidate;
                return;
            }
        }

        private static void CreateViewControlHint()
        {
            Canvas canvas = WildlifeUI.EnsureCanvas();
            GameObject panel = WildlifeUI.CreatePanel(canvas.transform, "View Control Hint",
                new Vector2(470f, 48f), new Vector2(0f, 34f), new Color(0.015f, 0.035f, 0.045f, 0.68f));
            Image background = panel.GetComponent<Image>();
            if (background != null) background.raycastTarget = false;

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 34f);

            WildlifeUI.CreateText(panel.transform, "View Control Hint Text",
                "시점 조작: 마우스를 움직이세요", 17,
                new Color(0.86f, 0.93f, 0.91f), TextAnchor.MiddleCenter,
                new Vector2(450f, 42f), Vector2.zero);
        }

        private void Update()
        {
            if (global::OpeningCutscene.IsPlaying)
                return;

            if (transform.position.y < recoveryHeight)
            {
                characterController.enabled = false;
                transform.SetPositionAndRotation(spawnPosition, spawnRotation);
                characterController.enabled = true;
                verticalVelocity = 0f;
            }

            if (controlsPaused || FieldEvidenceBook.IsOpen || ExplorerHud.IsExpanded ||
                FieldGuideExperienceUI.IsOpen || FieldObservationUI.IsOpen || ObservationUI.IsOpen ||
                BinocularObservation.IsCapturePaused)
                return;

            Keyboard keyboard = Keyboard.current;
            if (Mouse.current != null && viewTransform != null)
            {
                Vector2 mouseDelta = Mouse.current.delta.ReadValue();
                transform.Rotate(0f, mouseDelta.x * mouseLookSensitivity, 0f, Space.Self);
                lookPitch = Mathf.Clamp(lookPitch - mouseDelta.y * mouseLookSensitivity,
                    minimumLookPitch, maximumLookPitch);
                viewTransform.localRotation = Quaternion.Euler(lookPitch, 0f, 0f);
            }

            if (keyboard == null || BinocularObservation.IsActive)
                return;

            float forward = 0f;
            if (keyboard.upArrowKey.isPressed) forward += 1f;
            if (keyboard.downArrowKey.isPressed) forward -= 1f;

            float sideways = 0f;
            if (keyboard.rightArrowKey.isPressed) sideways += 1f;
            if (keyboard.leftArrowKey.isPressed) sideways -= 1f;

            if (characterController.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = (transform.forward * forward + transform.right * sideways) * moveSpeed;
            velocity = Vector3.ClampMagnitude(velocity, moveSpeed);
            velocity.y = verticalVelocity;
            Vector3 movement = velocity * Time.deltaTime;
            movement = WildlifeSlice.ForestTreeCollisionGuard.ConstrainCharacterMotion(characterController, movement);
            characterController.Move(movement);
        }
    }
}
