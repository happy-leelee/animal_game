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

    private void Awake()
    {
        instance = this;
        Build();
    }

    private void Update()
    {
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

        Image card = Panel("Field Notebook Card", root, new Vector2(.20f, .16f), new Vector2(.80f, .84f), Hex("#E7D9B8FF"));
        Outline outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = Hex("#75583C99");
        outline.effectDistance = new Vector2(1f, -1f);
        targetTitle = MakeText("Field Note Target", card.transform, "관찰 메모", 28, Hex("#493923"),
            new Vector2(.06f, .87f), new Vector2(.94f, .97f), TextAnchor.MiddleLeft, FontStyle.Bold);
        Font handwritingTitle = Resources.Load<Font>("FieldEvidenceBook/PilGi");
        if (handwritingTitle != null) targetTitle.font = handwritingTitle;
        AddNotebookRules(card.transform);
        noteInput = MakeMultilineInput(card.transform, new Vector2(.06f, .16f), new Vector2(.94f, .77f));
        MakeButton("Save Field Note Only", card.transform, "기록 저장",
            new Vector2(.36f, .07f), new Vector2(.57f, .15f), SaveOnly, Hex("#75583C"), Hex("#FFF8E8"), 16);
        MakeButton("Close Field Notebook", card.transform, "닫기",
            new Vector2(.61f, .07f), new Vector2(.82f, .15f), Close, Hex("#B9A987"), Hex("#493923"), 16);
        MakeText("Field Note Escape Hint", card.transform, "Esc 닫기", 12, Hex("#76664B"),
            new Vector2(.06f, .025f), new Vector2(.94f, .075f), TextAnchor.MiddleRight);
        overlay.SetActive(false);
    }

    private void AddNotebookRules(Transform parent)
    {
        for (int i = 0; i < 9; i++)
        {
            float y = .72f - i * .062f;
            GameObject rule = new GameObject("Notebook Rule " + i, typeof(RectTransform), typeof(Image));
            RectTransform rect = rule.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(.06f, y);
            rect.anchorMax = new Vector2(.94f, y);
            rect.offsetMin = new Vector2(0f, 0f);
            rect.offsetMax = new Vector2(0f, 1f);
            Image line = rule.GetComponent<Image>();
            line.color = new Color(.43f, .34f, .22f, .14f);
            line.raycastTarget = false;
        }
        GameObject margin = new GameObject("Notebook Margin", typeof(RectTransform), typeof(Image));
        RectTransform marginRect = margin.GetComponent<RectTransform>();
        marginRect.SetParent(parent, false);
        marginRect.anchorMin = new Vector2(.105f, .18f);
        marginRect.anchorMax = new Vector2(.105f, .74f);
        marginRect.offsetMin = marginRect.offsetMax = Vector2.zero;
        marginRect.sizeDelta = new Vector2(1f, 0f);
        Image marginLine = margin.GetComponent<Image>();
        marginLine.color = new Color(.72f, .28f, .20f, .28f);
        marginLine.raycastTarget = false;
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
        targetTitle.text = "관찰 메모 : " + AnimalPhotoPickerUI.UnknownLabelFor(id);
        string saved = ObservationDatabase.Instance != null ? ObservationDatabase.Instance.MemoFor(id) : string.Empty;
        noteInput.SetTextWithoutNotify(saved);
        overlay.transform.SetAsLastSibling();
        overlay.SetActive(true);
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

    private void SaveNote()
    {
        string note = noteInput != null ? noteInput.text : string.Empty;
        if (ObservationDatabase.Instance != null)
            ObservationDatabase.Instance.SaveMemo(targetId, AnimalPhotoPickerUI.UnknownLabelFor(targetId), note);
        FieldGuideExperienceUI.RecordManualFieldMemo(targetId, note);
        AnimalPhotoPickerUI.RefreshEmbeddedMemoFor(targetId);
        PlayerPrefs.SetInt("NatureReveal.Discovered." + targetId, 1);
        PlayerPrefs.Save();
        ExplorerHud.ReportEvidence("관찰 메모를 사진과 함께 저장했습니다");
    }

    public void Close()
    {
        if (overlay != null) overlay.SetActive(false);
        IsOpen = false;
        if (!FieldGuideExperienceUI.IsOpen && !FieldEvidenceBook.IsOpen && !ExplorerHud.IsExpanded)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private InputField MakeMultilineInput(Transform parent, Vector2 min, Vector2 max)
    {
        GameObject go = new GameObject("Field Note Input", typeof(RectTransform), typeof(Image), typeof(InputField));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image background = go.GetComponent<Image>(); background.color = Hex("#F5EBD477"); ApplyRounded(background);
        InputField input = go.GetComponent<InputField>(); input.targetGraphic = background;
        input.lineType = InputField.LineType.MultiLineNewline;
        Text value = MakeText("Field Note Text", rect, "", 15, Hex("#E8EDF2"),
            new Vector2(.13f, .04f), new Vector2(.975f, .96f), TextAnchor.UpperLeft);
        Font handwriting = Resources.Load<Font>("FieldEvidenceBook/PilGi");
        if (handwriting != null) value.font = handwriting;
        value.color = Hex("#493923");
        value.supportRichText = false; input.textComponent = value;
        Text placeholder = MakeText("Field Note Placeholder", rect,
            "예시 : 분류군, 색깔, 크기, 서식공간, 행동", 20, Hex("#9B8A6A"),
            new Vector2(.13f, .04f), new Vector2(.975f, .96f), TextAnchor.UpperLeft);
        if (handwriting != null) placeholder.font = handwriting;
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
