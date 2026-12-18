using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Stores field photographs and sound observations and presents them in a paper field book.</summary>
public sealed class FieldEvidenceBook : MonoBehaviour
{
    private enum Section { Pictures, Sounds }

    [Serializable]
    private sealed class Entry
    {
        public string id;
        public string section;
        public string title;
        public string note;
        public string imageFile;
        public string recordedAt;
        public bool showsFootprints;
        public List<string> capturedAnimalIds = new List<string>();
    }

    [Serializable]
    public sealed class AnimalPhotoSummary
    {
        public string id;
        public string title;
        public List<string> animalIds;
    }

    [Serializable]
    public sealed class PhotoReviewRecord
    {
        public string id;
        public string title;
        public string note;
        public string recordedAt;
    }

    [Serializable]
    private sealed class SaveData { public List<Entry> entries = new List<Entry>(); }

    private static FieldEvidenceBook instance;
    private static string SavePath => Path.Combine(Application.persistentDataPath, "field-evidence-book.json");
    private static string ImageFolder => Path.Combine(Application.persistentDataPath, "field-evidence-images");
    private const int PhotoSlotCount = 18;
    private const string GallerySpriteResource = "FieldEvidenceBook/EvidenceBookGalleryTransparent";
    private const string DetailSpriteResource = "FieldEvidenceBook/EvidenceBookDetailTransparent";
    private const string IndexTabSpriteResource = "FieldEvidenceBook/EvidenceBookIndexTab";
    private const string EvidenceFontResource = "FieldEvidenceBook/PilGi";
    private static Font evidenceFont;
    private static bool evidenceFontIsDynamic;
    private readonly List<Entry> entries = new List<Entry>();
    private Section section = Section.Pictures;
    private Entry selected;
    private bool captureInProgress;
    private RectTransform bookPanel;
    private GameObject evidenceOpenButton;
    private RectTransform detailRoot;
    private Image backgroundImage;
    private Sprite galleryBackground;
    private Sprite detailBackground;
    private Sprite indexTabSprite;
    private Sprite actionTabSprite;
    private Sprite openButtonSprite;
    private Texture2D openButtonTexture;
    private RawImage photoView;
    private AspectRatioFitter selectedPhotoAspect;
    private InputField titleField;
    private InputField notesField;
    private Button deletePhotoButton;
    private Texture2D loadedPhoto;
    private int lastClickedPhotoSlot = -1;
    private float lastPhotoClickTime = -1f;
    private readonly List<Texture2D> rowThumbnails = new List<Texture2D>();
    private readonly List<PhotoSlot> photoSlots = new List<PhotoSlot>(PhotoSlotCount);
    private readonly List<Button> sectionTabs = new List<Button>(3);
    private readonly List<RectTransform> sectionTabRects = new List<RectTransform>(3);
    private readonly List<Color> sectionTabColors = new List<Color>(3);
    private readonly List<Section> sectionTabSections = new List<Section>(3);

    private sealed class PhotoSlot
    {
        public Button button;
        public RawImage photo;
        public Text soundIcon;
        public Text soundTitle;
    }

    public static bool IsOpen { get; private set; }
    public static List<AnimalPhotoSummary> GetAnimalPhotoSummaries()
    {
        var photos = new List<AnimalPhotoSummary>();
        if (instance == null) return photos;
        foreach (Entry entry in instance.entries)
        {
            if (entry == null || entry.section != Section.Pictures.ToString() ||
                string.IsNullOrEmpty(entry.imageFile) || entry.capturedAnimalIds == null || entry.capturedAnimalIds.Count == 0)
                continue;
            photos.Add(new AnimalPhotoSummary { id = entry.id, title = entry.title, animalIds = new List<string>(entry.capturedAnimalIds) });
        }
        return photos;
    }

    public static Texture2D LoadAnimalPhotoImage(string evidenceId)
    {
        if (instance == null || string.IsNullOrEmpty(evidenceId)) return null;
        Entry entry = instance.entries.Find(item => item != null && item.id == evidenceId && item.section == Section.Pictures.ToString());
        if (entry == null || string.IsNullOrEmpty(entry.imageFile)) return null;
        return LoadPhoto(Path.Combine(ImageFolder, entry.imageFile));
    }

    public static List<PhotoReviewRecord> GetPhotoReviewRecords()
    {
        var result = new List<PhotoReviewRecord>();
        foreach (Entry entry in GetEntriesForRead())
        {
            if (entry == null || entry.section != Section.Pictures.ToString() || string.IsNullOrWhiteSpace(entry.imageFile)) continue;
            result.Add(new PhotoReviewRecord
            {
                id = entry.id,
                title = entry.title,
                note = entry.note,
                recordedAt = entry.recordedAt
            });
        }
        result.Reverse();
        return result;
    }

    public static Texture2D LoadReviewPhotoImage(string evidenceId)
    {
        if (string.IsNullOrWhiteSpace(evidenceId)) return null;
        Entry entry = GetEntriesForRead().Find(item => item != null && item.id == evidenceId &&
            item.section == Section.Pictures.ToString() && !string.IsNullOrWhiteSpace(item.imageFile));
        return entry == null ? null : LoadPhoto(Path.Combine(ImageFolder, entry.imageFile));
    }

    private static List<Entry> GetEntriesForRead()
    {
        if (instance != null) return instance.entries;
        if (!File.Exists(SavePath)) return new List<Entry>();
        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            return data != null && data.entries != null ? data.entries : new List<Entry>();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not read saved field photos for review: " + exception.Message);
            return new List<Entry>();
        }
    }
    public static bool IsTyping => instance != null &&
        ((instance.notesField != null && instance.notesField.isFocused) ||
         (instance.titleField != null && instance.titleField.isFocused));

    public static void OpenFromGuide()
    {
        if (instance != null) instance.SetOpen(true);
    }

    public static void SetOpenButtonVisible(bool visible)
    {
        if (instance != null && instance.evidenceOpenButton != null)
            instance.evidenceOpenButton.SetActive(visible);
    }

    public static void RemoveOpenButtonsOutsideForest()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Forest") return;
        foreach (Button button in FindObjectsByType<Button>(FindObjectsSortMode.None))
            if (button != null && button.gameObject.name == "Evidence Book Button")
                Destroy(button.gameObject);
    }

    private void Awake()
    {
        instance = this;
        Directory.CreateDirectory(ImageFolder);
        Load();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetEvidenceStorageForNewSession()
    {
        AnimalIdentificationSession.Clear();
        EndingSequenceState.Reset();
        FieldGuideExperienceUI.ResetSavedProgress();
        RevealManager.ResetProgressForNewRun();
    }

    public static void ClearSessionData()
    {
        try
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            if (Directory.Exists(ImageFolder)) Directory.Delete(ImageFolder, true);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not clear saved field photos: " + exception.Message);
        }

        if (instance != null)
        {
            instance.entries.Clear();
            instance.RefreshBook();
        }
    }

    private void Start()
    {
        // Photo storage remains active for the field guide and review UI,
        // but the legacy standalone Evidence Book interface is intentionally removed.
        IsOpen = false;
    }

    private void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            SetOpen(false);
    }

    private void OnDestroy()
    {
        if (bookPanel != null && bookPanel.gameObject.scene != gameObject.scene)
            Destroy(bookPanel.gameObject);
        if (evidenceOpenButton != null && evidenceOpenButton.scene != gameObject.scene)
            Destroy(evidenceOpenButton);
        if (instance == this) { instance = null; IsOpen = false; }
        if (loadedPhoto != null) Destroy(loadedPhoto);
        foreach (Texture2D thumbnail in rowThumbnails) if (thumbnail != null) Destroy(thumbnail);
        if (actionTabSprite != null) Destroy(actionTabSprite);
        if (openButtonSprite != null) Destroy(openButtonSprite);
        if (openButtonTexture != null) Destroy(openButtonTexture);
        if (evidenceFontIsDynamic && evidenceFont != null) Destroy(evidenceFont);
        evidenceFont = null;
        evidenceFontIsDynamic = false;
    }

    public static void CaptureCurrentView()
    {
        if (instance != null && !IsOpen && !instance.captureInProgress)
        {
            instance.captureInProgress = true;
            instance.StartCoroutine(instance.CapturePhoto());
        }
    }

    public static bool SaveCapturedImage(Texture2D image, string speciesId, string memo = null, string title = null)
    {
        if (instance == null || image == null) return false;
        int photoCount = instance.entries.FindAll(item => item.section == Section.Pictures.ToString()).Count;
        // Always keep the finale memory in Exploration Review, even when the
        // regular field-photo grid has reached its normal capacity.
        bool finaleReviewPhoto = string.Equals(title, "탐험 후기 사진", StringComparison.Ordinal);
        if (photoCount >= PhotoSlotCount && !finaleReviewPhoto) return false;

        string id = Guid.NewGuid().ToString("N");
        string fileName = id + ".png";
        try
        {
            Directory.CreateDirectory(ImageFolder);
            File.WriteAllBytes(Path.Combine(ImageFolder, fileName), image.EncodeToPNG());
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not save binocular photograph: " + exception.Message);
            return false;
        }

        var animalIds = new List<string>();
        if (!string.IsNullOrWhiteSpace(speciesId)) animalIds.Add(speciesId);
        instance.entries.Add(new Entry
        {
            id = id,
            section = Section.Pictures.ToString(),
            imageFile = fileName,
            title = string.IsNullOrWhiteSpace(title) ? "쌍안경 촬영 사진" : title,
            note = memo ?? "쌍안경으로 촬영한 현장 관찰 사진입니다.",
            recordedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            capturedAnimalIds = animalIds
        });
        instance.Save();
        if (IsOpen) instance.RefreshBook();
        AnimalPhotoPickerUI.RefreshEmbeddedGallery();
        ExplorerHud.ReportEvidence("쌍안경 사진을 저장했습니다");
        return true;
    }

    public static void RecordSound(string speciesId, string clue)
    {
        if (instance == null) return;
        string title = string.IsNullOrWhiteSpace(speciesId) ? "주변에서 들은 소리" : "주변에서 들은 소리";
        instance.entries.Add(new Entry
        {
            id = Guid.NewGuid().ToString("N"), section = Section.Sounds.ToString(), title = title,
            note = string.IsNullOrWhiteSpace(clue) ? "숲에서 들은 소리를 기록했습니다." : clue,
            recordedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        });
        instance.Save();
        instance.RefreshBook();
    }

    private IEnumerator CapturePhoto()
    {
        int capturedPhotoCount = entries.FindAll(item => item.section == Section.Pictures.ToString()).Count;
        if (capturedPhotoCount >= PhotoSlotCount)
        {
            captureInProgress = false;
            ExplorerHud.ReportEvidence("현장 기록 사진 칸이 가득 찼습니다.");
            yield break;
        }

        yield return new WaitForEndOfFrame();
        Camera view = Camera.main;
        if (view == null) { captureInProgress = false; yield break; }

        RenderTexture target = RenderTexture.GetTemporary(640, 360, 16, RenderTextureFormat.ARGB32);
        RenderTexture previousTarget = view.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        Texture2D image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        List<string> capturedAnimals = new List<string>();
        try
        {
            view.targetTexture = target;
            view.Render();
            capturedAnimals = AnimalPhotoCoverage.FindQualifyingAnimalIds(view);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
        }
        finally
        {
            view.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
        }

        string id = Guid.NewGuid().ToString("N");
        string fileName = id + ".png";
        File.WriteAllBytes(Path.Combine(ImageFolder, fileName), image.EncodeToPNG());
        Destroy(image);

        entries.Add(new Entry
        {
            id = id, section = Section.Pictures.ToString(), imageFile = fileName,
            title = capturedAnimals.Count > 0 ? "동물 촬영 사진" : CenterRayLooksAtFootprints(view) ? "발자국 사진" : "숲에서 촬영한 사진",
            note = string.Empty,
            recordedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), showsFootprints = CenterRayLooksAtFootprints(view),
            capturedAnimalIds = capturedAnimals
        });
        Save();
        captureInProgress = false;
        ExplorerHud.ReportEvidence(capturedAnimals.Count > 0 ? "동물 사진 촬영 · 현장 기록에 저장됨" : "사진 촬영 · 70% 이상 동물이 담기지 않음");
    }

    private static bool CenterRayLooksAtFootprints(Camera view)
    {
        Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, 35f, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            WildlifeEvidence evidence = hit.collider != null ? hit.collider.GetComponentInParent<WildlifeEvidence>() : null;
            if (evidence != null && evidence.EvidenceType == WildlifeEvidenceType.Tracks)
                return true;
        }

        foreach (WildlifeEvidence evidence in FindObjectsByType<WildlifeEvidence>(FindObjectsSortMode.None))
        {
            if (evidence == null || evidence.EvidenceType != WildlifeEvidenceType.Tracks) continue;
            Vector3 screen = view.WorldToViewportPoint(evidence.transform.position);
            if (screen.z > 0f && Mathf.Abs(screen.x - 0.5f) < 0.045f && Mathf.Abs(screen.y - 0.5f) < 0.06f &&
                Vector3.Distance(view.transform.position, evidence.transform.position) < 24f) return true;
        }
        return false;
    }

    private void CreateOpenButton(Transform canvas)
    {
        GameObject buttonObject = new GameObject("Evidence Book Button", typeof(RectTransform), typeof(Image), typeof(Button));
        evidenceOpenButton = buttonObject;
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(canvas, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(28f, -28f);
        rect.sizeDelta = new Vector2(154f, 46f);
        Image image = buttonObject.GetComponent<Image>();
        image.sprite = openButtonSprite;
        image.preserveAspect = false;
        image.color = Hex("#B78349");
        image.raycastTarget = true;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => SetOpen(!IsOpen));
        Font font = GetEvidenceFont(16);
        Text label = MakeText("Evidence Label", rect, "증거 수첩", 16, Hex("#40352A"), Vector2.zero, rect.sizeDelta, TextAnchor.MiddleCenter);
        if (font != null) label.font = font;
        label.fontStyle = FontStyle.Bold;
    }

    private void CreateBook(Transform canvas)
    {
        GameObject rootObject = new GameObject("Field Evidence Book", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
        bookPanel = rootObject.GetComponent<RectTransform>();
        bookPanel.SetParent(canvas, false);
        bookPanel.anchorMin = new Vector2(0.05f, 0.04f);
        bookPanel.anchorMax = new Vector2(0.95f, 0.96f);
        bookPanel.offsetMin = bookPanel.offsetMax = Vector2.zero;
        AspectRatioFitter bookAspect = rootObject.GetComponent<AspectRatioFitter>();
        bookAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        bookAspect.aspectRatio = 1.5f;
        rootObject.GetComponent<Image>().color = Color.clear;
        rootObject.GetComponent<Image>().raycastTarget = false;

        galleryBackground = Resources.Load<Sprite>(GallerySpriteResource);
        detailBackground = Resources.Load<Sprite>(DetailSpriteResource);
        indexTabSprite = Resources.Load<Sprite>(IndexTabSpriteResource);
        if (indexTabSprite != null && indexTabSprite.texture.isReadable)
        {
            actionTabSprite = Sprite.Create(indexTabSprite.texture, new Rect(250f, 800f, 380f, 170f),
                new Vector2(0.5f, 0.5f), indexTabSprite.pixelsPerUnit);
            openButtonTexture = CreateRoundedTexture(indexTabSprite.texture, new Rect(250f, 800f, 380f, 170f), 18f);
            openButtonSprite = Sprite.Create(openButtonTexture, new Rect(0f, 0f, openButtonTexture.width, openButtonTexture.height),
                new Vector2(0.5f, 0.5f), indexTabSprite.pixelsPerUnit);
        }
        if (galleryBackground == null || detailBackground == null || indexTabSprite == null || actionTabSprite == null)
            Debug.LogError("Evidence book sprites are missing. Check Assets/Resources/FieldEvidenceBook and import them as Sprites.");

        GameObject backgroundObject = new GameObject("Evidence Book Artwork", typeof(RectTransform), typeof(Image));
        RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
        backgroundRect.SetParent(bookPanel, false);
        Stretch(backgroundRect);
        backgroundImage = backgroundObject.GetComponent<Image>();
        backgroundImage.preserveAspect = true;
        backgroundImage.raycastTarget = false;
        backgroundImage.sprite = galleryBackground;

        detailRoot = new GameObject("Selected Photo Page", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        detailRoot.SetParent(bookPanel, false);
        Stretch(detailRoot);
        detailRoot.GetComponent<Image>().color = Color.clear;
        detailRoot.GetComponent<Image>().raycastTarget = false;

        CreatePhotoSlots();
        CreateTabs();

        MakeStyledActionButton("Back to Photo Grid", detailRoot, "← 뒤로", 0.055f, 0.06f, 0.107f, 0.095f,
            Hex("#8D9DA0"), ShowGrid);

        GameObject photoFrame = new GameObject("Selected Photo Frame", typeof(RectTransform), typeof(Image));
        RectTransform photoFrameRect = photoFrame.GetComponent<RectTransform>();
        photoFrameRect.SetParent(detailRoot, false);
        SetNormalizedRect(photoFrameRect, 0.075f, 0.345f, 0.452f, 0.663f);
        Image frameImage = photoFrame.GetComponent<Image>();
        frameImage.color = Color.clear;
        frameImage.raycastTarget = false;
        GameObject selectedPhotoObject = new GameObject("Selected Photo", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        RectTransform selectedPhotoRect = selectedPhotoObject.GetComponent<RectTransform>();
        selectedPhotoRect.SetParent(photoFrame.transform, false);
        selectedPhotoRect.anchorMin = Vector2.zero;
        selectedPhotoRect.anchorMax = Vector2.one;
        selectedPhotoRect.offsetMin = new Vector2(2f, 2f);
        selectedPhotoRect.offsetMax = new Vector2(-2f, -2f);
        photoView = selectedPhotoObject.GetComponent<RawImage>();
        selectedPhotoAspect = selectedPhotoObject.GetComponent<AspectRatioFitter>();
        selectedPhotoAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        selectedPhotoAspect.aspectRatio = 16f / 9f;
        photoView.raycastTarget = false;
        AddPhotoFrameOutline(photoFrameRect);

        titleField = MakeNormalizedInput("Editable Evidence Title", detailRoot, 0.55f, 0.15f, 0.91f, 0.22f,
            "제목을 입력하세요", 28, false, TextAnchor.MiddleLeft);
        titleField.onEndEdit.AddListener(SaveCurrentTitle);
        notesField = MakeNormalizedInput("Editable Evidence Notes", detailRoot, 0.535f, 0.285f, 0.92f, 0.865f,
            "관찰한 특징을 기록하세요...", 17, true, TextAnchor.UpperLeft);
        notesField.onEndEdit.AddListener(SaveCurrentNote);
        deletePhotoButton = MakeStyledActionButton("Delete Selected Photo", detailRoot, "사진 삭제",
            0.83f, 0.89f, 0.92f, 0.927f, Hex("#B85B50"), DeleteSelectedPhoto);

        detailRoot.gameObject.SetActive(false);
        bookPanel.gameObject.SetActive(false);
    }

    private void CreatePhotoSlots()
    {
        float[,] bounds =
        {
            { 0.060f, 0.227f, 0.184f, 0.334f }, { 0.201f, 0.227f, 0.325f, 0.334f }, { 0.340f, 0.227f, 0.464f, 0.334f },
            { 0.060f, 0.435f, 0.184f, 0.543f }, { 0.201f, 0.435f, 0.325f, 0.543f }, { 0.340f, 0.435f, 0.464f, 0.543f },
            { 0.060f, 0.647f, 0.184f, 0.754f }, { 0.201f, 0.647f, 0.325f, 0.754f }, { 0.340f, 0.647f, 0.464f, 0.754f },
            { 0.517f, 0.227f, 0.641f, 0.334f }, { 0.658f, 0.227f, 0.782f, 0.334f }, { 0.798f, 0.227f, 0.922f, 0.334f },
            { 0.517f, 0.435f, 0.641f, 0.543f }, { 0.658f, 0.435f, 0.782f, 0.543f }, { 0.798f, 0.435f, 0.922f, 0.543f },
            { 0.517f, 0.647f, 0.641f, 0.754f }, { 0.658f, 0.647f, 0.782f, 0.754f }, { 0.798f, 0.647f, 0.922f, 0.754f }
        };

        for (int i = 0; i < PhotoSlotCount; i++)
        {
            int slotIndex = i;
            GameObject slotObject = new GameObject("Photo Slot " + (i + 1).ToString("00"), typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rect = slotObject.GetComponent<RectTransform>();
            rect.SetParent(bookPanel, false);
            SetNormalizedRect(rect, bounds[i, 0], bounds[i, 1], bounds[i, 2], bounds[i, 3]);
            Image buttonImage = slotObject.GetComponent<Image>();
            buttonImage.color = Color.clear;
            Button button = slotObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;
            button.onClick.AddListener(() => HandlePhotoSlotClick(slotIndex));

            GameObject photoObject = new GameObject("Photo", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            RectTransform photoRect = photoObject.GetComponent<RectTransform>();
            photoRect.SetParent(rect, false);
            photoRect.anchorMin = new Vector2(0.025f, 0.025f);
            photoRect.anchorMax = new Vector2(0.975f, 0.975f);
            photoRect.offsetMin = photoRect.offsetMax = Vector2.zero;
            RawImage photo = photoObject.GetComponent<RawImage>();
            photo.raycastTarget = false;
            AspectRatioFitter fit = photoObject.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;

            Text soundIcon = MakeText("Sound Icon", rect, "♪", 42, Hex("#806647"), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            Stretch(soundIcon.rectTransform);
            Text soundTitle = MakeText("Sound Title", rect, "", 13, Hex("#493A2A"), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            soundTitle.rectTransform.anchorMin = new Vector2(0.03f, 0.02f);
            soundTitle.rectTransform.anchorMax = new Vector2(0.97f, 0.3f);
            soundTitle.rectTransform.offsetMin = soundTitle.rectTransform.offsetMax = Vector2.zero;
            soundTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            photoSlots.Add(new PhotoSlot { button = button, photo = photo, soundIcon = soundIcon, soundTitle = soundTitle });
        }
    }

    private void CreateTabs()
    {
        string[] labels = { "사진", "증거" };
        Section[] sections = { Section.Pictures, Section.Sounds };
        float[] tops = { 0.16f, 0.34f };
        Color[] colors = { Hex("#D0A765"), Hex("#8A9BA5") };
        Font tabFont = GetEvidenceFont(18);

        for (int i = 0; i < labels.Length; i++)
        {
            int tabIndex = i;
            Button tab = MakeIndexTab(labels[i] + " Tab", bookPanel, labels[i], 0.93f, tops[i], 1.00f, tops[i] + 0.14f,
                colors[i], tabFont, () => SelectSection(sections[tabIndex]));
            sectionTabs.Add(tab);
            sectionTabRects.Add(tab.GetComponent<RectTransform>());
            sectionTabColors.Add(colors[i]);
            sectionTabSections.Add(sections[i]);
        }
        UpdateTabStates();
    }

    private void SelectSection(Section value) { section = value; selected = null; UpdateTabStates(); RefreshBook(); }

    private void UpdateTabStates()
    {
        for (int i = 0; i < sectionTabs.Count; i++)
        {
            bool selectedTab = i < sectionTabSections.Count && sectionTabSections[i] == section;
            sectionTabs[i].image.color = selectedTab ? sectionTabColors[i] : sectionTabColors[i] * 0.92f;
            RectTransform rect = sectionTabRects[i];
            rect.offsetMin = new Vector2(selectedTab ? 12f : 0f, rect.offsetMin.y);
            rect.offsetMax = new Vector2(selectedTab ? 12f : 0f, rect.offsetMax.y);
            if (selectedTab) sectionTabs[i].transform.SetAsLastSibling();
        }
    }

    private void RefreshBook()
    {
        if (bookPanel == null) return;
        selected = null;
        lastClickedPhotoSlot = -1;
        lastPhotoClickTime = -1f;
        foreach (Texture2D thumbnail in rowThumbnails) if (thumbnail != null) Destroy(thumbnail);
        rowThumbnails.Clear();
        if (loadedPhoto != null) { Destroy(loadedPhoto); loadedPhoto = null; }
        if (backgroundImage != null) backgroundImage.sprite = galleryBackground;
        List<Entry> visible = entries.FindAll(item => item.section == section.ToString());
        for (int i = 0; i < photoSlots.Count; i++)
        {
            PhotoSlot slot = photoSlots[i];
            Entry entry = i < visible.Count ? visible[i] : null;
            slot.button.interactable = entry != null;
            slot.button.image.color = Color.clear;
            slot.photo.texture = null;
            slot.photo.gameObject.SetActive(entry != null && !string.IsNullOrEmpty(entry.imageFile));
            slot.soundIcon.gameObject.SetActive(entry != null && string.IsNullOrEmpty(entry.imageFile));
            slot.soundTitle.gameObject.SetActive(entry != null && string.IsNullOrEmpty(entry.imageFile));
            if (entry == null) continue;
            if (!string.IsNullOrEmpty(entry.imageFile))
            {
                Texture2D thumbnail = LoadPhoto(Path.Combine(ImageFolder, entry.imageFile));
                if (thumbnail != null)
                {
                    rowThumbnails.Add(thumbnail);
                    slot.photo.texture = thumbnail;
                    slot.photo.GetComponent<AspectRatioFitter>().aspectRatio =
                        (float)thumbnail.width / Mathf.Max(1, thumbnail.height);
                }
            }
            else
            {
                slot.soundIcon.text = "♪";
                slot.soundTitle.text = entry.title ?? "소리 기록";
            }
        }
        ShowGrid();
    }

    private void HandlePhotoSlotClick(int index)
    {
        List<Entry> visible = entries.FindAll(item => item.section == section.ToString());
        if (index < 0 || index >= visible.Count) return;

        Entry item = visible[index];
        // Sound records are not photographs, so retain their one-click detail view.
        if (string.IsNullOrEmpty(item.imageFile))
        {
            lastClickedPhotoSlot = -1;
            lastPhotoClickTime = -1f;
            SelectEntry(item);
            return;
        }

        bool isDoubleClick = lastClickedPhotoSlot == index &&
                             Time.unscaledTime - lastPhotoClickTime <= 0.4f;
        selected = item;
        if (isDoubleClick)
        {
            lastClickedPhotoSlot = -1;
            lastPhotoClickTime = -1f;
            ShowSelected();
            return;
        }

        lastClickedPhotoSlot = index;
        lastPhotoClickTime = Time.unscaledTime;
    }

    private void SelectEntry(Entry item) { selected = item; ShowSelected(); }

    private void ShowGrid()
    {
        if (backgroundImage != null) backgroundImage.sprite = galleryBackground;
        foreach (PhotoSlot slot in photoSlots) slot.button.gameObject.SetActive(true);
        if (detailRoot != null) detailRoot.gameObject.SetActive(false);
    }

    private void ShowSelected()
    {
        if (bookPanel == null || selected == null) return;
        foreach (PhotoSlot slot in photoSlots) slot.button.gameObject.SetActive(false);
        if (backgroundImage != null) backgroundImage.sprite = detailBackground;
        if (detailRoot != null) detailRoot.gameObject.SetActive(true);
        if (loadedPhoto != null) { Destroy(loadedPhoto); loadedPhoto = null; }
        if (titleField != null) titleField.SetTextWithoutNotify(selected.title ?? string.Empty);
        if (notesField != null) notesField.SetTextWithoutNotify(selected.note ?? "");
        if (deletePhotoButton != null) deletePhotoButton.gameObject.SetActive(!string.IsNullOrEmpty(selected.imageFile));
        if (photoView == null && detailRoot != null)
        {
            Transform frame = detailRoot.Find("Selected Photo Frame");
            if (frame != null)
            {
                Transform preview = frame.Find("Selected Photo");
                if (preview == null)
                {
                    GameObject previewObject = new GameObject("Selected Photo", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                    previewObject.transform.SetParent(frame, false);
                    RectTransform previewRect = previewObject.GetComponent<RectTransform>();
                    previewRect.anchorMin = Vector2.zero; previewRect.anchorMax = Vector2.one;
                    previewRect.offsetMin = new Vector2(8f, 8f); previewRect.offsetMax = new Vector2(-8f, -8f);
                    selectedPhotoAspect = previewObject.GetComponent<AspectRatioFitter>();
                    selectedPhotoAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    selectedPhotoAspect.aspectRatio = 16f / 9f;
                    preview = previewObject.transform;
                }
                photoView = preview.GetComponent<RawImage>();
            }
        }
        if (photoView != null) photoView.texture = null;
        if (!string.IsNullOrEmpty(selected.imageFile))
        {
            string path = Path.Combine(ImageFolder, selected.imageFile);
            if (File.Exists(path))
            {
                loadedPhoto = LoadPhoto(path);
                if (loadedPhoto != null && photoView != null)
                {
                    photoView.texture = loadedPhoto;
                    if (selectedPhotoAspect != null)
                        selectedPhotoAspect.aspectRatio = (float)loadedPhoto.width / Mathf.Max(1, loadedPhoto.height);
                }
            }
        }
    }

    private static Texture2D LoadPhoto(string path)
    {
        try
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (texture.LoadImage(File.ReadAllBytes(path))) return texture;
            UnityEngine.Object.Destroy(texture);
        }
        catch (Exception exception) { Debug.LogWarning("Could not load field photo: " + exception.Message); }
        return null;
    }

    private void SaveCurrentNote(string value)
    {
        if (selected == null) return;
        selected.note = value;
        Save();
    }

    private void SaveCurrentTitle(string value)
    {
        if (selected == null) return;
        selected.title = value;
        Save();
    }

    private void DeleteSelectedPhoto()
    {
        if (selected == null || string.IsNullOrEmpty(selected.imageFile)) return;
        string path = Path.Combine(ImageFolder, selected.imageFile);
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception exception) { Debug.LogWarning("Could not delete field photo: " + exception.Message); }
        entries.Remove(selected);
        selected = null;
        Save();
        RefreshBook();
    }

    private void SetOpen(bool value)
    {
        if (bookPanel == null) value = false;
        IsOpen = value;
        if (bookPanel != null)
        {
            bookPanel.gameObject.SetActive(value);
            if (value) bookPanel.SetAsLastSibling();
        }
        if (value) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; RefreshBook(); }
        else if (!ExplorerHud.IsExpanded && !FieldGuideExperienceUI.IsOpen && !FieldObservationUI.IsOpen && !ObservationUI.IsOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(SavePath)) return;
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            if (data != null && data.entries != null) entries.AddRange(data.entries);
        }
        catch (Exception ex) { Debug.LogWarning("Could not load field evidence book: " + ex.Message); }
    }

    private void Save()
    {
        try { File.WriteAllText(SavePath, JsonUtility.ToJson(new SaveData { entries = entries }, true)); }
        catch (Exception ex) { Debug.LogError("Could not save field evidence book: " + ex.Message); }
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void SetNormalizedRect(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = new Vector2(left, 1f - bottom);
        rect.anchorMax = new Vector2(right, 1f - top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Texture2D CreateRoundedTexture(Texture2D source, Rect sourceRect, float radius)
    {
        int width = Mathf.RoundToInt(sourceRect.width);
        int height = Mathf.RoundToInt(sourceRect.height);
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Evidence Book Open Button Texture";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = source.GetPixels(Mathf.RoundToInt(sourceRect.x), Mathf.RoundToInt(sourceRect.y), width, height);
        float r = Mathf.Min(radius, Mathf.Min(width, height) * 0.5f);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float dx = Mathf.Max(r - x - 0.5f, 0f, x + 0.5f - (width - r));
            float dy = Mathf.Max(r - y - 0.5f, 0f, y + 0.5f - (height - r));
            if (dx * dx + dy * dy > r * r) pixels[y * width + x].a = 0f;
        }
        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private Button MakeIndexTab(string name, Transform parent, string label, float left, float top,
        float right, float bottom, Color color, Font font, UnityEngine.Events.UnityAction action)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        SetNormalizedRect(rect, left, top, right, bottom);
        Image image = go.GetComponent<Image>();
        image.sprite = indexTabSprite;
        image.preserveAspect = false;
        image.color = color;
        image.raycastTarget = true;
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(action);
        Text text = MakeText("Tab Label", rect, label, 18, Hex("#40352A"), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        if (font != null) text.font = font;
        RectTransform labelRect = text.rectTransform;
        Stretch(labelRect);
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.anchoredPosition = Vector2.zero;
        text.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return button;
    }

    private Button MakeStyledActionButton(string name, Transform parent, string label, float left, float top,
        float right, float bottom, Color color, UnityEngine.Events.UnityAction action)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        SetNormalizedRect(rect, left, top, right, bottom);
        Image image = go.GetComponent<Image>();
        image.sprite = openButtonSprite;
        image.preserveAspect = false;
        image.color = color;
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(action);
        Font font = GetEvidenceFont(17);
        Text text = MakeText("Action Label", rect, label, 17, Hex("#40352A"), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        if (font != null) text.font = font;
        Stretch(text.rectTransform);
        return button;
    }

    private static void AddPhotoFrameOutline(RectTransform parent)
    {
        Color outline = Hex("#745233");
        CreatePhotoFrameEdge(parent, "Photo Frame Top", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, 2.2f), outline);
        CreatePhotoFrameEdge(parent, "Photo Frame Bottom", Vector2.zero, new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 2.2f), outline);
        CreatePhotoFrameEdge(parent, "Photo Frame Left", Vector2.zero, new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), new Vector2(2.2f, 0f), outline);
        CreatePhotoFrameEdge(parent, "Photo Frame Right", new Vector2(1f, 0f), Vector2.one,
            new Vector2(1f, 0.5f), new Vector2(2.2f, 0f), outline);
    }

    private static void CreatePhotoFrameEdge(RectTransform owner, string name, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 pivot, Vector2 size, Color color)
    {
        GameObject edge = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = edge.GetComponent<RectTransform>();
        rect.SetParent(owner, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        Image image = edge.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static InputField MakeNormalizedInput(string name, Transform parent, float left, float top,
        float right, float bottom, string placeholderText, int fontSize, bool multiline, TextAnchor alignment)
    {
        Font evidenceFont = GetEvidenceFont(fontSize);
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        SetNormalizedRect(rect, left, top, right, bottom);
        Image image = go.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.01f);
        InputField input = go.GetComponent<InputField>();
        input.targetGraphic = image;
        input.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
        input.shouldHideMobileInput = false;

        Text text = MakeText("Editable Text", rect, "", fontSize, Hex("#493A2A"), Vector2.zero, Vector2.zero, alignment);
        if (evidenceFont != null) text.font = evidenceFont;
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(14f, 8f);
        text.rectTransform.offsetMax = new Vector2(-14f, -8f);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        input.textComponent = text;

        Text placeholder = MakeText("Placeholder", rect, placeholderText, fontSize, Hex("#9C907B"), Vector2.zero, Vector2.zero, alignment);
        if (evidenceFont != null) placeholder.font = evidenceFont;
        Stretch(placeholder.rectTransform);
        placeholder.rectTransform.offsetMin = new Vector2(14f, 8f);
        placeholder.rectTransform.offsetMax = new Vector2(-14f, -8f);
        placeholder.horizontalOverflow = HorizontalWrapMode.Wrap;
        placeholder.verticalOverflow = VerticalWrapMode.Overflow;
        placeholder.fontStyle = FontStyle.Italic;
        input.placeholder = placeholder;
        return input;
    }

    private static Text MakeText(string name, Transform parent, string value, int size, Color color, Vector2 position, Vector2 dimensions, TextAnchor anchor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f); rect.pivot = new Vector2(0f, 1f); rect.anchoredPosition = position; rect.sizeDelta = dimensions;
        Text text = go.GetComponent<Text>(); text.font = GetEvidenceFont(size); text.text = value; text.fontSize = size; text.color = color; text.alignment = anchor; text.raycastTarget = false; text.supportRichText = false; return text;
    }

    private static Font GetEvidenceFont(int fontSize)
    {
        if (evidenceFont != null) return evidenceFont;
        evidenceFont = Resources.Load<Font>(EvidenceFontResource);
        if (evidenceFont != null) return evidenceFont;
        if (evidenceFont == null)
        {
            evidenceFont = Font.CreateDynamicFontFromOSFont("PilGi", fontSize);
            evidenceFontIsDynamic = evidenceFont != null;
        }
        return evidenceFont != null ? evidenceFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static Color Hex(string value)
    {
        Color color; if (ColorUtility.TryParseHtmlString(value, out color)) return color; return Color.white;
    }
}
