using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Quick, free-form field notebook opened while observing a focused specimen.</summary>
public sealed class FieldObservationUI : MonoBehaviour
{
    private static FieldObservationUI instance;
    public static bool IsOpen { get; private set; }

    private GameObject overlay;
    private GameObject openTab;
    private InputField noteInput;
    private Text targetTitle;
    private RectTransform keywordRoot;
    private string targetId;
    private Vector3 targetPosition;
    private int selectedKeywordCategory;

    private static readonly string[] KeywordCategories = { "분류", "색깔", "형태", "행동" };

    public static void OpenFor(string speciesId, Vector3 worldPosition)
    {
        if (string.IsNullOrWhiteSpace(speciesId)) return;
        if (instance == null)
        {
            Canvas canvas = null;
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            foreach (Canvas candidate in canvases)
            {
                if (candidate == null || candidate.name == "Binocular Scope Canvas" || candidate.name == "Binocular Capture Canvas") continue;
                canvas = candidate;
                break;
            }
            if (canvas == null) return;
            instance = canvas.GetComponent<FieldObservationUI>();
            if (instance == null) instance = canvas.gameObject.AddComponent<FieldObservationUI>();
        }
        instance.Show(speciesId, worldPosition);
    }

    public static void ToggleCurrentObservation()
    {
        if (IsOpen)
        {
            if (instance != null) instance.Close();
            return;
        }

        string id = RevealManager.Instance != null ? RevealManager.Instance.IdentificationTargetId : null;
        Revealable subject = FindRevealable(id);
        if (subject == null)
        {
            Camera camera = Camera.main;
            if (camera != null)
            {
                RaycastHit[] hits = Physics.RaycastAll(
                    camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f)), 80f, ~0, QueryTriggerInteraction.Collide);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit hit in hits)
                {
                    subject = hit.collider != null ? hit.collider.GetComponentInParent<Revealable>() : null;
                    if (subject != null) break;
                }
            }
        }

        if (subject == null)
        {
            id = ExplorerHud.CurrentObservationTargetId;
            subject = FindRevealable(id);
        }

        if (subject == null)
        {
            ExplorerHud.ReportEvidence("관찰할 동물을 화면 중앙에 두고 기록을 등록하세요.");
            return;
        }

        OpenFor(subject.RevealId, subject.transform.position);
    }

    private static Revealable FindRevealable(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        foreach (Revealable item in FindObjectsByType<Revealable>(FindObjectsSortMode.None))
            if (item != null && item.RevealId == id) return item;
        return null;
    }

    private void Awake()
    {
        instance = this;
        Build();
    }

    private void Update()
    {
        if (openTab != null) openTab.SetActive(!IsOpen);
        if (!IsOpen) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
    }

    private void Build()
    {
        if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
        overlay = new GameObject("Field Observation Popup", typeof(RectTransform), typeof(Image));
        RectTransform root = overlay.GetComponent<RectTransform>();
        root.SetParent(transform, false);
        Stretch(root);
        Image shade = overlay.GetComponent<Image>();
        shade.color = new Color(.025f, .035f, .03f, .72f);

        Image card = Panel("Field Notebook Card", root, new Vector2(.20f, .16f), new Vector2(.80f, .84f), Hex("#181A20EF"));
        Outline outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, .82f, .72f, .22f);
        outline.effectDistance = new Vector2(1f, -1f);
        targetTitle = MakeText("Field Note Target", card.transform, "현장 관찰 기록", 24, Hex("#E8EDF2"),
            new Vector2(.06f, .87f), new Vector2(.94f, .97f), TextAnchor.MiddleLeft, FontStyle.Bold);
        MakeText("Field Note Subtitle", card.transform, "눈에 보이거나 들은 단서를 편하게 적어 두세요",
            14, Hex("#A8B2BE"), new Vector2(.06f, .80f), new Vector2(.94f, .88f), TextAnchor.MiddleLeft);

        BuildKeywordPicker(card.transform);

        MakeText("Field Note Label", card.transform, "관찰 메모", 15, Hex("#E8EDF2"),
            new Vector2(.06f, .445f), new Vector2(.94f, .505f), TextAnchor.MiddleLeft, FontStyle.Bold);
        noteInput = MakeMultilineInput(card.transform, new Vector2(.06f, .16f), new Vector2(.94f, .44f));
        MakeButton("Save Field Note Only", card.transform, "기록 저장",
            new Vector2(.25f, .08f), new Vector2(.47f, .17f), SaveOnly, Hex("#303640E8"), Hex("#E4E8EE"), 15);
        MakeButton("Save Field Note And Open Codex", card.transform, "저장 후 도감에서 분석하기",
            new Vector2(.51f, .08f), new Vector2(.88f, .17f), SaveAndOpenCodex, Hex("#00D2B8"), Hex("#10171A"), 15);
        MakeText("Field Note Escape Hint", card.transform, "Esc 닫기", 11, Hex("#A8B2BE"),
            new Vector2(.06f, .025f), new Vector2(.94f, .075f), TextAnchor.MiddleRight);
        overlay.SetActive(false);

        Button tab = MakeButton("Observation Record Edge Tab", transform, "관찰 기록 등록 [Q]",
            Vector2.zero, Vector2.one, ToggleCurrentObservation, Hex("#082338F2"), Hex("#D9F7FF"), 15);
        openTab = tab.gameObject;
        RectTransform tabRect = tab.GetComponent<RectTransform>();
        tabRect.anchorMin = tabRect.anchorMax = new Vector2(1f, .5f);
        tabRect.pivot = new Vector2(1f, .5f);
        tabRect.sizeDelta = new Vector2(66f, 270f);
        tabRect.anchoredPosition = Vector2.zero;
        Text tabLabel = tab.GetComponentInChildren<Text>();
        if (tabLabel != null)
        {
            RectTransform labelRect = tabLabel.rectTransform;
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(.5f, .5f);
            labelRect.pivot = new Vector2(.5f, .5f);
            labelRect.sizeDelta = new Vector2(260f, 54f);
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }
        Outline tabOutline = tab.gameObject.AddComponent<Outline>();
        tabOutline.effectColor = Hex("#22D8FFFF");
        tabOutline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private void BuildKeywordPicker(Transform parent)
    {
        for (int i = 0; i < KeywordCategories.Length; i++)
        {
            int category = i;
            float x = .06f + i * .225f;
            MakeButton("Observation Keyword Category " + KeywordCategories[i], parent, KeywordCategories[i],
                new Vector2(x, .715f), new Vector2(x + .205f, .775f), () => ShowKeywordCategory(category),
                i == selectedKeywordCategory ? Hex("#00D2B8") : Hex("#303640E8"),
                i == selectedKeywordCategory ? Hex("#10171A") : Hex("#E4E8EE"), 12);
        }

        GameObject root = new GameObject("Database Keyword Chips", typeof(RectTransform));
        keywordRoot = root.GetComponent<RectTransform>();
        keywordRoot.SetParent(parent, false);
        keywordRoot.anchorMin = Vector2.zero;
        keywordRoot.anchorMax = Vector2.one;
        keywordRoot.offsetMin = keywordRoot.offsetMax = Vector2.zero;
        ShowKeywordCategory(selectedKeywordCategory);
    }

    private void ShowKeywordCategory(int category)
    {
        selectedKeywordCategory = category;
        Transform parent = keywordRoot != null ? keywordRoot.parent : null;
        if (parent == null) return;

        for (int i = 0; i < KeywordCategories.Length; i++)
        {
            Transform button = parent.Find("Observation Keyword Category " + KeywordCategories[i]);
            if (button == null) continue;
            Image image = button.GetComponent<Image>();
            bool selected = i == selectedKeywordCategory;
            if (image != null) image.color = selected ? Hex("#00D2B8") : Hex("#303640E8");
            Text label = button.GetComponentInChildren<Text>();
            if (label != null) label.color = selected ? Hex("#10171A") : Hex("#E4E8EE");
        }

        for (int i = keywordRoot.childCount - 1; i >= 0; i--)
        {
            keywordRoot.GetChild(i).gameObject.SetActive(false);
            Destroy(keywordRoot.GetChild(i).gameObject);
        }

        string[] keywords = DatabaseKeywords(category);
        if (keywords.Length == 0)
        {
            MakeText("No Database Keywords", keywordRoot, "이 분류에 저장된 키워드가 없습니다.", 12,
                Hex("#A8B2BE"), new Vector2(.06f, .58f), new Vector2(.94f, .70f), TextAnchor.MiddleLeft);
            return;
        }

        const int columns = 5;
        for (int i = 0; i < keywords.Length; i++)
        {
            string tag = keywords[i];
            int column = i % columns;
            int row = i / columns;
            float x = .06f + column * .18f;
            float top = .70f - row * .047f;
            Button button = MakeButton("Database Keyword " + tag, keywordRoot, "＋ " + tag,
                new Vector2(x, top - .044f), new Vector2(x + .17f, top), () => AppendTag(tag),
                Hex("#303640E8"), Hex("#E4E8EE"), 11);
            button.GetComponentInChildren<Text>().resizeTextForBestFit = true;
        }
    }

    private static string[] DatabaseKeywords(int category)
    {
        var values = new HashSet<string>(ExplorerHud.GetKeywordsForCategory(category), StringComparer.OrdinalIgnoreCase);
        if (category == 2)
        {
            values.UnionWith(ObservationDatabase.KeywordsFor(ObservationKind.Leaf));
            values.UnionWith(ObservationDatabase.KeywordsFor(ObservationKind.Tracks));
        }
        else if (category == 3)
        {
            values.UnionWith(ObservationDatabase.KeywordsFor(ObservationKind.Behavior));
            values.UnionWith(ObservationDatabase.KeywordsFor(ObservationKind.Sound));
        }
        values.RemoveWhere(value => string.IsNullOrWhiteSpace(value) || value.Contains("점액질") || value.Contains("부패"));
        var result = new List<string>(values);
        result.Sort(StringComparer.Ordinal);
        return result.ToArray();
    }

    private void Show(string id, Vector3 position)
    {
        targetId = id;
        targetPosition = position;
        if (RevealManager.Instance != null) RevealManager.Instance.SetIdentificationTarget(id);
        targetTitle.text = "현장 관찰 기록  ·  미확인 개체";
        string saved = ObservationDatabase.Instance != null ? ObservationDatabase.Instance.MemoFor(id) : string.Empty;
        noteInput.SetTextWithoutNotify(saved);
        overlay.transform.SetAsLastSibling();
        overlay.SetActive(true);
        if (openTab != null) openTab.SetActive(false);
        IsOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        noteInput.ActivateInputField();
    }

    private void AppendTag(string tag)
    {
        if (noteInput == null) return;
        string text = noteInput.text ?? string.Empty;
        if (!string.IsNullOrEmpty(text) && !char.IsWhiteSpace(text[text.Length - 1])) text += " ";
        noteInput.text = text + "[" + tag + "] ";
        noteInput.ActivateInputField();
        noteInput.MoveTextEnd(false);
    }

    private void SaveOnly()
    {
        SaveNote();
        Close();
    }

    private void SaveAndOpenCodex()
    {
        SaveNote();
        Close();
        ExplorerHud.SetCodexPanelOpen(true);
    }

    private void SaveNote()
    {
        string note = noteInput != null ? noteInput.text : string.Empty;
        if (ObservationDatabase.Instance != null)
            ObservationDatabase.Instance.SaveMemo(targetId, "미확인 생물 표본", note);
        PlayerPrefs.SetInt("NatureReveal.Discovered." + targetId, 1);
        PlayerPrefs.Save();
        ExplorerHud.ReportEvidence("현장 관찰 메모를 저장했습니다");
    }

    public void Close()
    {
        if (overlay != null) overlay.SetActive(false);
        IsOpen = false;
        if (openTab != null) openTab.SetActive(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private InputField MakeMultilineInput(Transform parent, Vector2 min, Vector2 max)
    {
        GameObject go = new GameObject("Field Note Input", typeof(RectTransform), typeof(Image), typeof(InputField));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image background = go.GetComponent<Image>(); background.color = Hex("#252A33EB"); ApplyRounded(background);
        InputField input = go.GetComponent<InputField>(); input.targetGraphic = background;
        input.lineType = InputField.LineType.MultiLineNewline;
        Text value = MakeText("Field Note Text", rect, "", 15, Hex("#E8EDF2"),
            new Vector2(.025f, .04f), new Vector2(.975f, .96f), TextAnchor.UpperLeft);
        value.supportRichText = false; input.textComponent = value;
        Text placeholder = MakeText("Field Note Placeholder", rect,
            "이 대상에 대해 발견한 특징이나 공략 메모를 남겨보세요...", 14, Hex("#8C96A5"),
            new Vector2(.025f, .04f), new Vector2(.975f, .96f), TextAnchor.UpperLeft);
        input.placeholder = placeholder;
        return input;
    }

    private static Button MakeButton(string name, Transform parent, string label,
        Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action, Color background, Color foreground, int size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>(); image.color = background; ApplyRounded(image);
        Button button = go.GetComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(action);
        ColorBlock colors = button.colors; colors.normalColor = Color.white;
        colors.highlightedColor = Color.Lerp(background, Hex("#C9A653"), .25f);
        colors.pressedColor = Hex("#C9A653"); button.colors = colors;
        Text text = MakeText("Button Label", rect, label, size, foreground, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
        text.raycastTarget = false;
        text.rectTransform.offsetMin = new Vector2(3f, 1f);
        text.rectTransform.offsetMax = new Vector2(-3f, -1f);
        return button;
    }

    private static Image Panel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>(); image.color = color; ApplyRounded(image);
        return image;
    }

    private static void ApplyRounded(Image image)
    {
        if (image == null) return;
        image.sprite = FieldGuidePresentation.RoundedPanelSprite;
        image.type = Image.Type.Sliced;
    }

    private static Text MakeText(string name, Transform parent, string value, int size, Color color,
        Vector2 min, Vector2 max, TextAnchor alignment, FontStyle style = FontStyle.Normal)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Text text = go.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value; text.fontSize = size; text.color = color; text.alignment = alignment;
        text.fontStyle = style; text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate; text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }

    private static Color Hex(string value)
    { Color color; return ColorUtility.TryParseHtmlString(value, out color) ? color : Color.white; }
}
