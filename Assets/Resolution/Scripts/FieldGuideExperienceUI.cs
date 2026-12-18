using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Natural-history field journal: specimen index, connected eight-clue page, clue entry, and completion.
/// </summary>
public sealed class FieldGuideExperienceUI : MonoBehaviour
{
    private const float CodexFontScale = 1.2f;
    private enum Page { Index, Incomplete, Entry, Complete }

    private sealed class Clue
    {
        public string title;
        public string question;
        public string hint;
        public string answer;
        public string[] choices;
        public Clue(string title, string question, string hint, string answer, params string[] choices)
        { this.title = title; this.question = question; this.hint = hint; this.answer = answer; this.choices = choices; }
    }

    private sealed class Profile
    {
        public string id;
        public string name;
        public string family;
        public Clue[] clues;
        public Profile(string id, string name, string family, Clue[] clues)
        { this.id = id; this.name = name; this.family = family; this.clues = clues; }
    }

    public static bool IsOpen { get; private set; }
    public static bool IsTyping => instance != null &&
        ((instance.memoField != null && instance.memoField.isFocused) ||
         (instance.speciesSearchField != null && instance.speciesSearchField.isFocused));
    public static int CompletedPageCount => instance == null
        ? RevealManager.RevealedIds.Count(id => Array.Exists(ProfileIdsForSave, known => string.Equals(known, id, StringComparison.OrdinalIgnoreCase)))
        : instance.progress.Count(value => value >= 8);
    public static float OverallProgress => instance == null
        ? CompletedPageCount / (float)Mathf.Max(1, ProfileIdsForSave.Length)
        : instance.progress.Sum(value => Mathf.Clamp(value, 0, 8)) /
          (float)Mathf.Max(1, instance.progress.Length * 8);
    public static bool IsPageComplete(string speciesId)
    {
        if (instance == null) return RevealManager.RevealedIds.Contains(speciesId);
        int index = Array.FindIndex(instance.profiles, p => string.Equals(p.id, speciesId, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? RevealManager.RevealedIds.Contains(speciesId) : instance.progress[index] >= 8;
    }

    private static readonly Color Ink = Hex("#E8EDF2");
    private static readonly Color MutedInk = Hex("#A8B2BE");
    private static readonly Color Paper = Hex("#181A20EF");
    private static readonly Color PaperShade = Hex("#252A33E8");
    private static readonly Color Moss = Hex("#00D2B8");
    private static readonly Color MossLight = Hex("#24413F");
    private static readonly Color Rust = Hex("#FFB800");
    private static readonly Color Gold = Hex("#FFB800");
    private static readonly string SavePrefix = "NatureReveal.FieldGuide.";
    private const string ObservationProgressVersionKey = "NatureReveal.FieldGuide.ObservationProgressVersion";
    private static readonly string[] ProfileIdsForSave = { "raccoon_dog_01", "nuthatch_01", "woodpecker_01", "badger_01", "weasel_01" };
    private static FieldGuideExperienceUI instance;

    private readonly Profile[] profiles = CreateProfiles();
    private readonly int[] progress = new int[5];
    private readonly string[,] savedAnswers = new string[5, 8];
    private readonly string[] memos = new string[5];
    private readonly Dictionary<string, Texture2D> artCache = new Dictionary<string, Texture2D>();

    private RectTransform book;
    private RectTransform body;
    private RectTransform overlayRect;
    private CanvasGroup overlayGroup;
    private RectTransform speciesListContent;
    private RectTransform speciesListViewport;
    private ScrollRect speciesListScroll;
    private Text bookTitle;
    private Text bookSubtitle;
    private Text toast;
    private InputField memoField;
    private InputField speciesSearchField;
    private readonly Button[] statusFilterButtons = new Button[3];
    private int statusFilter;
    private string indexSearchQuery = string.Empty;
    private float drawerX;
    private float drawerTargetX;
    private const float DrawerWidth = 1100f;
    private int selectedProfile;
    private int selectedClue;
    private Page page = Page.Index;

    private void Awake()
    {
        instance = this;
        IsOpen = false;
        EnsureEventSystem();
        LoadProgress();
        Build();
    }

    public static void SetOpen(bool open)
    {
        if (instance == null) return;
        if (open) instance.Open(); else instance.Hide();
    }

    public static void OpenWithSpecies(string speciesId)
    {
        if (instance == null) return;
        int index = Array.FindIndex(instance.profiles, profile =>
            string.Equals(profile.id, speciesId, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            instance.selectedProfile = index;
            instance.indexSearchQuery = string.Empty;
            instance.statusFilter = 0;
        }
        instance.Open();
    }

    public static void RecordManualFieldMemo(string speciesId, string note)
    {
        if (instance == null || string.IsNullOrWhiteSpace(speciesId)) return;
        int index = Array.FindIndex(instance.profiles, profile =>
            string.Equals(profile.id, speciesId, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return;
        instance.memos[index] = note ?? string.Empty;
        instance.selectedProfile = index;
        instance.SaveProgress(index);
        if (instance.page == Page.Index) instance.RefreshIndexSpeciesList();
    }

    public static void ResetSavedProgress()
    {
        foreach (string id in ProfileIdsForSave)
        {
            string key = SavePrefix + id;
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key + ".memo");
            PlayerPrefs.DeleteKey("NatureReveal.Discovered." + id);
        }
        PlayerPrefs.Save();
        if (instance == null) return;
        for (int p = 0; p < instance.profiles.Length; p++)
        {
            instance.progress[p] = 0;
            instance.memos[p] = "";
            for (int i = 0; i < 8; i++) instance.savedAnswers[p, i] = "";
        }
    }

    private void OnDestroy()
    {
        if (IsOpen) Close();
        foreach (Texture2D texture in artCache.Values)
            if (texture != null) Destroy(texture);
        artCache.Clear();
        if (instance == this) instance = null;
    }

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject go = new GameObject("Field Guide EventSystem", typeof(EventSystem));
            eventSystem = go.GetComponent<EventSystem>();
        }

        InputSystemUIInputModule input = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (input == null)
        {
            input = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            input.AssignDefaultActions();
        }
    }

    private void Build()
    {
        GameObject overlayObject = new GameObject("Field Journal Experience", typeof(RectTransform), typeof(Image));
        overlayRect = overlayObject.GetComponent<RectTransform>();
        overlayRect.SetParent(transform, false);
        Stretch(overlayRect);
        overlayGroup = overlayObject.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;
        Image dim = overlayObject.GetComponent<Image>();
        dim.color = new Color(0.09f, 0.12f, 0.10f, 0.48f);
        dim.raycastTarget = true;

        book = Panel("Open Field Journal", overlayRect, new Vector2(.045f, .055f), new Vector2(.955f, .945f), Paper).rectTransform;
        book.anchorMin = new Vector2(1f, 0f);
        book.anchorMax = new Vector2(1f, 1f);
        book.pivot = new Vector2(1f, .5f);
        book.sizeDelta = new Vector2(DrawerWidth, -54f);
        drawerX = drawerTargetX = DrawerWidth;
        book.anchoredPosition = new Vector2(drawerX, 0f);
        Outline outline = book.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(.08f, .10f, .07f, .52f);
        outline.effectDistance = new Vector2(3f, -4f);

        Image topRule = Panel("Header Rule", book, new Vector2(.035f, .835f), new Vector2(.965f, .839f), Gold);
        topRule.raycastTarget = false;
        bookTitle = MakeText("Journal Title", book, "FIELD JOURNAL", 28, Ink,
            new Vector2(.035f, .895f), new Vector2(.70f, .98f), TextAnchor.MiddleLeft, FontStyle.Bold);
        bookSubtitle = MakeText("Journal Subtitle", book, "자연을 관찰하고, 흩어진 기록을 복구하세요", 15, MutedInk,
            new Vector2(.035f, .845f), new Vector2(.72f, .895f), TextAnchor.MiddleLeft);
        MakeButton("Close Journal", book, "닫기  ×", new Vector2(.86f, .90f), new Vector2(.965f, .97f), Close, PaperShade, Ink, 15);
        body = Panel("Journal Pages", book, new Vector2(.035f, .075f), new Vector2(.965f, .82f), Paper).rectTransform;
        toast = MakeText("Journal Toast", book, "", 14, Moss,
            new Vector2(.035f, .012f), new Vector2(.965f, .068f), TextAnchor.MiddleCenter, FontStyle.Bold);
        MakeText("Journal Controls", book, "닫기 버튼 또는 Esc  ·  도감 닫기", 12, MutedInk,
            new Vector2(.60f, .012f), new Vector2(.965f, .048f), TextAnchor.MiddleRight);
        overlayObject.SetActive(false);
    }

    public void Open()
    {
        if (book == null) return;
        SyncAlreadyRevealedSpecies();
        IsOpen = true;
        book.parent.gameObject.SetActive(true);
        book.parent.SetAsLastSibling();
        drawerTargetX = 0f;
        overlayGroup.interactable = true;
        overlayGroup.blocksRaycasts = true;
        toast.text = "";
        ShowIndex();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Close()
    {
        Hide();
    }

    private void Hide()
    {
        IsOpen = false;
        drawerTargetX = DrawerWidth;
        if (overlayGroup != null) { overlayGroup.interactable = false; overlayGroup.blocksRaycasts = false; }
        if (Application.isPlaying && !ExplorerHud.IsExpanded)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Update()
    {
        if (overlayRect == null || !overlayRect.gameObject.activeSelf) return;
        drawerX = Mathf.Lerp(drawerX, drawerTargetX, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f));
        book.anchoredPosition = new Vector2(drawerX, 0f);
        float targetAlpha = IsOpen ? 1f : 0f;
        overlayGroup.alpha = Mathf.Lerp(overlayGroup.alpha, targetAlpha, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f));
        if (!IsOpen && drawerX > DrawerWidth - 2f && overlayGroup.alpha < .015f)
            overlayRect.gameObject.SetActive(false);
    }

    private void ShowIndex()
    {
        page = Page.Index;
        bookTitle.text = "FIELD JOURNAL";
        bookSubtitle.text = "발견 목록  ·  기록이 채워질수록 생물이 선명해집니다";
        ClearBody();
        Panel("Specimen List Paper", body, new Vector2(.015f, .025f), new Vector2(.405f, .97f), Hex("#EEE5D1"));
        Panel("Specimen Detail Paper", body, new Vector2(.425f, .025f), new Vector2(.985f, .97f), Hex("#F8F3E7"));
        MakeText("Index Heading", body, "발견한 생물", 23, Ink,
            new Vector2(.04f, .88f), new Vector2(.38f, .97f), TextAnchor.MiddleLeft, FontStyle.Bold);
        MakeText("Index Count", body, "8개 관찰 정보로 한 페이지를 복구합니다", 14, MutedInk,
            new Vector2(.04f, .82f), new Vector2(.39f, .89f), TextAnchor.MiddleLeft);
        speciesSearchField = MakeInputField(body, "이름 또는 기록된 단서 검색", new Vector2(.04f, .755f), new Vector2(.39f, .815f));
        speciesSearchField.SetTextWithoutNotify(indexSearchQuery);
        speciesSearchField.onValueChanged.AddListener(_ => RefreshIndexSpeciesList());
        string[] statusLabels = { "전체", "복원중", "완성됨" };
        for (int i = 0; i < statusLabels.Length; i++)
        {
            int captured = i;
            float x0 = .04f + i * .118f;
            statusFilterButtons[i] = MakeButton("Species Status Filter " + statusLabels[i], body, statusLabels[i],
                new Vector2(x0, .68f), new Vector2(x0 + .112f, .735f), () => SetStatusFilter(captured),
                i == statusFilter ? Moss : PaperShade, i == statusFilter ? Color.white : Ink, 12);
        }
        BuildSpeciesListScroll();
        int firstDiscovered = -1;
        for (int i = 0; i < profiles.Length; i++)
            if (IsDiscovered(i)) { firstDiscovered = i; break; }
        if (firstDiscovered >= 0 && !IsDiscovered(selectedProfile)) selectedProfile = firstDiscovered;
        RefreshIndexSpeciesList();

        if (firstDiscovered < 0)
        {
            MakeText("Codex Waiting State", body, "현장 기록이 아직 비어 있습니다\n\n흐릿한 생물을 쌍안경으로 관찰하거나 주변 흔적을 조사하면\n종 목록과 8개 복원 슬롯이 여기에 나타납니다.",
                18, MutedInk, new Vector2(.47f, .28f), new Vector2(.94f, .76f), TextAnchor.MiddleCenter);
            return;
        }

        Profile profile = profiles[selectedProfile];
        bool complete = progress[selectedProfile] >= 8;
        MakeText("Index Preview Title", body, complete ? profile.name : "미확인 생물 [" + (selectedProfile + 1).ToString("00") + "]",
            24, Ink, new Vector2(.45f, .86f), new Vector2(.94f, .95f), TextAnchor.MiddleLeft, FontStyle.Bold);
        MakeText("Index Preview Family", body, complete ? profile.family : "8개 관찰 단서를 연결해 종 정보를 복구하세요",
            14, MutedInk, new Vector2(.45f, .81f), new Vector2(.94f, .87f), TextAnchor.MiddleLeft);
        AddArt(body, profile, complete ? 1f : progress[selectedProfile] / 8f, new Vector2(.45f, .67f), new Vector2(.59f, .80f));
        MakeText("Index Progress Text", body, "복원 진행  " + progress[selectedProfile] + " / 8",
            17, Rust, new Vector2(.61f, .73f), new Vector2(.94f, .80f), TextAnchor.MiddleLeft, FontStyle.Bold);
        AddProgressBar(body, new Vector2(.61f, .69f), new Vector2(.94f, .715f), progress[selectedProfile] / 8f);
        MakeText("Index Board Heading", body, "단서 복원 보드  ·  연결된 관찰 기록",
            17, Ink, new Vector2(.45f, .60f), new Vector2(.95f, .66f), TextAnchor.MiddleLeft, FontStyle.Bold);
        BuildIndexClueBoard(profile, complete);
        MakeText("Index Next Step", body, complete ? "페이지 완성 · 생물의 모습과 이름이 선명해졌습니다." : NextPrompt(profile),
            13, MutedInk, new Vector2(.45f, .095f), new Vector2(.95f, .155f), TextAnchor.MiddleLeft);
        MakeButton("Open Selected Page", body, complete ? "완성 페이지 보기  →" : "전체 단서 보기  →",
            new Vector2(.73f, .035f), new Vector2(.95f, .09f), OpenSelectedPage, Moss, Color.white, 14);
    }

    private void SelectProfile(int index)
    {
        if (speciesSearchField != null) indexSearchQuery = speciesSearchField.text;
        selectedProfile = index;
        ShowIndex();
    }

    private void BuildSpeciesListScroll()
    {
        GameObject scrollObject = new GameObject("Species List ScrollView", typeof(RectTransform), typeof(ScrollRect));
        RectTransform scrollRect = scrollObject.GetComponent<RectTransform>();
        scrollRect.SetParent(body, false);
        scrollRect.anchorMin = new Vector2(.04f, .08f);
        scrollRect.anchorMax = new Vector2(.39f, .665f);
        scrollRect.offsetMin = scrollRect.offsetMax = Vector2.zero;
        GameObject viewportObject = new GameObject("Species List Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
        speciesListViewport = viewportObject.GetComponent<RectTransform>();
        speciesListViewport.SetParent(scrollRect, false);
        Stretch(speciesListViewport);
        Image viewportImage = viewportObject.GetComponent<Image>(); viewportImage.color = new Color(1f,1f,1f,.01f);
        viewportObject.GetComponent<Mask>().showMaskGraphic = false;

        GameObject contentObject = new GameObject("Species List Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        speciesListContent = contentObject.GetComponent<RectTransform>(); speciesListContent.SetParent(speciesListViewport, false);
        speciesListContent.anchorMin = new Vector2(0f,1f); speciesListContent.anchorMax = new Vector2(1f,1f);
        speciesListContent.pivot = new Vector2(.5f,1f);
        VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 6f; layout.padding = new RectOffset(2, 2, 2, 2);
        layout.childAlignment = TextAnchor.UpperCenter; layout.childControlWidth = true; layout.childControlHeight = false;
        layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = contentObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained; fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        speciesListScroll = scrollObject.GetComponent<ScrollRect>();
        speciesListScroll.content = speciesListContent; speciesListScroll.viewport = speciesListViewport;
        speciesListScroll.horizontal = false; speciesListScroll.vertical = true;
        speciesListScroll.movementType = ScrollRect.MovementType.Clamped;
    }

    private void RefreshIndexSpeciesList()
    {
        if (speciesListContent == null) return;
        for (int i = speciesListContent.childCount - 1; i >= 0; i--)
        {
            speciesListContent.GetChild(i).gameObject.SetActive(false);
            Destroy(speciesListContent.GetChild(i).gameObject);
        }
        string query = speciesSearchField != null ? speciesSearchField.text.Trim() : string.Empty;
        var visible = Enumerable.Range(0, profiles.Length).Where(i =>
        {
            if (!IsDiscovered(i)) return false;
            if (statusFilter == 1 && progress[i] >= 8) return false;
            if (statusFilter == 2 && progress[i] < 8) return false;
            if (string.IsNullOrWhiteSpace(query)) return true;
            Profile p = profiles[i];
            string databaseText = string.Empty;
            if (ObservationDatabase.Instance != null)
                databaseText = string.Join(" ", ObservationDatabase.Instance.Records
                    .Where(record => string.Equals(record.targetId, p.id, StringComparison.OrdinalIgnoreCase))
                    .Select(record => record.displayName + " " + record.fieldNote + " " + string.Join(" ", record.features)));
            string databaseMemo = ObservationDatabase.Instance != null ? ObservationDatabase.Instance.MemoFor(p.id) : string.Empty;
            return p.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.family.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (!string.IsNullOrEmpty(memos[i]) && memos[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (!string.IsNullOrEmpty(databaseMemo) && databaseMemo.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   databaseText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   Enumerable.Range(0, 8).Any(slot => !string.IsNullOrEmpty(savedAnswers[i, slot]) &&
                       savedAnswers[i, slot].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }).ToArray();
        if (visible.Length == 0)
        {
            Text empty = MakeText("Empty Discovered Species", speciesListContent,
                string.IsNullOrWhiteSpace(query) ? "현장에서 생물을 관찰하면\n이 목록에 기록됩니다." : "검색 결과가 없습니다.",
                14, MutedInk, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;
            return;
        }
        for (int row = 0; row < visible.Length; row++)
        {
            int index = visible[row];
            Button button = MakeButton("Species Search Result " + index, speciesListContent,
                (progress[index] >= 8 ? profiles[index].name : "미확인 생물 [" + (index + 1).ToString("00") + "]") +
                "\n" + progress[index] + " / 8  단서 복구",
                Vector2.zero, Vector2.one, () => SelectProfile(index),
                index == selectedProfile ? MossLight : Paper, Ink, 14);
            LayoutElement rowLayout = button.gameObject.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = 81f; rowLayout.flexibleHeight = 0f;
            Text label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(76f, 0f);
            label.rectTransform.offsetMax = new Vector2(-8f, 0f);
            AddSpeciesPreview(button.transform, index);
        }
    }

    private void AddSpeciesPreview(Transform parent, int profileIndex)
    {
        GameObject artObject = new GameObject("Species Preview", typeof(RectTransform), typeof(RawImage));
        RectTransform rect = artObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(0f, .5f);
        rect.pivot = new Vector2(0f, .5f); rect.anchoredPosition = new Vector2(9f, 0f); rect.sizeDelta = new Vector2(58f, 62f);
        RawImage image = artObject.GetComponent<RawImage>(); image.texture = GetArt(profiles[profileIndex], progress[profileIndex] / 8f); image.raycastTarget = false;
    }

    private bool IsDiscovered(int profileIndex)
    {
        string id = profiles[profileIndex].id;
        if (progress[profileIndex] > 0 || PlayerPrefs.GetInt("NatureReveal.Discovered." + id, 0) == 1) return true;
        return ObservationDatabase.Instance != null && ObservationDatabase.Instance.Records.Any(record =>
            string.Equals(record.targetId, id, StringComparison.OrdinalIgnoreCase));
    }

    private void SetStatusFilter(int filter)
    {
        statusFilter = filter;
        for (int i = 0; i < statusFilterButtons.Length; i++)
        {
            Button button = statusFilterButtons[i];
            if (button == null) continue;
            Image image = button.GetComponent<Image>();
            if (image != null) image.color = i == statusFilter ? Moss : PaperShade;
            Text label = button.GetComponentInChildren<Text>();
            if (label != null) label.color = i == statusFilter ? Color.white : Ink;
        }
        RefreshIndexSpeciesList();
    }

    private void BuildIndexClueBoard(Profile profile, bool complete)
    {
        float left = .455f, cellW = .12f, gap = .012f;
        for (int i = 0; i < 8; i++)
        {
            int captured = i;
            int row = i / 4, col = i % 4;
            float x = left + col * (cellW + gap);
            float top = row == 0 ? .60f : .40f;
            bool filled = !string.IsNullOrEmpty(savedAnswers[selectedProfile, i]);
            string value = filled ? "✓  " + profile.clues[i].title + "\n" + savedAnswers[selectedProfile, i] :
                (i + 1).ToString("00") + "  " + profile.clues[i].title + "\n＋  단서 기록";
            Button node = MakeButton("Index Clue Slot " + (i + 1), body, value,
                new Vector2(x, top - .19f), new Vector2(x + cellW, top),
                () => OpenEntry(captured), filled ? MossLight : PaperShade, filled ? Moss : Ink, 12);
            node.GetComponentInChildren<Text>().lineSpacing = 1.12f;
            Vector2 center = new Vector2(x + cellW * .5f, top - .095f);
            if (col < 3)
            {
                int neighbor = row * 4 + col + 1;
                bool linkRestored = filled && !string.IsNullOrEmpty(savedAnswers[selectedProfile, neighbor]);
                MakeConnector(body, new Vector2(x + cellW, center.y), new Vector2(x + cellW + gap, center.y), linkRestored ? Gold : Hex("#B7AA8B"));
            }
            if (row == 0)
            {
                bool linkRestored = filled && !string.IsNullOrEmpty(savedAnswers[selectedProfile, i + 4]);
                MakeConnector(body, new Vector2(center.x, .41f), new Vector2(center.x, .40f), linkRestored ? Gold : Hex("#B7AA8B"), true);
            }
        }
    }

    private void OpenSelectedPage()
    {
        if (progress[selectedProfile] >= 8) ShowComplete();
        else ShowIncomplete();
    }

    private void ShowIncomplete()
    {
        page = Page.Incomplete;
        Profile profile = profiles[selectedProfile];
        bookTitle.text = "FIELD STUDY  /  " + (selectedProfile + 1).ToString("00");
        bookSubtitle.text = "쌍안경으로 관찰하고, 발자국과 소리를 기록해 페이지를 복구하세요";
        ClearBody();
        Panel("Specimen Plate", body, new Vector2(.015f, .025f), new Vector2(.325f, .97f), Hex("#EDE4D1"));
        Panel("Clue Network Paper", body, new Vector2(.345f, .025f), new Vector2(.985f, .97f), Hex("#F8F3E7"));
        MakeText("Specimen Unknown Label", body, "미확인 생물", 24, Ink,
            new Vector2(.04f, .87f), new Vector2(.30f, .97f), TextAnchor.MiddleLeft, FontStyle.Bold);
        MakeText("Specimen Number", body, "표본  " + (selectedProfile + 1).ToString("00") + "     ·     FIELD SAMPLE",
            13, MutedInk, new Vector2(.04f, .82f), new Vector2(.30f, .88f), TextAnchor.MiddleLeft);
        AddArt(body, profile, progress[selectedProfile] / 8f, new Vector2(.045f, .43f), new Vector2(.295f, .78f));
        MakeText("Progress Heading", body, "페이지 복구", 17, Ink,
            new Vector2(.045f, .34f), new Vector2(.295f, .40f), TextAnchor.MiddleLeft, FontStyle.Bold);
        MakeText("Progress Numbers", body, progress[selectedProfile] + " / 8", 31, Rust,
            new Vector2(.045f, .25f), new Vector2(.295f, .35f), TextAnchor.MiddleLeft, FontStyle.Bold);
        AddProgressBar(body, new Vector2(.045f, .22f), new Vector2(.295f, .24f), progress[selectedProfile] / 8f);
        MakeText("Next Hint", body, NextPrompt(profile), 14, MutedInk,
            new Vector2(.045f, .08f), new Vector2(.295f, .19f), TextAnchor.UpperLeft);
        MakeText("Network Heading", body, "관찰 단서 연결망", 21, Ink,
            new Vector2(.37f, .86f), new Vector2(.94f, .96f), TextAnchor.MiddleLeft, FontStyle.Bold);
        MakeText("Network Instructions", body, "정답을 고르는 대신 현장에서 직접 관찰하면 빈 칸이 자동으로 채워집니다",
            14, MutedInk, new Vector2(.37f, .80f), new Vector2(.95f, .87f), TextAnchor.MiddleLeft);
        BuildNetwork(profile);
        MakeButton("Back to Specimen Index", body, "← 발견 목록",
            new Vector2(.37f, .04f), new Vector2(.56f, .12f), ShowIndex, PaperShade, Ink, 14);
    }

    private void BuildNetwork(Profile profile)
    {
        float[] xs = { .405f, .585f, .765f, .945f };
        float[] ys = { .61f, .28f };
        Color link = Hex("#B7AA8B");
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 3; col++)
                MakeConnector(body, new Vector2(xs[col], ys[row]), new Vector2(xs[col + 1], ys[row]), link);
        MakeConnector(body, new Vector2(xs[3], ys[0]), new Vector2(xs[3], ys[1]), link, true);
        MakeConnector(body, new Vector2(xs[3], ys[1]), new Vector2(xs[2], ys[1]), link);
        MakeConnector(body, new Vector2(xs[2], ys[1]), new Vector2(xs[1], ys[1]), link);
        MakeConnector(body, new Vector2(xs[1], ys[1]), new Vector2(xs[0], ys[1]), link);

        for (int i = 0; i < 8; i++)
        {
            int captured = i;
            int row = i / 4;
            int col = row == 0 ? i : 7 - i;
            bool filled = !string.IsNullOrEmpty(savedAnswers[selectedProfile, i]);
            Vector2 point = new Vector2(xs[col], ys[row]);
            string value = filled ? "✓  " + profile.clues[i].title + "\n" + savedAnswers[selectedProfile, i] :
                (i + 1).ToString("00") + "  " + profile.clues[i].title + "\n＋  관찰 정보 입력";
            Color background = filled ? MossLight : Paper;
            Color foreground = filled ? Moss : Ink;
            Button node = MakeButton("Clue Node " + (i + 1), body, value,
                point - new Vector2(.075f, .085f), point + new Vector2(.075f, .085f),
                () => OpenEntry(captured), background, foreground, 13);
            node.GetComponentInChildren<Text>().lineSpacing = 1.18f;
        }
    }

    private void OpenEntry(int clueIndex)
    {
        selectedClue = clueIndex;
        ShowEntry();
    }

    private void ShowEntry()
    {
        page = Page.Entry;
        Profile profile = profiles[selectedProfile];
        Clue clue = profile.clues[selectedClue];
        bookTitle.text = "FIELD NOTE  /  " + (selectedClue + 1).ToString("00");
        bookSubtitle.text = "선택지 없이 현장 관찰이 쌓이면 이 항목이 기록됩니다";
        ClearBody();
        Panel("Entry Page", body, new Vector2(.035f, .04f), new Vector2(.965f, .96f), Hex("#F8F3E7"));
        bool recorded = !string.IsNullOrEmpty(savedAnswers[selectedProfile, selectedClue]);
        MakeText("Entry Eyebrow", body, "관찰 항목  " + (selectedClue + 1) + " / 8  ·  " + (recorded ? "기록됨" : "아직 관찰 전"), 14, Moss,
            new Vector2(.08f, .82f), new Vector2(.90f, .90f), TextAnchor.MiddleCenter, FontStyle.Bold);
        MakeText("Entry Question", body, recorded ? clue.title + " · " + savedAnswers[selectedProfile, selectedClue] : clue.question, 25, Ink,
            new Vector2(.10f, .67f), new Vector2(.90f, .83f), TextAnchor.MiddleCenter, FontStyle.Bold);
        MakeText("Entry Hint", body, "관찰 포인트  ·  " + clue.hint, 15, MutedInk,
            new Vector2(.12f, .59f), new Vector2(.88f, .68f), TextAnchor.MiddleCenter);

        MakeText("Observation Direction", body, recorded ? "이 단서는 현장 기록에 연결되었습니다." : "현장으로 돌아가 쌍안경(우클릭), 발자국(E), 주변 소리(L)를 관찰하세요.", 18, Moss,
            new Vector2(.12f, .33f), new Vector2(.88f, .52f), TextAnchor.MiddleCenter, FontStyle.Bold);
        MakeText("Observation Hint", body, "관찰 포인트  ·  " + clue.hint, 15, MutedInk,
            new Vector2(.12f, .20f), new Vector2(.88f, .34f), TextAnchor.MiddleCenter);
        MakeButton("Entry Back", body, "← 관찰 페이지로", new Vector2(.38f, .055f), new Vector2(.62f, .14f), ShowIncomplete, PaperShade, Ink, 15);
    }

    public static void RecordFieldObservation(string speciesId, ObservationKind kind, string note, Vector3 position)
    {
        if (instance == null || string.IsNullOrWhiteSpace(speciesId)) return;
        int profileIndex = Array.FindIndex(instance.profiles, p => string.Equals(p.id, speciesId, StringComparison.OrdinalIgnoreCase));
        if (profileIndex < 0 || instance.progress[profileIndex] >= 8) return;
        instance.selectedProfile = profileIndex;
        PlayerPrefs.SetInt("NatureReveal.Discovered." + speciesId, 1);

        int selected = FindObservationSlot(instance.profiles[profileIndex], profileIndex, kind);
        if (selected < 0) return;
        Profile profile = instance.profiles[profileIndex];
        instance.savedAnswers[profileIndex, selected] = profile.clues[selected].answer;
        string evidence = kind == ObservationKind.Leaf ? "잎" : kind == ObservationKind.Tracks ? "발자국" :
            kind == ObservationKind.Sound ? "울음소리" : kind == ObservationKind.Behavior ? "움직임" : "쌍안경 관찰";
        string fieldLine = string.IsNullOrWhiteSpace(note) ? evidence : evidence + " · " + note;
        if (string.IsNullOrWhiteSpace(instance.memos[profileIndex])) instance.memos[profileIndex] = fieldLine;
        else if (!instance.memos[profileIndex].Contains(fieldLine)) instance.memos[profileIndex] += "\n" + fieldLine;
        instance.SaveProgress(profileIndex);
        instance.RecountProgress(profileIndex);
        if (ObservationDatabase.Instance != null)
            ObservationDatabase.Instance.SaveMemo(speciesId, "미확인 개체 #" + (profileIndex + 1).ToString("00"), instance.memos[profileIndex]);
        instance.toast.text = "현장 관찰이 연결되었습니다  ·  " + instance.progress[profileIndex] + " / 8";
        if (instance.progress[profileIndex] >= 8)
        {
            instance.selectedProfile = profileIndex;
            if (RevealManager.Instance != null) RevealManager.Instance.Reveal(speciesId);
            if (instance.page == Page.Incomplete || instance.page == Page.Entry) instance.ShowComplete();
        }
        else if (instance.page == Page.Incomplete || instance.page == Page.Entry)
        {
            instance.selectedProfile = profileIndex;
            instance.ShowIncomplete();
        }
    }

    private static int FindObservationSlot(Profile profile, int profileIndex, ObservationKind kind)
    {
        Func<int, bool> empty = i => string.IsNullOrEmpty(instance.savedAnswers[profileIndex, i]);
        if (kind == ObservationKind.Visual)
            for (int i = 0; i < Mathf.Min(5, profile.clues.Length); i++) if (empty(i)) return i;

        string[] terms = kind == ObservationKind.Sound ? new[] { "소리", "울음", "노래" } :
            kind == ObservationKind.Tracks ? new[] { "발자국", "발톱", "흙", "흔적" } :
            kind == ObservationKind.Behavior ? new[] { "움직임", "이동", "꼬리", "나무 타기", "먹이", "굴 파기" } :
            new[] { "잎", "나무" };
        for (int i = 0; i < profile.clues.Length; i++)
            if (empty(i) && Array.Exists(terms, term => profile.clues[i].title.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)) return i;
        if (kind == ObservationKind.Tracks || kind == ObservationKind.Sound || kind == ObservationKind.Leaf) return -1;
        for (int i = 0; i < profile.clues.Length; i++) if (empty(i)) return i;
        return -1;
    }

    private void ShowComplete()
    {
        page = Page.Complete;
        Profile profile = profiles[selectedProfile];
        bookTitle.text = "FIELD JOURNAL  /  PAGE RESTORED";
        bookSubtitle.text = "흩어진 관찰 기록이 하나의 생물로 이어졌습니다";
        ClearBody();
        Panel("Complete Illustration Paper", body, new Vector2(.025f, .04f), new Vector2(.49f, .96f), Hex("#EEE5D1"));
        Panel("Complete Notes Paper", body, new Vector2(.51f, .04f), new Vector2(.975f, .96f), Hex("#F8F3E7"));
        MakeText("Complete Seal", body, "✦  PAGE COMPLETE  ✦", 15, Rust,
            new Vector2(.06f, .85f), new Vector2(.45f, .94f), TextAnchor.MiddleCenter, FontStyle.Bold);
        AddArt(body, profile, 1f, new Vector2(.07f, .37f), new Vector2(.45f, .83f));
        MakeText("Revealed Name", body, profile.name, 32, Ink,
            new Vector2(.07f, .22f), new Vector2(.45f, .34f), TextAnchor.MiddleCenter, FontStyle.Bold);
        MakeText("Revealed Family", body, profile.family + "  ·  발견 기록 8 / 8", 15, MutedInk,
            new Vector2(.07f, .16f), new Vector2(.45f, .23f), TextAnchor.MiddleCenter);
        MakeText("Complete Facts Header", body, "이어진 관찰 정보", 21, Ink,
            new Vector2(.55f, .84f), new Vector2(.94f, .95f), TextAnchor.MiddleLeft, FontStyle.Bold);
        for (int i = 0; i < 8; i++)
        {
            int row = i;
            float top = .78f - row * .085f;
            MakeText("Complete Fact " + (i + 1), body,
                "✓  " + profile.clues[i].title + "     " + savedAnswers[selectedProfile, i],
                14, i % 2 == 0 ? Moss : Ink,
                new Vector2(.56f, top - .07f), new Vector2(.95f, top), TextAnchor.MiddleLeft);
        }
        if (!string.IsNullOrEmpty(memos[selectedProfile]))
            MakeText("Saved Memo", body, "나의 메모  ·  " + memos[selectedProfile], 13, MutedInk,
                new Vector2(.56f, .075f), new Vector2(.95f, .18f), TextAnchor.UpperLeft);
        MakeButton("Complete Back To Index", body, "발견 목록으로  →",
            new Vector2(.68f, .025f), new Vector2(.95f, .11f), ShowIndex, Moss, Color.white, 15);
        if (RevealManager.Instance != null) RevealManager.Instance.Reveal(profile.id);
    }

    private string NextPrompt(Profile profile)
    {
        for (int i = 0; i < 8; i++)
            if (string.IsNullOrEmpty(savedAnswers[selectedProfile, i]))
                return "다음 관찰 질문\n" + profile.clues[i].question;
        return "모든 정보가 연결되었습니다.";
    }

    private void AddArt(Transform parent, Profile profile, float clarity, Vector2 min, Vector2 max)
    {
        GameObject go = new GameObject("Specimen Artwork", typeof(RectTransform), typeof(RawImage));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        RawImage image = go.GetComponent<RawImage>();
        image.texture = GetArt(profile, clarity);
        image.color = Color.Lerp(new Color(.81f, .84f, .75f, .92f), Color.white, Mathf.Clamp01(clarity));
        image.raycastTarget = false;
    }

    private Texture2D GetArt(Profile profile, float clarity)
    {
        int clarityStep = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(clarity) * 8f), 0, 8);
        clarity = clarityStep / 8f;
        bool clear = clarityStep == 8;
        string key = profile.id + "_clarity_" + clarityStep;
        Texture2D texture;
        if (artCache.TryGetValue(key, out texture)) return texture;
        int size = Mathf.RoundToInt(Mathf.Lerp(36f, 256f, clarity));
        texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Field Journal " + key;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color transparent = new Color(0, 0, 0, 0);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) texture.SetPixel(x, y, transparent);
        float s = size / 256f;
        Color revealedBase = profile.id == "weasel_01" ? Hex("#927451") : profile.id == "nuthatch_01" ? Hex("#607C8E") :
            profile.id == "woodpecker_01" ? Hex("#536E4D") :
            profile.id == "badger_01" ? Hex("#77736A") : Hex("#897A61");
        Color revealedDetail = profile.id == "weasel_01" ? Hex("#D5C7AC") : profile.id == "woodpecker_01" ? Hex("#D34239") :
            profile.id == "badger_01" ? Hex("#E7E1D4") :
            profile.id == "nuthatch_01" ? Hex("#D29367") : Hex("#C8B79B");
        Color baseColor = Color.Lerp(Hex("#65685C"), revealedBase, clarity);
        Color detail = Color.Lerp(Hex("#7C7E73"), revealedDetail, clarity);

        if (profile.id == "weasel_01")
        {
            FillEllipse(texture, 114, 116, 94, 37, baseColor, s);
            FillEllipse(texture, 190, 139, 42, 31, baseColor, s);
            FillEllipse(texture, 213, 145, 20, 16, detail, s);
            FillEllipse(texture, 180, 163, 9, 9, detail, s);
            if (clear) { FillEllipse(texture, 208, 149, 4, 4, Ink, s); DrawLine(texture, 52, 112, 25, 98, 7, baseColor, s); }
        }
        else if (profile.id == "raccoon_dog_01")
        {
            FillEllipse(texture, 113, 108, 92, 63, baseColor, s);
            FillEllipse(texture, 176, 142, 49, 45, clear ? Hex("#86745C") : baseColor, s);
            FillEllipse(texture, 163, 189, 25, 28, clear ? Hex("#8B7A64") : baseColor, s);
            FillEllipse(texture, 193, 190, 25, 28, clear ? Hex("#8B7A64") : baseColor, s);
            FillEllipse(texture, 192, 133, 32, 25, clear ? Hex("#36342F") : detail, s);
            if (clear) { FillEllipse(texture, 205, 148, 5, 5, Ink, s); DrawLine(texture, 194, 111, 238, 104, 5, Hex("#39352E"), s); }
        }
        else if (profile.id == "nuthatch_01")
        {
            FillEllipse(texture, 117, 105, 73, 48, baseColor, s);
            FillEllipse(texture, 160, 143, 43, 41, clear ? Hex("#D49A69") : baseColor, s);
            FillEllipse(texture, 107, 98, 50, 31, clear ? Hex("#405864") : detail, s);
            DrawLine(texture, 192, 146, 241, 139, 7, clear ? Hex("#282A28") : baseColor, s);
            FillEllipse(texture, 177, 154, 5, 5, clear ? Ink : baseColor, s);
            DrawLine(texture, 83, 74, 47, 47, 5, baseColor, s);
        }
        else if (profile.id == "woodpecker_01")
        {
            FillEllipse(texture, 116, 107, 76, 49, baseColor, s);
            FillEllipse(texture, 164, 148, 45, 42, clear ? Hex("#6E8650") : baseColor, s);
            FillEllipse(texture, 102, 138, 53, 22, clear ? Hex("#D8D0A6") : detail, s);
            FillEllipse(texture, 162, 180, 17, 14, detail, s);
            DrawLine(texture, 187, 150, 231, 145, 6, clear ? Hex("#292A28") : baseColor, s);
            FillEllipse(texture, 179, 158, 5, 5, clear ? Ink : baseColor, s);
            DrawLine(texture, 78, 76, 45, 50, 5, baseColor, s);
        }
        else
        {
            FillEllipse(texture, 118, 106, 91, 58, baseColor, s);
            FillEllipse(texture, 179, 143, 51, 47, clear ? Hex("#E5DCC7") : baseColor, s);
            FillEllipse(texture, 180, 150, 18, 39, clear ? Hex("#292927") : detail, s);
            FillEllipse(texture, 207, 150, 18, 39, clear ? Hex("#292927") : detail, s);
            FillEllipse(texture, 194, 133, 5, 5, clear ? Ink : baseColor, s);
            DrawLine(texture, 60, 77, 30, 52, 7, baseColor, s);
            if (clear) { FillEllipse(texture, 86, 121, 16, 13, detail, s); FillEllipse(texture, 147, 121, 17, 13, detail, s); }
        }
        texture.Apply(false, true);
        artCache[key] = texture;
        return texture;
    }

    private void AddProgressBar(Transform parent, Vector2 min, Vector2 max, float value)
    {
        Image back = Panel("Page Repair Track", parent, min, max, PaperShade);
        Image fill = Panel("Page Repair Fill", parent, min, new Vector2(min.x + (max.x - min.x) * Mathf.Clamp01(value), max.y), Moss);
        back.raycastTarget = false; fill.raycastTarget = false;
    }

    private static void MakeConnector(Transform parent, Vector2 a, Vector2 b, Color color, bool vertical = false)
    {
        GameObject go = new GameObject("Evidence Connection", typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        Vector2 mid = (a + b) * .5f;
        rect.anchorMin = rect.anchorMax = mid;
        rect.anchoredPosition = Vector2.zero;
        RectTransform parentRect = parent as RectTransform;
        float width = parentRect != null ? parentRect.rect.width : 1000f;
        float height = parentRect != null ? parentRect.rect.height : 700f;
        rect.sizeDelta = vertical
            ? new Vector2(3, Mathf.Max(12f, (Mathf.Abs(a.y - b.y) - .17f) * height))
            : new Vector2(Mathf.Max(12f, (Mathf.Abs(a.x - b.x) - .15f) * width), 3f);
        go.GetComponent<Image>().color = color;
        go.GetComponent<Image>().raycastTarget = false;
    }

    private InputField MakeInputField(Transform parent, string placeholder, Vector2 min, Vector2 max, bool multiline = false)
    {
        GameObject go = new GameObject("Observation Memo Input", typeof(RectTransform), typeof(Image), typeof(InputField));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>(); image.color = PaperShade; image.raycastTarget = true;
        ApplyRounded(image);
        InputField input = go.GetComponent<InputField>(); input.targetGraphic = image; input.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
        Text value = MakeText("Memo Text", rect, "", 14, Ink, new Vector2(.025f, 0f), new Vector2(.98f, 1f), multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft);
        value.supportRichText = false; input.textComponent = value;
        Text hint = MakeText("Memo Placeholder", rect, placeholder, 14, Hex("#8C96A5"), new Vector2(.025f, 0f), new Vector2(.98f, 1f), multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft);
        input.placeholder = hint;
        return input;
    }

    private Button MakeButton(string name, Transform parent, string label, Vector2 min, Vector2 max,
        UnityEngine.Events.UnityAction action, Color background, Color foreground, int fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        bool accent = background == Moss || background == Gold || background == Rust;
        bool selected = background == MossLight;
        Color normalBackground = accent ? background : selected ? MossLight : Hex("#303640E8");
        Color normalForeground = accent ? Hex("#10171A") : selected ? Moss : Hex("#E4E8EE");
        Image image = go.GetComponent<Image>(); image.color = normalBackground; image.raycastTarget = true;
        ApplyRounded(image);
        Button button = go.GetComponent<Button>(); button.targetGraphic = image;
        button.onClick.AddListener(action);
        ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = Color.Lerp(normalBackground, Moss, .22f);
        colors.pressedColor = Color.Lerp(normalBackground, Gold, .28f); colors.selectedColor = colors.highlightedColor; colors.disabledColor = new Color(normalBackground.r, normalBackground.g, normalBackground.b, .5f); button.colors = colors;
        Text text = MakeText("Label", rect, label, fontSize, normalForeground, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
        text.raycastTarget = false; text.lineSpacing = 1.05f;
        return button;
    }

    private Text MakeText(string name, Transform parent, string value, int fontSize, Color color,
        Vector2 min, Vector2 max, TextAnchor alignment, FontStyle style = FontStyle.Normal)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        Text text = go.GetComponent<Text>(); text.font = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value; text.fontSize = Mathf.RoundToInt(fontSize * CodexFontScale); text.color = color; text.alignment = alignment;
        text.fontStyle = style; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
        text.supportRichText = false; text.raycastTarget = false;
        return text;
    }

    private static Image Panel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>(); image.color = GlassPanelColor(color); image.raycastTarget = false;
        ApplyRounded(image);
        return image;
    }

    private static Color GlassPanelColor(Color source)
    {
        if (source.r > .95f && source.g > .93f && source.b > .88f)
            return Hex("#181A20EF");
        if (source.r > .72f && source.g > .68f && source.b > .50f)
            return Hex("#252A33EB");
        return source;
    }

    private static void ApplyRounded(UnityEngine.UI.Image image)
    {
        if (image == null) return;
        image.sprite = FieldGuidePresentation.RoundedPanelSprite;
        image.type = UnityEngine.UI.Image.Type.Sliced;
    }

    private void ClearBody()
    {
        memoField = null;
        speciesSearchField = null;
        speciesListContent = null;
        speciesListViewport = null;
        speciesListScroll = null;
        for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
    }

    private static void Stretch(RectTransform rect)
    { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }

    private void LoadProgress()
    {
        if (PlayerPrefs.GetInt(ObservationProgressVersionKey, 0) < 2)
        {
            foreach (string id in ProfileIdsForSave)
            {
                PlayerPrefs.DeleteKey(SavePrefix + id);
                PlayerPrefs.DeleteKey(SavePrefix + id + ".memo");
            }
            PlayerPrefs.SetInt(ObservationProgressVersionKey, 2);
            PlayerPrefs.Save();
        }
        for (int p = 0; p < profiles.Length; p++)
        {
            string packed = PlayerPrefs.GetString(SavePrefix + profiles[p].id, "");
            string[] values = packed.Split(new[] { '\n' }, StringSplitOptions.None);
            for (int i = 0; i < 8 && i < values.Length; i++) savedAnswers[p, i] = values[i];
            memos[p] = PlayerPrefs.GetString(SavePrefix + profiles[p].id + ".memo", "");
            RecountProgress(p);
        }
    }

    private void SyncAlreadyRevealedSpecies()
    {
        if (RevealManager.Instance == null) return;
        for (int p = 0; p < profiles.Length; p++)
        {
            if (progress[p] >= 8) continue;

            bool isAlreadyRevealed = false;
            foreach (string revealedId in RevealManager.RevealedIds)
            {
                if (string.Equals(revealedId, profiles[p].id, StringComparison.Ordinal))
                {
                    isAlreadyRevealed = true;
                    break;
                }
            }

            if (!isAlreadyRevealed) continue;

            for (int i = 0; i < 8; i++) savedAnswers[p, i] = profiles[p].clues[i].answer;
            RecountProgress(p);
            SaveProgress(p);
        }
    }

    private void SaveProgress(int profileIndex)
    {
        string[] values = new string[8];
        for (int i = 0; i < 8; i++) values[i] = savedAnswers[profileIndex, i] ?? "";
        PlayerPrefs.SetString(SavePrefix + profiles[profileIndex].id, string.Join("\n", values));
        PlayerPrefs.SetString(SavePrefix + profiles[profileIndex].id + ".memo", memos[profileIndex] ?? "");
        PlayerPrefs.Save();
    }

    private void RecountProgress(int profileIndex)
    {
        int count = 0;
        for (int i = 0; i < 8; i++) if (!string.IsNullOrEmpty(savedAnswers[profileIndex, i])) count++;
        progress[profileIndex] = count;
    }

    private static Color Hex(string value)
    { Color color; return ColorUtility.TryParseHtmlString(value, out color) ? color : Color.white; }

    private static Clue C(string title, string question, string hint, string answer, params string[] choices)
    { return new Clue(title, question, hint, answer, choices); }

    private static Profile[] CreateProfiles()
    {
        return new[]
        {
            new Profile("raccoon_dog_01", "너구리", "포유류  ·  개과", new[]
            {
                C("분류", "이 생물은 어떤 무리에 속하나요?", "털과 몸의 구조를 관찰하세요", "포유류", "포유류", "조류", "파충류"),
                C("털빛", "등과 얼굴에서 어떤 색이 보이나요?", "얼굴 무늬와 등 털을 함께 살펴보세요", "갈색과 검은색", "갈색과 검은색", "회색과 흰색", "초록색과 노란색"),
                C("크기", "몸집은 어느 정도인가요?", "주변 나뭇잎이나 발자국과 비교하세요", "중간", "작음", "중간", "큼"),
                C("활동 시간", "어두워질 때 더 활발한가요?", "발견 시각과 주변 흔적을 확인하세요", "야행성", "주행성", "야행성", "항상 활동"),
                C("사는 곳", "몸을 숨기고 쉬는 곳은 어디인가요?", "낮은 풀과 덤불 주변을 살펴보세요", "덤불", "큰 나무", "덤불", "물속"),
                C("배설 흔적", "배설물은 어떤 방식으로 남기나요?", "같은 장소에 반복된 흔적이 있는지 살펴보세요", "한 곳에 모음", "한 곳에 모음", "넓게 흩어짐", "물속에 남김"),
                C("발자국", "발자국에서 발가락은 몇 개 보이나요?", "흙에 찍힌 발가락 자국을 세어보세요", "4개", "2개", "4개", "5개"),
                C("움직임", "먹이를 찾을 때 어떤 모습인가요?", "냄새를 맡고 걷는 모습을 관찰하세요", "천천히 냄새 맡기", "천천히 냄새 맡기", "빠르게 날기", "나무를 거꾸로 내려오기")
            }),
            new Profile("nuthatch_01", "동고비", "조류  ·  숲의 나무에서 관찰", new[]
            {
                C("분류", "이 생물은 어떤 무리에 속하나요?", "깃털과 부리의 특징을 살펴보세요", "조류", "조류", "포유류", "곤충"),
                C("깃털 색", "깃털에서 어떤 색이 보이나요?", "등, 배, 눈가 줄무늬를 나누어 보세요", "회색·흰색·검은색·주황색", "회색·흰색·검은색·주황색", "빨간색·초록색", "노란색·갈색"),
                C("크기", "몸집은 어느 정도인가요?", "나무껍질 무늬와 몸 크기를 비교하세요", "작음", "작음", "중간", "큼"),
                C("부리", "부리 끝은 어떤 모양인가요?", "나무껍질을 쪼는 부리의 형태를 살펴보세요", "가늘고 뾰족함", "가늘고 뾰족함", "넓고 납작함", "짧고 둥긂"),
                C("사는 곳", "주로 어디에서 먹이를 찾나요?", "큰 줄기와 가지의 갈라지는 곳을 살펴보세요", "큰 나무", "큰 나무", "땅속 굴", "물가"),
                C("나무 타기", "나무줄기를 어떻게 내려오나요?", "머리와 발의 방향을 관찰하세요", "거꾸로 내려옴", "거꾸로 내려옴", "꼬리로 매달림", "땅 위를 뛰어감"),
                C("울음소리", "울음소리는 어떤 느낌인가요?", "짧은 음이 반복되는지 들어보세요", "짧고 맑은 소리", "짧고 맑은 소리", "낮고 긴 울음", "소리 없이 날갯짓"),
                C("먹이 흔적", "먹이를 찾은 흔적은 무엇인가요?", "나무껍질 표면의 작은 흔적을 살펴보세요", "나무를 쪼아 생긴 자국", "나무를 쪼아 생긴 자국", "깊은 발자국", "물결 흔적"),
                C("발자국", "나무 아래 땅에는 어떤 발자국이 남았나요?", "흙이나 낙엽 위의 작은 발가락 자국을 찾아보세요", "작고 가는 발자국", "작고 가는 발자국", "넓고 둥근 발자국", "물갈퀴 자국")
            }),
            new Profile("woodpecker_01", "청딱다구리", "조류  ·  큰 나무 줄기에서 관찰", new[]
            {
                C("분류", "이 생물은 어떤 무리에 속하나요?", "부리와 깃털을 관찰하세요", "조류", "조류", "포유류", "곤충"),
                C("깃털 색", "등과 머리에서 어떤 색이 보이나요?", "초록빛 깃털과 머리의 붉은색을 살펴보세요", "초록색·회색·빨간색", "초록색·회색·빨간색", "주황색·파란색", "노란색·갈색"),
                C("크기", "몸집은 어느 정도인가요?", "나무줄기 너비와 몸 크기를 비교하세요", "중간", "작음", "중간", "큼"),
                C("부리", "나무를 두드리는 부리는 어떤 모양인가요?", "단단한 나무껍질을 쪼는 부리를 살펴보세요", "곧고 단단함", "곧고 단단함", "넓고 납작함", "짧고 둥긂"),
                C("사는 곳", "주로 어디에서 먹이를 찾나요?", "큰 나무의 줄기와 오래된 껍질을 살펴보세요", "큰 나무 줄기", "큰 나무 줄기", "땅속 굴", "물가"),
                C("먹이 찾기", "나무껍질에서 무엇을 하나요?", "나무를 두드리며 먹이를 찾는지 관찰하세요", "나무를 쪼아댐", "나무를 쪼아댐", "땅을 파냄", "물속을 헤엄침"),
                C("울음소리", "주변에서 어떤 소리가 들리나요?", "나무를 두드리는 소리와 울음소리를 들어보세요", "짧고 또렷한 소리", "짧고 또렷한 소리", "낮고 긴 울음", "소리 없이 날갯짓"),
                C("발자국", "나무줄기를 잡는 발은 어떤가요?", "앞뒤로 갈라진 발가락을 살펴보세요", "나무를 잡는 발가락", "나무를 잡는 발가락", "물갈퀴 발", "긴 발톱으로 땅 파기")
            }),
            new Profile("badger_01", "오소리", "포유류  ·  땅속 굴 주변에서 관찰", new[]
            {
                C("분류", "이 생물은 어떤 무리에 속하나요?", "털과 몸의 구조를 관찰하세요", "포유류", "포유류", "조류", "양서류"),
                C("털빛", "얼굴과 몸에서 어떤 색이 두드러지나요?", "밝은 줄무늬와 어두운 줄을 살펴보세요", "회색·검은색·흰색", "회색·검은색·흰색", "주황색·초록색", "파란색·노란색"),
                C("크기", "몸집은 어느 정도인가요?", "발자국과 몸 길이를 주변 사물에 견줘 보세요", "중간", "작음", "중간", "큼"),
                C("활동 시간", "주로 언제 움직이나요?", "굴 주변의 흔적과 발견 시각을 살펴보세요", "야행성", "주행성", "야행성", "한낮에만 활동"),
                C("사는 곳", "쉬거나 새끼를 돌보는 곳은?", "흙에 난 굴 입구를 찾아보세요", "땅속 굴", "큰 나무", "땅속 굴", "물가"),
                C("발톱", "앞발은 어떤 일을 하기에 알맞나요?", "발자국과 흙을 긁은 흔적을 살펴보세요", "긴 발톱으로 팜", "긴 발톱으로 팜", "짧은 발톱으로 나무를 탐", "물갈퀴로 헤엄침"),
                C("발자국", "발자국에서 발가락은 몇 개 보이나요?", "흙에 찍힌 발가락 자국을 세어보세요", "5개", "3개", "4개", "5개"),
                C("굴 파기", "주변 땅에 어떤 흔적을 남기나요?", "굴 입구의 흙더미를 관찰하세요", "땅을 팜", "땅을 팜", "나무껍질을 쪼음", "수면을 헤엄침")
            }),
            new Profile("weasel_01", "족제비", "포유류  ·  족제비과", new[]
            {
                C("분류", "이 생물은 어떤 무리에 속하나요?", "털과 몸의 구조를 관찰하세요", "포유류", "포유류", "조류", "파충류"),
                C("털빛", "몸에서 어떤 색이 보이나요?", "등과 배의 털빛을 비교하세요", "갈색과 흰색", "갈색과 흰색", "회색과 검은색", "초록색과 노란색"),
                C("크기", "몸집은 어느 정도인가요?", "풀잎이나 주변 흔적과 비교하세요", "작음", "작음", "중간", "큼"),
                C("활동 시간", "주로 언제 움직이나요?", "발견 시각과 주변 흔적을 확인하세요", "야행성", "주행성", "야행성", "한낮에만 활동"),
                C("사는 곳", "어떤 곳을 지나 다니나요?", "풀숲과 좁은 은신처를 살펴보세요", "풀숲과 덤불", "큰 나무", "풀숲과 덤불", "물속"),
                C("몸의 형태", "몸은 어떤 모양인가요?", "머리부터 꼬리까지의 모습을 보세요", "길고 가늘며 유연함", "길고 가늘며 유연함", "짧고 둥근 몸", "날개가 있는 몸"),
                C("발자국", "발자국에서 발가락은 몇 개 보이나요?", "흙에 찍힌 발가락 자국을 세어보세요", "5개", "3개", "4개", "5개"),
                C("이동", "좁은 틈을 만났을 때 어떻게 하나요?", "몸을 낮추고 지나가는 모습을 살펴보세요", "좁은 틈을 통과함", "좁은 틈을 통과함", "나무를 쪼아 구멍을 냄", "물 위를 헤엄침")
            })
        };
    }

    private static void FillEllipse(Texture2D t, int cx, int cy, int rx, int ry, Color color, float scale)
    {
        int x0 = Mathf.Max(0, Mathf.RoundToInt((cx - rx) * scale)); int x1 = Mathf.Min(t.width - 1, Mathf.RoundToInt((cx + rx) * scale));
        int y0 = Mathf.Max(0, Mathf.RoundToInt((cy - ry) * scale)); int y1 = Mathf.Min(t.height - 1, Mathf.RoundToInt((cy + ry) * scale));
        float sx = Mathf.Max(1, rx * scale); float sy = Mathf.Max(1, ry * scale);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
        { float dx = (x - cx * scale) / sx; float dy = (y - cy * scale) / sy; if (dx * dx + dy * dy <= 1f) t.SetPixel(x, y, color); }
    }

    private static void FillRect(Texture2D t, int x0, int y0, int x1, int y1, Color color, float scale)
    {
        for (int y = Mathf.Max(0, Mathf.RoundToInt(y0 * scale)); y < Mathf.Min(t.height, Mathf.RoundToInt(y1 * scale)); y++)
            for (int x = Mathf.Max(0, Mathf.RoundToInt(x0 * scale)); x < Mathf.Min(t.width, Mathf.RoundToInt(x1 * scale)); x++) t.SetPixel(x, y, color);
    }

    private static void DrawLine(Texture2D t, int x0, int y0, int x1, int y1, int width, Color color, float scale)
    {
        int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++)
        {
            float f = steps == 0 ? 0f : (float)i / steps;
            int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, f)); int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, f));
            FillEllipse(t, x, y, width / 2, width / 2, color, scale);
        }
    }
}
