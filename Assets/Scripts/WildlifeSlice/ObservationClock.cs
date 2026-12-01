using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class ObservationClock : MonoBehaviour
    {
        [SerializeField] private int startHour = 5;
        [SerializeField] private int startMinute = 45;
        [SerializeField] private float secondsPerGameMinute = 5f;

        private Text clockText;
        private float elapsedSeconds;
        private int elapsedMinutes;

        public string CurrentTime
        {
            get
            {
                int totalMinutes = (startHour * 60 + startMinute + elapsedMinutes) % (24 * 60);
                return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
            }
        }

        public void Register(Text label)
        {
            clockText = label;
            Refresh();
        }

        private void Update()
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            while (elapsedSeconds >= secondsPerGameMinute)
            {
                elapsedSeconds -= secondsPerGameMinute;
                elapsedMinutes++;
            }
            Refresh();
        }

        private void Refresh()
        {
            if (clockText != null)
                clockText.text = CurrentTime;
        }
    }
}
