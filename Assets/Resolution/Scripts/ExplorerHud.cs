using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class ExplorerHud : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Text objectiveText;
    [SerializeField] private UnityEngine.UI.Text discoveriesText;
    [SerializeField] private string[] objectiveIds = { "oak_01", "pine_01", "maple_01", "woodpecker_01", "butterfly_01", "koi_01", "raccoon_dog_01", "nuthatch_01", "weasel_01" };

    private static readonly string[] ClassificationOptions = { "식물", "포유류", "조류", "양서류", "파충류", "어류" };

    private sealed class JournalEntry
    {
        public string id;
        public string name;
        public string scientificName;
        public string habitat;
        public string note;
        public string searchTerms;
        public string[] classifications = Array.Empty<string>();
        public string[] colors = Array.Empty<string>();
        public string[] forms = Array.Empty<string>();
        public string[] behaviors = Array.Empty<string>();
        public int atlasCell;
        public Color tileColor;
    }

    private static readonly JournalEntry[] Entries =
    {
        new JournalEntry
        {
            id = "oak_01", name = "Ancient Oak", scientificName = "Quercus",
            habitat = "WOODLAND", note = "A centuries-old oak. Its roots shelter insects, birds and small mammals.",
            searchTerms = "oak tree acorn woodland forest 참나무 도토리 숲 나무 교목 갈색",
            atlasCell = 0, tileColor = new Color(0.79f, 0.85f, 0.69f)
        },
        new JournalEntry
        {
            id = "woodpecker_01", name = "청딱다구리", scientificName = "Picus canus",
            habitat = "WOODLAND", note = "A green woodpecker that rests on tree trunks and taps bark while searching for insects.",
            searchTerms = "woodpecker grey-headed woodpecker Picus canus 청딱다구리 딱따구리 새 숲 조류 초록색 빨간색 회색 중간 깃털 부리 나무줄기 큰 나무 쪼기",
            atlasCell = 1, tileColor = new Color(0.48f, 0.69f, 0.48f)
        },
        new JournalEntry
        {
            id = "butterfly_01", name = "Blue Butterfly", scientificName = "Lycaenidae",
            habitat = "MEADOW", note = "A small blue-winged pollinator resting among sunlit flowers.",
            searchTerms = "butterfly insect meadow flower blue 나비 곤충 들판 꽃 파랑 곤충 파란색 작음 비행 주행성 관목",
            atlasCell = 2, tileColor = new Color(0.66f, 0.79f, 0.84f)
        },
        new JournalEntry
        {
            id = "koi_01", name = "Pond Koi", scientificName = "Cyprinus carpio",
            habitat = "WETLAND", note = "A colorful carp gliding slowly through the clear pond.",
            searchTerms = "koi fish pond wetland carp 비단잉어 잉어 물고기 연못 습지 어류 주황색 흰색 중간 느림 물가",
            atlasCell = 3, tileColor = new Color(0.73f, 0.84f, 0.81f)
        },
        new JournalEntry
        {
            id = "raccoon_dog_01", name = "너구리", scientificName = "Nyctereutes procyonoides",
            habitat = "WOODLAND", note = "A cautious forest canid that wanders between cover, pausing to sniff trails before hurrying away from nearby visitors.",
            searchTerms = "raccoon dog tanuki Nyctereutes woodland forest 너구리 포유류 갈색 검은색 야행성 덤불 중간 털 발자국 개과 숲 냄새",
            atlasCell = -1, tileColor = new Color(0.72f, 0.66f, 0.56f)
        },
        new JournalEntry
        {
            id = "nuthatch_01", name = "Eurasian Nuthatch", scientificName = "Sitta europaea",
            habitat = "WOODLAND", note = "A blue-grey woodland bird that can climb down tree trunks head-first, tapping the bark for insects before flying to another tree.",
            searchTerms = "nuthatch bird Sitta europaea tree trunk forest 동고비 조류 회색 검은색 흰색 주황색 교목 거꾸로 깃털 작음 나무 큰나무 새 숲 먹이",
            atlasCell = -2, tileColor = new Color(0.62f, 0.72f, 0.78f)
        },
        new JournalEntry
        {
            id = "badger_01", name = "오소리", scientificName = "Meles meles",
            habitat = "WOODLAND", note = "A shy, mostly nocturnal burrow-dweller. Look for broad paw prints and pale stripes across its dark face.",
            searchTerms = "badger Meles meles woodland burrow 오소리 포유류 털 흰색 회색 검은색 야행성 굴 땅속굴 족제비과 발자국",
            atlasCell = -3, tileColor = new Color(0.68f, 0.68f, 0.64f)
        },
        new JournalEntry
        {
            id = "weasel_01", name = "족제비", scientificName = "Mustela sibirica",
            habitat = "WOODLAND", note = "A small, long-bodied mustelid that moves through grass and narrow cover.",
            searchTerms = "weasel Siberian weasel Mustela sibirica 족제비 포유류 족제비과 갈색 흰색 작음 풀숲 덤불 야행성 발자국 굴",
            atlasCell = -6, tileColor = new Color(.72f, .63f, .48f)
        },
        new JournalEntry
        {
            id = "pine_01", name = "Pine", scientificName = "Pinus", habitat = "WOODLAND",
            note = "Needles grow in bundles and show parallel veins.", searchTerms = "pine conifer 침엽수 바늘형 나란히맥 초록색 교목",
            atlasCell = -4, tileColor = new Color(.34f,.52f,.32f)
        },
        new JournalEntry
        {
            id = "maple_01", name = "Maple", scientificName = "Acer", habitat = "WOODLAND",
            note = "A broad leaf with a toothed, often lobed edge.", searchTerms = "maple 활엽수 원형 톱니 겹톱니 그물맥 초록색 교목",
            atlasCell = -5, tileColor = new Color(.61f,.45f,.29f)
        }
    };

    static ExplorerHud()
    {
        SetTags("oak_01", new[] { "식물" }, new[] { "초록색", "갈색" }, new[] { "큼", "나무" }, new[] { "교목" });
        SetTags("woodpecker_01", new[] { "조류" }, new[] { "초록색", "회색", "빨간색" }, new[] { "중간", "깃털", "부리" }, new[] { "주행성", "큰 나무", "나무줄기", "쪼기", "비행" });
        SetTags("butterfly_01", new[] { "곤충" }, new[] { "파란색" }, new[] { "작음", "날개" }, new[] { "비행", "주행성", "관목" });
        SetTags("koi_01", new[] { "어류" }, new[] { "주황색", "흰색" }, new[] { "중간", "느림" }, new[] { "수영" });
        SetTags("raccoon_dog_01", new[] { "포유류", "개과" }, new[] { "갈색", "검은색" }, new[] { "중간", "털", "발자국" }, new[] { "야행성", "덤불" });
        SetTags("nuthatch_01", new[] { "조류" }, new[] { "회색", "검은색", "흰색", "주황색" }, new[] { "작음", "거꾸로", "깃털", "부리" }, new[] { "교목", "나무줄기", "비행" });
        SetTags("badger_01", new[] { "포유류", "족제비과" }, new[] { "흰색", "회색", "검은색" }, new[] { "털", "발자국" }, new[] { "야행성", "굴" });
        SetTags("weasel_01", new[] { "포유류", "족제비과" }, new[] { "갈색", "흰색" }, new[] { "작음", "길쭉한 몸", "털", "발자국" }, new[] { "야행성", "풀숲", "굴", "좁은 틈 통과" });
        SetTags("pine_01", new[] { "식물" }, new[] { "초록색" }, new[] { "큼", "바늘형" }, new[] { "교목" });
        SetTags("maple_01", new[] { "식물" }, new[] { "초록색", "갈색" }, new[] { "중간", "원형" }, new[] { "교목" });
    }

    private static void SetTags(string id, string[] classifications, string[] colors, string[] forms, string[] behaviors)
    {
        foreach (var entry in Entries)
        {
            if (entry.id != id) continue;
            entry.classifications = classifications;
            entry.colors = colors;
            entry.forms = forms;
            entry.behaviors = behaviors;
            return;
        }
    }

    public static string[] GetKeywordsForCategory(int category)
    {
        if (category == 0) return ClassificationOptions;
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Entries)
        {
            string[] tags = category == 0 ? entry.classifications : category == 1 ? entry.colors : category == 2 ? entry.forms : entry.behaviors;
            foreach (string tag in tags) if (!string.IsNullOrWhiteSpace(tag)) values.Add(tag);
        }
        var result = new List<string>(values);
        result.Sort(StringComparer.Ordinal);
        return result.ToArray();
    }

    private readonly HashSet<string> discovered = new HashSet<string>();
    private RectTransform panelRect;
    private Image panelImage;
    private RectTransform pagesRoot;
    private RectTransform cardsRoot;
    private InputField searchField;
    private Text countText;
    private Text selectedTitle;
    private Text selectedLatin;
    private Text selectedHabitat;
    private Text selectedNote;
    private RawImage selectedArtwork;
    private Text emptySearchText;
    private RectTransform compactResultsRoot;
    private RectTransform compactResultsContent;
    private ScrollRect compactResultsScroll;
    private Text identificationStatusText;
    private Text observationPromptText;
    private Button addSpeciesButton;
    private string selectedCandidateId;
    private bool searchSubmitted;
    private static string nearbyEvidencePrompt;
    private static string nearbyLeafPrompt;
    private static ExplorerHud activeHud;
    private static Font codexFont;
    private string identificationStatus = "발자국을 조사하거나 L로 소리를 들어 목표 동물을 정하세요.";
    private Texture2D atlas;
    private static Texture2D raccoonDogIcon;
    private static Texture2D nuthatchIcon;
    private static Texture2D badgerIcon;
    private static Texture2D generatedLeafIcon;
    private string selectedId;
    private bool expanded;
    private Button codexOpenButton;

    public static bool IsExpanded { get; private set; }
    public static bool IsTypingInAnyField
    {
        get
        {
            if (FieldEvidenceBook.IsTyping || FieldGuideExperienceUI.IsTyping)
                return true;

            EventSystem eventSystem = EventSystem.current;
            GameObject selectedObject = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            InputField selectedField = selectedObject != null
                ? selectedObject.GetComponent<InputField>() ?? selectedObject.GetComponentInParent<InputField>()
                : null;
            return selectedField != null && selectedField.isActiveAndEnabled && selectedField.isFocused;
        }
    }
    public static string CurrentObservationTargetId
    {
        get
        {
            string activeTarget = RevealManager.Instance != null ? RevealManager.Instance.IdentificationTargetId : null;
            if (!string.IsNullOrWhiteSpace(activeTarget)) return activeTarget;
            if (activeHud == null) return null;
            return !string.IsNullOrWhiteSpace(activeHud.selectedCandidateId) ? activeHud.selectedCandidateId : activeHud.selectedId;
        }
    }
    public static string CurrentObservationTargetName
    {
        get
        {
            string id = CurrentObservationTargetId;
            JournalEntry entry = activeHud != null ? activeHud.FindEntry(id) : null;
            return entry != null ? entry.name : id;
        }
    }

    public static void SetCodexPanelOpen(bool open)
    {
        if (activeHud != null) activeHud.SetJournalOpen(open);
    }

    private void OnEnable() => RevealManager.OnIdRevealed += OnRevealed;
    private void OnDisable() => RevealManager.OnIdRevealed -= OnRevealed;
    private void OnDestroy() { if (activeHud == this) activeHud = null; }

    private void Awake()
    {
        activeHud = this;
        IsExpanded = false;
        if (objectiveText != null && objectiveText.transform.parent != null)
        {
            panelRect = objectiveText.transform.parent.GetComponent<RectTransform>();
            panelImage = objectiveText.transform.parent.GetComponent<Image>();
        }

        EnsureEventSystem();
        atlas = Resources.Load<Texture2D>("FieldGuideAtlas");
        BuildJournalUI();
        ConfigureLayout();
        BuildCodexOpenButton();
        if (panelRect != null) panelRect.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (RevealManager.Instance != null)
            foreach (var id in RevealManager.RevealedIds)
                discovered.Add(id);
        selectedId = FirstDiscoveredId();
        Refresh();
    }

    private void Update()
    {
        UpdateCodexOpenButtonVisibility();
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;
        // Text entry takes priority over every letter shortcut.
        if (IsTypingInAnyField)
            return;

        bool evidenceOpen = FieldEvidenceBook.IsOpen;
        bool guideOpen = IsExpanded || FieldGuideExperienceUI.IsOpen || FieldGuidePresentation.IsGuideOpen;

        if (evidenceOpen)
            return;

        if (guideOpen)
        {
            if (keyboard.tabKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)
            {
                SetJournalOpen(false);
                FieldGuideExperienceUI.SetOpen(false);
                FieldGuidePresentation.SetGuideOpen(false);
            }
            return;
        }

        if (FieldObservationUI.IsOpen)
            return;

        if (ObservationUI.IsOpen || OpeningCutscene.IsPlaying || EndingSequenceState.IsActive)
            return;

        if (keyboard.tabKey.wasPressedThisFrame)
        {
            FieldGuidePresentation.SetGuideOpen(true);
            return;
        }

        if (keyboard.rKey.wasPressedThisFrame)
        {
            FieldGuideExperienceUI.ResetSavedProgress();
            RevealManager.ResetProgressForNewRun();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    public void Setup(UnityEngine.UI.Text objective, UnityEngine.UI.Text discoveriesTextRef)
    {
        objectiveText = objective;
        discoveriesText = discoveriesTextRef;
        if (objectiveText != null && objectiveText.transform.parent != null)
        {
            panelRect = objectiveText.transform.parent.GetComponent<RectTransform>();
            panelImage = objectiveText.transform.parent.GetComponent<Image>();
        }

        if (Application.isPlaying)
            BuildJournalUI();
        ConfigureLayout();
        BuildCodexOpenButton();
    }

    private void BuildCodexOpenButton()
    {
        if (codexOpenButton != null) return;
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;
        Transform root = canvas.rootCanvas != null ? canvas.rootCanvas.transform : canvas.transform;
        GameObject buttonObject = new GameObject("Open Field Guide Button", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-28f, 28f);
        rect.sizeDelta = new Vector2(172f, 50f);
        Image background = buttonObject.GetComponent<Image>();
        background.sprite = FieldGuidePresentation.RoundedPanelSprite;
        background.type = Image.Type.Sliced;
        background.color = new Color(.035f, .055f, .06f, .9f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(() => FieldGuidePresentation.SetGuideOpen(true));
        Text label = MakeText("Open Field Guide Button Label", rect, "도감 열기 (Tab키)", 18,
            ColorHex("#F0F2F5"), Vector2.zero, rect.sizeDelta, TextAnchor.MiddleCenter);
        label.font = GetCodexFont();
        label.fontStyle = FontStyle.Bold;
        label.raycastTarget = false;
        codexOpenButton = button;
    }

    private void UpdateCodexOpenButtonVisibility()
    {
        if (codexOpenButton == null) return;
        bool visible = SceneManager.GetActiveScene().name == "Forest" &&
            !OpeningCutscene.IsPlaying && !EndingSequenceState.IsActive &&
            !BinocularObservation.IsCapturePaused && !BinocularObservation.IsActive &&
            !FieldObservationUI.IsOpen && !ObservationUI.IsOpen && !FieldEvidenceBook.IsOpen &&
            !FieldGuideExperienceUI.IsOpen && !FieldGuidePresentation.IsGuideOpen && !IsExpanded;
        if (codexOpenButton.gameObject.activeSelf != visible)
            codexOpenButton.gameObject.SetActive(visible);
    }

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null)
            return;

        var eventSystemObject = new GameObject("EventSystem",
            typeof(EventSystem), typeof(InputSystemUIInputModule));
        var inputModule = eventSystemObject.GetComponent<InputSystemUIInputModule>();
        inputModule.AssignDefaultActions();
    }

    private void BuildJournalUI()
    {
        if (panelRect == null || compactResultsRoot != null)
            return;

        if (panelImage != null)
            panelImage.color = ColorHex("#181A20EC");

        if (discoveriesText != null)
            discoveriesText.gameObject.SetActive(false);

        if (objectiveText != null)
        {
            objectiveText.text = "도감";
            objectiveText.fontSize = 17;
            objectiveText.fontStyle = FontStyle.Bold;
            objectiveText.color = ColorHex("#F0F2F5");
            objectiveText.font = GetCodexFont();
            objectiveText.alignment = TextAnchor.MiddleLeft;
            objectiveText.raycastTarget = false;
        }

        Transform existingSearch = panelRect.Find("Search Background");
        InputField existingSearchField = existingSearch != null ? existingSearch.GetComponent<InputField>() : null;
        if (existingSearchField != null)
        {
            searchField = existingSearchField;
            searchField.characterLimit = 180;
            Text placeholder = searchField.placeholder as Text;
            if (placeholder != null) placeholder.text = "종명 또는 분류·색깔·크기 검색";
            searchField.onValueChanged.RemoveListener(OnSearchChanged);
            searchField.onValueChanged.AddListener(OnSearchChanged);
        }
        else
        {
            BuildSearchField(panelRect, new Vector2(18f, -58f), new Vector2(324f, 42f));
        }

        Transform existingResults = panelRect.Find("Compact Search Results");
        compactResultsRoot = existingResults != null
            ? existingResults as RectTransform
            : MakePanel("Compact Search Results", panelRect,
                new Vector2(18f, -110f), new Vector2(324f, 126f), ColorHex("#00000066"));
        Image resultPanelImage = compactResultsRoot.GetComponent<Image>();
        if (resultPanelImage != null)
        {
            resultPanelImage.color = ColorHex("#00000066");
            resultPanelImage.raycastTarget = true;
        }
        if (compactResultsRoot.GetComponent<RectMask2D>() == null)
            compactResultsRoot.gameObject.AddComponent<RectMask2D>();
        compactResultsScroll = compactResultsRoot.GetComponent<ScrollRect>();
        if (compactResultsScroll == null) compactResultsScroll = compactResultsRoot.gameObject.AddComponent<ScrollRect>();
        compactResultsScroll.viewport = compactResultsRoot;
        compactResultsScroll.horizontal = true;
        compactResultsScroll.vertical = false;
        compactResultsScroll.movementType = ScrollRect.MovementType.Clamped;
        compactResultsScroll.inertia = true;
        Transform existingContent = compactResultsRoot.Find("Species Candidates Content");
        if (existingContent != null)
            compactResultsContent = existingContent as RectTransform;
        else
        {
            GameObject contentObject = new GameObject("Species Candidates Content", typeof(RectTransform));
            compactResultsContent = contentObject.GetComponent<RectTransform>();
            compactResultsContent.SetParent(compactResultsRoot, false);
        }
        compactResultsContent.anchorMin = compactResultsContent.anchorMax = new Vector2(0f, 1f);
        compactResultsContent.pivot = new Vector2(0f, 1f);
        compactResultsContent.anchoredPosition = Vector2.zero;
        compactResultsScroll.content = compactResultsContent;
        Outline resultsOutline = compactResultsRoot.GetComponent<Outline>();
        if (resultsOutline == null) resultsOutline = compactResultsRoot.gameObject.AddComponent<Outline>();
        resultsOutline.effectColor = ColorHex("#35BDEB85");
        resultsOutline.effectDistance = new Vector2(1.5f, -1.5f);
        resultsOutline.useGraphicAlpha = true;
        identificationStatusText = MakeText("Identification Status", panelRect,
            identificationStatus, 12, ColorHex("#725B3E"), new Vector2(18f, -242f),
            new Vector2(324f, 32f), TextAnchor.MiddleLeft);
        identificationStatusText.horizontalOverflow = HorizontalWrapMode.Wrap;
        BuildAddSpeciesButton(panelRect, new Vector2(18f, -282f), new Vector2(324f, 38f));
        BuildObservationPrompt();
        BuildCloseButton(panelRect, new Vector2(314f, -10f));

        Font font = GetCodexFont();
        if (font != null)
            foreach (Text text in panelRect.GetComponentsInChildren<Text>(true))
                if (text != null) text.font = font;
    }

    private void BuildSearchField(RectTransform parent, Vector2 position, Vector2 size)
    {
        var background = MakePanel("Search Background", parent, position, size, ColorHex("#00000066"));
        var outline = background.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, .82f, .72f, .28f);
        outline.effectDistance = new Vector2(1f, -1f);

        var input = background.gameObject.AddComponent<InputField>();
        input.lineType = InputField.LineType.SingleLine;
        input.characterLimit = 180;
        input.targetGraphic = background.GetComponent<Image>();
        input.targetGraphic.raycastTarget = true;

        var valueText = MakeText("Search Text", background, "", 16,
            ColorHex("#F0F2F5"), new Vector2(12f, -4f), new Vector2(size.x - 24f, size.y - 8f), TextAnchor.MiddleLeft);
        valueText.supportRichText = false;
        input.textComponent = valueText;

        var placeholder = MakeText("Search Placeholder", background, "종명 또는 분류·색깔·크기 검색",
            16, ColorHex("#9AA4B2"), new Vector2(12f, -4f), new Vector2(size.x - 24f, size.y - 8f), TextAnchor.MiddleLeft);
        placeholder.fontStyle = FontStyle.Italic;
        placeholder.raycastTarget = false;
        input.placeholder = placeholder;

        searchField = input;
        searchField.onValueChanged.AddListener(OnSearchChanged);
    }

    private void BuildCloseButton(RectTransform parent, Vector2 position)
    {
        var buttonObject = new GameObject("Close Journal Button",
            typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(38f, 38f);

        var image = buttonObject.GetComponent<Image>();
        image.color = ColorHex("#303640");
        image.sprite = FieldGuidePresentation.RoundedPanelSprite; image.type = Image.Type.Sliced;
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => SetJournalOpen(false));

        var label = MakeText("Close Label", rect, "×", 24, ColorHex("#F0F2F5"),
            Vector2.zero, rect.sizeDelta, TextAnchor.MiddleCenter);
        label.raycastTarget = false;
    }

    private void ToggleJournal() => SetJournalOpen(!expanded);

    private void SetJournalOpen(bool value)
    {
        if (expanded != value)
            InvalidateSearchResults();
        expanded = value;
        IsExpanded = expanded;
        if (panelRect != null)
        {
            if (expanded)
            {
                panelRect.gameObject.SetActive(true);
                panelRect.SetAsLastSibling();
                panelRect.anchorMin = new Vector2(1f, 0f);
                panelRect.anchorMax = panelRect.anchorMin;
                panelRect.pivot = new Vector2(1f, 0f);
                panelRect.anchoredPosition = new Vector2(-28f, 28f);
                panelRect.sizeDelta = new Vector2(360f, 330f);
            }
            else
            {
                if (searchField != null)
                    searchField.DeactivateInputField();
                if (!FieldGuidePresentation.IsAvailable) panelRect.gameObject.SetActive(false);
            }
        }

        FieldGuidePresentation.SetGuideOpen(expanded);

        if (objectiveText != null)
        {
            objectiveText.rectTransform.anchorMin = new Vector2(0f, 1f);
            objectiveText.rectTransform.anchorMax = new Vector2(0f, 1f);
            objectiveText.rectTransform.pivot = new Vector2(0f, 1f);
            objectiveText.rectTransform.anchoredPosition = new Vector2(18f, -10f);
            objectiveText.rectTransform.sizeDelta = new Vector2(270f, 38f);
            objectiveText.fontSize = 17;
            objectiveText.fontStyle = FontStyle.Bold;
            objectiveText.color = ColorHex("#F0F2F5");
            objectiveText.alignment = TextAnchor.MiddleLeft;
        }

        if (panelImage != null)
            panelImage.color = ColorHex("#00000066");

        RefreshCount();
        RefreshCompactResults();
    }

    private void ConfigureLayout()
    {
        if (panelRect == null || objectiveText == null)
            return;

        // The compact journal contains controls down to roughly 320 px from its top.
        // Keep its backing panel tall enough for them and anchor it safely to the upper-left.
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.anchoredPosition = new Vector2(28f, -28f);
        panelRect.sizeDelta = new Vector2(360f, 350f);

        SetJournalOpen(false);
    }

    private void OnRevealed(string id)
    {
        discovered.Add(id);
        selectedId = id;
        Refresh();
    }

    private void OnSearchChanged(string ignored)
    {
        searchSubmitted = false;
        RefreshCards();
        RefreshCompactResults();
    }

    private void OnCardSelected(string id)
    {
        selectedId = id;
        RefreshCards();
        RefreshDetail();
    }

    private void Refresh()
    {
        RefreshCount();
        RefreshCards();
        RefreshCompactResults();
        RefreshDetail();
    }

    private void RefreshCount()
    {
        int count = 0;
        foreach (var entry in Entries)
            if (discovered.Contains(entry.id)) count++;

        if (countText != null)
            countText.text = count + " / " + Entries.Length + " 발견";

        if (objectiveText != null)
            objectiveText.text = "도감  ·  " + count + "/" + Entries.Length;
    }

    private void RefreshCards()
    {
        if (cardsRoot == null)
            return;

        foreach (Transform child in cardsRoot)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        string query = searchField != null ? searchField.text.Trim().ToLowerInvariant() : "";
        int visible = 0;
        bool selectionVisible = false;

        foreach (var entry in Entries)
        {
            bool known = discovered.Contains(entry.id);
            if (query.Length > 0 && (!known || !Matches(entry, query)))
                continue;

            CreateCard(entry, known);
            visible++;
            if (known && entry.id == selectedId)
                selectionVisible = true;
        }

        if (query.Length > 0 && !selectionVisible)
            selectedId = null;
        else if (query.Length == 0 && (selectedId == null || !discovered.Contains(selectedId)))
            selectedId = FirstDiscoveredId();

        if (emptySearchText != null)
            emptySearchText.gameObject.SetActive(query.Length > 0 && visible == 0);
        RefreshDetail();
        RefreshCompactResults();
    }

    public void PerformSearch()
    {
        searchSubmitted = true;
        if (compactResultsScroll != null) compactResultsScroll.horizontalNormalizedPosition = 0f;
        RefreshCompactResults();
    }

    public void InvalidateSearchResults()
    {
        searchSubmitted = false;
        RefreshCompactResults();
    }

    private void RefreshCompactResults()
    {
        if (compactResultsRoot == null) return;
        // Remove from the end so changing the parent cannot skip alternating children.
        // Forward iteration over Transform is unsafe here because the child count shrinks.
        if (compactResultsContent != null)
        {
            for (int i = compactResultsContent.childCount - 1; i >= 0; i--)
            {
                Transform child = compactResultsContent.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
        }
        for (int i = compactResultsRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = compactResultsRoot.GetChild(i);
            if (child == compactResultsContent || child.name != "No Compact Results") continue;
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
        if (!searchSubmitted)
        {
            selectedCandidateId = null;
            ShowNoCompactResults();
            LayoutCompactResults();
            return;
        }
        string query = searchField != null ? searchField.text : "";
        List<WildlifeClueEntry> matches = AnimalClueDatabase.Search(query);
        if (matches.Count == 0)
        {
            selectedCandidateId = null;
            ShowNoCompactResults();
            LayoutCompactResults();
            return;
        }
        for (int i = 0; i < matches.Count; i++)
        {
            WildlifeClueEntry entry = matches[i];
            GameObject candidateObject = new GameObject("Species Candidate Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            RectTransform candidateRect = candidateObject.GetComponent<RectTransform>();
            candidateRect.SetParent(compactResultsContent, false);
            candidateRect.anchorMin = candidateRect.anchorMax = new Vector2(0f, 1f);
            candidateRect.pivot = new Vector2(0f, 1f);
            Image candidateImage = candidateObject.GetComponent<Image>();
            candidateImage.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(44f);
            candidateImage.type = Image.Type.Sliced;
            bool selected = entry.unitySpeciesId == selectedCandidateId;
            candidateImage.color = ColorHex("#00000066");
            Button candidateButton = candidateObject.GetComponent<Button>();
            candidateButton.targetGraphic = candidateImage;
            ColorBlock candidateColors = candidateButton.colors;
            candidateColors.normalColor = Color.white;
            candidateColors.highlightedColor = Color.white;
            candidateColors.pressedColor = Color.white;
            candidateButton.colors = candidateColors;
            Outline candidateOutline = candidateObject.GetComponent<Outline>();
            candidateOutline.enabled = selected;
            candidateOutline.effectColor = ColorHex("#D6E1E0");
            candidateOutline.effectDistance = new Vector2(2f, -2f);
            candidateOutline.useGraphicAlpha = true;
            Text label = MakeText("Species Candidate Label", candidateRect, entry.speciesName, 14,
                ColorHex("#F0F2F5"), Vector2.zero, candidateRect.sizeDelta, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(8f, 3f);
            label.rectTransform.offsetMax = new Vector2(-8f, -3f);
            label.raycastTarget = false;
            if (!string.IsNullOrWhiteSpace(entry.unitySpeciesId))
            {
                string capturedId = entry.unitySpeciesId;
                candidateButton.onClick.AddListener(() => SelectCandidate(capturedId));
            }
        }
        LayoutCompactResults();
    }

    private void ShowNoCompactResults()
    {
        Text empty = MakeText("No Compact Results", compactResultsRoot, "검색 결과 없음", 15,
            ColorHex("#B9D9E8"), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        RectTransform rect = empty.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.offsetMin = new Vector2(10f, 4f);
        rect.offsetMax = new Vector2(-10f, -4f);
        empty.raycastTarget = false;
    }

    public void LayoutCompactResults()
    {
        if (compactResultsRoot == null || compactResultsContent == null) return;
        float viewportWidth = compactResultsRoot.rect.width;
        float viewportHeight = compactResultsRoot.rect.height;
        if (viewportWidth <= 1f || viewportHeight <= 1f) return;
        const float horizontalPadding = 14f;
        const float gap = 10f;
        const float buttonHeight = 48f;
        int itemCount = compactResultsContent.childCount;
        if (itemCount == 0)
        {
            compactResultsContent.sizeDelta = new Vector2(viewportWidth, viewportHeight);
            return;
        }
        int visibleSlots = Mathf.Max(1, Mathf.FloorToInt((viewportWidth - horizontalPadding * 2f + gap) / (130f + gap)));
        float buttonWidth = Mathf.Clamp((viewportWidth - horizontalPadding * 2f - (visibleSlots - 1) * gap) / visibleSlots, 104f, 170f);
        float rowWidth = itemCount * buttonWidth + (itemCount - 1) * gap;
        bool overflow = rowWidth > viewportWidth - horizontalPadding * 2f;
        float contentWidth = overflow ? rowWidth + horizontalPadding * 2f : viewportWidth;
        float startX = overflow ? horizontalPadding : (viewportWidth - rowWidth) * .5f;
        compactResultsContent.sizeDelta = new Vector2(contentWidth, viewportHeight);
        for (int i = 0; i < itemCount; i++)
        {
            RectTransform item = compactResultsContent.GetChild(i) as RectTransform;
            if (item == null) continue;
            item.anchoredPosition = new Vector2(startX + i * (buttonWidth + gap), -(viewportHeight - buttonHeight) * .5f);
            item.sizeDelta = new Vector2(buttonWidth, buttonHeight);
        }
        if (compactResultsScroll != null && !overflow) compactResultsScroll.horizontalNormalizedPosition = .5f;
    }

    private void SelectCandidate(string id)
    {
        selectedCandidateId = id;
        JournalEntry entry = FindEntry(id);
        if (RevealManager.IsAlreadyRevealed(id))
            SetIdentificationStatus("이미 확인한 종입니다: " + (entry != null ? entry.name : id));
        else
            SetIdentificationStatus(entry == null ? "종을 선택하세요." : entry.name + " 선택됨. ‘정보 매칭’을 누르세요.");
        RefreshCompactResults();
    }

    private bool Matches(JournalEntry entry, string query)
    {
        string text = (entry.name + " " + entry.scientificName + " " + entry.habitat + " " + entry.note + " " + entry.searchTerms + " " + string.Join(" ", entry.classifications) + " " + string.Join(" ", entry.colors) + " " + string.Join(" ", entry.forms) + " " + string.Join(" ", entry.behaviors)).ToLowerInvariant();
        char[] separators = { ',', '，', '/', ';', '|', '+', '\n', '\r', '\t', ' ' };
        var tokens = query.ToLowerInvariant().Split(separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return false;
        foreach (string token in tokens)
        {
            if (!text.Contains(token)) return false;
            if (ObservationDatabase.IsObservationFeature(token) && !ObservationDatabase.HasAccurateFeature(entry.id, token)) return false;
        }
        return true;
    }

    private void BuildAddSpeciesButton(RectTransform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject("Add Species Button", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f); rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        var image = go.GetComponent<Image>(); image.color = ColorHex("#FFB800"); image.raycastTarget = true;
        image.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(size.y); image.type = Image.Type.Sliced;
        var button = go.GetComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(SubmitSpecies);
        var label = MakeText("Add Species Label", rect, "정보 매칭", 15, ColorHex("#171A1E"), Vector2.zero, size, TextAnchor.MiddleCenter);
        label.fontStyle = FontStyle.Bold;
    }

    private void SubmitSpecies()
    {
        if (string.IsNullOrEmpty(selectedCandidateId)) { SetIdentificationStatus("키워드를 조합해 종을 검색하고 후보를 선택하세요."); return; }
        JournalEntry candidate = FindEntry(selectedCandidateId);
        if (RevealManager.IsAlreadyRevealed(selectedCandidateId))
        {
            SetIdentificationStatus("이미 확인한 종입니다: " + (candidate != null ? candidate.name : selectedCandidateId));
            return;
        }
        string displayName = selectedCandidateId == "raccoon_dog_01" ? "너구리" : candidate != null ? candidate.name : selectedCandidateId;
        if (!AnimalPhotoPickerUI.SubmitSelectedPhoto(selectedCandidateId, displayName))
            SetIdentificationStatus("왼쪽 사진 목록에서 사진을 먼저 선택하세요.");
    }

    private void BuildObservationPrompt()
    {
        if (panelRect == null || panelRect.parent == null) return;
        var rect = MakePanel("Wildlife Observation Prompt", panelRect.parent, Vector2.zero, new Vector2(440f, 46f), ColorHex("#EDE3CE"));
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f); rect.pivot = new Vector2(0.5f, 0f); rect.anchoredPosition = new Vector2(0f, 28f);
        observationPromptText = MakeText("Observation Prompt Text", rect, "", 15, ColorHex("#473A2B"), new Vector2(12f, -4f), new Vector2(416f, 38f), TextAnchor.MiddleCenter);
        observationPromptText.horizontalOverflow = HorizontalWrapMode.Wrap; rect.gameObject.SetActive(!string.IsNullOrEmpty(nearbyEvidencePrompt) || !string.IsNullOrEmpty(nearbyLeafPrompt));
        if (!string.IsNullOrEmpty(nearbyLeafPrompt)) observationPromptText.text = nearbyLeafPrompt;
    }

    private void RefreshObservationPrompt()
    {
        if (observationPromptText == null) return;
        string prompt = !string.IsNullOrEmpty(nearbyLeafPrompt) ? nearbyLeafPrompt : nearbyEvidencePrompt;
        bool visible = !string.IsNullOrEmpty(prompt);
        observationPromptText.transform.parent.gameObject.SetActive(visible);
        if (visible) observationPromptText.text = prompt;
    }

    public static void SetNearbyEvidencePrompt(string prompt)
    { nearbyEvidencePrompt = prompt; if (activeHud != null) activeHud.RefreshObservationPrompt(); }

    public static void SetNearbyLeafPrompt(string prompt)
    { nearbyLeafPrompt = prompt; if (activeHud != null) activeHud.RefreshObservationPrompt(); }

    public static void ReportEvidence(string clue)
    { if (activeHud != null) activeHud.SetIdentificationStatus("현장 기록: " + clue + " · 오른쪽 아래 [도감 열기]에서 확인하세요."); }

    private void SetIdentificationStatus(string message)
    { identificationStatus = message; if (identificationStatusText != null) identificationStatusText.text = message; }

    private void CreateCard(JournalEntry entry, bool known)
    {
        var cardObject = new GameObject("Card - " + (known ? entry.name : "Undiscovered"),
            typeof(RectTransform), typeof(Image), typeof(Button));
        var cardRect = cardObject.GetComponent<RectTransform>();
        cardRect.SetParent(cardsRoot, false);

        var cardImage = cardObject.GetComponent<Image>();
        cardImage.color = ColorHex(known && entry.id == selectedId ? "#E4D1A9" : "#F1E7D2");
        var button = cardObject.GetComponent<Button>();
        button.targetGraphic = cardImage;
        button.interactable = known;
        if (known)
        {
            string capturedId = entry.id;
            button.onClick.AddListener(() => OnCardSelected(capturedId));
        }

        var tile = MakePanel("Illustration Tile", cardRect, new Vector2(8f, -8f),
            new Vector2(208f, 142f), entry.tileColor);
        var artwork = MakeRawImage("Natural History Illustration", tile.transform,
            new Vector2(6f, -5f), new Vector2(196f, 132f));
        SetAtlasCell(artwork, entry.atlasCell);
        artwork.color = known ? Color.white : new Color(0.12f, 0.16f, 0.14f, 0.96f);

        var habitat = MakeText("Habitat", cardRect,
            known ? entry.habitat : "FIELD NOTE", 11,
            ColorHex(known ? "#54716A" : "#8A7D67"),
            new Vector2(10f, -154f), new Vector2(198f, 18f), TextAnchor.MiddleLeft);
        habitat.fontStyle = FontStyle.Bold;

        var label = MakeText("Species Name", cardRect,
            known ? entry.name : "Undiscovered", 16,
            ColorHex("#473A2B"), new Vector2(10f, -174f),
            new Vector2(198f, 24f), TextAnchor.MiddleLeft);
        label.fontStyle = FontStyle.Bold;

        if (!known)
        {
            var question = MakeText("Unknown Mark", tile, "?", 35,
                ColorHex("#E9DFC9"), new Vector2(0f, -38f),
                new Vector2(208f, 64f), TextAnchor.MiddleCenter);
            question.raycastTarget = false;
        }
    }

    private void RefreshDetail()
    {
        if (selectedTitle == null)
            return;

        JournalEntry entry = FindEntry(selectedId);
        bool known = entry != null && discovered.Contains(entry.id);
        if (!known)
        {
            if (selectedArtwork != null)
                selectedArtwork.gameObject.SetActive(false);
            selectedHabitat.text = "도감";
            selectedTitle.text = "관찰을 시작하세요";
            selectedLatin.text = "";
            selectedNote.text = "숲에서 생물을 관찰하면 발견한 정보가 이곳에 기록됩니다.";
            return;
        }

        selectedArtwork.gameObject.SetActive(entry.atlasCell < 0 || atlas != null);
        selectedArtwork.texture = atlas;
        SetAtlasCell(selectedArtwork, entry.atlasCell);
        selectedArtwork.color = Color.white;
        selectedHabitat.text = entry.habitat;
        selectedTitle.text = entry.name;
        selectedLatin.text = entry.scientificName;
        selectedNote.text = entry.note;
    }

    private string FirstDiscoveredId()
    {
        foreach (var entry in Entries)
            if (discovered.Contains(entry.id)) return entry.id;
        return null;
    }

    private JournalEntry FindEntry(string id)
    {
        if (id == null) return null;
        foreach (var entry in Entries)
            if (entry.id == id) return entry;
        return null;
    }

    private void SetAtlasCell(RawImage image, int cell)
    {
        if (image == null)
            return;
        if (cell < 0)
        {
            if (cell == -3)
            {
                if (badgerIcon == null) badgerIcon = BuildBadgerIcon();
                image.texture = badgerIcon;
            }
            else if (cell == -4 || cell == -5)
            {
                if (generatedLeafIcon == null) generatedLeafIcon = BuildLeafIcon();
                image.texture = generatedLeafIcon;
            }
            else if (cell == -2)
            {
                if (nuthatchIcon == null) nuthatchIcon = BuildNuthatchIcon();
                image.texture = nuthatchIcon;
            }
            else
            {
                if (raccoonDogIcon == null) raccoonDogIcon = BuildRaccoonDogIcon();
                image.texture = raccoonDogIcon;
            }
            image.uvRect = new Rect(0f, 0f, 1f, 1f);
            image.color = Color.white;
            image.enabled = true;
            image.raycastTarget = false;
            return;
        }
        if (atlas == null)
            return;

        image.texture = atlas;
        float x = (cell == 1 || cell == 3) ? 0.5f : 0f;
        float y = (cell == 0 || cell == 1) ? 0.5f : 0f;
        image.uvRect = new Rect(x, y, 0.5f, 0.5f);
        image.raycastTarget = false;
    }

    private static Texture2D BuildLeafIcon()
    {
        const int size = 64;
        var texture = new Texture2D(size,size,TextureFormat.RGBA32,false) { name="Field Guide Leaf Icon",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
        var clear=new Color(0,0,0,0); for(int y=0;y<size;y++)for(int x=0;x<size;x++)texture.SetPixel(x,y,clear);
        var green=new Color(.28f,.46f,.24f);var vein=new Color(.78f,.73f,.48f);
        for(int y=10;y<55;y++){float t=(y-10f)/45f;int half=Mathf.RoundToInt(Mathf.Sin(t*Mathf.PI)*13);for(int x=32-half;x<=32+half;x++)texture.SetPixel(x,y,green);texture.SetPixel(32,y,vein);}
        for(int i=0;i<5;i++){int y=17+i*7;for(int x=17;x<32;x++)if(x<texture.width){int yy=y+(x-17)/2;if(yy<size)texture.SetPixel(x,yy,vein);}}
        texture.Apply(false,true);return texture;
    }

    private static Texture2D BuildRaccoonDogIcon()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Raccoon Dog Journal Icon";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        var clear = new Color(0f, 0f, 0f, 0f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) texture.SetPixel(x, y, clear);

        DrawIconEllipse(texture, 15, 51, 7, 8, new Color(0.35f, 0.31f, 0.26f));
        DrawIconEllipse(texture, 49, 51, 7, 8, new Color(0.35f, 0.31f, 0.26f));
        DrawIconEllipse(texture, 15, 51, 4, 5, new Color(0.78f, 0.70f, 0.57f));
        DrawIconEllipse(texture, 49, 51, 4, 5, new Color(0.78f, 0.70f, 0.57f));
        DrawIconEllipse(texture, 32, 31, 23, 25, new Color(0.66f, 0.59f, 0.47f));
        DrawIconEllipse(texture, 32, 35, 20, 9, new Color(0.18f, 0.17f, 0.15f));
        DrawIconEllipse(texture, 22, 36, 8, 6, new Color(0.18f, 0.17f, 0.15f));
        DrawIconEllipse(texture, 42, 36, 8, 6, new Color(0.18f, 0.17f, 0.15f));
        DrawIconEllipse(texture, 22, 37, 2, 2, new Color(0.035f, 0.03f, 0.025f));
        DrawIconEllipse(texture, 42, 37, 2, 2, new Color(0.035f, 0.03f, 0.025f));
        DrawIconEllipse(texture, 32, 22, 12, 8, new Color(0.84f, 0.78f, 0.67f));
        DrawIconEllipse(texture, 32, 26, 4, 3, new Color(0.075f, 0.065f, 0.055f));
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D BuildNuthatchIcon()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Eurasian Nuthatch Journal Icon";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        var clear = new Color(0f, 0f, 0f, 0f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) texture.SetPixel(x, y, clear);

        var blueGrey = new Color(0.39f, 0.51f, 0.60f);
        var slate = new Color(0.26f, 0.36f, 0.43f);
        var charcoal = new Color(0.06f, 0.07f, 0.075f);
        var cream = new Color(0.88f, 0.83f, 0.73f);
        DrawIconEllipse(texture, 33, 30, 21, 15, blueGrey);
        DrawIconEllipse(texture, 30, 23, 14, 10, new Color(0.77f, 0.58f, 0.41f));
        DrawIconEllipse(texture, 21, 42, 13, 11, blueGrey);
        DrawIconEllipse(texture, 18, 43, 10, 3, charcoal);
        DrawIconEllipse(texture, 18, 43, 2, 2, new Color(0.015f, 0.014f, 0.012f));
        DrawIconEllipse(texture, 16, 44, 1, 1, cream);
        DrawIconEllipse(texture, 8, 42, 7, 2, charcoal);
        DrawIconEllipse(texture, 43, 34, 12, 8, slate);
        DrawIconEllipse(texture, 53, 30, 9, 2, blueGrey);
        texture.Apply(false, true);
        return texture;
    }
    private static Texture2D BuildBadgerIcon()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Eurasian Badger Journal Icon", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var clear = new Color(0f, 0f, 0f, 0f);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) texture.SetPixel(x, y, clear);
        var grey = new Color(0.43f, 0.43f, 0.41f); var white = new Color(0.91f, 0.89f, 0.82f); var black = new Color(0.10f, 0.105f, 0.10f);
        DrawIconEllipse(texture, 32, 30, 25, 22, grey); DrawIconEllipse(texture, 32, 29, 19, 18, white);
        DrawIconEllipse(texture, 32, 33, 8, 19, black); DrawIconEllipse(texture, 19, 35, 6, 17, black); DrawIconEllipse(texture, 45, 35, 6, 17, black);
        DrawIconEllipse(texture, 25, 30, 2, 2, black); DrawIconEllipse(texture, 39, 30, 2, 2, black); DrawIconEllipse(texture, 32, 19, 4, 3, black);
        DrawIconEllipse(texture, 14, 47, 7, 7, grey); DrawIconEllipse(texture, 50, 47, 7, 7, grey); texture.Apply(false, true); return texture;
    }

    private static void DrawIconEllipse(Texture2D texture, int centerX, int centerY,
        int radiusX, int radiusY, Color color)
    {
        int minX = Mathf.Max(0, centerX - radiusX);
        int maxX = Mathf.Min(texture.width - 1, centerX + radiusX);
        int minY = Mathf.Max(0, centerY - radiusY);
        int maxY = Mathf.Min(texture.height - 1, centerY + radiusY);
        float rx2 = radiusX * radiusX;
        float ry2 = radiusY * radiusY;
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - centerX;
                float dy = y - centerY;
                if ((dx * dx) / rx2 + (dy * dy) / ry2 <= 1f)
                    texture.SetPixel(x, y, color);
            }
    }
    private RectTransform MakePanel(string name, Transform parent, Vector2 position,
        Vector2 size, Color color)
    {
        var gameObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = gameObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private Text MakeText(string name, Transform parent, string value, int size,
        Color color, Vector2 position, Vector2 dimensions, TextAnchor alignment)
    {
        var gameObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;

        var text = gameObject.GetComponent<Text>();
        bool partOfCodexPanel = panelRect != null && parent != null &&
            (parent == panelRect || parent.IsChildOf(panelRect));
        text.font = partOfCodexPanel && GetCodexFont() != null
            ? GetCodexFont()
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false;
        text.raycastTarget = false;
        return text;
    }

    private static Font GetCodexFont()
    {
        if (codexFont == null) codexFont = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        return codexFont;
    }

    private RawImage MakeRawImage(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var gameObject = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        var rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = gameObject.GetComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = atlas;
        return image;
    }

    private static Color ColorHex(string html)
    {
        Color color;
        return ColorUtility.TryParseHtmlString(html, out color) ? color : Color.white;
    }
}
