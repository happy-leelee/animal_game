using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Runs the progress-bar prelude and final black title screen.</summary>
public sealed class GameCompletionScene : MonoBehaviour
{
    private EndingSequenceSettings settings;
    private CanvasGroup group;
    private Text title;

    private void Start()
    {
        settings = Resources.Load<EndingSequenceSettings>("EndingSequence/EndingSequenceSettings");
        if (settings == null) settings = ScriptableObject.CreateInstance<EndingSequenceSettings>();
        BuildScreen();
        if (EndingSequenceState.Current == EndingSequenceState.Stage.FinalScreen)
        {
            title.gameObject.SetActive(true);
            StartCoroutine(FadeTitleIn());
        }
        else
        {
            title.gameObject.SetActive(false);
            StartCoroutine(PlayProgressPrelude());
        }
    }

    private void BuildScreen()
    {
        GameObject canvasObject = new GameObject("Ending Sequence Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1900;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;
        group = canvasObject.AddComponent<CanvasGroup>();
        group.alpha = 1f;

        GameObject background = new GameObject("Ending Black Background", typeof(RectTransform), typeof(Image));
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.SetParent(canvasObject.transform, false);
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        Image backgroundImage = background.GetComponent<Image>();
        backgroundImage.color = Color.black;
        backgroundImage.raycastTarget = false;

        GameObject titleObject = new GameObject("Editable Ending Title", typeof(RectTransform), typeof(Text));
        RectTransform titleRect = titleObject.GetComponent<RectTransform>();
        titleRect.SetParent(canvasObject.transform, false);
        titleRect.anchorMin = new Vector2(.2f, .4f);
        titleRect.anchorMax = new Vector2(.8f, .6f);
        titleRect.offsetMin = titleRect.offsetMax = Vector2.zero;
        title = titleObject.GetComponent<Text>();
        title.font = settings.displayFont != null ? settings.displayFont : Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        if (title.font == null) title.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        title.text = settings.endingTitle;
        title.fontSize = 64;
        title.alignment = TextAnchor.MiddleCenter;
        title.color = settings.textColor;
        title.raycastTarget = false;
    }

    private IEnumerator PlayProgressPrelude()
    {
        DiscoveryProgressBar progressBar = null;
        for (int i = 0; i < 120 && progressBar == null; i++)
        {
            progressBar = FindFirstObjectByType<DiscoveryProgressBar>();
            if (progressBar == null) yield return null;
        }

        if (progressBar != null)
        {
            yield return progressBar.PlayEndingCompletion(settings.progressFillDuration, new Vector2(660f, 62f));
            yield return progressBar.FadeEndingCompletion(settings.fadeDuration);
            progressBar.RestoreAfterEndingCompletion();
        }
        yield return new WaitForSecondsRealtime(.1f);
        EndingSequenceState.BeginForestCinematic();
        SceneManager.LoadScene("Forest");
    }

    private IEnumerator FadeTitleIn()
    {
        title.gameObject.SetActive(true);
        group.alpha = 0f;
        float elapsed = 0f;
        while (elapsed < settings.fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = settings.fadeDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / settings.fadeDuration);
            yield return null;
        }
        group.alpha = 1f;
    }

    public static void LoadFinalScreen()
    {
        EndingSequenceState.ShowFinalScreen();
        SceneManager.LoadScene("Ending");
    }
}
