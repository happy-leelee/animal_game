using UnityEngine;

namespace WildlifeSlice
{
    public sealed class DeviceInventoryPanel : MonoBehaviour
    {
        private GameObject overlay;
        private Transform content;
        private bool initialized;

        private void Start()
        {
            Canvas canvas = WildlifeUI.EnsureCanvas();
            overlay = WildlifeUI.CreatePanel(canvas.transform, "Equipment Inventory", Vector2.zero, Vector2.zero,
                new Color(0.015f, 0.035f, 0.045f, 0.88f), true);
            overlay.SetActive(false);
            GameObject sheet = WildlifeUI.CreatePanel(overlay.transform, "Toolbox Inventory Sheet", new Vector2(900f, 620f), Vector2.zero,
                new Color(0.06f, 0.14f, 0.16f, 1f));
            WildlifeUI.CreateText(sheet.transform, "Toolbox Title", "현장 관찰 장비", 38, new Color(0.73f, 0.94f, 0.88f),
                TextAnchor.MiddleCenter, new Vector2(760f, 70f), new Vector2(0f, 245f));
            content = sheet.transform;
            initialized = true;
        }

        public void Open()
        {
            if (!initialized || overlay == null) return;
            overlay.SetActive(true);
            ArrowKeyFirstPersonController.SetControlsPaused(true);
            Refresh();
        }

        public void ShowMessage(string message)
        {
            if (!initialized || overlay == null) return;
            overlay.SetActive(true);
            ArrowKeyFirstPersonController.SetControlsPaused(true);
            DrawMessage(message);
        }

        private void Refresh()
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Transform child = content.GetChild(i);
                if (child.name != "Toolbox Title") Destroy(child.gameObject);
            }
            DayOneFlowController flow = DayOneFlowController.Instance;
            FieldDeviceDefinition cameraDefinition = FieldDeviceDefinition.Load(FieldDevice.Camera);
            FieldDeviceDefinition recorderDefinition = FieldDeviceDefinition.Load(FieldDevice.AudioRecorder);
            string cameraName = cameraDefinition != null ? cameraDefinition.displayName : "관찰 카메라";
            string recorderName = recorderDefinition != null ? recorderDefinition.displayName : "음성 녹음기";
            bool any = false;
            if (!flow.HasCamera && !flow.CameraInstalled)
            {
                any = true;
                WildlifeUI.CreateText(content, "Camera Item", cameraName, 26, new Color(0.85f, 0.91f, 0.83f), TextAnchor.MiddleLeft,
                    new Vector2(330f, 65f), new Vector2(-180f, 105f));
                WildlifeUI.CreateButton(content, "Take Camera", "가져가기", new Vector2(210f, 62f), new Vector2(260f, 105f),
                    () => { flow.TakeDevice(FieldDevice.Camera); Refresh(); });
            }
            else
            {
                string cameraStatus = flow.CameraInstalled ? cameraName + "  ·  숲에 설치됨" : cameraName + "  ·  확보됨";
                WildlifeUI.CreateText(content, "Camera Taken", cameraStatus, 24, new Color(0.58f, 0.76f, 0.69f), TextAnchor.MiddleLeft,
                    new Vector2(560f, 55f), new Vector2(0f, 105f));
            }

            if (!flow.HasRecorder && !flow.RecorderInstalled)
            {
                any = true;
                WildlifeUI.CreateText(content, "Recorder Item", recorderName, 26, new Color(0.85f, 0.91f, 0.83f), TextAnchor.MiddleLeft,
                    new Vector2(330f, 65f), new Vector2(-180f, 10f));
                WildlifeUI.CreateButton(content, "Take Recorder", "가져가기", new Vector2(210f, 62f), new Vector2(260f, 10f),
                    () => { flow.TakeDevice(FieldDevice.AudioRecorder); Refresh(); });
            }
            else
            {
                string recorderStatus = flow.RecorderInstalled ? recorderName + "  ·  숲에 설치됨" : recorderName + "  ·  확보됨";
                WildlifeUI.CreateText(content, "Recorder Taken", recorderStatus, 24, new Color(0.58f, 0.76f, 0.69f), TextAnchor.MiddleLeft,
                    new Vector2(560f, 55f), new Vector2(0f, 10f));
            }

            string hint = flow.CanPlayRecording
                ? flow.RecordingReady ? "촬영이 완료되었습니다. 오후에 도착한 알림에서 영상을 확인하세요." : "두 장비를 설치했습니다. 오후에 촬영 결과가 준비됩니다."
                : any
                    ? "필요한 장비를 가져가 숲으로 돌아가세요."
                    : "장비를 모두 확보했습니다. 숲으로 돌아가 나무에 설치하세요.";
            WildlifeUI.CreateText(content, "Inventory Hint", hint,
                21, new Color(0.7f, 0.82f, 0.77f), TextAnchor.MiddleCenter, new Vector2(720f, 55f), new Vector2(0f, -135f));
            WildlifeUI.CreateButton(content, "Close Inventory", "닫기", new Vector2(180f, 58f), new Vector2(0f, -235f), Close);
        }

        private void DrawMessage(string message)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Transform child = content.GetChild(i);
                if (child.name != "Toolbox Title") Destroy(child.gameObject);
            }
            WildlifeUI.CreateText(content, "Toolbox Message", message, 25, new Color(0.8f, 0.9f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(730f, 120f), new Vector2(0f, 20f));
            WildlifeUI.CreateButton(content, "Close Inventory", "닫기", new Vector2(180f, 58f), new Vector2(0f, -190f), Close);
        }

        private void Close()
        {
            if (overlay != null) overlay.SetActive(false);
            ArrowKeyFirstPersonController.SetControlsPaused(false);
        }
    }
}
