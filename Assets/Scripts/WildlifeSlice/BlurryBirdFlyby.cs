using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class BlurryBirdFlyby : MonoBehaviour
    {
        private bool playing;

        public void Play(Camera viewCamera, Action onSeen)
        {
            if (playing || viewCamera == null)
                return;
            StartCoroutine(FlybyRoutine(onSeen));
        }

        private IEnumerator FlybyRoutine(Action onSeen)
        {
            playing = true;
            Canvas canvas = WildlifeUI.EnsureCanvas();
            GameObject streak = WildlifeUI.CreatePanel(canvas.transform, "Anonymous Passing Blur", new Vector2(510f, 68f),
                new Vector2(-750f, 210f), new Color(0.86f, 0.94f, 1f, 0.24f));
            RectTransform rect = streak.GetComponent<RectTransform>();
            Image image = streak.GetComponent<Image>();
            image.raycastTarget = false;
            GameObject glow = WildlifeUI.CreatePanel(streak.transform, "Blur Glow", new Vector2(390f, 126f), Vector2.zero,
                new Color(0.8f, 0.91f, 1f, 0.22f));
            glow.transform.SetAsFirstSibling();
            glow.GetComponent<Image>().raycastTarget = false;

            float elapsed = 0f;
            const float duration = 0.72f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                rect.anchoredPosition = new Vector2(Mathf.Lerp(-750f, 760f, t), 210f + Mathf.Sin(t * Mathf.PI) * 35f);
                float fade = Mathf.Sin(t * Mathf.PI);
                image.color = new Color(0.86f, 0.94f, 1f, 0.25f * fade);
                yield return null;
            }

            Destroy(streak);
            playing = false;
            onSeen?.Invoke();
        }
    }
}
