using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Places the two physical field devices inside the lab toolbox.</summary>
    [ExecuteAlways]
    public sealed class LabEquipmentPickupSpawner : MonoBehaviour
    {
        private DayOneFlowController flow;
        private FieldDevicePickup cameraPickup;
        private FieldDevicePickup recorderPickup;
        private bool subscribedToFlow;

        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                ActivateRuntimeSpawner();
                return;
            }

#if UNITY_EDITOR
            cameraPickup = EnsurePickup(FieldDeviceDefinition.Load(FieldDevice.Camera));
            recorderPickup = EnsurePickup(FieldDeviceDefinition.Load(FieldDevice.AudioRecorder));
            if (cameraPickup != null || recorderPickup != null)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }

        private void Start()
        {
            if (Application.isPlaying)
                ActivateRuntimeSpawner();
        }

        private void OnDisable()
        {
            if (flow != null && subscribedToFlow)
                flow.StateChanged -= Refresh;
            subscribedToFlow = false;
        }

        private void ActivateRuntimeSpawner()
        {
            flow = DayOneFlowController.EnsureInstance();
            cameraPickup = EnsurePickup(FieldDeviceDefinition.Load(FieldDevice.Camera));
            recorderPickup = EnsurePickup(FieldDeviceDefinition.Load(FieldDevice.AudioRecorder));
            if (!subscribedToFlow)
            {
                flow.StateChanged += Refresh;
                subscribedToFlow = true;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (flow != null && subscribedToFlow)
                flow.StateChanged -= Refresh;
            subscribedToFlow = false;
        }

        private FieldDevicePickup EnsurePickup(FieldDeviceDefinition definition)
        {
            if (definition == null)
            {
                Debug.LogError("A field device definition is missing from Resources/FieldEquipment.");
                return null;
            }

            GameObject model = Resources.Load<GameObject>(definition.modelResourcePath);
            if (model == null)
            {
                Debug.LogError($"Could not load field equipment model at Resources/{definition.modelResourcePath}.obj");
                return null;
            }

            string pickupName = definition.displayName + " Pickup";
            Transform existing = transform.Find(pickupName);
            GameObject pickup = existing != null ? existing.gameObject : new GameObject(pickupName);
            if (existing == null)
                pickup.transform.SetParent(transform, false);

            pickup.SetActive(true);
            pickup.transform.localPosition = definition.pickupPosition;
            pickup.transform.localRotation = Quaternion.Euler(definition.pickupEulerAngles);
            float parentScale = Mathf.Max(0.001f, transform.lossyScale.x);
            pickup.transform.localScale = Vector3.one * (definition.pickupScale / parentScale);

            Transform visual = pickup.transform.Find(definition.displayName + " Model");
            if (visual == null || !HasUsableModel(visual.gameObject))
            {
                if (visual != null)
                    RemoveVisual(visual.gameObject);

                GameObject modelInstance = Instantiate(model, pickup.transform, false);
                modelInstance.name = definition.displayName + " Model";
                modelInstance.transform.localPosition = Vector3.zero;
                modelInstance.transform.localRotation = Quaternion.identity;
            }
            else
            {
                visual.gameObject.SetActive(true);
            }

            BoxCollider collider = pickup.GetComponent<BoxCollider>();
            if (collider == null) collider = pickup.AddComponent<BoxCollider>();
            collider.size = definition.pickupColliderSize;
            FieldDevicePickup pickupInteraction = pickup.GetComponent<FieldDevicePickup>();
            if (pickupInteraction == null) pickupInteraction = pickup.AddComponent<FieldDevicePickup>();
            pickupInteraction.Initialize(definition);
            return pickupInteraction;
        }

        private static bool HasUsableModel(GameObject modelRoot)
        {
            MeshFilter[] meshFilters = modelRoot.GetComponentsInChildren<MeshFilter>(true);
            bool hasMesh = false;
            foreach (MeshFilter meshFilter in meshFilters)
            {
                if (meshFilter.sharedMesh != null)
                {
                    hasMesh = true;
                    break;
                }
            }
            if (!hasMesh)
                return false;

            foreach (Renderer renderer in modelRoot.GetComponentsInChildren<Renderer>(true))
                foreach (Material material in renderer.sharedMaterials)
                    if (material == null)
                        return false;

            return true;
        }

        private static void RemoveVisual(GameObject visual)
        {
            if (Application.isPlaying)
                Destroy(visual);
            else
                DestroyImmediate(visual);
        }

        private void Refresh()
        {
            if (flow == null) return;
            if (cameraPickup != null)
                cameraPickup.gameObject.SetActive(!flow.HasCamera && !flow.CameraInstalled);
            if (recorderPickup != null)
                recorderPickup.gameObject.SetActive(!flow.HasRecorder && !flow.RecorderInstalled);
        }
    }
}
