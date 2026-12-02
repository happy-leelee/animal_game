using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class ForestReturnButton : MonoBehaviour
    {
        private Button button;
        private DayOneFlowController flow;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            Canvas canvas = WildlifeUI.EnsureCanvas();
            button = WildlifeUI.CreateButton(canvas.transform, "Return To Lab", "연구실로 돌아가기", new Vector2(280f, 58f),
                new Vector2(-760f, 485f), () => flow.LoadScene("Lab"));
            Refresh();
            flow.StateChanged += Refresh;
        }

        private void OnDestroy()
        {
            if (flow != null) flow.StateChanged -= Refresh;
        }

        private void Refresh()
        {
            if (button != null) button.gameObject.SetActive(flow.HasSeenFlyby);
        }
    }
}
