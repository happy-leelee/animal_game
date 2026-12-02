using UnityEngine;

namespace WildlifeSlice
{
    public sealed class ForestTreeDeviceMount : WorldClickable
    {
        [SerializeField] public string stableTreeId;
        private DayOneFlowController flow;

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
            Vector3 localFacing = transform.InverseTransformDirection(towardPlayer);
            localFacing.y = 0f;
            localFacing.Normalize();
            float side = device == FieldDevice.Camera ? 0.12f : -0.12f;
            mount.transform.localPosition = new Vector3(localFacing.x * 0.32f + side, 2.25f, localFacing.z * 0.32f);
            mount.transform.rotation = Quaternion.LookRotation(towardPlayer, Vector3.up);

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
