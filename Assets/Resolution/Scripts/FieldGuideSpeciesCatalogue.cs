using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Database catalogue, search, candidate drop target and identification button for the field guide.</summary>
public sealed class FieldGuideSpeciesCatalogue : MonoBehaviour
{
    private const float CodexFontScale = 1.2f;
    private static readonly Color CardColor = new Color(.075f, .09f, .10f, .96f);
    private static readonly Color TextMain = new Color(.94f, .95f, .91f);
    private static readonly Color TextMuted = new Color(.72f, .78f, .76f);
    private static readonly Color Accent = new Color(.32f, .78f, .65f);
    private RectTransform root;
    private RectTransform listViewport;
    private RectTransform listContent;
    private InputField searchField;
    private Text candidateLabel;
    private Text statusLabel;
    private GameObject statusPanel;
    private Button matchButton;
    private Text matchButtonLabel;
    private readonly string[] filterNames = { "분류", "색깔", "서식 공간", "크기" };
    private readonly string[][] filterOptions =
    {
        new[] { "포유류", "조류", "양서류", "파충류", "어류" },
        new[] { "검은색", "회색", "흰색", "누런색/갈색", "붉은색/적갈색", "노란색", "올리브색/초록색", "파란색", "주황색" },
        new[] { "나무", "덤불", "물가", "나무 구멍" },
        new[] { "작음", "중간", "큼" }
    };
    private readonly Dictionary<int, string> selectedFilters = new Dictionary<int, string>();
    private readonly List<List<Button>> filterButtons = new List<List<Button>>();
    private float lastListWidth = -1f;
    private WildlifeClueEntry selectedCandidate;
    private readonly List<WildlifeClueEntry> visibleEntries = new List<WildlifeClueEntry>();

    public static FieldGuideSpeciesCatalogue Attach(RectTransform panel, InputField search)
    {
        if (panel == null) return null;
        FieldGuideSpeciesCatalogue view = panel.GetComponent<FieldGuideSpeciesCatalogue>();
        if (view == null) view = panel.gameObject.AddComponent<FieldGuideSpeciesCatalogue>();
        view.Build(panel, search);
        return view;
    }

    public bool Owns(Transform element) => root != null && element != null && (element == root || element.IsChildOf(root));

    public void Layout(Vector2 topLeftPosition, Vector2 size)
    {
        if (root == null) return;
        root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = topLeftPosition;
        root.sizeDelta = size;
        float currentWidth = size.x;
        if (Mathf.Abs(currentWidth - lastListWidth) > 1f) Refresh();
    }

    private void Build(RectTransform panel, InputField search)
    {
        if (root != null) return;
        searchField = search;
        HideLegacyKeywordSearch(panel);
        GameObject rootObject = new GameObject("Species Catalogue", typeof(RectTransform));
        root = rootObject.GetComponent<RectTransform>(); root.SetParent(panel, false);
        root.anchorMin = root.anchorMax = new Vector2(0f, 1f); root.pivot = new Vector2(0f, 1f);
        BuildFilterRows();
        BuildScrollList();
        BuildCandidateZone();
        BuildMatchButton();
        if (searchField != null) searchField.gameObject.SetActive(false);
        Transform searchBackground = panel.Find("Search Background");
        if (searchBackground != null) searchBackground.gameObject.SetActive(false);
        Refresh();
    }

    private static void HideLegacyKeywordSearch(RectTransform panel)
    {
        string[] hiddenNames =
        {
            "Keyword Categories", "Keyword Choices", "Search Keywords Button", "Reset Keywords Button",
            "Compact Search Results", "Identification Status", "Add Species Button", "Selected Filters Summary",
            "Search Background"
        };
        foreach (string name in hiddenNames)
        {
            Transform old = panel.Find(name);
            if (old != null) old.gameObject.SetActive(false);
        }
    }

    private void BuildFilterRows()
    {
        GameObject filterObject = new GameObject("Catalogue Filter Rows", typeof(RectTransform));
        RectTransform filters = filterObject.GetComponent<RectTransform>();
        filters.SetParent(root, false);
        filters.anchorMin = new Vector2(0f, 1f); filters.anchorMax = new Vector2(1f, 1f);
        filters.pivot = new Vector2(.5f, 1f); filters.anchoredPosition = Vector2.zero;
        filters.sizeDelta = new Vector2(0f, 155f);

        Text instruction = MakeText("Filter Instruction", filters,
            "사진과 일치하는 키워드를 선택해서 검색해보세요.", 15, new Color(1f, .84f, .22f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), new Vector2(-16f, 22f), TextAnchor.MiddleLeft);
        instruction.fontStyle = FontStyle.Bold;

        const float rowHeight = 30f;
        const float rowGap = 3f;
        const float labelWidth = .19f;
        for (int rowIndex = 0; rowIndex < filterNames.Length; rowIndex++)
        {
            int capturedRow = rowIndex;
            GameObject rowObject = new GameObject(filterNames[rowIndex] + " Filter Row", typeof(RectTransform));
            RectTransform row = rowObject.GetComponent<RectTransform>(); row.SetParent(filters, false);
            row.anchorMin = new Vector2(0f, 1f); row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -23f - rowIndex * (rowHeight + rowGap));
            row.sizeDelta = new Vector2(0f, rowHeight);

            MakeText("Filter Category", row, filterNames[rowIndex], 15, TextMain,
                new Vector2(0f, 0f), new Vector2(labelWidth, 1f), new Vector2(8f, 0f), new Vector2(-12f, 0f), TextAnchor.MiddleLeft)
                .fontStyle = FontStyle.Bold;

            GameObject viewportObject = new GameObject("Filter Options Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            RectTransform viewport = viewportObject.GetComponent<RectTransform>(); viewport.SetParent(row, false);
            viewport.anchorMin = new Vector2(labelWidth, 0f); viewport.anchorMax = new Vector2(1f, 1f);
            viewport.offsetMin = new Vector2(2f, 0f); viewport.offsetMax = new Vector2(-3f, 0f);
            Image viewportImage = viewportObject.GetComponent<Image>(); viewportImage.color = new Color(1f, 1f, 1f, .015f); viewportImage.raycastTarget = true;

            GameObject contentObject = new GameObject("Filter Options", typeof(RectTransform));
            RectTransform content = contentObject.GetComponent<RectTransform>(); content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 0f); content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, .5f); content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);
            ScrollRect scroll = viewportObject.GetComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 28f;
            scroll.inertia = true;

            List<Button> rowButtons = new List<Button>();
            float x = 0f;
            for (int optionIndex = 0; optionIndex < filterOptions[rowIndex].Length; optionIndex++)
            {
                string option = filterOptions[rowIndex][optionIndex];
                float chipWidth = Mathf.Clamp(34f + option.Length * 12f, 66f, 142f);
                GameObject chipObject = new GameObject("Filter " + option, typeof(RectTransform), typeof(Image), typeof(Button));
                RectTransform chipRect = chipObject.GetComponent<RectTransform>(); chipRect.SetParent(content, false);
                chipRect.anchorMin = chipRect.anchorMax = new Vector2(0f, .5f);
                chipRect.pivot = new Vector2(0f, .5f); chipRect.anchoredPosition = new Vector2(x, 0f);
                chipRect.sizeDelta = new Vector2(chipWidth, rowHeight - 4f);
                Image chipImage = chipObject.GetComponent<Image>();
                chipImage.sprite = FieldGuidePresentation.RoundedPanelSprite; chipImage.type = Image.Type.Sliced;
                chipImage.color = capturedRow == 1 ? ColorSwatchFor(option) : new Color(.09f, .12f, .14f, .95f);
                Button chipButton = chipObject.GetComponent<Button>(); chipButton.targetGraphic = chipImage;
                chipButton.transition = Selectable.Transition.None;
                Text chipLabel = MakeText("Filter Option Label", chipRect, option, 12,
                    capturedRow == 1 && IsLight(ColorSwatchFor(option)) ? new Color(.12f, .14f, .15f) : Color.white,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
                chipLabel.resizeTextForBestFit = true; chipLabel.resizeTextMinSize = 9; chipLabel.resizeTextMaxSize = 12;
                Outline outline = chipObject.AddComponent<Outline>(); outline.enabled = false;
                outline.effectColor = new Color(.25f, .95f, .9f, .95f); outline.effectDistance = new Vector2(2f, -2f);
                chipButton.onClick.AddListener(() => ToggleFilter(capturedRow, option));
                rowButtons.Add(chipButton);
                x += chipWidth + 6f;
            }
            content.sizeDelta = new Vector2(Mathf.Max(x, viewport.rect.width), 0f);
            filterButtons.Add(rowButtons);
        }
    }

    private void ToggleFilter(int row, string option)
    {
        if (selectedFilters.TryGetValue(row, out string current) && string.Equals(current, option, StringComparison.Ordinal))
            selectedFilters.Remove(row);
        else
            selectedFilters[row] = option;
        RefreshFilterButtons();
        Refresh();
    }

    private void RefreshFilterButtons()
    {
        for (int row = 0; row < filterButtons.Count; row++)
        for (int i = 0; i < filterButtons[row].Count; i++)
        {
            Button button = filterButtons[row][i];
            string option = filterOptions[row][i];
            bool selected = selectedFilters.TryGetValue(row, out string current) && current == option;
            Image image = button.GetComponent<Image>();
            if (image != null) image.color = row == 1 ? ColorSwatchFor(option) :
                selected ? new Color(.05f, .66f, .57f, .98f) : new Color(.09f, .12f, .14f, .95f);
            Text text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.color = row == 1 && IsLight(ColorSwatchFor(option)) ? new Color(.12f, .14f, .15f) :
                    selected || row == 1 ? Color.white : TextMuted;
                text.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
            }
            Outline outline = button.GetComponent<Outline>();
            if (outline != null) { outline.enabled = selected; outline.effectDistance = selected ? new Vector2(3f, -3f) : new Vector2(1f, -1f); }
        }
    }

    private static Color ColorSwatchFor(string option)
    {
        string hex = "#252A30";
        if (option == "검은색") hex = "#242326";
        else if (option == "회색") hex = "#85888A";
        else if (option == "흰색") hex = "#F4F4F0";
        else if (option == "누런색/갈색") hex = "#B68A5C";
        else if (option == "붉은색/적갈색") hex = "#8F2E27";
        else if (option == "노란색") hex = "#E8D52A";
        else if (option == "올리브색/초록색") hex = "#626D49";
        else if (option == "파란색") hex = "#456FA7";
        else if (option == "주황색") hex = "#C36B24";
        Color color;
        return ColorUtility.TryParseHtmlString(hex, out color) ? color : new Color(.09f, .12f, .14f, .95f);
    }

    private static bool IsLight(Color color) => color.r * .299f + color.g * .587f + color.b * .114f > .58f;

    private void BuildScrollList()
    {
        GameObject viewportObject = new GameObject("Species Catalogue Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        listViewport = viewportObject.GetComponent<RectTransform>(); listViewport.SetParent(root, false);
        listViewport.anchorMin = Vector2.zero; listViewport.anchorMax = Vector2.one;
        listViewport.offsetMin = new Vector2(0f, 104f); listViewport.offsetMax = new Vector2(0f, -165f);
        Image viewportImage = viewportObject.GetComponent<Image>(); viewportImage.color = new Color(1f, 1f, 1f, .015f);
        GameObject contentObject = new GameObject("Species Catalogue Rows", typeof(RectTransform));
        listContent = contentObject.GetComponent<RectTransform>(); listContent.SetParent(listViewport, false);
        listContent.anchorMin = new Vector2(0f, 1f); listContent.anchorMax = new Vector2(1f, 1f);
        listContent.pivot = new Vector2(.5f, 1f); listContent.anchoredPosition = Vector2.zero;
        ScrollRect scroll = viewportObject.GetComponent<ScrollRect>();
        scroll.content = listContent; scroll.viewport = listViewport; scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 34f;
    }

    private void BuildCandidateZone()
    {
        GameObject drop = new GameObject("Candidate Drop Block", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(FieldGuideSpeciesDropZone));
        RectTransform rect = drop.GetComponent<RectTransform>(); rect.SetParent(root, false);
        rect.anchorMin = new Vector2(0f, 0f); rect.anchorMax = new Vector2(.69f, 0f);
        rect.pivot = new Vector2(0f, 0f); rect.anchoredPosition = new Vector2(0f, 2f); rect.sizeDelta = new Vector2(-12f, 88f);
        Image image = drop.GetComponent<Image>(); image.sprite = FieldGuidePresentation.RoundedPanelSprite; image.type = Image.Type.Sliced;
        image.color = new Color(.055f, .075f, .08f, .96f); image.raycastTarget = true;
        Outline outline = drop.GetComponent<Outline>(); outline.effectColor = new Color(Accent.r, Accent.g, Accent.b, .6f); outline.effectDistance = new Vector2(1f, -1f);
        drop.GetComponent<FieldGuideSpeciesDropZone>().Owner = this;
        Text candidateHeading = MakeText("Candidate Heading", drop.transform, "후보 · 도감에서 + 표시를 눌러 후보 종을 추가하세요", 12, TextMuted,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -5f), new Vector2(-20f, 26f), TextAnchor.MiddleLeft);
        candidateHeading.horizontalOverflow = HorizontalWrapMode.Wrap;
        candidateLabel = MakeText("Candidate Species", drop.transform, "선택된 후보 없음", 17, TextMain,
            new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-20f, -34f), TextAnchor.MiddleLeft);
        candidateLabel.fontStyle = FontStyle.Bold;
        statusPanel = new GameObject("Catalogue Match Status Backdrop", typeof(RectTransform), typeof(Image));
        RectTransform statusRect = statusPanel.GetComponent<RectTransform>(); statusRect.SetParent(root, false);
        statusRect.anchorMin = new Vector2(.71f, 0f); statusRect.anchorMax = new Vector2(1f, 0f);
        statusRect.pivot = new Vector2(.5f, 0f); statusRect.anchoredPosition = new Vector2(0f, 62f);
        statusRect.sizeDelta = new Vector2(0f, 34f);
        Image statusBackground = statusPanel.GetComponent<Image>();
        statusBackground.sprite = FieldGuidePresentation.RoundedPanelSprite;
        statusBackground.type = Image.Type.Sliced;
        statusBackground.color = new Color(.008f, .012f, .02f, .98f);
        statusBackground.raycastTarget = false;
        statusLabel = MakeText("Catalogue Match Status", statusRect, "", 17, TextMuted,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -2f), TextAnchor.MiddleCenter);
        statusLabel.fontStyle = FontStyle.Bold;
        statusPanel.SetActive(false);
    }

    private void BuildMatchButton()
    {
        GameObject buttonObject = new GameObject("Catalogue Information Match Button", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>(); rect.SetParent(root, false);
        rect.anchorMin = new Vector2(.72f, 0f); rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0f, 58f);
        Image image = buttonObject.GetComponent<Image>(); image.sprite = FieldGuidePresentation.RoundedPanelSprite; image.type = Image.Type.Sliced;
        image.color = new Color(.17f, .48f, .39f, .98f);
        matchButton = buttonObject.GetComponent<Button>(); matchButton.targetGraphic = image;
        ColorBlock colors = matchButton.colors; colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.55f, .9f, .74f); colors.pressedColor = new Color(.32f, .72f, .56f); matchButton.colors = colors;
        matchButtonLabel = MakeText("Match Label", rect, "정보 매칭", 17, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        matchButtonLabel.fontStyle = FontStyle.Bold;
        matchButton.onClick.AddListener(SubmitCandidate);
    }

    private void Refresh()
    {
        if (listContent == null) return;
        foreach (Transform child in listContent) Destroy(child.gameObject);
        visibleEntries.Clear();
        foreach (WildlifeClueEntry entry in AnimalClueDatabase.Entries)
        {
            if (entry == null) continue;
            bool matches = true;
            foreach (KeyValuePair<int, string> selected in selectedFilters)
                if (!MatchesFilter(entry, selected.Key, selected.Value)) { matches = false; break; }
            if (matches) visibleEntries.Add(entry);
        }
        const int columns = 3;
        const float gap = 10f;
        const float rowHeight = 252f;
        float width = listViewport.rect.width > 0f ? listViewport.rect.width : 680f;
        lastListWidth = width;
        float cardWidth = Mathf.Max(100f, (width - gap * (columns + 1)) / columns);
        for (int i = 0; i < visibleEntries.Count; i++) CreateCard(visibleEntries[i], i, cardWidth, rowHeight, gap, columns);
        int rows = Mathf.CeilToInt(visibleEntries.Count / (float)columns);
        listContent.sizeDelta = new Vector2(0f, rows * (rowHeight + gap) + gap);
        Canvas.ForceUpdateCanvases();
    }

    private static bool MatchesFilter(WildlifeClueEntry entry, int category, string option)
    {
        string classification = Normalize(entry.classification);
        string colors = Normalize(entry.colors);
        string habitat = Normalize(entry.habitat);
        string behaviors = Normalize(entry.distinctiveBehavior + " " + entry.traceCharacteristic + " " + entry.trace);
        switch (category)
        {
            case 0:
                return classification.Contains(Normalize(option));
            case 1:
                if (option == "누런색/갈색") return ContainsAny(colors, "누런색", "갈색", "밤색");
                if (option == "붉은색/적갈색") return ContainsAny(colors, "붉은색", "빨간색", "적갈색", "주홍색");
                if (option == "올리브색/초록색") return ContainsAny(colors, "올리브색", "초록색", "녹색");
                return colors.Contains(Normalize(option));
            case 2:
                if (option == "나무") return ContainsAny(habitat, "나무", "교목", "수목");
                if (option == "덤불") return ContainsAny(habitat, "덤불", "관목", "풀숲");
                if (option == "물가") return ContainsAny(habitat, "물가", "습지", "강", "호수");
                if (option == "나무 구멍") return ContainsAny(habitat + behaviors, "나무구멍", "나무에구멍", "나무구멍에", "나무속", "구멍에둥지", "나무를쪼아댐");
                return false;
            case 3:
                return Normalize(entry.size).Contains(Normalize(option));
            default:
                return true;
        }
    }

    private static bool ContainsAny(string value, params string[] terms)
    {
        for (int i = 0; i < terms.Length; i++)
            if (value.Contains(Normalize(terms[i]))) return true;
        return false;
    }

    private void CreateCard(WildlifeClueEntry entry, int index, float cardWidth, float rowHeight, float gap, int columns)
    {
        GameObject card = new GameObject("Species Card · " + entry.speciesName, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = card.GetComponent<RectTransform>(); rect.SetParent(listContent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        int column = index % columns, row = index / columns;
        rect.anchoredPosition = new Vector2(gap + column * (cardWidth + gap), -gap - row * (rowHeight + gap));
        rect.sizeDelta = new Vector2(cardWidth, rowHeight);
        Image background = card.GetComponent<Image>(); background.sprite = FieldGuidePresentation.RoundedPanelSprite;
        background.type = Image.Type.Sliced; background.color = CardColor;
        Button cardButton = card.GetComponent<Button>(); cardButton.targetGraphic = background;
        ColorBlock colors = cardButton.colors; colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.18f, .25f, .23f); colors.pressedColor = new Color(.13f, .21f, .19f); cardButton.colors = colors;

        GameObject artFrame = new GameObject("Species Illustration Frame", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        RectTransform artFrameRect = artFrame.GetComponent<RectTransform>(); artFrameRect.SetParent(rect, false);
        artFrameRect.anchorMin = new Vector2(.18f, .62f); artFrameRect.anchorMax = new Vector2(.82f, .82f);
        artFrameRect.offsetMin = artFrameRect.offsetMax = Vector2.zero;
        Image artFrameImage = artFrame.GetComponent<Image>(); artFrameImage.color = new Color(.025f, .04f, .045f, .92f);
        GameObject art = new GameObject("Species Illustration", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        RectTransform artRect = art.GetComponent<RectTransform>(); artRect.SetParent(artFrameRect, false);
        artRect.anchorMin = Vector2.zero; artRect.anchorMax = Vector2.one; artRect.offsetMin = new Vector2(5f, 4f); artRect.offsetMax = new Vector2(-5f, -4f);
        RawImage raw = art.GetComponent<RawImage>(); raw.texture = Resources.Load<Texture2D>("SpeciesIllustrations/" + entry.speciesName); raw.raycastTarget = false;
        if (raw.texture != null)
        {
            AspectRatioFitter fitter = art.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fitter.aspectRatio = (float)raw.texture.width / Mathf.Max(1, raw.texture.height);
        }

        Text name = MakeText("Species Name", rect, entry.speciesName, 18, TextMain,
            new Vector2(.06f, .84f), new Vector2(.94f, .98f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        name.fontStyle = FontStyle.Bold;
        string detailsText = "분류  " + Value(entry.classification) + "\n색깔  " + Value(entry.colors) + "\n크기  " + Value(entry.size) +
            "\n서식  " + Value(entry.habitat) + "\n특징  " + FeatureText(entry);
        Text details = MakeText("Species Details", rect, detailsText, Mathf.Clamp(Mathf.RoundToInt(cardWidth * .055f), 11, 14), TextMuted,
            new Vector2(.07f, .04f), new Vector2(.93f, .52f), Vector2.zero, Vector2.zero, TextAnchor.UpperLeft);
        details.horizontalOverflow = HorizontalWrapMode.Wrap; details.verticalOverflow = VerticalWrapMode.Truncate;

        GameObject handle = new GameObject("Drag Candidate Handle", typeof(RectTransform), typeof(Image), typeof(FieldGuideSpeciesDragSource));
        RectTransform handleRect = handle.GetComponent<RectTransform>(); handleRect.SetParent(rect, false);
        handleRect.anchorMin = handleRect.anchorMax = new Vector2(1f, 0f);
        handleRect.pivot = new Vector2(1f, 0f); handleRect.anchoredPosition = new Vector2(-8f, 8f); handleRect.sizeDelta = new Vector2(34f, 34f);
        Image handleImage = handle.GetComponent<Image>(); handleImage.sprite = FieldGuidePresentation.RoundedPanelSprite;
        handleImage.type = Image.Type.Sliced; handleImage.color = new Color(.2f, .47f, .39f, .95f);
        FieldGuideSpeciesDragSource drag = handle.GetComponent<FieldGuideSpeciesDragSource>(); drag.SpeciesName = entry.speciesName;
        Button addCandidate = handle.GetComponent<Button>();
        if (addCandidate == null) addCandidate = handle.gameObject.AddComponent<Button>();
        addCandidate.targetGraphic = handleImage;
        addCandidate.transition = Selectable.Transition.None;
        addCandidate.onClick.AddListener(() => SelectCandidate(entry.speciesName));
        Text dragIcon = MakeText("Drag Icon", handle.transform, "＋", 23, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        dragIcon.raycastTarget = false;
        cardButton.onClick.AddListener(() => SelectCandidate(entry.speciesName));
    }

    public void SelectCandidate(string speciesName)
    {
        selectedCandidate = AnimalClueDatabase.Entries.FirstOrDefault(entry => entry != null && entry.speciesName == speciesName);
        if (candidateLabel != null) candidateLabel.text = selectedCandidate != null ? selectedCandidate.speciesName : "선택된 후보 없음";
        SetMatchStatus(selectedCandidate != null ? "후보가 등록되었습니다" : string.Empty, new Color(.9f, .79f, .32f));
    }

    private void SubmitCandidate()
    {
        if (selectedCandidate == null)
        {
            SetMatchStatus("도감에서 후보 종을 먼저 추가하세요.", new Color(1f, .75f, .2f));
            return;
        }
        if (string.IsNullOrEmpty(AnimalPhotoPickerUI.SelectedPhotoId))
        {
            SetMatchStatus("왼쪽에서 미확인 동물 사진을 먼저 선택하세요.", new Color(1f, .75f, .2f));
            return;
        }
        StartCoroutine(IdentifyCandidate());
    }

    private IEnumerator IdentifyCandidate()
    {
        WildlifeClueEntry candidate = selectedCandidate;
        if (candidate == null) yield break;
        string speciesName = candidate.speciesName;
        string speciesId = string.IsNullOrWhiteSpace(candidate.unitySpeciesId)
            ? speciesName : candidate.unitySpeciesId;
        if (matchButton != null) matchButton.interactable = false;
        SetMatchStatus("사진과 관찰 정보를 비교합니다…", new Color(.55f, .75f, 1f));
        if (matchButtonLabel != null) matchButtonLabel.text = "확인중";
        yield return new WaitForSecondsRealtime(.75f);

        FieldEvidenceBook.AnimalPhotoSummary photo = FieldEvidenceBook.GetAnimalPhotoSummaries()
            .FirstOrDefault(item => item != null && item.id == AnimalPhotoPickerUI.SelectedPhotoId);
        bool matched = photo != null && photo.animalIds != null && photo.animalIds.Any(id =>
            string.Equals(id, speciesId, StringComparison.OrdinalIgnoreCase));
        if (matched)
        {
            SetMatchStatus("정보 매칭 성공 · " + speciesName, new Color(.34f, .68f, 1f));
            AnimalPhotoPickerUI.MarkSpeciesIdentified(speciesId, speciesName);
            RevealManager.Instance?.Reveal(speciesId);
            AnimalPhotoPickerUI.PlayIdentificationReveal(speciesId, speciesName);
        }
        else
        {
            SetMatchStatus("정보 매칭 실패 · 사진 속 대상의 단서를 더 모아보세요", new Color(1f, .31f, .34f));
        }
        if (matchButtonLabel != null) matchButtonLabel.text = "정보 매칭";
        if (matchButton != null) matchButton.interactable = true;
    }

    private void SetMatchStatus(string message, Color color)
    {
        if (statusLabel == null || statusPanel == null) return;
        statusLabel.text = message;
        statusLabel.color = color;
        statusPanel.SetActive(!string.IsNullOrWhiteSpace(message));
    }

    private static string FeatureText(WildlifeClueEntry entry)
    {
        string[] values = { entry.traceCharacteristic, entry.distinctiveBehavior, entry.trace };
        string text = string.Join(", ", values.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct());
        return Value(text);
    }

    private static string Value(string value) => string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
    private static string Normalize(string value) => new string((value ?? string.Empty).Where(character => !char.IsWhiteSpace(character)).ToArray()).ToLowerInvariant();

    private static Text MakeText(string objectName, Transform parent, string value, int fontSize, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, TextAnchor alignment)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        RectTransform rect = textObject.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        Text label = textObject.GetComponent<Text>(); label.text = value;
        label.font = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = Mathf.RoundToInt(fontSize * CodexFontScale); label.color = color; label.alignment = alignment; label.raycastTarget = false;
        return label;
    }
}


