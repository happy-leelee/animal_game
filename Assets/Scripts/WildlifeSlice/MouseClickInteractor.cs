using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace WildlifeSlice
{
    public sealed class MouseClickInteractor : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private float interactionDistance = 12f;

        private void Awake()
        {
            if (viewCamera == null)
                viewCamera = GetComponentInChildren<Camera>();
        }

        private void Update()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            if (viewCamera == null)
                return;

            Vector2 pointerPosition = Mouse.current.position.ReadValue();
            Ray pointerRay = viewCamera.ScreenPointToRay(pointerPosition);
            if (Physics.Raycast(pointerRay, out RaycastHit hit, interactionDistance))
            {
                WorldClickable clickable = hit.collider.GetComponentInParent<WorldClickable>();
                if (clickable != null)
                    clickable.Interact();
            }
        }
    }
}
