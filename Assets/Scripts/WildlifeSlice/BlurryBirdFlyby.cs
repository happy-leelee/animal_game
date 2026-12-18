using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class BlurryBirdFlyby : MonoBehaviour
    {
        private bool playing;
        private Texture2D blurTexture;
        private Sprite blurSprite;

        public void Play(Camera viewCamera, Action onSeen)
        {
            if (global::EndingSequenceState.IsActive || global::OpeningCutscene.IsPlaying || playing || viewCamera == null)
                return;
            StartCoroutine(FlybyRoutine(onSeen));
        }

        private IEnumerator FlybyRoutine(Action onSeen)
        {
            playing = true;
            Canvas canvas = WildlifeUI.EnsureCanvas();
            GameObject streak = WildlifeUI.CreatePanel(canvas.transform, "Defocused Bird Passing", new Vector2(600f, 245f),
                new Vector2(-800f, 210f), new Color(0.24f, 0.32f, 0.24f, 0.72f));
            RectTransform rect = streak.GetComponent<RectTransform>();
            Image image = streak.GetComponent<Image>();
            image.raycastTarget = false;
            image.sprite = GetBlurSprite();
            image.type = Image.Type.Simple;
            GameObject glow = WildlifeUI.CreatePanel(streak.transform, "Soft Forest Color Blur", new Vector2(800f, 400f), Vector2.zero,
                new Color(0.48f, 0.57f, 0.4f, 0.56f));
            glow.transform.SetAsFirstSibling();
            Image glowImage = glow.GetComponent<Image>();
            glowImage.raycastTarget = false;
            glowImage.sprite = blurSprite;

            GameObject shade = WildlifeUI.CreatePanel(streak.transform, "Bird Shape Shadow", new Vector2(430f, 170f),
                new Vector2(0f, -12f), new Color(0.22f, 0.26f, 0.23f, 0.52f));
            shade.transform.SetAsLastSibling();
            Image shadeImage = shade.GetComponent<Image>();
            shadeImage.raycastTarget = false;
            shadeImage.sprite = blurSprite;

            float elapsed = 0f;
            const float duration = 0.95f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                rect.anchoredPosition = new Vector2(Mathf.Lerp(-900f, 900f, t), 210f + Mathf.Sin(t * Mathf.PI) * 55f);
                float fade = Mathf.Sin(t * Mathf.PI);
                image.color = new Color(0.24f, 0.32f, 0.24f, 0.76f * fade);
                glowImage.color = new Color(0.48f, 0.57f, 0.4f, 0.56f * fade);
                shadeImage.color = new Color(0.22f, 0.26f, 0.23f, 0.52f * fade);
                yield return null;
            }

            Destroy(streak);
            playing = false;
            onSeen?.Invoke();
        }

        private Sprite GetBlurSprite()
        {
            if (blurSprite != null)
                return blurSprite;

            const int size = 96;
            blurTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Soft Defocused Forest Bird",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float distance = dx * dx * 1.6f + dy * dy * 3.8f;
                    float alpha = Mathf.Exp(-distance * 2.1f) * (1f - Mathf.SmoothStep(0.72f, 1.1f, distance));
                    blurTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            blurTexture.Apply(false, true);
            blurSprite = Sprite.Create(blurTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            return blurSprite;
        }

        private void OnDestroy()
        {
            if (blurSprite != null) Destroy(blurSprite);
            if (blurTexture != null) Destroy(blurTexture);
        }
    }
}
