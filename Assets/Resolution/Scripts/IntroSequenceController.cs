using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Builds and plays the editable title, quote, forest arrival, and notebook introduction.</summary>
public sealed class IntroSequenceController : MonoBehaviour
{
    private static bool hasPlayedThisRun;
    private IntroSequenceSettings settings;
    private Canvas canvas;
    private RectTransform canvasRect;
    private CanvasGroup titleGroup;
    private CanvasGroup englishGroup;
    private CanvasGroup koreanGroup;
    private CanvasGroup thoughtGroup;
    private CanvasGroup filesGroup;
    private CanvasGroup inputGroup;
    private CanvasGroup notebookGroup;
    private Text firstThoughtText;
    private Text secondThoughtText;
    private RectTransform notebookArtworkRect;
    private Image blackScreen;
    private AudioSource audioSource;
    private Transform player;
    private Camera viewCamera;
    private Vector3 cameraStartPosition;
    private Quaternion cameraStartRotation;
    private bool sequenceStarted;
    private readonly Dictionary<Canvas, bool> gameplayCanvasStates = new Dictionary<Canvas, bool>();
    private float timeScaleBeforeIntro = 1f;
    private bool worldPaused;
    private Animator[] pausedAnimators;
    private float[] animatorSpeeds;
    private AudioSource[] pausedAudioSources;
    private ParticleSystem[] pausedParticleSystems;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRunState()
    {
        hasPlayedThisRun = false;
        OpeningCutscene.IsPlaying = false;
        Time.timeScale = 1f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BeginIntroOnForestLoad()
    {
        if (hasPlayedThisRun || SceneManager.GetActiveScene().name != "Forest") return;
        IntroSequenceSettings data = Resources.Load<IntroSequenceSettings>("IntroSequence/IntroSequenceSettings");
        if (data == null)
        {
            Debug.LogWarning("Intro sequence settings were not found. Open Unity once to let the intro asset installer finish.");
            return;
        }
        GameObject host = new GameObject("Editable Opening Sequence");
        host.AddComponent<IntroSequenceController>();
    }

    private void Awake()
    {
        settings = Resources.Load<IntroSequenceSettings>("IntroSequence/IntroSequenceSettings");
        if (settings == null) { Destroy(gameObject); return; }
        OpeningCutscene.IsPlaying = true;
        PauseWorldSimulation();
        player = FindPlayer();
        viewCamera = Camera.main;
        if (viewCamera != null)
        {
            cameraStartPosition = viewCamera.transform.position;
            cameraStartRotation = viewCamera.transform.rotation;
        }
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        CreateCanvas();
        GateGameplayCanvases();
        CreateTitleScreen();
        CreateQuoteScreen();
        CreateErrorPanel();
        CreateBlackScreen();
    }

    private void Start()
    {
        Transform buttonTransform = titleGroup != null ? titleGroup.transform.Find("Start Button") : null;
        Button start = buttonTransform != null ? buttonTransform.GetComponent<Button>() : null;
        if (start == null)
        {
            Debug.LogError("Intro start button UI was not created; cannot begin the intro sequence.");
            return;
        }
        start.onClick.AddListener(() =>
        {
            if (sequenceStarted) return;
            sequenceStarted = true;
            StartCoroutine(PlaySequence());
        });
    }

    private void LateUpdate()
    {
        if (OpeningCutscene.IsPlaying) GateGameplayCanvases();
    }

    private void OnDestroy()
    {
        RestoreGameplayCanvases();
        ResumeWorldSimulation();
        if (OpeningCutscene.IsPlaying && !hasPlayedThisRun) OpeningCutscene.IsPlaying = false;
    }

    private IEnumerator PlaySequence()
    {
        // Cover the live forest while the title is still opaque. Then it is safe
        // to remove the title and reveal the quotation screen over black.
        yield return FadeBlack(0f, 1f, settings.fadeDuration);
        yield return FadeCanvas(titleGroup, 1f, 0f, settings.fadeDuration);
        yield return FadeCanvas(englishGroup, 0f, 1f, .8f);
        yield return new WaitForSecondsRealtime(.5f);
        yield return FadeCanvas(koreanGroup, 0f, 1f, .8f);
        yield return new WaitForSecondsRealtime(settings.quoteHoldSeconds);
        yield return FadeCanvas(englishGroup, 1f, 0f, .65f);
        yield return FadeCanvas(koreanGroup, 1f, 0f, .65f);

        if (settings.startBuzz != null) audioSource.PlayOneShot(settings.startBuzz);
        yield return new WaitForSecondsRealtime(settings.buzzLeadSeconds);
        SetEnvironmentPixelation(0f);
        yield return FadeBlack(1f, 0f, settings.fadeDuration);
        yield return new WaitForSecondsRealtime(1f);

        SetEnvironmentPixelation(1.5f);
        yield return new WaitForSecondsRealtime(2f);
        SetEnvironmentPixelation(0f);
        yield return new WaitForSecondsRealtime(.5f);
        SetEnvironmentPixelation(2f);
        yield return new WaitForSecondsRealtime(1.5f);
        SetEnvironmentPixelation(3.5f);
        yield return new WaitForSecondsRealtime(1.5f);

        yield return FadeCanvas(inputGroup, 0f, 1f, .45f);
        yield return new WaitForSecondsRealtime(5f);
        yield return FadeBlack(0f, 1f, settings.fadeDuration);
        SetEnvironmentPixelation(0f);
        englishGroup.gameObject.SetActive(false);
        koreanGroup.gameObject.SetActive(false);
        inputGroup.gameObject.SetActive(false);
        yield return FadeBlack(1f, 0f, .9f);
        blackScreen.gameObject.SetActive(false);
        RestoreGameplayCanvases();
        ResumeWorldSimulation();
        OpeningCutscene.IsPlaying = false;
        hasPlayedThisRun = true;
        Destroy(gameObject);
    }

    private void SetEnvironmentPixelation(float scale)
    {
        Shader.SetGlobalFloat("_EnvironmentPixelationScale", scale);
    }

    private IEnumerator LookAround(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (viewCamera == null) yield break;
        Vector3 origin = cameraStartRotation.eulerAngles;
        float elapsed = 0f;
        const float duration = 1.2f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float wave = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI * 2f);
            viewCamera.transform.rotation = Quaternion.Euler(origin.x + Mathf.Sin(elapsed * 2f) * 1.5f, origin.y + wave * 12f, origin.z);
            yield return null;
        }
        viewCamera.transform.rotation = cameraStartRotation;
    }

    private IEnumerator HighlightFirstFile()
    {
        Transform first = filesGroup.transform.Find("Files/File 0");
        if (first != null)
        {
            Image glow = first.Find("Selection Glow").GetComponent<Image>();
            IntroFolderIconGraphic icon = first.Find("Folder Icon").GetComponent<IntroFolderIconGraphic>();
            if (icon != null) icon.FolderColor = new Color32(108, 249, 255, 255);
            glow.enabled = true;
            for (int i = 0; i < 3; i++)
            {
                glow.color = new Color(.25f, .95f, 1f, .95f);
                yield return new WaitForSecondsRealtime(.18f);
                glow.color = new Color(.25f, .95f, 1f, .3f);
                yield return new WaitForSecondsRealtime(.18f);
            }
        }
    }

    private IEnumerator MoveTowardBook()
    {
        if (player != null)
        {
            CharacterController character = player.GetComponent<CharacterController>();
            bool wasEnabled = character != null && character.enabled;
            if (character != null) character.enabled = false;
            player.position += player.forward * .45f;
            if (character != null) character.enabled = wasEnabled;
        }
        if (viewCamera != null)
        {
            Vector3 lowView = player != null ? player.position + Vector3.up * .62f : cameraStartPosition;
            Vector3 cameraFrom = viewCamera.transform.position;
            Quaternion lookDown = Quaternion.Euler(62f, cameraStartRotation.eulerAngles.y, 0f);
            float t = 0f;
            while (t < .65f)
            {
                t += Time.unscaledDeltaTime;
                float eased = Mathf.SmoothStep(0f, 1f, t / .65f);
                viewCamera.transform.SetPositionAndRotation(Vector3.Lerp(cameraFrom, lowView, eased), Quaternion.Slerp(cameraStartRotation, lookDown, eased));
                yield return null;
            }
        }
        if (notebookArtworkRect != null)
        {
            notebookArtworkRect.anchorMin = new Vector2(.39f, .02f);
            notebookArtworkRect.anchorMax = new Vector2(.61f, .28f);
            notebookArtworkRect.offsetMin = notebookArtworkRect.offsetMax = Vector2.zero;
            notebookGroup.gameObject.SetActive(true);
            float t = 0f;
            while (t < .55f)
            {
                t += Time.unscaledDeltaTime;
                float eased = Mathf.SmoothStep(0f, 1f, t / .55f);
                notebookArtworkRect.anchorMin = Vector2.Lerp(new Vector2(.39f, .02f), new Vector2(.12f, .08f), eased);
                notebookArtworkRect.anchorMax = Vector2.Lerp(new Vector2(.61f, .28f), new Vector2(.88f, .92f), eased);
                yield return null;
            }
        }
        yield return null;
    }

    private void CreateCanvas()
    {
        GameObject canvasObject = new GameObject("Intro Sequence Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 700;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasRect = canvasObject.GetComponent<RectTransform>();
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            GameObject eventObject = new GameObject("Intro UI Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventObject.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        else
        {
            InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (inputModule != null) inputModule.enabled = true;
            else
            {
                foreach (BaseInputModule module in eventSystem.GetComponents<BaseInputModule>()) module.enabled = false;
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }
    }

    private void GateGameplayCanvases()
    {
        foreach (Canvas candidate in Resources.FindObjectsOfTypeAll<Canvas>())
        {
            if (candidate == null || candidate == canvas || !candidate.gameObject.scene.IsValid()) continue;
            if (!gameplayCanvasStates.ContainsKey(candidate)) gameplayCanvasStates.Add(candidate, candidate.enabled);
            candidate.enabled = false;
        }
    }

    private void RestoreGameplayCanvases()
    {
        foreach (KeyValuePair<Canvas, bool> pair in gameplayCanvasStates)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        gameplayCanvasStates.Clear();
    }

    private void PauseWorldSimulation()
    {
        if (worldPaused) return;
        timeScaleBeforeIntro = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        worldPaused = true;

        List<Animator> animators = new List<Animator>();
        List<float> speeds = new List<float>();
        foreach (Animator animator in Resources.FindObjectsOfTypeAll<Animator>())
        {
            if (animator == null || !animator.gameObject.scene.IsValid()) continue;
            animators.Add(animator);
            speeds.Add(animator.speed);
            animator.speed = 0f;
        }
        pausedAnimators = animators.ToArray();
        animatorSpeeds = speeds.ToArray();

        List<AudioSource> playingAudio = new List<AudioSource>();
        foreach (AudioSource source in Resources.FindObjectsOfTypeAll<AudioSource>())
        {
            if (source == null || !source.gameObject.scene.IsValid() || !source.isPlaying) continue;
            source.Pause();
            playingAudio.Add(source);
        }
        pausedAudioSources = playingAudio.ToArray();

        List<ParticleSystem> playingParticles = new List<ParticleSystem>();
        foreach (ParticleSystem particles in Resources.FindObjectsOfTypeAll<ParticleSystem>())
        {
            if (particles == null || !particles.gameObject.scene.IsValid() || !particles.isPlaying) continue;
            particles.Pause(false);
            playingParticles.Add(particles);
        }
        pausedParticleSystems = playingParticles.ToArray();
    }

    private void ResumeWorldSimulation()
    {
        if (!worldPaused) return;
        if (pausedAnimators != null)
            for (int i = 0; i < pausedAnimators.Length; i++)
                if (pausedAnimators[i] != null) pausedAnimators[i].speed = animatorSpeeds[i];
        if (pausedAudioSources != null)
            foreach (AudioSource source in pausedAudioSources) if (source != null) source.UnPause();
        if (pausedParticleSystems != null)
            foreach (ParticleSystem particles in pausedParticleSystems) if (particles != null) particles.Play(false);
        Time.timeScale = timeScaleBeforeIntro;
        worldPaused = false;
    }

    private void CreateErrorPanel()
    {
        inputGroup = CreateLayer("Editable Information Error Panel", 0f);
        CreateTechnologyPanel(inputGroup.transform);
        Text input = CreateText("Editable Information Error Message", inputGroup.transform,
            settings.missingInformation, 46, TextAnchor.MiddleCenter);
        input.rectTransform.anchorMin = new Vector2(.12f, .36f);
        input.rectTransform.anchorMax = new Vector2(.88f, .64f);
        input.rectTransform.offsetMin = input.rectTransform.offsetMax = Vector2.zero;
    }

    private void CreateTitleScreen()
    {
        titleGroup = CreateLayer("Title Screen", 1f);
        titleGroup.interactable = true;
        titleGroup.blocksRaycasts = true;
        Image artwork = CreateImage("Title Artwork", titleGroup.transform, Color.white);
        artwork.sprite = settings.titleArtwork;
        artwork.preserveAspect = false;
        RectTransform artworkRect = artwork.rectTransform;
        Stretch(artworkRect);
        Image shade = CreateImage("Title Shade", titleGroup.transform, new Color(0f, 0f, 0f, .24f));
        Stretch(shade.rectTransform);
        Button button = CreateOctagonalButton("Start Button", titleGroup.transform, settings.startButtonText, settings.startButtonColor, new Vector2(0f, .055f), new Vector2(1f, .16f));
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(.37f, .06f); rect.anchorMax = new Vector2(.63f, .16f); rect.offsetMin = rect.offsetMax = Vector2.zero;
        titleGroup.transform.SetAsFirstSibling();
    }

    private void CreateQuoteScreen()
    {
        englishGroup = CreateLayer("English Quote UI", 0f);
        koreanGroup = CreateLayer("Korean Quote UI", 0f);
        CreateQuoteBlock(englishGroup.transform, settings.englishQuote, settings.englishAttribution, .55f, .83f);
        CreateQuoteBlock(koreanGroup.transform, settings.koreanQuote, settings.koreanAttribution, .18f, .45f);
    }

    private void CreateQuoteBlock(Transform parent, string quote, string attribution, float yMin, float yMax)
    {
        Text text = CreateText("Editable Quote", parent, quote, 31, TextAnchor.MiddleCenter);
        text.rectTransform.anchorMin = new Vector2(.13f, yMin); text.rectTransform.anchorMax = new Vector2(.87f, yMax); text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        Text credit = CreateText("Editable Attribution", parent, attribution, 27, TextAnchor.MiddleCenter);
        credit.rectTransform.anchorMin = new Vector2(.32f, yMin - .1f); credit.rectTransform.anchorMax = new Vector2(.68f, yMin); credit.rectTransform.offsetMin = credit.rectTransform.offsetMax = Vector2.zero;
    }

    private void CreateForestScreens()
    {
        thoughtGroup = CreateLayer("Editable Thought Text UI", 0f);
        Image thoughtBox = CreateImage("Thought Text Box", thoughtGroup.transform, new Color(.005f, .08f, .12f, .68f));
        RectTransform thoughtRect = thoughtBox.rectTransform;
        thoughtRect.anchorMin = new Vector2(.18f, .035f); thoughtRect.anchorMax = new Vector2(.82f, .13f); thoughtRect.offsetMin = thoughtRect.offsetMax = Vector2.zero;
        firstThoughtText = CreateText("Editable First Thought Text", thoughtGroup.transform, settings.firstThought, 32, TextAnchor.MiddleCenter);
        firstThoughtText.rectTransform.anchorMin = new Vector2(.2f, .04f); firstThoughtText.rectTransform.anchorMax = new Vector2(.8f, .125f); firstThoughtText.rectTransform.offsetMin = firstThoughtText.rectTransform.offsetMax = Vector2.zero;

        filesGroup = CreateLayer("Editable Unidentified File Panel", 0f);
        CreateTechnologyPanel(filesGroup.transform);
        RectTransform filesRect = CreateRect("Files", filesGroup.transform);
        filesRect.anchorMin = new Vector2(.12f, .19f); filesRect.anchorMax = new Vector2(.88f, .81f); filesRect.offsetMin = filesRect.offsetMax = Vector2.zero;
        int count = Mathf.Max(1, settings.fileIconCount);
        for (int i = 0; i < count; i++) CreateFileItem(filesRect, i, count);

        inputGroup = CreateLayer("Editable Input Required Panel", 0f);
        CreateTechnologyPanel(inputGroup.transform);
        Text input = CreateText("Editable Missing Information Message", inputGroup.transform, settings.missingInformation, 48, TextAnchor.MiddleCenter);
        input.rectTransform.anchorMin = new Vector2(.12f, .38f); input.rectTransform.anchorMax = new Vector2(.88f, .62f); input.rectTransform.offsetMin = input.rectTransform.offsetMax = Vector2.zero;

        secondThoughtText = CreateText("Editable Second Thought Text", thoughtGroup.transform, settings.secondThought, 32, TextAnchor.MiddleCenter);
        secondThoughtText.rectTransform.anchorMin = new Vector2(.2f, .04f); secondThoughtText.rectTransform.anchorMax = new Vector2(.8f, .125f); secondThoughtText.rectTransform.offsetMin = secondThoughtText.rectTransform.offsetMax = Vector2.zero;
        secondThoughtText.gameObject.SetActive(false);

        notebookGroup = CreateLayer("Editable Notebook Page UI", 0f);
        Image book = CreateImage("Evidence Notebook Artwork", notebookGroup.transform, Color.white);
        notebookArtworkRect = book.rectTransform;
        book.sprite = Resources.Load<Sprite>("FieldEvidenceBook/EvidenceBookGalleryTransparent");
        book.preserveAspect = true;
        book.rectTransform.anchorMin = new Vector2(.12f, .08f); book.rectTransform.anchorMax = new Vector2(.88f, .92f); book.rectTransform.offsetMin = book.rectTransform.offsetMax = Vector2.zero;
        Image page = CreateImage("Notebook Instruction Page", notebookGroup.transform, new Color(.96f, .94f, .88f, .97f));
        page.rectTransform.anchorMin = new Vector2(.51f, .19f); page.rectTransform.anchorMax = new Vector2(.79f, .81f); page.rectTransform.offsetMin = page.rectTransform.offsetMax = Vector2.zero;
        Text notebookText = CreateText("Editable Notebook Message", notebookGroup.transform, settings.notebookMessage, 34, TextAnchor.MiddleCenter);
        notebookText.rectTransform.anchorMin = new Vector2(.54f, .29f); notebookText.rectTransform.anchorMax = new Vector2(.76f, .71f); notebookText.rectTransform.offsetMin = notebookText.rectTransform.offsetMax = Vector2.zero;
    }

    private void CreateFileItem(RectTransform parent, int index, int count)
    {
        GameObject item = new GameObject("File " + index, typeof(RectTransform));
        RectTransform itemRect = item.GetComponent<RectTransform>(); itemRect.SetParent(parent, false);
        float width = .78f / count;
        itemRect.anchorMin = new Vector2(.11f + index * width, .19f); itemRect.anchorMax = new Vector2(.11f + (index + 1) * width, .81f); itemRect.offsetMin = itemRect.offsetMax = Vector2.zero;
        GameObject glowObject = new GameObject("Selection Glow", typeof(RectTransform), typeof(Image), typeof(Outline));
        RectTransform glowRect = glowObject.GetComponent<RectTransform>(); glowRect.SetParent(itemRect, false); Stretch(glowRect);
        Image glow = glowObject.GetComponent<Image>(); glow.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(160); glow.type = Image.Type.Sliced; glow.color = new Color(.2f, .9f, 1f, .7f); glow.enabled = false; glow.raycastTarget = false;
        Outline outline = glowObject.GetComponent<Outline>(); outline.effectColor = new Color(.4f, 1f, 1f, .9f); outline.effectDistance = new Vector2(5f, -5f);
        GameObject iconObject = new GameObject("Folder Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(IntroFolderIconGraphic));
        RectTransform iconRect = iconObject.GetComponent<RectTransform>(); iconRect.SetParent(itemRect, false); iconRect.anchorMin = new Vector2(.19f, .33f); iconRect.anchorMax = new Vector2(.81f, .89f); iconRect.offsetMin = iconRect.offsetMax = Vector2.zero;
        Text label = CreateText("Editable File Label", itemRect, settings.unidentifiedLabel, 22, TextAnchor.MiddleCenter);
        label.rectTransform.anchorMin = new Vector2(0f, .08f); label.rectTransform.anchorMax = new Vector2(1f, .31f); label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
    }

    private void CreateTechnologyPanel(Transform parent)
    {
        Image fill = CreateImage("Reusable Blue Panel Fill", parent, Color.white);
        fill.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelFillBlue"); fill.preserveAspect = false; Stretch(fill.rectTransform);
        Image edge = CreateImage("Reusable Cyan Panel Edges", parent, Color.white);
        edge.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelEdgesCyan"); edge.preserveAspect = false; Stretch(edge.rectTransform);
    }

    private void CreateBlackScreen()
    {
        blackScreen = CreateImage("Full Screen Fade to Black", canvasRect, Color.black);
        Stretch(blackScreen.rectTransform); blackScreen.raycastTarget = false;
        blackScreen.transform.SetAsLastSibling();
        blackScreen.color = new Color(0f, 0f, 0f, 0f);
    }

    private CanvasGroup CreateLayer(string name, float alpha)
    {
        GameObject group = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = group.GetComponent<RectTransform>(); rect.SetParent(canvasRect, false); Stretch(rect);
        group.transform.SetAsLastSibling();
        CanvasGroup result = group.GetComponent<CanvasGroup>(); result.alpha = alpha; result.interactable = false; result.blocksRaycasts = false;
        return result;
    }

    private Image CreateImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        Image image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false;
        return image;
    }

    private RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private Text CreateText(string name, Transform parent, string value, int size, TextAnchor alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        Text text = go.GetComponent<Text>(); text.text = value; text.font = settings.introFont != null ? settings.introFont : Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = size; text.color = Color.white; text.alignment = alignment; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow; text.raycastTarget = false;
        return text;
    }

    private Button CreateOctagonalButton(string name, Transform parent, string label, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>(); image.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(64); image.type = Image.Type.Sliced; image.color = color;
        Button button = go.GetComponent<Button>(); button.targetGraphic = image;
        ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color32(142, 242, 255, 255); colors.pressedColor = Color.white; colors.selectedColor = Color.white; button.colors = colors;
        Text text = CreateText("Editable Button Label", go.transform, label, 34, TextAnchor.MiddleCenter); Stretch(text.rectTransform);
        return button;
    }

    private IEnumerator FadeCanvas(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null) yield break;
        group.gameObject.SetActive(true); group.alpha = from;
        group.interactable = group == titleGroup && to > .01f;
        group.blocksRaycasts = group.interactable;
        if (to > 0f) group.transform.SetAsLastSibling();
        if (duration <= 0f) { group.alpha = to; yield break; }
        float elapsed = 0f;
        while (elapsed < duration) { elapsed += Time.unscaledDeltaTime; group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)); yield return null; }
        group.alpha = to;
    }

    private IEnumerator FadeBlack(float from, float to, float duration)
    {
        if (blackScreen == null) yield break;
        blackScreen.gameObject.SetActive(true);
        blackScreen.transform.SetAsLastSibling();
        if (duration <= 0f) { blackScreen.color = new Color(0f, 0f, 0f, to); yield break; }
        float elapsed = 0f;
        while (elapsed < duration) { elapsed += Time.unscaledDeltaTime; float alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)); blackScreen.color = new Color(0f, 0f, 0f, alpha); yield return null; }
        blackScreen.color = new Color(0f, 0f, 0f, to);
    }

    private static Transform FindPlayer()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        return playerObject != null ? playerObject.transform : null;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
