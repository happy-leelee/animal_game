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
    private CanvasGroup startMessageGroup;
    private CanvasGroup menuDialogGroup;
    private Text menuDialogTitle;
    private Text menuDialogBody;
    private GameObject menuDialogSettings;
    private RectTransform reviewViewport;
    private RectTransform reviewContent;
    private Text reviewEmptyLabel;
    private int reviewRecordCount;
    private readonly List<Texture2D> reviewTextures = new List<Texture2D>();
    private RectTransform mainMenuContent;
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
    private float menuDriftStartTime;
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
    private static void RegisterIntroSceneHandler()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    public static void ResetForNewRun() => hasPlayedThisRun = false;

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (hasPlayedThisRun || scene.name != "Forest") return;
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
        // Keep the forest alive behind the title. OpeningCutscene still blocks player controls.
        player = FindPlayer();
        viewCamera = Camera.main;
        if (viewCamera != null)
        {
            cameraStartPosition = viewCamera.transform.position;
            cameraStartRotation = viewCamera.transform.rotation;
            menuDriftStartTime = Time.unscaledTime;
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
        Transform buttonTransform = titleGroup != null ? titleGroup.transform.Find("Main Menu Content/Start Button") : null;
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
            StartCoroutine(ShowStartMessageThenPlay());
        });
    }

    private void LateUpdate()
    {
        if (OpeningCutscene.IsPlaying) GateGameplayCanvases();
        UpdateTitleBackgroundMotion();
    }

    private void UpdateTitleBackgroundMotion()
    {
        if (sequenceStarted || titleGroup == null || !titleGroup.gameObject.activeInHierarchy ||
            mainMenuContent == null || !mainMenuContent.gameObject.activeInHierarchy || viewCamera == null)
            return;

        float elapsed = Time.unscaledTime - menuDriftStartTime;
        Vector3 right = cameraStartRotation * Vector3.right;
        Vector3 up = cameraStartRotation * Vector3.up;
        viewCamera.transform.position = cameraStartPosition + right * (Mathf.Sin(elapsed * 0.16f) * 0.10f) +
            up * (Mathf.Sin(elapsed * 0.21f + 0.7f) * 0.035f);
        viewCamera.transform.rotation = cameraStartRotation * Quaternion.Euler(
            Mathf.Sin(elapsed * 0.15f) * 0.18f, Mathf.Sin(elapsed * 0.12f) * 0.35f, 0f);
    }

    private void OnDestroy()
    {
        RestoreGameplayCanvases();
        ResumeWorldSimulation();
        foreach (Texture2D texture in reviewTextures) if (texture != null) Destroy(texture);
        reviewTextures.Clear();
        if (OpeningCutscene.IsPlaying && !hasPlayedThisRun) OpeningCutscene.IsPlaying = false;
    }

    private IEnumerator PlaySequence()
    {
        // Cover the live forest while the title is still opaque. Then it is safe
        // to remove the title and reveal the quotation screen over black.
        yield return FadeBlack(0f, 1f, settings.fadeDuration);
        yield return FadeCanvas(titleGroup, 1f, 0f, settings.fadeDuration);
        Coroutine englishFadeIn = StartCoroutine(FadeCanvas(englishGroup, 0f, 1f, .35f));
        yield return FadeCanvas(koreanGroup, 0f, 1f, .35f);
        yield return englishFadeIn;
        yield return new WaitForSecondsRealtime(settings.quoteHoldSeconds);
        Coroutine englishFadeOut = StartCoroutine(FadeCanvas(englishGroup, 1f, 0f, .3f));
        yield return FadeCanvas(koreanGroup, 1f, 0f, .3f);
        yield return englishFadeOut;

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
        yield return new WaitForSecondsRealtime(settings.instructionHoldSeconds);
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

    private IEnumerator ShowStartMessageThenPlay()
    {
        if (mainMenuContent != null) mainMenuContent.gameObject.SetActive(false);
        if (titleGroup != null)
        {
            titleGroup.interactable = false;
            titleGroup.blocksRaycasts = false;
        }
        if (startMessageGroup != null) startMessageGroup.gameObject.SetActive(false);

        const string quoteText = "더 많은 것들을 직접 만져 보고, 그것들의 이름과 쓰임새를 알아 갈수록\n세상 만물과 내가 서로 연결되어 있다는 느낌은 더욱 커졌고,\n그 속에서 더 큰 기쁨과 확신을 느꼈다.\n-헬렌 켈러";
        Text quote = englishGroup != null ? englishGroup.transform.Find("Editable Quote")?.GetComponent<Text>() : null;
        Text credit = englishGroup != null ? englishGroup.transform.Find("Editable Attribution")?.GetComponent<Text>() : null;
        if (quote != null)
        {
            quote.text = string.Empty;
            quote.fontSize = 25;
            quote.alignment = TextAnchor.LowerLeft;
            quote.rectTransform.anchorMin = new Vector2(.06f, .14f);
            quote.rectTransform.anchorMax = new Vector2(.79f, .36f);
            quote.rectTransform.offsetMin = quote.rectTransform.offsetMax = Vector2.zero;
        }
        if (credit != null) credit.gameObject.SetActive(false);

        if (koreanGroup != null) koreanGroup.gameObject.SetActive(false);
        if (englishGroup != null)
        {
            englishGroup.gameObject.SetActive(true);
            englishGroup.alpha = 1f;
        }
        yield return FadeBlack(0f, 1f, .2f);
        if (englishGroup != null) englishGroup.transform.SetAsLastSibling();
        if (quote != null) yield return TypeQuote(quote, quoteText, 4f);
        else yield return new WaitForSecondsRealtime(4f);
        yield return new WaitForSecondsRealtime(1f);

        SetEnvironmentPixelation(0f);
        Coroutine quoteFade = englishGroup != null ? StartCoroutine(FadeCanvas(englishGroup, 1f, 0f, .25f)) : null;
        yield return FadeBlack(1f, 0f, .4f);
        if (quoteFade != null) yield return quoteFade;

        yield return new WaitForSecondsRealtime(.3f);
        SetEnvironmentPixelation(1.25f);
        yield return new WaitForSecondsRealtime(.5f);
        SetEnvironmentPixelation(0f);
        yield return new WaitForSecondsRealtime(.3f);
        SetEnvironmentPixelation(2f);
        yield return new WaitForSecondsRealtime(.55f);
        yield return AnimateEnvironmentPixelation(2f, 0f, .75f);

        if (englishGroup != null) englishGroup.gameObject.SetActive(false);
        if (koreanGroup != null) koreanGroup.gameObject.SetActive(false);
        if (thoughtGroup != null) thoughtGroup.gameObject.SetActive(false);
        if (filesGroup != null) filesGroup.gameObject.SetActive(false);
        if (inputGroup != null) inputGroup.gameObject.SetActive(false);
        if (notebookGroup != null) notebookGroup.gameObject.SetActive(false);
        blackScreen.gameObject.SetActive(false);
        RestoreGameplayCanvases();
        ResumeWorldSimulation();
        OpeningCutscene.IsPlaying = false;
        hasPlayedThisRun = true;
        Destroy(gameObject);
    }

    private IEnumerator TypeQuote(Text label, string value, float duration)
    {
        label.text = string.Empty;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            int visibleCharacters = Mathf.Clamp(Mathf.FloorToInt(value.Length * Mathf.Clamp01(elapsed / duration)), 0, value.Length);
            label.text = value.Substring(0, visibleCharacters);
            yield return null;
        }
        label.text = value;
    }

    private IEnumerator AnimateEnvironmentPixelation(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetEnvironmentPixelation(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        SetEnvironmentPixelation(to);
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
        SetEnvironmentPixelation(1.5f);
        titleGroup = CreateLayer("Title Screen", 1f);
        titleGroup.interactable = true;
        titleGroup.blocksRaycasts = true;
        Image shade = CreateImage("Gameplay Background Tint", titleGroup.transform, new Color(0f, 0f, 0f, .16f));
        Stretch(shade.rectTransform);
        mainMenuContent = CreateRect("Main Menu Content", titleGroup.transform);
        Stretch(mainMenuContent);
        Texture2D titleLogoTexture = Resources.Load<Texture2D>("ResolutionTitleLogo");
        if (titleLogoTexture != null)
        {
            titleLogoTexture.filterMode = FilterMode.Point;
            titleLogoTexture.wrapMode = TextureWrapMode.Clamp;
            GameObject logoObject = new GameObject("Game Title Logo", typeof(RectTransform), typeof(RawImage));
            RectTransform logoRect = logoObject.GetComponent<RectTransform>();
            logoRect.SetParent(mainMenuContent, false);
            logoRect.anchorMin = logoRect.anchorMax = new Vector2(.5f, .5f);
            float logoAspect = (float)titleLogoTexture.width / Mathf.Max(1, titleLogoTexture.height);
            logoRect.sizeDelta = new Vector2(560f, 560f / logoAspect);
            logoRect.anchoredPosition = new Vector2(0f, 322f);
            RawImage logoGraphic = logoObject.GetComponent<RawImage>();
            logoGraphic.texture = titleLogoTexture;
            logoGraphic.raycastTarget = false;
        }
        else
        {
            Text title = CreateText("Game Title", mainMenuContent, "해상도", 62, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(.24f, .72f);
            title.rectTransform.anchorMax = new Vector2(.76f, .88f);
            title.rectTransform.offsetMin = title.rectTransform.offsetMax = Vector2.zero;
        }

        string[] labels = { "게임 시작", "탐험 후기", "게임 설정", "게임 종료" };
        string[] names = { "Start Button", "Exploration Review Button", "Game Settings Button", "Exit Game Button" };
        Button[] buttons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            buttons[i] = CreateOctagonalButton(names[i], mainMenuContent, labels[i], Color.black,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            RectTransform rect = buttons[i].GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0f, 112f - i * 76f);
            rect.sizeDelta = new Vector2(460f, 62f);
            Text buttonLabel = buttons[i].GetComponentInChildren<Text>();
            if (buttonLabel != null) buttonLabel.fontSize = 28;
        }
        buttons[1].onClick.AddListener(() =>
        {
            OpenExplorationReview();
        });
        buttons[2].onClick.AddListener(() => OpenMenuDialog("게임 설정", "마스터 음량", true));
        buttons[3].onClick.AddListener(Application.Quit);

        startMessageGroup = CreateMenuGroup("Start Message Panel", titleGroup.transform);
        Image notice = CreateImage("Start Message Background", startMessageGroup.transform, new Color(0f, 0f, 0f, .4f));
        RectTransform noticeRect = notice.rectTransform;
        noticeRect.anchorMin = new Vector2(.23f, .37f);
        noticeRect.anchorMax = new Vector2(.77f, .63f);
        noticeRect.offsetMin = noticeRect.offsetMax = Vector2.zero;
        Text noticeText = CreateText("Start Message", startMessageGroup.transform, settings.missingInformation, 34, TextAnchor.MiddleCenter);
        noticeText.rectTransform.anchorMin = new Vector2(.26f, .40f);
        noticeText.rectTransform.anchorMax = new Vector2(.74f, .60f);
        noticeText.rectTransform.offsetMin = noticeText.rectTransform.offsetMax = Vector2.zero;
        startMessageGroup.gameObject.SetActive(false);

        CreateMenuDialog();
        titleGroup.transform.SetAsFirstSibling();
    }

    private void CreateMenuDialog()
    {
        menuDialogGroup = CreateMenuGroup("Main Menu Dialog", titleGroup.transform);
        Image dim = CreateImage("Dialog Dimmer", menuDialogGroup.transform, new Color(0f, 0f, 0f, .28f));
        dim.raycastTarget = true;
        Stretch(dim.rectTransform);
        Image panel = CreateImage("Dialog Panel", menuDialogGroup.transform, new Color(0f, 0f, 0f, .4f));
        panel.rectTransform.anchorMin = new Vector2(.19f, .18f);
        panel.rectTransform.anchorMax = new Vector2(.81f, .82f);
        panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;

        menuDialogTitle = CreateText("Dialog Title", menuDialogGroup.transform, "", 34, TextAnchor.MiddleCenter);
        menuDialogTitle.rectTransform.anchorMin = new Vector2(.24f, .70f);
        menuDialogTitle.rectTransform.anchorMax = new Vector2(.76f, .79f);
        menuDialogTitle.rectTransform.offsetMin = menuDialogTitle.rectTransform.offsetMax = Vector2.zero;
        menuDialogBody = CreateText("Dialog Body", menuDialogGroup.transform, "", 19, TextAnchor.MiddleCenter);
        menuDialogBody.rectTransform.anchorMin = new Vector2(.25f, .31f);
        menuDialogBody.rectTransform.anchorMax = new Vector2(.75f, .68f);
        menuDialogBody.rectTransform.offsetMin = menuDialogBody.rectTransform.offsetMax = Vector2.zero;
        menuDialogBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        menuDialogBody.verticalOverflow = VerticalWrapMode.Truncate;

        menuDialogSettings = new GameObject("Settings Volume Controls", typeof(RectTransform));
        RectTransform settingsRect = menuDialogSettings.GetComponent<RectTransform>();
        settingsRect.SetParent(menuDialogGroup.transform, false);
        settingsRect.anchorMin = new Vector2(.30f, .41f);
        settingsRect.anchorMax = new Vector2(.70f, .58f);
        settingsRect.offsetMin = settingsRect.offsetMax = Vector2.zero;
        CreateVolumeSlider(settingsRect);
        menuDialogSettings.SetActive(false);

        GameObject reviewViewportObject = new GameObject("Exploration Review Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        reviewViewport = reviewViewportObject.GetComponent<RectTransform>();
        reviewViewport.SetParent(menuDialogGroup.transform, false);
        reviewViewport.anchorMin = new Vector2(.24f, .30f);
        reviewViewport.anchorMax = new Vector2(.76f, .67f);
        reviewViewport.offsetMin = reviewViewport.offsetMax = Vector2.zero;
        reviewViewportObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, .18f);
        ScrollRect reviewScroll = reviewViewportObject.GetComponent<ScrollRect>();
        reviewScroll.horizontal = false;
        reviewScroll.vertical = true;
        reviewScroll.movementType = ScrollRect.MovementType.Clamped;
        reviewScroll.scrollSensitivity = 38f;
        GameObject reviewContentObject = new GameObject("Exploration Review Entries", typeof(RectTransform));
        reviewContent = reviewContentObject.GetComponent<RectTransform>();
        reviewContent.SetParent(reviewViewport, false);
        reviewContent.anchorMin = new Vector2(0f, 1f);
        reviewContent.anchorMax = new Vector2(1f, 1f);
        reviewContent.pivot = new Vector2(.5f, 1f);
        reviewContent.anchoredPosition = Vector2.zero;
        reviewScroll.content = reviewContent;
        reviewScroll.viewport = reviewViewport;
        reviewEmptyLabel = CreateText("Exploration Review Empty", menuDialogGroup.transform,
            "아직 저장된 사진이 없습니다. 숲에서 사진을 찍고 메모를 저장해 보세요.", 19, TextAnchor.MiddleCenter);
        reviewEmptyLabel.rectTransform.anchorMin = new Vector2(.26f, .40f);
        reviewEmptyLabel.rectTransform.anchorMax = new Vector2(.74f, .60f);
        reviewEmptyLabel.rectTransform.offsetMin = reviewEmptyLabel.rectTransform.offsetMax = Vector2.zero;
        reviewViewport.gameObject.SetActive(false);
        reviewEmptyLabel.gameObject.SetActive(false);

        Button back = CreateOctagonalButton("Dialog Back Button", menuDialogGroup.transform, "돌아가기", Color.black,
            new Vector2(.39f, .22f), new Vector2(.61f, .30f));
        back.onClick.AddListener(() => menuDialogGroup.gameObject.SetActive(false));
        menuDialogGroup.gameObject.SetActive(false);
    }

    private void CreateVolumeSlider(Transform parent)
    {
        GameObject sliderObject = new GameObject("Master Volume Slider", typeof(RectTransform), typeof(Slider));
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.SetParent(parent, false);
        Stretch(sliderRect);

        GameObject background = new GameObject("Slider Background", typeof(RectTransform), typeof(Image));
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.SetParent(sliderRect, false);
        backgroundRect.anchorMin = new Vector2(0f, .35f);
        backgroundRect.anchorMax = new Vector2(1f, .65f);
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = new Color(0f, 0f, 0f, .4f);

        GameObject fill = new GameObject("Slider Fill", typeof(RectTransform), typeof(Image));
        RectTransform fillRect = fill.GetComponent<RectTransform>();
        fillRect.SetParent(sliderRect, false);
        fillRect.anchorMin = new Vector2(0f, .40f);
        fillRect.anchorMax = new Vector2(1f, .60f);
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().color = new Color(1f, 1f, 1f, .85f);

        GameObject handle = new GameObject("Slider Handle", typeof(RectTransform), typeof(Image));
        RectTransform handleRect = handle.GetComponent<RectTransform>();
        handleRect.SetParent(sliderRect, false);
        handleRect.sizeDelta = new Vector2(20f, 30f);
        handle.GetComponent<Image>().color = Color.white;

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.direction = Slider.Direction.LeftToRight;
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle.GetComponent<Image>();
        float volume = PlayerPrefs.GetFloat("Resolution.MasterVolume", AudioListener.volume);
        slider.SetValueWithoutNotify(volume);
        AudioListener.volume = volume;
        slider.onValueChanged.AddListener(value =>
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat("Resolution.MasterVolume", value);
            PlayerPrefs.Save();
        });
    }

    private void OpenMenuDialog(string heading, string body, bool showSettings)
    {
        Transform panelTransform = menuDialogGroup.transform.Find("Dialog Panel");
        Image dialogPanel = panelTransform != null ? panelTransform.GetComponent<Image>() : null;
        if (dialogPanel != null) dialogPanel.color = new Color(0f, 0f, 0f, .4f);
        if (reviewViewport != null) reviewViewport.gameObject.SetActive(false);
        if (reviewEmptyLabel != null) reviewEmptyLabel.gameObject.SetActive(false);
        menuDialogTitle.text = heading;
        menuDialogBody.text = body;
        menuDialogBody.gameObject.SetActive(true);
        if (showSettings)
        {
            menuDialogBody.rectTransform.anchorMin = new Vector2(.30f, .60f);
            menuDialogBody.rectTransform.anchorMax = new Vector2(.70f, .69f);
            RectTransform settingsRect = menuDialogSettings.GetComponent<RectTransform>();
            settingsRect.anchorMin = new Vector2(.30f, .42f);
            settingsRect.anchorMax = new Vector2(.70f, .56f);
            menuDialogSettings.GetComponentInChildren<Slider>(true).SetValueWithoutNotify(AudioListener.volume);
        }
        else
        {
            menuDialogBody.rectTransform.anchorMin = new Vector2(.25f, .31f);
            menuDialogBody.rectTransform.anchorMax = new Vector2(.75f, .68f);
            RectTransform settingsRect = menuDialogSettings.GetComponent<RectTransform>();
            settingsRect.anchorMin = new Vector2(.30f, .41f);
            settingsRect.anchorMax = new Vector2(.70f, .58f);
        }
        menuDialogSettings.SetActive(showSettings);
        menuDialogGroup.gameObject.SetActive(true);
    }

    private void OpenExplorationReview()
    {
        OpenMenuDialog("탐험 후기", "촬영한 사진과 관찰 메모", false);
        Transform panelTransform = menuDialogGroup.transform.Find("Dialog Panel");
        Image panelImage = panelTransform != null ? panelTransform.GetComponent<Image>() : null;
        if (panelImage != null) panelImage.color = new Color(.025f, .035f, .04f, .95f);
        menuDialogBody.rectTransform.anchorMin = new Vector2(.24f, .64f);
        menuDialogBody.rectTransform.anchorMax = new Vector2(.76f, .69f);
        menuDialogBody.alignment = TextAnchor.MiddleCenter;
        menuDialogSettings.SetActive(false);
        RefreshExplorationReview();
        bool hasRecords = reviewRecordCount > 0;
        if (reviewViewport != null) reviewViewport.gameObject.SetActive(hasRecords);
        if (reviewEmptyLabel != null) reviewEmptyLabel.gameObject.SetActive(!hasRecords);
    }

    private void RefreshExplorationReview()
    {
        if (reviewContent == null) return;
        foreach (Transform child in reviewContent) Destroy(child.gameObject);
        foreach (Texture2D texture in reviewTextures) if (texture != null) Destroy(texture);
        reviewTextures.Clear();

        List<FieldEvidenceBook.PhotoReviewRecord> records = FieldEvidenceBook.GetPhotoReviewRecords();
        reviewRecordCount = records.Count;
        float rowHeight = 190f;
        float gap = 10f;
        reviewContent.sizeDelta = new Vector2(0f, records.Count == 0 ? 0f : records.Count * (rowHeight + gap));
        for (int i = 0; i < records.Count; i++)
        {
            FieldEvidenceBook.PhotoReviewRecord record = records[i];
            GameObject card = new GameObject("Review Photo · " + record.title, typeof(RectTransform), typeof(Image));
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.SetParent(reviewContent, false);
            cardRect.anchorMin = new Vector2(0f, 1f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.pivot = new Vector2(.5f, 1f);
            cardRect.anchoredPosition = new Vector2(0f, -i * (rowHeight + gap));
            cardRect.sizeDelta = new Vector2(0f, rowHeight);
            Image cardImage = card.GetComponent<Image>();
            cardImage.color = new Color(.03f, .055f, .065f, .8f);
            cardImage.raycastTarget = false;

            GameObject photoObject = new GameObject("Review Photo", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            RectTransform photoRect = photoObject.GetComponent<RectTransform>(); photoRect.SetParent(cardRect, false);
            photoRect.anchorMin = new Vector2(.025f, .06f); photoRect.anchorMax = new Vector2(.44f, .94f);
            photoRect.offsetMin = photoRect.offsetMax = Vector2.zero;
            RawImage photo = photoObject.GetComponent<RawImage>(); photo.raycastTarget = false;
            Texture2D texture = FieldEvidenceBook.LoadReviewPhotoImage(record.id);
            if (texture != null)
            {
                reviewTextures.Add(texture);
                photo.texture = texture;
                photo.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                photo.GetComponent<AspectRatioFitter>().aspectRatio = (float)texture.width / Mathf.Max(1, texture.height);
            }

            Text heading = CreateText("Review Photo Heading", cardRect,
                (string.IsNullOrWhiteSpace(record.title) ? "탐험 후기 사진" : record.title) + "\n" + (record.recordedAt ?? ""),
                16, TextAnchor.MiddleLeft);
            heading.rectTransform.anchorMin = new Vector2(.47f, .68f); heading.rectTransform.anchorMax = new Vector2(.97f, .96f);
            heading.rectTransform.offsetMin = heading.rectTransform.offsetMax = Vector2.zero;
            heading.fontStyle = FontStyle.Bold;
            Text memo = CreateText("Review Photo Memo", cardRect,
                string.IsNullOrWhiteSpace(record.note) ? "메모 없음" : record.note,
                17, TextAnchor.UpperLeft);
            memo.rectTransform.anchorMin = new Vector2(.47f, .06f); memo.rectTransform.anchorMax = new Vector2(.97f, .65f);
            memo.rectTransform.offsetMin = memo.rectTransform.offsetMax = Vector2.zero;
            memo.horizontalOverflow = HorizontalWrapMode.Wrap;
            memo.verticalOverflow = VerticalWrapMode.Truncate;
        }
        Canvas.ForceUpdateCanvases();
    }

    private CanvasGroup CreateMenuGroup(string name, Transform parent)
    {
        GameObject group = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = group.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect);
        CanvasGroup groupCanvas = group.GetComponent<CanvasGroup>();
        groupCanvas.interactable = true;
        groupCanvas.blocksRaycasts = true;
        return groupCanvas;
    }

    private void CreateQuoteScreen()
    {
        englishGroup = CreateLayer("English Quote UI", 0f);
        koreanGroup = CreateLayer("Korean Quote UI", 0f);
        CreateQuoteBlock(englishGroup.transform, settings.englishQuote, settings.englishAttribution, .63f, .91f);
        CreateQuoteBlock(koreanGroup.transform, settings.koreanQuote, settings.koreanAttribution, .26f, .53f);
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
        fill.sprite = null; fill.color = new Color(0f, 0f, 0f, .4f); Stretch(fill.rectTransform);
        Image edge = CreateImage("Reusable Cyan Panel Edges", parent, Color.white);
        edge.gameObject.SetActive(false);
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
        Image image = go.GetComponent<Image>(); image.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(64); image.type = Image.Type.Sliced; image.color = new Color(0f, 0f, 0f, .4f);
        Button button = go.GetComponent<Button>(); button.targetGraphic = image;
        ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(.86f, .9f, .92f, 1f); colors.pressedColor = Color.white; colors.selectedColor = Color.white; button.colors = colors;
        Text text = CreateText("Editable Button Label", go.transform, label, 24, TextAnchor.MiddleCenter); Stretch(text.rectTransform);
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


