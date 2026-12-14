using UnityEngine;

namespace WildlifeSlice
{
    public sealed class ForestTreeDeviceMount : WorldClickable
    {
        [SerializeField] public string stableTreeId;
        [SerializeField, Min(0.1f)] private float trunkColliderRadius = 1.15f;
        [SerializeField, Min(1f)] private float trunkColliderHeight = 5.5f;
        [SerializeField, Min(0f)] private float trunkColliderCenterHeight = 2.75f;
        private DayOneFlowController flow;

        private void Awake()
        {
            AttachTreeMeshToGround();
            ConfigureTrunkCollider();
        }

        private void AttachTreeMeshToGround()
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

            float groundY = ground.SampleHeight(transform.position) + ground.transform.position.y;
            float lowestMeshY = float.PositiveInfinity;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                if (renderer != null && renderer.enabled) lowestMeshY = Mathf.Min(lowestMeshY, renderer.bounds.min.y);

            if (!float.IsInfinity(lowestMeshY))
                transform.position += Vector3.up * (groundY - lowestMeshY);
        }

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            foreach (FieldDevice device in flow.GetInstalledDevicesAtTree(stableTreeId))
                CreateInstalledDevice(device);
        }

        public override void Interact()
        {
            if (flow == null) flow = DayOneFlowController.EnsureInstance();
            if (!flow.TryInstallSelectedDevice(stableTreeId, out FieldDevice device))
            {
                ForestDeviceSelector selector = FindAnyObjectByType<ForestDeviceSelector>();
                if (selector != null)
                    selector.ShowMessage(flow.SelectedDevice.HasValue ? "이 나무에는 이미 같은 장비가 설치되어 있습니다." : "먼저 장비를 선택하세요.");
                return;
            }
            CreateInstalledDevice(device);
        }

        private void CreateInstalledDevice(FieldDevice device)
        {
            GameObject mount = new GameObject(device == FieldDevice.Camera ? "Installed Observation Camera" : "Installed Audio Recorder");
            mount.transform.SetParent(transform, false);
            Vector3 towardPlayer = Camera.main != null ? Camera.main.transform.position - transform.position : Vector3.back;
            towardPlayer.y = 0f;
            if (towardPlayer.sqrMagnitude < 0.001f) towardPlayer = Vector3.back;
            towardPlayer.Normalize();
            FieldDeviceDefinition definition = FieldDeviceDefinition.Load(device);
            GameObject model = definition != null ? Resources.Load<GameObject>(definition.modelResourcePath) : null;
            if (model != null)
            {
                Vector3 surfacePoint = FindTreeMountSurface(towardPlayer, definition.mountedHeightOffset);
                mount.transform.position = surfacePoint
                    + towardPlayer * (definition.mountedBackOffset * definition.mountedScale);
                // The model's front is local -Z, so align that face toward the player while its back rests on the trunk.
                mount.transform.rotation = Quaternion.LookRotation(-towardPlayer, Vector3.up);

                GameObject visual = Instantiate(model, mount.transform, false);
                visual.name = device == FieldDevice.Camera ? "Trail Camera Model" : "Field Audio Recorder Model";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * definition.mountedScale;

                AddTreeStraps(visual.transform, device, definition.mountedBackOffset);

                BoxCollider clickTarget = mount.AddComponent<BoxCollider>();
                clickTarget.size = definition.mountedColliderSize * definition.mountedScale;
                if (device == FieldDevice.Camera)
                    mount.AddComponent<ForestInstalledCameraInteraction>();
                return;
            }

            // Keep the fallback visibly attached too when an imported model is unavailable.
            float fallbackHeightOffset = definition != null ? definition.mountedHeightOffset : -1.35f;
            Vector3 fallbackSurface = FindTreeMountSurface(towardPlayer, fallbackHeightOffset);
            mount.transform.position = fallbackSurface + towardPlayer * 0.12f;
            mount.transform.rotation = Quaternion.LookRotation(towardPlayer, Vector3.up);

            Debug.LogWarning("Field equipment OBJ model was not imported from Resources; showing simple fallback model.");

            if (device == FieldDevice.Camera)
            {
                CreatePart(PrimitiveType.Cube, "Camera Body", mount.transform, new Vector3(0f, 0f, 0f), new Vector3(0.36f, 0.24f, 0.22f), new Color(0.11f, 0.17f, 0.2f));
                GameObject lens = CreatePart(PrimitiveType.Cylinder, "Camera Lens", mount.transform, new Vector3(0f, 0f, 0.16f), new Vector3(0.105f, 0.08f, 0.105f), new Color(0.12f, 0.57f, 0.69f));
                lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                BoxCollider clickTarget = mount.AddComponent<BoxCollider>();
                clickTarget.size = new Vector3(0.48f, 0.32f, 0.4f);
                mount.AddComponent<ForestInstalledCameraInteraction>();
            }
            else
            {
                CreatePart(PrimitiveType.Cube, "Recorder Body", mount.transform, Vector3.zero, new Vector3(0.3f, 0.38f, 0.16f), new Color(0.28f, 0.35f, 0.28f));
                CreatePart(PrimitiveType.Cylinder, "Recorder Mic", mount.transform, new Vector3(0f, 0.26f, 0f), new Vector3(0.055f, 0.12f, 0.055f), new Color(0.16f, 0.2f, 0.18f));
            }
        }

        private void ConfigureTrunkCollider()
        {
            CapsuleCollider trunk = GetComponent<CapsuleCollider>();
            if (trunk == null)
                trunk = gameObject.AddComponent<CapsuleCollider>();

            // The tree prefab's default capsule surrounds the whole canopy (radius 1.81 m,
            // center 4.81 m up). Use a trunk-sized collider for contact and mounting instead.
            trunk.direction = 1;
            trunk.radius = trunkColliderRadius;
            trunk.height = trunkColliderHeight;
            trunk.center = new Vector3(0f, trunkColliderCenterHeight, 0f);
            trunk.isTrigger = false;
            trunk.enabled = true;
        }

        private Vector3 FindTreeMountSurface(Vector3 towardPlayer, float verticalOffsetFromTrunkCenter)
        {
            CapsuleCollider trunk = GetComponent<CapsuleCollider>();
            if (trunk != null && trunk.direction == 1)
            {
                Vector3 localMountPoint = trunk.center + Vector3.up * verticalOffsetFromTrunkCenter;
                Vector3 center = trunk.transform.TransformPoint(localMountPoint);
                Vector3 scale = trunk.transform.lossyScale;
                float radius = trunk.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                return center + towardPlayer * radius;
            }

            float verticalScale = Mathf.Abs(transform.lossyScale.y);
            Vector3 target = transform.position + Vector3.up *
                ((trunkColliderCenterHeight + verticalOffsetFromTrunkCenter) * verticalScale);
            Ray ray = new Ray(target + towardPlayer * 5f, -towardPlayer);
            RaycastHit nearest = default;
            bool found = false;
            float nearestDistance = float.PositiveInfinity;
            foreach (Collider candidate in GetComponentsInChildren<Collider>())
            {
                if (candidate == null || candidate.isTrigger) continue;
                if (candidate.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < nearestDistance)
                {
                    nearest = hit;
                    nearestDistance = hit.distance;
                    found = true;
                }
            }

            if (found) return nearest.point;
            return target + towardPlayer * 0.42f;
        }

        private static void AddTreeStraps(Transform visual, FieldDevice device, float backOffset)
        {
            float width = device == FieldDevice.Camera ? 0.038f : 0.06f;
            float height = device == FieldDevice.Camera ? 0.47f : 0.34f;
            float x = device == FieldDevice.Camera ? 0.19f : 0.27f;
            Color strapColor = new Color(0.075f, 0.085f, 0.065f);
            CreatePart(PrimitiveType.Cube, "Trunk mounting strap left", visual,
                new Vector3(-x, 0f, backOffset), new Vector3(width, height, 0.028f), strapColor);
            CreatePart(PrimitiveType.Cube, "Trunk mounting strap right", visual,
                new Vector3(x, 0f, backOffset), new Vector3(width, height, 0.028f), strapColor);
        }

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Renderer renderer = part.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material material = new Material(shader) { color = color };
            renderer.material = material;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            return part;
        }
    }
}
