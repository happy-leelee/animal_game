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
            if (global::EndingSequenceState.IsActive || global::OpeningCutscene.IsPlaying)
                return;

            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            if (viewCamera == null)
                return;

            Vector2 pointerPosition = Mouse.current.position.ReadValue();
            Ray pointerRay = viewCamera.ScreenPointToRay(pointerPosition);
            RaycastHit[] hits = Physics.RaycastAll(pointerRay, interactionDistance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            WorldClickable closestClickable = null;
            float closestDistance = float.PositiveInfinity;
            FieldDevicePickup closestPickup = null;
            float closestPickupDistance = float.PositiveInfinity;
            foreach (RaycastHit hit in hits)
            {
                WorldClickable clickable = hit.collider.GetComponentInParent<WorldClickable>();
                FieldDevicePickup pickup = hit.collider.GetComponentInParent<FieldDevicePickup>();
                if (pickup != null && hit.distance < closestPickupDistance)
                {
                    closestPickup = pickup;
                    closestPickupDistance = hit.distance;
                }
                if (clickable == null || hit.distance >= closestDistance)
                    continue;
                closestClickable = clickable;
                closestDistance = hit.distance;
            }
            // Pickups inside the wooden box must remain clickable through its broad toolbox hit collider.
            if (closestPickup != null)
                closestPickup.Interact();
            else if (closestClickable != null)
                closestClickable.Interact();
        }
    }
}
