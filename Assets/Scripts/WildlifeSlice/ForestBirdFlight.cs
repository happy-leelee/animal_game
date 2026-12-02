using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Visible looping bird used to make the forest scene easy to inspect during development.</summary>
    public sealed class ForestBirdFlight : MonoBehaviour
    {
        [SerializeField] private Vector3 orbitCenter = new Vector3(0f, 3.4f, 1f);
        [SerializeField] private float orbitRadius = 5.5f;
        [SerializeField] private float angularSpeed = 0.48f;
        [SerializeField] private float bobHeight = 0.28f;
        [SerializeField] private float modelScale = 3.2f;
        private DayOneFlowController flow;
        private Camera viewCamera;
        private float angle = -Mathf.PI * 0.5f;
        private bool markedVisible;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            viewCamera = Camera.main;
            transform.localScale *= modelScale;
            HidePerchBranch();
            UpdateFlightPose();
        }

        private void Update()
        {
            angle = Mathf.Repeat(angle + angularSpeed * Time.deltaTime, Mathf.PI * 2f);
            UpdateFlightPose();
            if (markedVisible || viewCamera == null)
                return;
            Vector3 viewport = viewCamera.WorldToViewportPoint(transform.position);
            if (viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f)
            {
                markedVisible = true;
                flow.MarkFlybySeen();
            }
        }

        private void UpdateFlightPose()
        {
            float bob = Mathf.Sin(Time.time * 2.2f) * bobHeight;
            transform.position = orbitCenter + new Vector3(Mathf.Cos(angle) * orbitRadius, bob, Mathf.Sin(angle) * orbitRadius);
            Vector3 direction = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        private void HidePerchBranch()
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
                if (child.name.ToLowerInvariant().Contains("branch"))
                    child.gameObject.SetActive(false);
        }
    }
}
