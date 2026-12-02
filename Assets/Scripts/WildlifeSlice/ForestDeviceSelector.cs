using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class ForestDeviceSelector : MonoBehaviour
    {
        private GameObject panel;
        private Text status;
        private Text clockText;
        private DayOneFlowController flow;
        private bool initialized;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            Canvas canvas = WildlifeUI.EnsureCanvas();
            clockText = WildlifeUI.CreateText(canvas.transform, "Forest Digital Clock", flow.TimeText, 27,
                new Color(0.75f, 0.97f, 0.87f), TextAnchor.MiddleRight, new Vector2(190f, 50f), new Vector2(760f, 500f));
            panel = WildlifeUI.CreatePanel(canvas.transform, "Forest Equipment HUD", new Vector2(500f, 190f), new Vector2(-670f, -390f),
                new Color(0.015f, 0.035f, 0.045f, 0.68f));
            WildlifeUI.CreateText(panel.transform, "Equipment HUD Title", "현장 장비", 22, new Color(0.75f, 0.91f, 0.81f),
                TextAnchor.MiddleLeft, new Vector2(230f, 40f), new Vector2(-110f, 65f));
            status = WildlifeUI.CreateText(panel.transform, "Equipment Status", "", 18, new Color(0.8f, 0.9f, 0.84f),
                TextAnchor.MiddleLeft, new Vector2(460f, 38f), new Vector2(0f, -67f));
            WildlifeUI.CreateButton(panel.transform, "Select Camera", "카메라", new Vector2(185f, 56f), new Vector2(-120f, 5f),
                () => Select(FieldDevice.Camera));
            WildlifeUI.CreateButton(panel.transform, "Select Recorder", "녹음기", new Vector2(185f, 56f), new Vector2(90f, 5f),
                () => Select(FieldDevice.AudioRecorder));
            WildlifeUI.CreateButton(panel.transform, "Cancel Placement", "취소", new Vector2(90f, 40f), new Vector2(195f, 65f),
                () => DayOneFlowController.Instance.ClearSelectedDevice());
            initialized = true;
            Refresh();
            flow.StateChanged += Refresh;
        }

        private void OnDestroy()
        {
            if (flow != null)
                flow.StateChanged -= Refresh;
        }

        private void Select(FieldDevice device)
        {
            DayOneFlowController flow = this.flow;
            if (flow != null && flow.SelectDevice(device))
                ShowMessage(device == FieldDevice.Camera ? "카메라를 설치할 나무를 클릭하세요." : "녹음기를 설치할 나무를 클릭하세요.");
            else
                ShowMessage("연구실 도구 상자에서 장비를 먼저 가져오세요.");
        }

        public void ShowMessage(string message)
        {
            if (status != null) status.text = message;
        }

        private void Refresh()
        {
            if (!initialized || panel == null) return;
            DayOneFlowController flow = this.flow;
            if (flow == null) return;
            if (clockText != null) clockText.text = flow.TimeText;
            panel.SetActive(flow != null && flow.HasSeenFlyby && (flow.HasCamera || flow.HasRecorder));
            if (status != null && flow != null && flow.SelectedDevice.HasValue)
                status.text = flow.SelectedDevice.Value == FieldDevice.Camera ? "카메라 설치 위치를 선택하세요." : "녹음기 설치 위치를 선택하세요.";
        }
    }
}
