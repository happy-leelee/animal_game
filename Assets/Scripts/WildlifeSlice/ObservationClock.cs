using System;
using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class ObservationClock : MonoBehaviour
    {
        private Text clockText;
        private DayOneFlowController flow;
        private float refreshAt;

        public string CurrentTime
        {
            get
            {
                string worldTime = flow != null ? flow.TimeText : "06:00";
                return DateTime.Now.ToString("yyyy.MM.dd  HH:mm") + "   |   " + worldTime;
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

        private void Update()
        {
            if (Time.unscaledTime >= refreshAt) { refreshAt = Time.unscaledTime + 1f; Refresh(); }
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
