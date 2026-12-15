using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Translucent field-guide overlay, clickable keyword groups, and top-left controls.</summary>
public sealed class FieldGuidePresentation : MonoBehaviour
{
    private static readonly string[] Categories = { "분류", "색깔", "크기", "발가락 개수", "서식 공간" };
    private static readonly string[] SizeOptions = { "작음", "중간", "큼" };
    private static readonly string[] HabitatOptions = { "큰나무", "덤불", "땅속굴", "물가", "해안" };
    private static readonly string[] ColorLabels = { "검은색", "회색", "흰색", "누런색/갈색", "붉은색/적갈색", "노란색", "올리브색", "파란색", "주황색" };
    private static readonly string[] ColorTokens = { "검은색", "회색", "흰색", "갈색", "적갈색", "노란색", "초록색", "파란색", "주황색" };
    private static readonly string[] ColorSwatches = { "#242326", "#85888A", "#F4F4F0", "#B68A5C", "#8F2E27", "#E8D52A", "#626D49", "#456FA7", "#C36B24" };
    private static readonly Color[] CategoryAccents =
    {
        new Color32(49, 205, 176, 255), new Color32(255, 129, 105, 255),
        new Color32(245, 183, 74, 255), new Color32(116, 188, 107, 255),
        new Color32(194, 148, 101, 255)
    };

    private static FieldGuidePresentation instance;
    private static Sprite roundedSprite;
    private static Texture2D roundedTexture;
    private static Sprite octagonSprite;
    private static Texture2D octagonTexture;
    private static readonly Dictionary<int, Sprite> octagonVariants = new Dictionary<int, Sprite>();
    private static readonly Dictionary<int, Texture2D> octagonVariantTextures = new Dictionary<int, Texture2D>();
    private static Font codexFont;
    private RectTransform canvasRect;
    private CanvasGroup panelCanvasGroup;
    private RectTransform techFrameRoot;
    private Canvas overlayCanvas;
    private Button searchButton;
    private Button resetButton;
    private bool opening;
    private float transitionStarted;
    private float transitionFromAlpha;
    private float transitionOffset;
    private float transitionFromOffset;
    private float transitionTargetOffset;
    private const float TransitionDuration = 0.22f;
    private const float CategoryButtonHeight = 44f;
    private const float CategoryButtonGap = 10f;
    private const float SmallButtonHeight = CategoryButtonHeight * .9f;
    private const float UtilityButtonHeight = CategoryButtonHeight * .8f;
    private const float OptionTopGap = 34f;
    private static readonly Vector2 NotesPanelExpandedSize = new Vector2(400f, 300f);
    private static readonly Vector2 NotesPanelCollapsedSize = new Vector2(44f, 36f);

    public static bool IsAvailable => instance != null;
    public static Sprite RoundedPanelSprite { get { EnsureRoundedSprite(); return roundedSprite; } }
    public static Sprite OctagonalButtonSprite { get { EnsureOctagonSprite(); return octagonSprite; } }
    public static Sprite OctagonalButtonSpriteForHeight(float height)
    {
        int cut = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(20f, height) * 10f / 44f), 4, 18);
        return GetOctagonSprite(cut);
    }

    public static Vector2 GetSharedPanelSize()
    {
        return instance != null ? new Vector2(instance.PanelWidth(), instance.PanelHeight()) : new Vector2(1843f, 820f);
    }

    public static Vector2 GetMatchButtonCenterPosition()
    {
        float panelHeight = instance != null ? instance.PanelHeight() : 820f;
        return new Vector2(0f, panelHeight * .5f - 664f - SmallButtonHeight * .5f);
    }

    public static void SetGuideOpen(bool open)
    {
        if (instance != null) instance.Transition(open);
    }
    private RectTransform journalPanel;
    private RectTransform categoryRoot;
    private RectTransform keywordRoot;
    private InputField searchField;
    private Text guideHeader;
    private GameObject topLeftControls;
    private RectTransform topLeftControlsRect;
    private GameObject topLeftControlsBody;
    private GameObject topLeftControlsGlow;
    private Text topLeftCollapseGlyph;
    private RectTransform topLeftToggleRect;
    private bool topLeftControlsCollapsed;
    private int activeCategory;
    private readonly HashSet<string> selectedKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private Button recordsCloseButton;
    private RectTransform recordsPanel;
    private RectTransform recordsViewport;
    private RectTransform recordsContent;
    private ScrollRect recordsScroll;
    private bool showingRecords;
    private readonly HashSet<string> selectedColors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private Text colorSelectionCount;
    private Text choiceSummaryText;
    private readonly Dictionary<Button, HoverButtonStyle> hoverButtonStyles = new Dictionary<Button, HoverButtonStyle>();
    private int selectedToeCount = 1;
    private bool toeFilterSelected;

    private sealed class HoverButtonStyle
    {
        public Button button;
        public Image image;
        public Text label;
        public Color normalColor;
        public Color hoverColor;
        public Color normalText;
        public Color hoverText;
        public bool persistentSelection;
        public bool cooldownAfterClick;
        public Func<bool> isSelected;
        public bool pointerInside;
        public float hoverBlockedUntil;
    }

    private void Start()
    {
        canvasRect = transform as RectTransform;
        Transform panelTransform = transform.Find("Field notes panel");
        if (panelTransform == null) return;
        journalPanel = panelTransform as RectTransform;
        instance = this;
        EnsureUiEventPath();
        panelCanvasGroup = journalPanel.GetComponent<CanvasGroup>();
        if (panelCanvasGroup == null) panelCanvasGroup = journalPanel.gameObject.AddComponent<CanvasGroup>();
        panelCanvasGroup.alpha = 0f;
        journalPanel.gameObject.SetActive(false);
        Transform searchBackground = journalPanel.Find("Search Background");
        searchField = searchBackground != null ? searchBackground.GetComponent<InputField>() : null;
        if (searchField == null)
            searchField = journalPanel.GetComponentsInChildren<InputField>(true).FirstOrDefault();
        if (searchField == null) return;
        if (searchBackground != null) searchBackground.gameObject.SetActive(false);
        Font interfaceFont = GetCodexFont();
        if (interfaceFont != null)
            foreach (Text text in journalPanel.GetComponentsInChildren<Text>(true))
                if (text != null) text.font = interfaceFont;

        Canvas rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null)
        {
            overlayCanvas = journalPanel.GetComponent<Canvas>();
            if (overlayCanvas == null) overlayCanvas = journalPanel.gameObject.AddComponent<Canvas>();
            int highestCanvasOrder = rootCanvas.sortingOrder;
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas != null && canvas != overlayCanvas) highestCanvasOrder = Mathf.Max(highestCanvasOrder, canvas.sortingOrder);
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = highestCanvasOrder + 10;
            if (journalPanel.GetComponent<GraphicRaycaster>() == null)
                journalPanel.gameObject.AddComponent<GraphicRaycaster>();
        }

        BuildTopLeftNotes();
        BuildKeywordControls();
        AnimalPhotoPickerUI.AttachEmbedded(journalPanel);
        BuildTechFrame();
        BuildRecordsPanel();
        LayoutPanel();
        StyleQuickPanel();
        transitionOffset = PanelWidth();
        transitionFromOffset = transitionTargetOffset = transitionOffset;
        LayoutPanel();
        ObservationDatabase.RecordsChanged += OnRecordsChanged;
    }

    private void OnDestroy()
    {
        ObservationDatabase.RecordsChanged -= OnRecordsChanged;
        FieldEvidenceBook.SetOpenButtonVisible(true);
        if (instance == this) instance = null;
        if (roundedSprite != null) Destroy(roundedSprite);
        if (roundedTexture != null) Destroy(roundedTexture);
        if (octagonSprite != null) Destroy(octagonSprite);
        if (octagonTexture != null) Destroy(octagonTexture);
        foreach (Sprite sprite in octagonVariants.Values) if (sprite != null) Destroy(sprite);
        foreach (Texture2D texture in octagonVariantTextures.Values) if (texture != null) Destroy(texture);
        octagonVariants.Clear();
        octagonVariantTextures.Clear();
        roundedSprite = null;
        roundedTexture = null;
        octagonSprite = null;
        octagonTexture = null;
    }

    private void Transition(bool open)
    {
        opening = open;
        transitionStarted = Time.unscaledTime;
        transitionFromAlpha = panelCanvasGroup != null ? panelCanvasGroup.alpha : 1f;
        transitionFromOffset = transitionOffset;
        transitionTargetOffset = open ? 0f : PanelWidth();
        if (open)
        {
            AnimalPhotoPickerUI.RefreshEmbeddedGallery();
            FieldEvidenceBook.SetOpenButtonVisible(false);
            if (topLeftControls != null) topLeftControls.SetActive(false);
            journalPanel.gameObject.SetActive(true);
            journalPanel.SetAsLastSibling();
            panelCanvasGroup.interactable = true;
            panelCanvasGroup.blocksRaycasts = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (panelCanvasGroup != null)
        {
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }
    }

    private void LateUpdate()
    {
        if (journalPanel == null) return;
        bool active = journalPanel.gameObject.activeSelf;
        if (!active) return;
        if (opening)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        float t = Mathf.Clamp01((Time.unscaledTime - transitionStarted) / TransitionDuration);
        float eased = t * t * (3f - 2f * t);
        float targetAlpha = opening ? 1f : 0f;
        if (panelCanvasGroup != null) panelCanvasGroup.alpha = Mathf.Lerp(transitionFromAlpha, targetAlpha, eased);
        transitionOffset = Mathf.Lerp(transitionFromOffset, transitionTargetOffset, eased);
        LayoutPanel();
        RefreshHoverButtonStyles();
        if (t >= 1f && !opening)
        {
            journalPanel.gameObject.SetActive(false);
            FieldEvidenceBook.SetOpenButtonVisible(true);
            if (topLeftControls != null) topLeftControls.SetActive(true);
            if (!ExplorerHud.IsExpanded && !FieldGuideExperienceUI.IsOpen && !FieldEvidenceBook.IsOpen && !FieldObservationUI.IsOpen && !ObservationUI.IsOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }

    private void EnsureUiEventPath()
    {
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null)
            canvas.gameObject.AddComponent<GraphicRaycaster>();

        EventSystem eventSystem = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject eventSystemObject = new GameObject("Field Guide EventSystem", typeof(EventSystem));
            eventSystem = eventSystemObject.GetComponent<EventSystem>();
        }
        if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            InputSystemUIInputModule input = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            input.AssignDefaultActions();
        }
    }

    private void TransitionSearch()
    {
        ExplorerHud hud = GetComponent<ExplorerHud>();
        if (hud != null) hud.PerformSearch();
    }

    private void ResetSearch()
    {
        selectedKeywords.Clear();
        selectedColors.Clear();
        toeFilterSelected = false;
        if (searchField != null) searchField.text = "";
        RefreshChoiceSummary();
        InvalidateSearchResults();
        ShowCategory(activeCategory);
        if (showingRecords) ToggleRecords();
    }

    private void BuildTopLeftNotes()
    {
        var panel = new GameObject("Field Notes Controls", typeof(RectTransform), typeof(Image));
        topLeftControls = panel;
        topLeftControlsRect = panel.GetComponent<RectTransform>();
        topLeftControlsRect.SetParent(transform, false);
        topLeftControlsRect.anchorMin = topLeftControlsRect.anchorMax = new Vector2(0f, 1f);
        topLeftControlsRect.pivot = new Vector2(0f, 1f);
        topLeftControlsRect.anchoredPosition = new Vector2(28f, -84f);
        topLeftControlsRect.sizeDelta = NotesPanelExpandedSize;

        Image image = panel.GetComponent<Image>();
        image.color = ColorHex("#031629F2");
        image.raycastTarget = false;
        ApplyOctagonal(image);
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = ColorHex("#43D8F2E8");
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = true;

        AddNotesFrameGlow(panel.transform as RectTransform);
        AddNotesFrameDetails(topLeftControlsRect);

        GameObject toggleObject = new GameObject("Field Notes Collapse Toggle", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform toggleRect = toggleObject.GetComponent<RectTransform>();
        topLeftToggleRect = toggleRect;
        toggleRect.SetParent(topLeftControlsRect, false);
        toggleRect.anchorMin = toggleRect.anchorMax = new Vector2(1f, 1f);
        toggleRect.pivot = new Vector2(1f, 1f);
        toggleRect.anchoredPosition = new Vector2(-12f, -10f);
        toggleRect.sizeDelta = new Vector2(34f, 30f);
        Image toggleImage = toggleObject.GetComponent<Image>();
        toggleImage.color = ColorHex("#075681E8");
        toggleImage.raycastTarget = true;
        ApplyOctagonal(toggleImage);
        Button toggleButton = toggleObject.GetComponent<Button>();
        toggleButton.targetGraphic = toggleImage;
        ColorBlock toggleColors = toggleButton.colors;
        toggleColors.normalColor = Color.white;
        toggleColors.highlightedColor = ColorHex("#A3EEFF");
        toggleColors.pressedColor = ColorHex("#66DDF6");
        toggleButton.colors = toggleColors;
        topLeftCollapseGlyph = MakeText("Field Notes Collapse Glyph", toggleRect, "⌃", 22, ColorHex("#F2FAFF"), Vector2.zero, toggleRect.sizeDelta, TextAnchor.MiddleCenter);
        topLeftCollapseGlyph.rectTransform.anchorMin = Vector2.zero;
        topLeftCollapseGlyph.rectTransform.anchorMax = Vector2.one;
        topLeftCollapseGlyph.rectTransform.pivot = new Vector2(.5f, .5f);
        topLeftCollapseGlyph.rectTransform.offsetMin = topLeftCollapseGlyph.rectTransform.offsetMax = Vector2.zero;
        topLeftCollapseGlyph.raycastTarget = false;
        toggleButton.onClick.AddListener(ToggleTopLeftControls);

        topLeftControlsBody = new GameObject("Field Notes Instruction Rows", typeof(RectTransform));
        RectTransform bodyRect = topLeftControlsBody.GetComponent<RectTransform>();
        bodyRect.SetParent(topLeftControlsRect, false);
        bodyRect.anchorMin = bodyRect.anchorMax = new Vector2(0f, 1f);
        bodyRect.pivot = new Vector2(0f, 1f);
        bodyRect.anchoredPosition = Vector2.zero;
        bodyRect.sizeDelta = NotesPanelExpandedSize;

        string[] keys = { "방향키", "마우스", "Q", "SPACE", "B", "P" };
        string[] descriptions = { "이동", "시점 바꾸기", "관찰 기록 등록", "사진 찍기", "쌍안경 관찰", "도감 열기" };
        for (int i = 0; i < keys.Length; i++)
        {
            float y = 58f + i * 38f;
            AddNotesKeycap(bodyRect, keys[i], y, i < 2 ? 98f : 80f);
            MakeText("Field Notes Instruction " + i, bodyRect, descriptions[i], 16,
                ColorHex("#F0F2F5"), new Vector2(132f, -y), new Vector2(246f, 30f), TextAnchor.MiddleLeft);
            if (i < keys.Length - 1)
                AddNotesDecoration(bodyRect, "Instruction Separator " + i,
                    new Vector2(18f, -(y + 35f)), new Vector2(364f, 1f), ColorHex("#8DD7E66B"));
        }
    }

    private static void AddNotesKeycap(Transform parent, string label, float y, float width)
    {
        GameObject keycap = new GameObject("Field Notes Keycap " + label, typeof(RectTransform), typeof(Image), typeof(Outline));
        RectTransform rect = keycap.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(18f, -y);
        rect.sizeDelta = new Vector2(width, 30f);
        Image image = keycap.GetComponent<Image>();
        image.color = ColorHex("#064A74E8");
        image.raycastTarget = false;
        ApplyOctagonal(image);
        Outline outline = keycap.GetComponent<Outline>();
        outline.effectColor = ColorHex("#23C9F5E0");
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        outline.useGraphicAlpha = true;
        Text keyText = MakeText("Keycap Label", rect, label, label == "SPACE" ? 13 : 14,
            ColorHex("#F1FAFF"), Vector2.zero, rect.sizeDelta, TextAnchor.MiddleCenter);
        keyText.rectTransform.anchorMin = Vector2.zero;
        keyText.rectTransform.anchorMax = Vector2.one;
        keyText.rectTransform.offsetMin = keyText.rectTransform.offsetMax = Vector2.zero;
    }

    private void AddNotesFrameGlow(RectTransform panelRect)
    {
        if (panelRect == null || panelRect.parent == null) return;
        GameObject glowObject = new GameObject("Field Notes Cyan Frame Glow", typeof(RectTransform), typeof(Image));
        topLeftControlsGlow = glowObject;
        RectTransform glowRect = glowObject.GetComponent<RectTransform>();
        glowRect.SetParent(panelRect.parent, false);
        glowRect.anchorMin = glowRect.anchorMax = panelRect.anchorMin;
        glowRect.pivot = panelRect.pivot;
        glowRect.anchoredPosition = panelRect.anchoredPosition;
        glowRect.sizeDelta = NotesPanelExpandedSize + new Vector2(8f, 8f);
        Image glow = glowObject.GetComponent<Image>();
        glow.sprite = OctagonalButtonSpriteForHeight(NotesPanelExpandedSize.y);
        glow.type = Image.Type.Sliced;
        glow.color = ColorHex("#087DAA50");
        glow.raycastTarget = false;
        glowRect.SetSiblingIndex(panelRect.GetSiblingIndex());
    }

    private static void AddNotesFrameDetails(RectTransform panelRect)
    {
        Color bright = ColorHex("#38D7F5E8");
        Color dim = ColorHex("#178AB9B8");

        AddNotesDecoration(panelRect, "Frame Top Left Horizontal", new Vector2(14f, -12f), new Vector2(25f, 2f), bright);
        AddNotesDecoration(panelRect, "Frame Top Left Vertical", new Vector2(14f, -12f), new Vector2(2f, 22f), bright);
        AddNotesDecoration(panelRect, "Frame Bottom Left Horizontal", new Vector2(14f, -286f), new Vector2(25f, 2f), dim);
        AddNotesDecoration(panelRect, "Frame Bottom Left Vertical", new Vector2(14f, -266f), new Vector2(2f, 22f), dim);
        AddNotesDecoration(panelRect, "Frame Bottom Right Horizontal", new Vector2(361f, -286f), new Vector2(25f, 2f), bright);
        AddNotesDecoration(panelRect, "Frame Bottom Right Vertical", new Vector2(384f, -266f), new Vector2(2f, 22f), bright);

        for (int i = 0; i < 3; i++)
        {
            RectTransform topSlash = AddNotesDecoration(panelRect, "Frame Top Slashes " + i,
                new Vector2(48f + i * 8f, -15f), new Vector2(3f, 10f), bright);
            topSlash.localRotation = Quaternion.Euler(0f, 0f, 35f);
            RectTransform bottomSlash = AddNotesDecoration(panelRect, "Frame Bottom Slashes " + i,
                new Vector2(358f + i * 8f, -275f), new Vector2(3f, 10f), bright);
            bottomSlash.localRotation = Quaternion.Euler(0f, 0f, 35f);
        }
    }

    private static RectTransform AddNotesDecoration(Transform parent, string objectName, Vector2 position, Vector2 size, Color color)
    {
        GameObject decoration = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = decoration.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = decoration.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private void ToggleTopLeftControls()
    {
        topLeftControlsCollapsed = !topLeftControlsCollapsed;
        if (topLeftControlsGlow != null) topLeftControlsGlow.SetActive(!topLeftControlsCollapsed);
        if (topLeftControlsRect != null)
            topLeftControlsRect.sizeDelta = topLeftControlsCollapsed ? NotesPanelCollapsedSize : NotesPanelExpandedSize;
        if (topLeftControlsRect != null)
        {
            Image panelImage = topLeftControlsRect.GetComponent<Image>();
            if (panelImage != null) panelImage.enabled = !topLeftControlsCollapsed;
            Outline outline = topLeftControlsRect.GetComponent<Outline>();
            if (outline != null) outline.enabled = !topLeftControlsCollapsed;
            for (int i = 0; i < topLeftControlsRect.childCount; i++)
            {
                Transform child = topLeftControlsRect.GetChild(i);
                if (topLeftToggleRect != null && child == topLeftToggleRect) continue;
                child.gameObject.SetActive(!topLeftControlsCollapsed);
            }
        }
        if (topLeftControlsBody != null) topLeftControlsBody.SetActive(!topLeftControlsCollapsed);
        if (topLeftCollapseGlyph != null) topLeftCollapseGlyph.text = topLeftControlsCollapsed ? "⌄" : "⌃";
    }

    private void BuildKeywordControls()
    {
        guideHeader = journalPanel.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Objective");
        var categoryObject = new GameObject("Keyword Categories", typeof(RectTransform));
        categoryRoot = categoryObject.GetComponent<RectTransform>(); categoryRoot.SetParent(journalPanel, false);
        ConfigureTopLeft(categoryRoot, new Vector2(18f, -100f), Vector2.zero);

        var choicesObject = new GameObject("Keyword Choices", typeof(RectTransform));
        keywordRoot = choicesObject.GetComponent<RectTransform>(); keywordRoot.SetParent(journalPanel, false);
        ConfigureTopLeft(keywordRoot, new Vector2(18f, -140f), Vector2.zero);

        for (int i = 0; i < Categories.Length; i++)
        {
            int captured = i;
            var button = MakeButton("Keyword Category • " + Categories[i], categoryRoot, Categories[i]);
            ApplyCategoryPalette(button, captured, captured == activeCategory);
            button.onClick.AddListener(() => ShowCategory(captured));
        }
        searchButton = MakeButton("Search Keywords Button", journalPanel, "검색");
        resetButton = MakeButton("Reset Keywords Button", journalPanel, "초기화");
        searchButton.onClick.AddListener(TransitionSearch);
        resetButton.onClick.AddListener(ResetSearch);
        choiceSummaryText = MakeText("Selected Filters Summary", journalPanel, "선택한 관찰 조건 없음", 19,
            ColorHex("#EAF8FFFF"), Vector2.zero, new Vector2(400f, 44f), TextAnchor.MiddleCenter);
        choiceSummaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
        choiceSummaryText.verticalOverflow = VerticalWrapMode.Truncate;
        ShowCategory(0);
    }

    private void BuildTechFrame()
    {
        if (journalPanel == null || techFrameRoot != null) return;
        techFrameRoot = new GameObject("Field Guide Circuit Frame", typeof(RectTransform)).GetComponent<RectTransform>();
        techFrameRoot.SetParent(journalPanel, false);
        techFrameRoot.anchorMin = Vector2.zero;
        techFrameRoot.anchorMax = Vector2.one;
        techFrameRoot.offsetMin = Vector2.zero;
        techFrameRoot.offsetMax = Vector2.zero;
        techFrameRoot.SetAsFirstSibling();

        Color outer = ColorHex("#48D8F2B8");
        Color inner = ColorHex("#31BBDDA0");
        // Thin, interrupted rails echo the reference's layered circuit frame.
        AddFrameHorizontal("Top rail left", .045f, .035f, .38f, 1.4f, outer);
        AddFrameHorizontal("Top rail right", .62f, .035f, .955f, 1.4f, outer);
        AddFrameHorizontal("Top inner trace left", .06f, .052f, .34f, 1f, inner);
        AddFrameHorizontal("Top inner trace right", .66f, .052f, .94f, 1f, inner);
        AddFrameHorizontal("Bottom rail left", .045f, .965f, .40f, 1.4f, outer);
        AddFrameHorizontal("Bottom rail right", .60f, .965f, .955f, 1.4f, outer);
        AddFrameHorizontal("Bottom inner trace left", .06f, .948f, .36f, 1f, inner);
        AddFrameHorizontal("Bottom inner trace right", .64f, .948f, .94f, 1f, inner);
        AddFrameVertical("Left rail upper", .04f, .09f, .42f, 1.4f, outer);
        AddFrameVertical("Left rail lower", .04f, .58f, .91f, 1.4f, outer);
        AddFrameVertical("Left inner trace upper", .055f, .12f, .39f, 1f, inner);
        AddFrameVertical("Left inner trace lower", .055f, .61f, .88f, 1f, inner);
        AddFrameVertical("Right rail upper", .96f, .09f, .42f, 1.4f, outer);
        AddFrameVertical("Right rail lower", .96f, .58f, .91f, 1.4f, outer);
        AddFrameVertical("Right inner trace upper", .945f, .12f, .39f, 1f, inner);
        AddFrameVertical("Right inner trace lower", .945f, .61f, .88f, 1f, inner);

        AddFrameNode("Top node left", .24f, .035f, 5f, ColorHex("#53DFF4D8"));
        AddFrameNode("Top node right", .77f, .052f, 4f, ColorHex("#53DFF4C8"));
        AddFrameNode("Left node", .04f, .52f, 5f, ColorHex("#53DFF4D8"));
        AddFrameNode("Right node", .96f, .48f, 5f, ColorHex("#53DFF4D8"));
        AddFrameNode("Bottom node", .39f, .965f, 5f, ColorHex("#53DFF4D8"));
        AddFrameHorizontal("Upper right micro trace", .80f, .075f, .90f, 1f, inner);
        AddFrameHorizontal("Lower left micro trace", .10f, .925f, .20f, 1f, inner);
    }

    private void AddFrameHorizontal(string name, float left, float top, float right, float thickness, Color color)
    {
        Image image = CreateFrameElement(name, color);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(left, 1f - top);
        rect.anchorMax = new Vector2(right, 1f - top);
        rect.offsetMin = new Vector2(0f, -thickness * .5f);
        rect.offsetMax = new Vector2(0f, thickness * .5f);
    }

    private void AddFrameVertical(string name, float x, float top, float bottom, float thickness, Color color)
    {
        Image image = CreateFrameElement(name, color);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(x, 1f - bottom);
        rect.anchorMax = new Vector2(x, 1f - top);
        rect.offsetMin = new Vector2(-thickness * .5f, 0f);
        rect.offsetMax = new Vector2(thickness * .5f, 0f);
    }

    private void AddFrameNode(string name, float x, float y, float size, Color color)
    {
        Image image = CreateFrameElement(name, color);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(x, 1f - y);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(size, size);
    }

    private Image CreateFrameElement(string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(techFrameRoot, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void BuildRecordsPanel()
    {
        recordsPanel = new GameObject("My Observation Records", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        recordsPanel.SetParent(journalPanel, false);
        var image = recordsPanel.GetComponent<Image>(); image.color = ColorHex("#20252DEE"); ApplyRounded(image);
        MakeText("Observation Records Heading", recordsPanel, "나의 현장 기록", 19, ColorHex("#F0F2F5"), new Vector2(14f, -10f), new Vector2(360f, 34f), TextAnchor.MiddleLeft);
        GameObject scrollObject = new GameObject("Observation Records Scroll", typeof(RectTransform), typeof(ScrollRect));
        RectTransform scrollRect = scrollObject.GetComponent<RectTransform>(); scrollRect.SetParent(recordsPanel, false);
        GameObject viewportObject = new GameObject("Observation Records Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
        recordsViewport = viewportObject.GetComponent<RectTransform>(); recordsViewport.SetParent(scrollRect, false);
        recordsViewport.anchorMin = Vector2.zero; recordsViewport.anchorMax = Vector2.one; recordsViewport.offsetMin = Vector2.zero; recordsViewport.offsetMax = Vector2.zero;
        Image viewportImage = viewportObject.GetComponent<Image>(); viewportImage.color = new Color(1f,1f,1f,.01f); viewportImage.raycastTarget = true;
        viewportObject.GetComponent<Mask>().showMaskGraphic = false;
        GameObject contentObject = new GameObject("Observation Records Content", typeof(RectTransform));
        recordsContent = contentObject.GetComponent<RectTransform>(); recordsContent.SetParent(recordsViewport, false);
        recordsContent.anchorMin = new Vector2(0f,1f); recordsContent.anchorMax = new Vector2(1f,1f); recordsContent.pivot = new Vector2(.5f,1f);
        recordsContent.sizeDelta = new Vector2(0f, 240f);
        recordsScroll = scrollObject.GetComponent<ScrollRect>(); recordsScroll.content = recordsContent; recordsScroll.viewport = recordsViewport;
        recordsScroll.horizontal = false; recordsScroll.vertical = true; recordsScroll.movementType = ScrollRect.MovementType.Clamped;
        recordsCloseButton = MakeButton("Close Observation Records", recordsPanel, "닫기");
        recordsCloseButton.onClick.AddListener(ToggleRecords);
        recordsPanel.gameObject.SetActive(false);
        RefreshRecords();
    }

    private void ToggleRecords()
    {
        showingRecords = !showingRecords;
        if (recordsPanel != null) recordsPanel.gameObject.SetActive(showingRecords);
        if (showingRecords) { RefreshRecords(); recordsPanel.SetAsLastSibling(); }
        else if (journalPanel != null && keywordRoot != null) keywordRoot.SetAsLastSibling();
    }

    private void StyleQuickPanel()
    {
        Image panelImage = journalPanel.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.color = ColorHex("#0B4E7760");
            ApplyOctagonal(panelImage);
            Outline outline = panelImage.GetComponent<Outline>();
            if (outline == null) outline = panelImage.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.26f, .82f, 1f, .46f);
            outline.effectDistance = new Vector2(2f, -2f);
            outline.useGraphicAlpha = true;
        }

        Image searchBackground = journalPanel.Find("Search Background") != null
            ? journalPanel.Find("Search Background").GetComponent<Image>() : null;
        if (searchBackground != null)
        {
            searchBackground.color = ColorHex("#082F4BCF");
            ApplyRounded(searchBackground);
        }
        StyleButton(searchButton, ColorHex("#55BCE9D9"), ColorHex("#78D8F7EB"), true, ColorHex("#F0F8FC"));
        RegisterHoverButton(searchButton, ColorHex("#55BCE9D9"), ColorHex("#78D8F7EB"),
            ColorHex("#F0F8FC"), ColorHex("#10202B"), false, null, true);
        StyleButton(resetButton, ColorHex("#F4F6F8"), ColorHex("#DCE8EE"), true, ColorHex("#111820"));
        RegisterHoverButton(resetButton, ColorHex("#F4F6F8"), ColorHex("#CDEBFA"),
            ColorHex("#111820"), ColorHex("#111820"), false, null, true);
        StyleButton(recordsCloseButton, ColorHex("#303640"), ColorHex("#00D2B8"));
        if (guideHeader != null) guideHeader.color = ColorHex("#F0F2F5");

        foreach (string buttonName in new[] { "Close Journal Button", "Add Species Button" })
        {
            Transform child = journalPanel.Find(buttonName);
            Button button = child != null ? child.GetComponent<Button>() : null;
            if (button != null)
            {
                bool matchButton = buttonName == "Add Species Button";
                Color normal = matchButton ? ColorHex("#B8F0C8") : ColorHex("#C53939");
                Color hover = matchButton ? ColorHex("#D9F8E1") : ColorHex("#EF5B5B");
                Color textNormal = matchButton ? ColorHex("#16331F") : Color.white;
                StyleButton(button, normal,
                    matchButton ? ColorHex("#D9F8E1") : ColorHex("#00D2B8"), true,
                    textNormal);
                RegisterHoverButton(button, normal, hover, textNormal,
                    matchButton ? ColorHex("#16331F") : Color.white, false, null, true);
            }
        }
        Text status = journalPanel.Find("Identification Status") != null ? journalPanel.Find("Identification Status").GetComponent<Text>() : null;
        if (status != null) status.color = ColorHex("#C4CCD7");
        ShowCategory(activeCategory);
        RefreshRecords();
    }

    private static void StyleButton(Button button, Color normal, Color highlight, bool octagonal = true, Color? foreground = null)
    {
        if (button == null) return;
        Image image = button.GetComponent<Image>();
        if (image != null)
        {
            image.color = normal;
            if (octagonal) ApplyOctagonalButton(image); else ApplyRounded(image);
        }
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(normal.r, normal.g, normal.b, .45f);
        button.colors = colors;
        Text label = button.GetComponentInChildren<Text>();
        if (label != null)
        {
            label.color = foreground ?? (normal.r + normal.g + normal.b > 2.1f ? ColorHex("#171A1E") : ColorHex("#F0F2F5"));
            CenterButtonLabel(label);
        }
    }

    private void RegisterHoverButton(Button button, Color normal, Color hover, Color normalText,
        Color hoverText, bool persistentSelection, Func<bool> isSelected, bool cooldownAfterClick)
    {
        if (button == null) return;
        HoverButtonStyle style = new HoverButtonStyle
        {
            button = button,
            image = button.GetComponent<Image>(),
            label = button.GetComponentInChildren<Text>(),
            normalColor = normal,
            hoverColor = hover,
            normalText = normalText,
            hoverText = hoverText,
            persistentSelection = persistentSelection,
            isSelected = isSelected,
            cooldownAfterClick = cooldownAfterClick
        };
        hoverButtonStyles[button] = style;
        Outline outline = button.GetComponent<Outline>();
        if (outline == null) outline = button.gameObject.AddComponent<Outline>();
        outline.enabled = true;
        outline.effectColor = ColorHex("#65D9FFDE");
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = true;

        EventTrigger trigger = button.GetComponent<EventTrigger>();
        if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();
        if (trigger.triggers == null) trigger.triggers = new List<EventTrigger.Entry>();
        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ =>
        {
            style.pointerInside = true;
            RenderHoverButton(style);
        });
        trigger.triggers.Add(enter);
        EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ =>
        {
            style.pointerInside = false;
            RenderHoverButton(style);
        });
        trigger.triggers.Add(exit);
        button.onClick.AddListener(() =>
        {
            if (style.cooldownAfterClick) style.hoverBlockedUntil = Time.unscaledTime + 2f;
            RenderHoverButton(style);
        });
        RenderHoverButton(style);
    }

    private static void RenderHoverButton(HoverButtonStyle style)
    {
        if (style == null || style.button == null) return;
        bool blocked = Time.unscaledTime < style.hoverBlockedUntil;
        bool selected = style.persistentSelection && style.isSelected != null && style.isSelected();
        bool highlighted = selected || (style.pointerInside && !blocked);
        if (style.image != null) style.image.color = highlighted ? style.hoverColor : style.normalColor;
        if (style.label != null) style.label.color = highlighted ? style.hoverText : style.normalText;
    }

    private void RefreshHoverButtonStyles()
    {
        foreach (HoverButtonStyle style in hoverButtonStyles.Values)
            if (style.pointerInside || style.persistentSelection) RenderHoverButton(style);
    }

    private static void ApplyRounded(Image image)
    {
        if (image == null) return;
        EnsureRoundedSprite();
        image.sprite = roundedSprite;
        image.type = Image.Type.Sliced;
    }

    private static void ApplyOctagonal(Image image)
    {
        if (image == null) return;
        EnsureOctagonSprite();
        image.sprite = octagonSprite;
        image.type = Image.Type.Sliced;
    }

    private static void ApplyOctagonalButton(Image image)
    {
        if (image == null) return;
        // Use the category buttons' bevel for every guide button, regardless of
        // its row height, so keyword options match the large category buttons.
        image.sprite = OctagonalButtonSpriteForHeight(44f);
        image.type = Image.Type.Sliced;
    }

    private static void EnsureOctagonSprite()
    {
        if (octagonSprite != null) return;
        octagonSprite = CreateOctagonSprite(10, out octagonTexture);
        octagonSprite.name = "Field Guide Octagonal Button";
    }

    private static Sprite GetOctagonSprite(int cut)
    {
        if (cut == 10) { EnsureOctagonSprite(); return octagonSprite; }
        if (octagonVariants.TryGetValue(cut, out Sprite cached)) return cached;
        Sprite sprite = CreateOctagonSprite(cut, out Texture2D texture);
        sprite.name = "Field Guide Octagonal Button " + cut;
        octagonVariants.Add(cut, sprite);
        octagonVariantTextures.Add(cut, texture);
        return sprite;
    }

    private static Sprite CreateOctagonSprite(int cut, out Texture2D texture)
    {
        const int size = 64;
        texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Field Guide Octagonal Button Texture " + cut;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = x + .5f;
            float py = y + .5f;
            float outside = Mathf.Max(
                cut - (px + size - py),
                cut - (size - px + size - py),
                cut - (px + py),
                cut - (size - px + py));
            float alpha = 1f - Mathf.Clamp01(outside);
            texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
        }
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect,
            new Vector4(cut, cut, cut, cut));
    }

    private static void EnsureRoundedSprite()
    {
        if (roundedSprite != null) return;
        const int size = 64;
        roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        roundedTexture.name = "Codex rounded 9-slice";
        roundedTexture.filterMode = FilterMode.Bilinear;
        roundedTexture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = Mathf.Abs(x + .5f - size * .5f) - (size * .5f - 14f);
                float py = Mathf.Abs(y + .5f - size * .5f) - (size * .5f - 14f);
                float distance = Mathf.Sqrt(Mathf.Max(px, 0f) * Mathf.Max(px, 0f) + Mathf.Max(py, 0f) * Mathf.Max(py, 0f)) + Mathf.Min(Mathf.Max(px, py), 0f) - 14f;
                float alpha = 1f - Mathf.Clamp01(distance + .5f);
                roundedTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        roundedTexture.Apply(false, true);
        roundedSprite = Sprite.Create(roundedTexture, new Rect(0f, 0f, size, size), new Vector2(.5f, .5f), size, 0,
            SpriteMeshType.FullRect, new Vector4(18f, 18f, 18f, 18f));
        roundedSprite.name = "Codex rounded 9-slice";
    }

    private float PanelWidth()
    {
        float canvasWidth = canvasRect != null ? canvasRect.rect.width : Screen.width;
        return Mathf.Max(360f, canvasWidth * .96f);
    }

    private static float CategoryButtonWidth(float panelWidth)
    {
        return Mathf.Max(90f, (RightContentWidth(panelWidth) - CategoryButtonGap * (Categories.Length - 1)) / Categories.Length);
    }

    private static float SmallButtonWidth(float panelWidth)
    {
        return CategoryButtonWidth(panelWidth) * .5f;
    }

    private static float RightContentStartX(float panelWidth) => panelWidth * .35f;
    private static float RightContentWidth(float panelWidth) => panelWidth - RightContentStartX(panelWidth) - 28f;

    private float PanelHeight()
    {
        float canvasHeight = canvasRect != null ? canvasRect.rect.height : Screen.height;
        return Mathf.Min(820f, Mathf.Max(640f, canvasHeight * .88f));
    }

    private void RefreshRecords()
    {
        if (recordsContent != null)
        {
            for (int i = recordsContent.childCount - 1; i >= 0; i--)
            {
                recordsContent.GetChild(i).gameObject.SetActive(false);
                Destroy(recordsContent.GetChild(i).gameObject);
            }

            List<ObservationRecord> saved = ObservationDatabase.Instance != null
                ? ObservationDatabase.Instance.Records.OrderByDescending(record => record.recordedAtUtc).ToList()
                : new List<ObservationRecord>();
            if (saved.Count == 0)
            {
                Text empty = MakeText("Empty Observation Records", recordsContent,
                    "아직 저장된 기록이 없습니다.\n쌍안경으로 생물을 포착해 클릭해 보세요.",
                    13, ColorHex("#A8B2BE"), Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
                empty.rectTransform.anchorMin = Vector2.zero; empty.rectTransform.anchorMax = Vector2.one;
                empty.rectTransform.offsetMin = new Vector2(10f, 0f); empty.rectTransform.offsetMax = new Vector2(-10f, 0f);
            }
            else
            {
                for (int i = 0; i < saved.Count; i++) BuildRecordButton(saved[i], i);
            }
            float height = Mathf.Max(240f, saved.Count * 58f + 12f);
            recordsContent.sizeDelta = new Vector2(0f, height);
        }
    }

    private void BuildRecordButton(ObservationRecord record, int index)
    {
        string title = string.IsNullOrWhiteSpace(record.displayName) ? record.targetId : record.displayName;
        string features = record.features != null && record.features.Count > 0
            ? string.Join(" · ", record.features.Take(4))
            : (record.fieldNote ?? string.Empty).Replace("\n", " ");
        if (features.Length > 72) features = features.Substring(0, 69) + "…";
        string labelText = title + "  ·  " + RecordKindLabel(record.kind) + "\n" + record.targetId +
            (string.IsNullOrWhiteSpace(features) ? string.Empty : "  ·  " + features);
        Button button = MakeButton("Observation Record " + index, recordsContent, labelText,
            Vector2.zero, Vector2.one, () => OpenObservationRecord(record),
            ColorHex("#252A33E8"), ColorHex("#E4E8EE"), 11);
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(.5f, 1f); rect.anchoredPosition = new Vector2(0f, -6f - index * 58f);
        rect.sizeDelta = new Vector2(0f, 52f);
        Text label = button.GetComponentInChildren<Text>();
        if (label != null)
        {
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(12f, 3f);
            label.rectTransform.offsetMax = new Vector2(-10f, -3f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 12;
        }
    }

    private static string RecordKindLabel(ObservationKind kind)
    {
        switch (kind)
        {
            case ObservationKind.Leaf: return "잎";
            case ObservationKind.Tracks: return "발자국";
            case ObservationKind.Sound: return "소리";
            case ObservationKind.Behavior: return "행동";
            default: return "쌍안경";
        }
    }

    private void OpenObservationRecord(ObservationRecord record)
    {
        if (record == null || string.IsNullOrWhiteSpace(record.targetId)) return;
        if (RevealManager.Instance != null) RevealManager.Instance.SetIdentificationTarget(record.targetId);
        ToggleRecords();
    }

    private void OnRecordsChanged()
    {
        RefreshRecords(); ShowCategory(activeCategory);
        InvalidateSearchResults();
    }

    private void InvalidateSearchResults()
    {
        ExplorerHud hud = GetComponent<ExplorerHud>();
        if (hud != null) hud.InvalidateSearchResults();
    }

    private static string[] GetKeywords(int category)
    {
        switch (category)
        {
            case 0: return ExplorerHud.GetKeywordsForCategory(0);
            case 1: return ColorTokens;
            case 2: return SizeOptions;
            case 3: return AnimalClueDatabase.TraceCharacteristicOptions();
            case 4: return HabitatOptions;
            default: return Array.Empty<string>();
        }
    }

    private static Color GetCategoryAccent(int category)
    {
        return CategoryAccents[Mathf.Clamp(category, 0, CategoryAccents.Length - 1)];
    }

    private static void ApplyCategoryPalette(Button button, int category, bool selected)
    {
        if (button == null) return;
        ColorBlock colors = button.colors;
        colors.normalColor = selected ? ColorHex("#55BCE9D9") : ColorHex("#247FB2A8");
        colors.highlightedColor = ColorHex("#78D8F7EB");
        colors.selectedColor = ColorHex("#78D8F7EB");
        colors.pressedColor = ColorHex("#A2ECFFFF");
        button.colors = colors;
        Image image = button.GetComponent<Image>();
        if (image != null) image.color = Color.white;
        Text label = button.GetComponentInChildren<Text>();
        if (label != null) { label.fontSize = 15; label.fontStyle = FontStyle.Bold; CenterButtonLabel(label); }
        Outline glow = button.GetComponent<Outline>();
        if (selected && glow == null) glow = button.gameObject.AddComponent<Outline>();
        if (glow != null)
        {
            glow.enabled = selected;
            glow.effectColor = ColorHex("#65D9FFDE");
            glow.effectDistance = new Vector2(3f, -3f);
            glow.useGraphicAlpha = true;
        }
    }

    private static void ApplyKeywordPalette(Button button, int category, bool selected)
    {
        if (button == null) return;
        Color accent = GetCategoryAccent(category);
        Color idle = Color.Lerp(ColorHex("#181A20"), accent, .24f);
        ColorBlock colors = button.colors;
        colors.normalColor = selected ? accent : idle;
        colors.highlightedColor = Color.Lerp(accent, Color.white, selected ? .12f : .36f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = Color.Lerp(accent, Color.black, .16f);
        button.colors = colors;
        Image image = button.GetComponent<Image>();
        if (image != null) image.color = Color.white;
        Text label = button.GetComponentInChildren<Text>();
        if (label != null) CenterButtonLabel(label);
        ApplyKeywordGlow(button, selected);
    }

    private static void ApplyKeywordGlow(Button button, bool selected)
    {
        if (button == null) return;
        Outline glow = button.GetComponent<Outline>();
        if (selected && glow == null) glow = button.gameObject.AddComponent<Outline>();
        if (glow == null) return;
        glow.enabled = selected;
        glow.effectColor = ColorHex("#65D9FFDE");
        glow.effectDistance = new Vector2(3f, -3f);
        glow.useGraphicAlpha = true;
    }

    private void ShowCategory(int category)
    {
        activeCategory = category;
        InvalidateSearchResults();
        foreach (Transform child in keywordRoot) Destroy(child.gameObject);
        for (int i = 0; i < categoryRoot.childCount; i++)
        {
            Button categoryButton = categoryRoot.GetChild(i).GetComponent<Button>();
            ApplyCategoryPalette(categoryButton, i, i == activeCategory);
            var label = categoryRoot.GetChild(i).GetComponentInChildren<Text>();
            if (label != null) label.color = i == activeCategory ? ColorHex("#F1FBFFFF") : ColorHex("#D2F1FCFF");
        }

        if (category == 1) { ShowColorPicker(); return; }
        if (category == 3) { ShowTrackSearch(); return; }
        string[] keywords = GetKeywords(category);
        float rightStart = RightContentStartX(PanelWidth());
        float rightWidth = RightContentWidth(PanelWidth());
        float buttonWidth = SmallButtonWidth(PanelWidth());
        float gap = CategoryButtonGap;
        int columns = Mathf.Clamp(Mathf.FloorToInt((rightWidth + gap) / (buttonWidth + gap)), 1, 8);
        columns = Mathf.Min(columns, Mathf.Max(1, keywords.Length));
        for (int i = 0; i < keywords.Length; i++)
        {
            string keyword = keywords[i];
            var button = MakeButton("Keyword • " + keyword, keywordRoot, keyword);
            var rect = button.GetComponent<RectTransform>();
            int column = i % columns, row = i / columns;
            int rowStart = row * columns;
            int rowCount = Mathf.Min(columns, keywords.Length - rowStart);
            float rowWidth = rowCount * buttonWidth + (rowCount - 1) * gap;
            rect.anchoredPosition = new Vector2(rightStart + (rightWidth - rowWidth) * .5f + column * (buttonWidth + gap), -OptionTopGap - row * (SmallButtonHeight + gap));
            rect.sizeDelta = new Vector2(buttonWidth, SmallButtonHeight);
            bool selected = selectedKeywords.Contains(keyword);
            ApplyKeywordPalette(button, category, selected);
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.color = selected ? ColorHex("#10171A") : Color.Lerp(GetCategoryAccent(category), Color.white, .38f);
            button.onClick.AddListener(() => ToggleKeyword(keyword));
        }
    }

    private void ShowColorPicker()
    {
        colorSelectionCount = MakeText("Color Selection Count", keywordRoot,
            "최대 3개까지 선택하세요 (" + selectedColors.Count + "/3)", 13, ColorHex("#B7C0CA"),
            new Vector2(RightContentStartX(PanelWidth()), -8f), new Vector2(RightContentWidth(PanelWidth()), 24f), TextAnchor.MiddleLeft);

        string[] labels = ColorLabels;
        string[] tokens = ColorTokens;
        float gap = 8f;
        float rightWidth = RightContentWidth(PanelWidth());
        float cellWidth = SmallButtonWidth(PanelWidth());
        int columns = Mathf.Clamp(Mathf.FloorToInt((rightWidth + gap) / (cellWidth + gap)), 1, 8);
        float colorRowWidth = columns * cellWidth + (columns - 1) * gap;
        float colorStartX = RightContentStartX(PanelWidth()) + (rightWidth - colorRowWidth) * .5f;
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            bool selected = selectedColors.Contains(tokens[index]);
            Color baseColor = ColorHex(ColorSwatches[index]);
            Button tile = MakeButton("Bird Color " + tokens[index], keywordRoot, string.Empty,
                new Vector2(0f, 1f), new Vector2(0f, 1f), () => ToggleColorChoice(tokens[index]),
                selected ? ColorHex("#43564F") : ColorHex("#252A30"), Color.white, 12);
            RectTransform tileRect = tile.GetComponent<RectTransform>();
            int row = index / columns;
            int rowCount = Mathf.Min(columns, labels.Length - row * columns);
            float rowWidth = rowCount * cellWidth + (rowCount - 1) * gap;
            float rowOffset = (colorRowWidth - rowWidth) * .5f;
            tileRect.anchoredPosition = new Vector2(colorStartX + rowOffset + (index % columns) * (cellWidth + gap), -OptionTopGap - row * (SmallButtonHeight + gap));
            tileRect.sizeDelta = new Vector2(cellWidth, 42f);
            Text tileLabel = tile.GetComponentInChildren<Text>();
            tileLabel.text = string.Empty;
            Image tileImage = tile.GetComponent<Image>();
            if (tileImage != null) tileImage.color = Color.white;
            ColorBlock tileColors = tile.colors;
            tileColors.normalColor = baseColor;
            tileColors.highlightedColor = baseColor;
            tileColors.selectedColor = baseColor;
            tileColors.pressedColor = baseColor;
            tile.colors = tileColors;
            Outline tileOutline = tile.GetComponent<Outline>();
            if (tileOutline == null) tileOutline = tile.gameObject.AddComponent<Outline>();
            tileOutline.enabled = true;
            tileOutline.effectColor = ColorHex("#65D9FF");
            tileOutline.effectDistance = selected ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);
            tileOutline.useGraphicAlpha = true;
        }
    }

    private void ToggleColorChoice(string token)
    {
        HashSet<string> tokens = ReadSearchTokens();
        bool wasSelected = selectedColors.Contains(token);
        if (wasSelected)
        {
            selectedColors.Remove(token);
            tokens.Remove(token);
        }
        else
        {
            if (selectedColors.Count >= 3) return;
            selectedColors.Add(token);
            tokens.Add(token);
        }
        searchField.text = string.Join(", ", tokens.OrderBy(value => value, StringComparer.Ordinal));
        RefreshChoiceSummary();
        RefreshColorSelectionVisuals();
        if (!wasSelected) ShowCategory(2);
    }

    private void RefreshColorSelectionVisuals()
    {
        if (colorSelectionCount != null)
            colorSelectionCount.text = "최대 3개까지 선택하세요 (" + selectedColors.Count + "/3)";
        if (keywordRoot == null) return;
        for (int i = 0; i < keywordRoot.childCount; i++)
        {
            Transform child = keywordRoot.GetChild(i);
            if (!child.name.StartsWith("Bird Color ", StringComparison.Ordinal)) continue;
            string token = child.name.Substring("Bird Color ".Length);
            bool selected = selectedColors.Contains(token);
            Outline outline = child.GetComponent<Outline>();
            if (outline == null) outline = child.gameObject.AddComponent<Outline>();
            outline.enabled = true;
            outline.effectColor = ColorHex("#65D9FF");
            outline.effectDistance = selected ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);
            outline.useGraphicAlpha = true;
        }
    }

    private void ShowTrackSearch()
    {
        float rightWidth = RightContentWidth(PanelWidth());
        float rightX = RightContentStartX(PanelWidth());
        float toeButtonSize = UtilityButtonHeight;
        float toeGap = CategoryButtonGap;
        float toeRowWidth = 5f * toeButtonSize + 4f * toeGap;
        for (int toe = 1; toe <= 5; toe++)
        {
            int captured = toe;
            Button button = MakeButton("Toe Count " + toe, keywordRoot, toe.ToString(), new Vector2(0f, 1f), new Vector2(0f, 1f),
                () => SelectToeCount(captured), toeFilterSelected && selectedToeCount == toe ? GetCategoryAccent(3) : ColorHex("#303640"), Color.white, 14);
            RectTransform rect = button.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(rightX + (rightWidth - toeRowWidth) * .5f + (toe - 1) * (toeButtonSize + toeGap), -OptionTopGap);
            rect.sizeDelta = new Vector2(toeButtonSize, toeButtonSize);
            Text label = button.GetComponentInChildren<Text>(); if (label != null) CenterButtonLabel(label);
            ApplyKeywordGlow(button, toeFilterSelected && selectedToeCount == toe);
        }
    }

    private void SelectToeCount(int count)
    {
        if (toeFilterSelected) RemoveSearchToken("발가락 " + selectedToeCount + "개");
        selectedToeCount = count; toeFilterSelected = true;
        AddSearchToken("발가락 " + count + "개");
        RefreshChoiceSummary();
        ShowCategory(activeCategory);
    }

    private void RefreshChoiceSummary()
    {
        if (choiceSummaryText == null) return;
        string[] tokens = (searchField != null ? searchField.text : string.Empty)
            .Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(value => value.Trim()).Where(value => value.Length > 0).ToArray();
        choiceSummaryText.text = tokens.Length == 0
            ? "선택한 관찰 조건 없음"
            : "선택한 조건  ·  " + string.Join("  ·  ", tokens);
    }

    private void AddSearchToken(string token)
    {
        var tokens = ReadSearchTokens(); tokens.Add(token);
        searchField.text = string.Join(", ", tokens);
    }

    private void RemoveSearchToken(string token)
    {
        var tokens = ReadSearchTokens(); tokens.Remove(token);
        searchField.text = string.Join(", ", tokens);
    }

    private HashSet<string> ReadSearchTokens()
    {
        return new HashSet<string>((searchField != null ? searchField.text : string.Empty)
            .Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries).Select(value => value.Trim()).Where(value => value.Length > 0),
            StringComparer.OrdinalIgnoreCase);
    }

    private InputField MakeSearchInput(Transform parent, string placeholderText, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject("Search Input", typeof(RectTransform), typeof(Image), typeof(InputField));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f); rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        Image background = go.GetComponent<Image>(); background.color = ColorHex("#5BA9C480"); ApplyRounded(background);
        InputField input = go.GetComponent<InputField>(); input.targetGraphic = background; input.lineType = InputField.LineType.SingleLine;
        Text value = MakeText("Search Value", rect, string.Empty, 13, Color.white, new Vector2(10f, -3f), size, TextAnchor.MiddleLeft);
        value.rectTransform.anchorMin = Vector2.zero; value.rectTransform.anchorMax = Vector2.one; value.rectTransform.offsetMin = new Vector2(10f, 2f); value.rectTransform.offsetMax = new Vector2(-10f, -2f);
        input.textComponent = value;
        Text hint = MakeText("Search Placeholder", rect, placeholderText, 13, ColorHex("#8C96A5"), new Vector2(10f, -3f), size, TextAnchor.MiddleLeft);
        hint.rectTransform.anchorMin = Vector2.zero; hint.rectTransform.anchorMax = Vector2.one; hint.rectTransform.offsetMin = new Vector2(10f, 2f); hint.rectTransform.offsetMax = new Vector2(-10f, -2f); hint.raycastTarget = false;
        input.placeholder = hint; return input;
    }

    private void ToggleKeyword(string keyword)
    {
        HashSet<string> tokens = ReadSearchTokens();
        string[] categoryOptions = GetKeywords(activeCategory);
        bool wasSelected = tokens.Contains(keyword);
        if (activeCategory == 0 || activeCategory == 2 || activeCategory == 4)
            foreach (string option in categoryOptions) tokens.Remove(option);
        if (wasSelected) tokens.Remove(keyword); else tokens.Add(keyword);
        selectedKeywords.Clear();
        foreach (string selected in tokens)
            if (Enumerable.Range(0, Categories.Length).SelectMany(GetKeywords).Contains(selected)) selectedKeywords.Add(selected);
        searchField.text = string.Join(", ", tokens.OrderBy(x => x, StringComparer.Ordinal));
        RefreshChoiceSummary();
        ShowCategory(!wasSelected && activeCategory < Categories.Length - 1 ? activeCategory + 1 : activeCategory);
    }

    private Button MakeButton(string objectName, Transform parent, string labelText)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f); rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(100f, 30f);
        var image = go.GetComponent<Image>(); image.color = ColorHex("#303640"); image.raycastTarget = true; ApplyOctagonalButton(image);
        var button = go.GetComponent<Button>(); button.targetGraphic = image;
        ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(.7f, 1f, .95f); colors.pressedColor = ColorHex("#FFB800"); button.colors = colors;
        var label = MakeText("Keyword Label", rect, labelText, 12, ColorHex("#E4E8EE"), Vector2.zero, rect.sizeDelta, TextAnchor.MiddleCenter);
        label.raycastTarget = false;
        return button;
    }

    private Button MakeButton(string objectName, Transform parent, string labelText,
        Vector2 anchorMin, Vector2 anchorMax, Action onClick, Color backgroundColor, Color labelColor, int fontSize)
    {
        Button button = MakeButton(objectName, parent, labelText);
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;

        Image image = button.GetComponent<Image>();
        if (image != null) image.color = backgroundColor;

        Text label = button.GetComponentInChildren<Text>();
        if (label != null)
        {
            label.color = labelColor;
            label.fontSize = fontSize;
        }

        if (onClick != null) button.onClick.AddListener(() => onClick());
        return button;
    }
    private void LayoutPanel()
    {
        if (journalPanel == null) return;
        journalPanel.anchorMin = new Vector2(0.5f, 0.5f);
        journalPanel.anchorMax = new Vector2(0.5f, 0.5f);
        journalPanel.pivot = new Vector2(0.5f, 0.5f);
        journalPanel.anchoredPosition = new Vector2(transitionOffset, 0f);
        journalPanel.sizeDelta = new Vector2(PanelWidth(), PanelHeight());

        float width = journalPanel.rect.width;
        float rightStart = RightContentStartX(width);
        float rightWidth = RightContentWidth(width);
        Place("Search Background", Vector2.zero, Vector2.zero);
        const float searchActionsY = -465f;
        const float searchResultsY = -520f;
        float statusY = -PanelHeight() * .83f;
        float addSpeciesY = -PanelHeight() * .90f;
        float resultsWidth = rightWidth * .8f;
        float resultsStartX = rightStart + (rightWidth - resultsWidth) * .5f;
        float actionWidth = Mathf.Min(SmallButtonWidth(width) * 1.35f, 190f);
        float actionGap = CategoryButtonGap;
        float actionStartX = resultsStartX + (resultsWidth - actionWidth * 2f - actionGap) * .5f;
        Place("Search Keywords Button", new Vector2(actionStartX, searchActionsY), new Vector2(actionWidth, SmallButtonHeight));
        Place("Reset Keywords Button", new Vector2(actionStartX + actionWidth + actionGap, searchActionsY), new Vector2(actionWidth, SmallButtonHeight));
        Place("Compact Search Results", new Vector2(resultsStartX, searchResultsY), new Vector2(resultsWidth, 112f));
        Place("Identification Status", new Vector2(resultsStartX, statusY), new Vector2(resultsWidth, 30f));
        float matchWidth = Mathf.Min(SmallButtonWidth(width) * 1.7f, 240f);
        Place("Add Species Button", new Vector2(rightStart + (rightWidth - matchWidth) * .5f, addSpeciesY),
            new Vector2(matchWidth, SmallButtonHeight));
        Transform addSpecies = journalPanel.Find("Add Species Button");
        if (addSpecies != null)
        {
            Text label = addSpecies.GetComponentInChildren<Text>();
            if (label != null) { label.rectTransform.sizeDelta = new Vector2(matchWidth, SmallButtonHeight); CenterButtonLabel(label); }
        }
        float closeButtonSize = UtilityButtonHeight;
        Place("Close Journal Button", new Vector2(width - closeButtonSize - 18f, -20f),
            new Vector2(closeButtonSize, closeButtonSize));
        Place("Objective", Vector2.zero, new Vector2(width - 300f, 42f));
        Transform objective = journalPanel.Find("Objective");
        if (objective != null)
        {
            RectTransform titleRect = objective as RectTransform;
            titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -18f);
            Text title = objective.GetComponent<Text>();
            if (title != null) { title.alignment = TextAnchor.MiddleCenter; title.fontSize = 26; }
        }
        Place("Discoveries", new Vector2(width - 210f, -24f), new Vector2(170f, 28f));
        Transform discoveryCount = journalPanel.Find("Discoveries");
        if (discoveryCount != null)
        {
            Text countText = discoveryCount.GetComponent<Text>();
            if (countText != null) countText.alignment = TextAnchor.MiddleRight;
        }

        if (categoryRoot != null)
        {
            float gap = CategoryButtonGap, buttonWidth = CategoryButtonWidth(width) * .9f;
            float groupWidth = Categories.Length * buttonWidth + (Categories.Length - 1) * gap;
            float categoryStartX = rightStart + (rightWidth - groupWidth) * .5f;
            categoryRoot.anchoredPosition = new Vector2(0f, -82f);
            for (int i = 0; i < categoryRoot.childCount; i++)
            {
                var rect = categoryRoot.GetChild(i) as RectTransform;
                rect.anchoredPosition = new Vector2(categoryStartX + i * (buttonWidth + gap), 0f);
                rect.sizeDelta = new Vector2(buttonWidth, CategoryButtonHeight);
                var label = rect.GetComponentInChildren<Text>(); if (label != null) label.rectTransform.sizeDelta = rect.sizeDelta;
            }
        }
        if (keywordRoot != null)
        {
            keywordRoot.anchoredPosition = new Vector2(0f, -140f);
        }
        if (choiceSummaryText != null)
        {
            RectTransform summaryRect = choiceSummaryText.rectTransform;
            summaryRect.anchorMin = summaryRect.anchorMax = new Vector2(0f, 1f);
            summaryRect.pivot = new Vector2(0f, 1f);
            summaryRect.anchoredPosition = new Vector2(resultsStartX, searchActionsY + 48f);
            summaryRect.sizeDelta = new Vector2(resultsWidth, 38f);
            choiceSummaryText.alignment = TextAnchor.MiddleLeft;
            choiceSummaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
            choiceSummaryText.verticalOverflow = VerticalWrapMode.Truncate;
        }
        if (searchButton != null) CenterButtonLabel(searchButton.GetComponentInChildren<Text>());
        if (resetButton != null) CenterButtonLabel(resetButton.GetComponentInChildren<Text>());
        float leftInset = width * .055f;
        float leftWidth = Mathf.Max(80f, rightStart - leftInset - 24f);
        AnimalPhotoPickerUI.LayoutEmbedded(new Vector2(leftInset, -58f),
            new Vector2(leftWidth, Mathf.Max(300f, PanelHeight() - 100f)), rightStart);
        if (guideHeader != null) { guideHeader.text = "관찰 기록 등록"; guideHeader.alignment = TextAnchor.MiddleCenter; }
        if (recordsPanel != null)
        {
            float height = Mathf.Min(650f, canvasRect.rect.height - 96f);
            recordsPanel.anchorMin = recordsPanel.anchorMax = new Vector2(0f, 1f); recordsPanel.pivot = new Vector2(0f, 1f); recordsPanel.anchoredPosition = new Vector2(14f, -52f); recordsPanel.sizeDelta = new Vector2(width - 28f, height);
            if (recordsScroll != null) { var r = recordsScroll.GetComponent<RectTransform>(); r.anchorMin = new Vector2(0f, .39f); r.anchorMax = Vector2.one; r.offsetMin = new Vector2(14f, 10f); r.offsetMax = new Vector2(-14f, -48f); }
            if (recordsCloseButton != null) { var r = recordsCloseButton.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(1f, 1f); r.anchoredPosition = new Vector2(-10f, -10f); r.sizeDelta = new Vector2(Mathf.Min(SmallButtonWidth(width), 190f), SmallButtonHeight); }
        }
        foreach (Button button in journalPanel.GetComponentsInChildren<Button>(true))
        {
            Image image = button != null ? button.GetComponent<Image>() : null;
            if (image != null) ApplyOctagonalButton(image);
            Text label = button != null ? button.GetComponentInChildren<Text>() : null;
            if (label != null) CenterButtonLabel(label);
        }
        LayoutSearchResults(rightWidth);
    }

    private void LayoutSearchResults(float width)
    {
        ExplorerHud hud = GetComponent<ExplorerHud>();
        if (hud != null) hud.LayoutCompactResults();
    }

    private void Place(string childName, Vector2 position, Vector2 size)
    {
        Transform child = journalPanel.Find(childName);
        if (child == null) return;
        var rect = child as RectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void CenterButtonLabel(Text label)
    {
        if (label == null) return;
        RectTransform rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
    }

    private static void ConfigureTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static Text MakeText(string name, Transform parent, string value, int size, Color color, Vector2 position, Vector2 dimensions, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f); rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position; rect.sizeDelta = dimensions;
        var text = go.GetComponent<Text>(); text.text = value; text.font = GetCodexFont();
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size; text.color = color; text.alignment = alignment; text.raycastTarget = false;
        return text;
    }

    private static Font GetCodexFont()
    {
        if (codexFont == null) codexFont = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        return codexFont;
    }

    private static Color ColorHex(string value)
    {
        Color color; return ColorUtility.TryParseHtmlString(value, out color) ? color : Color.white;
    }
}
