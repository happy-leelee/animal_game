using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class ObservationClock : MonoBehaviour
    {
        private Text clockText;
        private DayOneFlowController flow;

        public string CurrentTime
        {
            get
            {
                return flow != null ? flow.TimeText : "09:00";
            }
        }

        public void Register(Text label)
        {
            clockText = label;
            flow = DayOneFlowController.EnsureInstance();
            flow.StateChanged -= Refresh;
            flow.StateChanged += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (flow != null) flow.StateChanged -= Refresh;
        }

        private void Refresh()
        {
            if (clockText != null)
                clockText.text = CurrentTime;
        }
    }
}
