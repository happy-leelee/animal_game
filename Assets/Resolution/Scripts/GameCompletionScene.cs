using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Runs the progress-bar prelude before returning to the forest title screen.</summary>
public sealed class GameCompletionScene : MonoBehaviour
{
    private EndingSequenceSettings settings;
    private CanvasGroup group;
    private Text title;
    private Button returnButton;

    private void Start()
    {
        settings = Resources.Load<EndingSequenceSettings>("EndingSequence/EndingSequenceSettings");
        if (settings == null) settings = ScriptableObject.CreateInstance<EndingSequenceSettings>();
        if (EndingSequenceState.Current == EndingSequenceState.Stage.FinalScreen)
        {
            ReturnToStart();
            return;
        }
        BuildScreen();
        title.gameObject.SetActive(false);
        StartCoroutine(PlayProgressPrelude());
    }

    private void BuildScreen()
    {
        GameObject canvasObject = new GameObject("Ending Sequence Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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
        title.text = string.IsNullOrWhiteSpace(settings.endingTitle) ? "게임은 끝나도, 당신의 관찰과 탐험은 계속되길" : settings.endingTitle;
        title.fontSize = 42;
        title.alignment = TextAnchor.MiddleCenter;
        title.color = settings.textColor;
        title.raycastTarget = false;

        GameObject buttonObject = new GameObject("Return To Start Button", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(canvasObject.transform, false);
        buttonRect.anchorMin = new Vector2(.36f, .22f);
        buttonRect.anchorMax = new Vector2(.64f, .32f);
        buttonRect.offsetMin = buttonRect.offsetMax = Vector2.zero;
        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color(0f, 0f, 0f, .8f);
        Outline buttonOutline = buttonObject.AddComponent<Outline>();
        buttonOutline.effectColor = new Color(1f, 1f, 1f, .42f);
        buttonOutline.effectDistance = new Vector2(1.5f, -1.5f);
        buttonOutline.useGraphicAlpha = true;
        returnButton = buttonObject.GetComponent<Button>();
        returnButton.targetGraphic = buttonImage;
        ColorBlock buttonColors = returnButton.colors;
        buttonColors.normalColor = Color.white;
        buttonColors.highlightedColor = new Color(1f, 1f, 1f, .9f);
        buttonColors.pressedColor = new Color(.75f, .75f, .75f, .9f);
        returnButton.colors = buttonColors;
        returnButton.onClick.AddListener(ReturnToStart);
        GameObject labelObject = new GameObject("Return To Start Label", typeof(RectTransform), typeof(Text));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(buttonRect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        Text label = labelObject.GetComponent<Text>();
        label.font = title.font;
        label.text = "처음으로 돌아가기";
        label.fontSize = 28;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
        returnButton.gameObject.SetActive(false);
        EnsureEventSystem();
    }

    private IEnumerator PlayProgressPrelude()
    {
        // Skip the centered blue 100% progress presentation and start the forest finale directly.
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
        if (returnButton != null) returnButton.gameObject.SetActive(true);
    }

    private void ReturnToStart()
    {
        LoadMainMenu();
    }

    public static void LoadMainMenu()
    {
        // Clear discovery state while deliberately retaining FieldEvidenceBook's
        // saved photographs and notes for the Exploration Review screen.
        AnimalIdentificationSession.Clear();
        ObservationDatabase.ResetForNewRun();
        FieldGuideExperienceUI.ResetSavedProgress();
        RevealManager.ResetProgressForNewRun();
        EndingSequenceState.Reset();
        OpeningCutscene.IsPlaying = false;
        IntroSequenceController.ResetForNewRun();
        Time.timeScale = 1f;
        SceneManager.LoadScene("Forest");
    }

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            eventSystem = new GameObject("Ending Event System", typeof(EventSystem)).GetComponent<EventSystem>();
        }

        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null)
        {
            foreach (BaseInputModule module in eventSystem.GetComponents<BaseInputModule>())
                module.enabled = false;
            inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
        }
        else
            inputModule.enabled = true;
    }

    public static void LoadFinalScreen()
    {
        EndingSequenceState.ShowFinalScreen();
        SceneManager.LoadScene("Ending");
    }
}
