using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Creates the forest discovery progress UI and animates it from RevealManager data.</summary>
public sealed class DiscoveryProgressBar : MonoBehaviour
{
    private const float BarWidth = 660f;
    private const float BarHeight = 62f;
    private Canvas canvas;
    private RectTransform fillRect;
    private Image fillImage;
    private Text percentageText;
    private Sprite emptyBarSprite;
    private Sprite fillBarSprite;
    private Texture2D emptyBarTexture;
    private Texture2D fillBarTexture;
    private float displayedProgress;
    private Coroutine animationRoutine;
    private Coroutine endingRoutine;
    private bool endingStarted;
    private bool initialProgressHandled;
    private static bool hasShownProgressThisSession;
    private static float progressAcrossScenes;
    private bool endingPresentation;
    private bool savedCanvasEnabled;
    private Vector2 savedAnchorMin;
    private Vector2 savedAnchorMax;
    private Vector2 savedPivot;
    private Vector2 savedPosition;
    private Vector2 savedSize;
    private float savedActualProgress;
    private CanvasGroup endingCanvasGroup;
    private float savedCanvasAlpha = 1f;

    public static void ResetForNewRun()
    {
        hasShownProgressThisSession = false;
        progressAcrossScenes = 0f;
        DiscoveryProgressBar active = FindFirstObjectByType<DiscoveryProgressBar>();
        if (active != null) active.ResetDisplay();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateForForest()
    {
        if (FindFirstObjectByType<DiscoveryProgressBar>() != null)
            return;
        new GameObject("Animal Discovery Progress UI", typeof(DiscoveryProgressBar));
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        displayedProgress = progressAcrossScenes;
        BuildUI();
        SetDisplayed(displayedProgress);
        RefreshVisibility();
    }

    private void OnEnable()
    {
        RevealManager.OnProgressChanged += OnProgressChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        RevealManager.OnProgressChanged -= OnProgressChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Update() => RefreshVisibility();

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RefreshVisibility();

    private void RefreshVisibility()
    {
        if (canvas == null) return;
        if (endingPresentation)
        {
            canvas.enabled = true;
            return;
        }
        bool isForest = SceneManager.GetActiveScene().name == "Forest" && !EndingSequenceState.IsActive;
        canvas.enabled = isForest && !ExplorerHud.IsExpanded &&
                         !FieldGuideExperienceUI.IsOpen && !FieldEvidenceBook.IsOpen;
    }

    public IEnumerator PlayEndingCompletion(float duration, Vector2 centeredSize)
    {
        if (canvas == null || fillRect == null) yield break;
        RectTransform barRoot = canvas.transform.Find("Progress Bar Layers") as RectTransform;
        if (barRoot == null) yield break;

        endingPresentation = true;
        endingCanvasGroup = canvas.GetComponent<CanvasGroup>();
        if (endingCanvasGroup == null) endingCanvasGroup = canvas.gameObject.AddComponent<CanvasGroup>();
        savedCanvasAlpha = endingCanvasGroup.alpha;
        endingCanvasGroup.alpha = 1f;
        if (animationRoutine != null) StopCoroutine(animationRoutine);
        animationRoutine = null;
        savedCanvasEnabled = canvas.enabled;
        savedActualProgress = displayedProgress;
        savedAnchorMin = barRoot.anchorMin;
        savedAnchorMax = barRoot.anchorMax;
        savedPivot = barRoot.pivot;
        savedPosition = barRoot.anchoredPosition;
        savedSize = barRoot.sizeDelta;
        canvas.enabled = true;
        canvas.sortingOrder = 2000;
        barRoot.anchorMin = barRoot.anchorMax = new Vector2(.5f, .5f);
        barRoot.pivot = new Vector2(.5f, .5f);
        barRoot.anchoredPosition = Vector2.zero;
        barRoot.sizeDelta = centeredSize;
        float from = displayedProgress;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetDisplayed(Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(.001f, duration)))));
            yield return null;
        }
        SetDisplayed(1f);
    }

    public IEnumerator FadeEndingCompletion(float duration)
    {
        if (endingCanvasGroup == null) yield break;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            endingCanvasGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / Mathf.Max(.001f, duration)));
            yield return null;
        }
        endingCanvasGroup.alpha = 0f;
    }

    public void RestoreAfterEndingCompletion()
    {
        if (canvas == null) return;
        RectTransform barRoot = canvas.transform.Find("Progress Bar Layers") as RectTransform;
        if (barRoot != null)
        {
            barRoot.anchorMin = savedAnchorMin;
            barRoot.anchorMax = savedAnchorMax;
            barRoot.pivot = savedPivot;
            barRoot.anchoredPosition = savedPosition;
            barRoot.sizeDelta = savedSize;
        }
        progressAcrossScenes = savedActualProgress;
        SetDisplayed(savedActualProgress);
        if (endingCanvasGroup != null) endingCanvasGroup.alpha = savedCanvasAlpha;
        canvas.sortingOrder = 950;
        endingPresentation = false;
        canvas.enabled = savedCanvasEnabled;
        RefreshVisibility();
    }

    private IEnumerator Start()
    {
        // Wait until Revealable.Start has registered every animal in the scene.
        while (RevealManager.Instance != null && !RevealManager.Instance.ProgressRegistrationReady)
            yield return null;
        if (RevealManager.Instance != null && !initialProgressHandled)
        {
            int completed = RevealManager.Instance.CompletedAnimalCount;
            int total = RevealManager.Instance.TotalAnimalCount;
            bool shouldAnimate = hasShownProgressThisSession && total > 0 && Mathf.Abs((float)completed / total - displayedProgress) > .001f;
            ApplyProgress(completed, total, shouldAnimate);
            initialProgressHandled = true;
        }
        hasShownProgressThisSession = true;
    }

    private void BuildUI()
    {
        GameObject canvasObject = new GameObject("Discovery Progress Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 950;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;
        canvasObject.GetComponent<GraphicRaycaster>().enabled = false;

        emptyBarTexture = CreateBarTexture(false);
        fillBarTexture = CreateBarTexture(true);
        emptyBarSprite = Sprite.Create(emptyBarTexture, new Rect(0f, 0f, emptyBarTexture.width, emptyBarTexture.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(26f, 26f, 18f, 18f));
        fillBarSprite = Sprite.Create(fillBarTexture, new Rect(0f, 0f, fillBarTexture.width, fillBarTexture.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22f, 22f, 14f, 14f));

        RectTransform barRoot = CreateRect("Progress Bar Layers", canvasObject.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-42f, 42f), new Vector2(BarWidth, BarHeight));
        Image glow = CreateImage("Cyan Edge Glow", barRoot, emptyBarSprite, new Vector2(-7f, -7f), new Vector2(7f, 7f));
        glow.color = new Color(.12f, .82f, 1f, .28f);
        CreateImage("Empty Progress Bar", barRoot, emptyBarSprite, Vector2.zero, Vector2.zero);

        RectTransform fillHost = CreateRect("Progress Fill Track", barRoot, Vector2.zero, Vector2.one, new Vector2(0f, .5f), new Vector2(7f, 0f), new Vector2(-14f, -14f));
        fillRect = CreateRect("Light Blue Progress Fill", fillHost, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, .5f), Vector2.zero, new Vector2(0f, 0f));
        fillImage = fillRect.gameObject.AddComponent<Image>();
        fillImage.sprite = fillBarSprite;
        fillImage.type = Image.Type.Sliced;
        fillImage.raycastTarget = false;
        fillImage.enabled = false;

        RectTransform labelRect = CreateRect("Editable Percentage Text", barRoot, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        percentageText = labelRect.gameObject.AddComponent<Text>();
        percentageText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        percentageText.fontSize = 23;
        percentageText.fontStyle = FontStyle.Bold;
        percentageText.color = new Color(.55f, .91f, 1f, 1f);
        percentageText.alignment = TextAnchor.MiddleCenter;
        percentageText.raycastTarget = false;
        percentageText.text = "0%";
    }

    private static Image CreateImage(string name, RectTransform parent, Sprite sprite, Vector2 insetMin, Vector2 insetMax)
    {
        RectTransform rect = CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        rect.offsetMin = insetMin;
        rect.offsetMax = insetMax;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        return image;
    }

    private static Texture2D CreateBarTexture(bool fill)
    {
        const int width = 512;
        const int height = 64;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        texture.name = fill ? "Discovery Progress Fill Texture" : "Discovery Progress Empty Texture";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color32[] pixels = new Color32[width * height];
        Vector2[] points = {
            new Vector2(18, 0), new Vector2(width - 18, 0), new Vector2(width, 18),
            new Vector2(width, height - 18), new Vector2(width - 18, height), new Vector2(18, height),
            new Vector2(0, height - 18), new Vector2(0, 18)
        };
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Vector2 p = new Vector2(x + .5f, y + .5f);
            if (!IsInsideOctagon(p, points)) continue;
            if (fill)
            {
                Color c = Color.Lerp(new Color(.025f, .34f, .64f, 1f), new Color(.13f, .88f, 1f, 1f), x / (float)(width - 1));
                if (Mathf.Min(y, height - 1 - y) < 3f) c = Color.Lerp(c, new Color(.42f, .96f, 1f, 1f), .45f);
                pixels[y * width + x] = c;
            }
            else
            {
                pixels[y * width + x] = DistanceToPolygon(p, points) < 3.6f
                    ? new Color(.08f, .82f, 1f, 1f)
                    : new Color(.008f, .055f, .13f, 1f);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static bool IsInsideOctagon(Vector2 point, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i], b = polygon[j];
            if (((a.y > point.y) != (b.y > point.y)) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }

    private static float DistanceToPolygon(Vector2 point, Vector2[] polygon)
    {
        float nearest = float.MaxValue;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i], segment = polygon[(i + 1) % polygon.Length] - a;
            float t = segment.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, segment) / segment.sqrMagnitude) : 0f;
            nearest = Mathf.Min(nearest, Vector2.Distance(point, a + segment * t));
        }
        return nearest;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private void OnProgressChanged(int completed, int total)
    {
        bool animate = initialProgressHandled || hasShownProgressThisSession;
        ApplyProgress(completed, total, animate);
        initialProgressHandled = true;
    }

    private void ApplyProgress(int completed, int total, bool animate)
    {
        float target = total > 0 ? Mathf.Clamp01((float)completed / total) : 0f;
        if (animationRoutine != null) StopCoroutine(animationRoutine);
        animationRoutine = null;
        if (animate)
            animationRoutine = StartCoroutine(AnimateTo(target, .85f));
        else
            SetDisplayed(target);

        if (!EndingSequenceState.IsActive && target >= 1f && total > 0 && SceneManager.GetActiveScene().name == "Forest")
        {
            if (!endingStarted && endingRoutine == null)
                endingRoutine = StartCoroutine(LoadEndingAfterFill());
        }
        else
        {
            endingStarted = false;
            if (endingRoutine != null) { StopCoroutine(endingRoutine); endingRoutine = null; }
        }
    }

    private IEnumerator AnimateTo(float target, float duration)
    {
        float from = displayedProgress;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetDisplayed(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration))));
            yield return null;
        }
        SetDisplayed(target);
        animationRoutine = null;
    }

    private void SetDisplayed(float value)
    {
        displayedProgress = Mathf.Clamp01(value);
        progressAcrossScenes = displayedProgress;
        float hostWidth = BarWidth - 14f;
        fillRect.sizeDelta = new Vector2(hostWidth * displayedProgress, 0f);
        fillImage.enabled = displayedProgress > .001f;
        percentageText.text = Mathf.RoundToInt(displayedProgress * 100f) + "%";
    }

    private void ResetDisplay()
    {
        if (animationRoutine != null) StopCoroutine(animationRoutine);
        if (endingRoutine != null) StopCoroutine(endingRoutine);
        animationRoutine = null;
        endingRoutine = null;
        endingStarted = false;
        initialProgressHandled = false;
        SetDisplayed(0f);
    }

    private IEnumerator LoadEndingAfterFill()
    {
        while (animationRoutine != null) yield return null;
        yield return new WaitForSecondsRealtime(.75f);
        endingStarted = true;
        SceneManager.LoadScene("Ending");
        endingRoutine = null;
    }
}
