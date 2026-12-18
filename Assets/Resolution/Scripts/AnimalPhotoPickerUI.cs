using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Lets a player choose any captured animal photo before submitting a species guess.</summary>
public sealed class AnimalPhotoPickerUI : MonoBehaviour
{
    private const float CodexFontScale = 1.2f;
    private static AnimalPhotoPickerUI embedded;
    private string guessedSpeciesId;
    private string displayName;
    private string selectedPhotoId;
    private List<FieldEvidenceBook.AnimalPhotoSummary> photos;
    private Button submitButton;
    private CanvasGroup blackoutGroup;
    private GameObject enlargedPhotoOverlay;
    private Texture2D enlargedPhotoTexture;
    private int lastClickedPhoto = -1;
    private float lastPhotoClickTime = -1f;
    private readonly List<Texture2D> thumbnails = new List<Texture2D>();
    private RectTransform embeddedGalleryRoot;
    private RectTransform embeddedPhotoFrame;
    private RectTransform embeddedPhotoViewport;
    private RectTransform embeddedContent;
    private RectTransform embeddedDivider;
    private Text embeddedStatus;
    private Text embeddedEmptyMessage;
    private Text embeddedMemoText;
    private readonly List<Outline> embeddedSelections = new List<Outline>();
    private readonly List<RectTransform> embeddedTileRects = new List<RectTransform>();
    private readonly List<PhotoGroup> embeddedGroups = new List<PhotoGroup>();
    private RawImage embeddedPreview;
    private Texture2D embeddedPreviewTexture;
    private Button embeddedPreviousButton;
    private Button embeddedNextButton;
    private Button embeddedIllustrationButton;
    private Texture2D pixelatedIllustrationTexture;
    private bool showingSpeciesIllustration;
    private Text embeddedPageLabel;
    private int selectedGroupIndex = -1;
    private int selectedGroupPhotoIndex;
    private Coroutine identificationRevealRoutine;
    private Camera identificationPreviewCamera;
    private GameObject identificationPreviewRoot;
    private RenderTexture identificationRenderTexture;
    private readonly List<Mesh> identificationPreviewMeshes = new List<Mesh>();

    private sealed class PhotoGroup
    {
        public string animalId;
        public string title;
        public int lastSeenOrder;
        public readonly List<FieldEvidenceBook.AnimalPhotoSummary> photos = new List<FieldEvidenceBook.AnimalPhotoSummary>();
    }


    public static string SelectedPhotoId => embedded != null ? embedded.selectedPhotoId : null;

    public static string UnknownLabelFor(string speciesId)
    {
        string identifiedName = PlayerPrefs.GetString("Resolution.IdentifiedSpecies." + speciesId, string.Empty);
        if (!string.IsNullOrWhiteSpace(identifiedName)) return identifiedName;
        if (embedded != null)
        {
            PhotoGroup group = embedded.embeddedGroups.Find(item =>
                string.Equals(item.animalId, speciesId, System.StringComparison.OrdinalIgnoreCase));
            if (group != null) return "미확인 생물 [" + (embedded.embeddedGroups.IndexOf(group) + 1) + "]";
        }
        List<FieldEvidenceBook.AnimalPhotoSummary> summaries = FieldEvidenceBook.GetAnimalPhotoSummaries();
        var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (FieldEvidenceBook.AnimalPhotoSummary summary in summaries)
        {
            if (summary == null || summary.animalIds == null) continue;
            foreach (string animalId in summary.animalIds)
            {
                if (string.IsNullOrWhiteSpace(animalId) || !seen.Add(animalId)) continue;
                if (string.Equals(animalId, speciesId, System.StringComparison.OrdinalIgnoreCase))
                    return "미확인 생물 [" + seen.Count + "]";
            }
        }
        return "미확인 생물";
    }

    public static void MarkSpeciesIdentified(string speciesId, string speciesName)
    {
        if (string.IsNullOrWhiteSpace(speciesId) || string.IsNullOrWhiteSpace(speciesName)) return;
        PlayerPrefs.SetString("Resolution.IdentifiedSpecies." + speciesId, speciesName);
        PlayerPrefs.Save();
        RefreshEmbeddedGallery();
    }

    public static void PlayIdentificationReveal(string speciesId, string speciesName)
    {
        if (embedded == null || string.IsNullOrWhiteSpace(speciesId)) return;
        if (embedded.identificationRevealRoutine != null) embedded.StopCoroutine(embedded.identificationRevealRoutine);
        embedded.identificationRevealRoutine = embedded.StartCoroutine(embedded.ShowModelReveal(speciesId, speciesName));
    }

    public static void AttachEmbedded(RectTransform panel)
    {
        if (panel == null) return;
        AnimalPhotoPickerUI gallery = panel.GetComponent<AnimalPhotoPickerUI>();
        if (gallery == null) gallery = panel.gameObject.AddComponent<AnimalPhotoPickerUI>();
        if (embedded == gallery && gallery.embeddedGalleryRoot != null) return;
        embedded = gallery;
        gallery.BuildEmbedded(panel);
    }

    public static bool SubmitSelectedPhoto(string speciesId, string name)
    {
        if (embedded == null || string.IsNullOrEmpty(embedded.selectedPhotoId)) return false;
        embedded.BeginSubmission(speciesId, name, embedded.selectedPhotoId, embedded.SelectedGroupAnimalIds());
        return true;
    }

    public static void Open(string speciesId, string name)
    {
        var host = new GameObject("Animal Photo Picker");
        var picker = host.AddComponent<AnimalPhotoPickerUI>();
        picker.guessedSpeciesId = speciesId;
        picker.displayName = name;
        picker.Build();
    }

    private void OnDestroy()
    {
        if (embedded == this) embedded = null;
        foreach (Texture2D thumbnail in thumbnails) if (thumbnail != null) Destroy(thumbnail);
        if (enlargedPhotoTexture != null) Destroy(enlargedPhotoTexture);
        if (embeddedPreviewTexture != null) Destroy(embeddedPreviewTexture);
        if (pixelatedIllustrationTexture != null) Destroy(pixelatedIllustrationTexture);
        CleanupIdentificationPreview();
    }

    private void BuildEmbedded(RectTransform panel)
    {
        photos = FieldEvidenceBook.GetAnimalPhotoSummaries();
        BuildEmbeddedPhotoGroups();
        GameObject galleryObject = new GameObject("Animal Photo Gallery", typeof(RectTransform));
        embeddedGalleryRoot = galleryObject.GetComponent<RectTransform>();
        embeddedGalleryRoot.SetParent(panel, false);
        embeddedGalleryRoot.anchorMin = embeddedGalleryRoot.anchorMax = new Vector2(0f, 1f);
        embeddedGalleryRoot.pivot = new Vector2(0f, 1f);

        GameObject frameObject = new GameObject("Animal Photo Gallery Frame", typeof(RectTransform), typeof(Image));
        embeddedPhotoFrame = frameObject.GetComponent<RectTransform>();
        embeddedPhotoFrame.SetParent(embeddedGalleryRoot, false);
        embeddedPhotoFrame.anchorMin = Vector2.zero; embeddedPhotoFrame.anchorMax = Vector2.one;
        embeddedPhotoFrame.offsetMin = new Vector2(0f, 12f); embeddedPhotoFrame.offsetMax = new Vector2(0f, -88f);
        Image galleryBackground = frameObject.GetComponent<Image>();
        galleryBackground.color = new Color(.035f, .055f, .075f, .54f);
        galleryBackground.raycastTarget = false;

        Text heading = MakeText("Animal Photo Gallery Heading", embeddedGalleryRoot,
            "촬영 사진 · 미확인 생물", 19, new Color(.94f, .96f, .92f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -42f), new Vector2(0f, 32f), TextAnchor.MiddleCenter);
        heading.fontStyle = FontStyle.Bold;
        embeddedStatus = MakeText("Animal Photo Selection Status", embeddedGalleryRoot,
            "생물 묶음을 선택해 사진을 살펴보세요", 13, new Color(.78f, .84f, .84f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f), new Vector2(0f, 24f), TextAnchor.MiddleCenter);

        GameObject groupViewportObject = new GameObject("Unknown Animal Groups Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        embeddedPhotoViewport = groupViewportObject.GetComponent<RectTransform>();
        embeddedPhotoViewport.SetParent(embeddedPhotoFrame, false);
        embeddedPhotoViewport.anchorMin = new Vector2(0f, 0f); embeddedPhotoViewport.anchorMax = new Vector2(.28f, 1f);
        embeddedPhotoViewport.offsetMin = new Vector2(10f, 12f); embeddedPhotoViewport.offsetMax = new Vector2(-8f, -12f);
        Image groupViewportImage = groupViewportObject.GetComponent<Image>(); groupViewportImage.color = new Color(1f, 1f, 1f, .015f);
        embeddedContent = new GameObject("Unknown Animal Groups", typeof(RectTransform)).GetComponent<RectTransform>();
        embeddedContent.SetParent(embeddedPhotoViewport, false);
        embeddedContent.anchorMin = new Vector2(0f, 1f); embeddedContent.anchorMax = new Vector2(1f, 1f);
        embeddedContent.pivot = new Vector2(.5f, 1f); embeddedContent.anchoredPosition = Vector2.zero;
        ScrollRect groupScroll = groupViewportObject.GetComponent<ScrollRect>();
        groupScroll.content = embeddedContent; groupScroll.viewport = embeddedPhotoViewport;
        groupScroll.horizontal = false; groupScroll.vertical = true; groupScroll.movementType = ScrollRect.MovementType.Clamped;

        GameObject previewFrameObject = new GameObject("Centered Animal Photo Preview Frame", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        RectTransform previewFrame = previewFrameObject.GetComponent<RectTransform>(); previewFrame.SetParent(embeddedPhotoFrame, false);
        previewFrame.anchorMin = new Vector2(.30f, .28f); previewFrame.anchorMax = new Vector2(.99f, .98f);
        previewFrame.offsetMin = Vector2.zero; previewFrame.offsetMax = Vector2.zero;
        previewFrameObject.GetComponent<Image>().color = new Color(.015f, .025f, .035f, .68f);
        embeddedPreview = new GameObject("Centered Captured Animal Photo", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter))
            .GetComponent<RawImage>();
        embeddedPreview.rectTransform.SetParent(previewFrame, false);
        embeddedPreview.rectTransform.anchorMin = Vector2.zero; embeddedPreview.rectTransform.anchorMax = Vector2.one;
        embeddedPreview.rectTransform.offsetMin = new Vector2(12f, 12f); embeddedPreview.rectTransform.offsetMax = new Vector2(-12f, -12f);
        embeddedPreview.raycastTarget = false;
        AspectRatioFitter previewAspect = embeddedPreview.GetComponent<AspectRatioFitter>();
        // Fill the photo viewport and crop evenly around its center. Captures are
        // already aimed at the animal, so the centered crop keeps the subject prominent.
        previewAspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; previewAspect.aspectRatio = 1.6f;

        GameObject memoPanelObject = new GameObject("Selected Animal Field Memo Paper", typeof(RectTransform), typeof(Image));
        RectTransform memoPanel = memoPanelObject.GetComponent<RectTransform>();
        memoPanel.SetParent(embeddedPhotoFrame, false);
        memoPanel.anchorMin = new Vector2(.30f, .025f); memoPanel.anchorMax = new Vector2(.99f, .215f);
        memoPanel.offsetMin = memoPanel.offsetMax = Vector2.zero;
        Image memoBackground = memoPanelObject.GetComponent<Image>();
        memoBackground.sprite = FieldGuidePresentation.RoundedPanelSprite;
        memoBackground.type = Image.Type.Sliced;
        memoBackground.color = new Color(.87f, .82f, .69f, .94f);
        Text memoHeading = MakeText("Selected Animal Field Memo Heading", memoPanel, "관찰 메모", 13,
            new Color(.31f, .25f, .17f), new Vector2(.035f, .76f), new Vector2(.96f, .98f),
            Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
        memoHeading.fontStyle = FontStyle.Bold;
        embeddedMemoText = MakeText("Selected Animal Field Memo", memoPanel, "아직 저장된 메모가 없습니다.", 13,
            new Color(.29f, .25f, .19f), new Vector2(.035f, .05f), new Vector2(.96f, .76f),
            Vector2.zero, Vector2.zero, TextAnchor.UpperLeft);
        embeddedMemoText.horizontalOverflow = HorizontalWrapMode.Wrap;
        embeddedMemoText.verticalOverflow = VerticalWrapMode.Truncate;
        Font handwriting = Resources.Load<Font>("FieldEvidenceBook/PilGi");
        if (handwriting != null) embeddedMemoText.font = handwriting;

        embeddedEmptyMessage = MakeText("No Captured Animal Photos", previewFrame,
            "동물이 담긴 사진이 없습니다.", 16, new Color(.76f, .82f, .82f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        embeddedEmptyMessage.rectTransform.offsetMin = embeddedEmptyMessage.rectTransform.offsetMax = Vector2.zero;
        embeddedEmptyMessage.gameObject.SetActive(embeddedGroups.Count == 0);

        embeddedPreviousButton = MakeEmbeddedButton("Previous Animal Photo", embeddedPhotoFrame, "‹", new Vector2(.57f, .25f), new Vector2(52f, 32f));
        embeddedNextButton = MakeEmbeddedButton("Next Animal Photo", embeddedPhotoFrame, "›", new Vector2(.74f, .25f), new Vector2(52f, 32f));
        embeddedPageLabel = MakeText("Animal Photo Page", embeddedPhotoFrame, "", 13, Color.white,
            new Vector2(.59f, .25f), new Vector2(.72f, .25f), Vector2.zero, new Vector2(90f, 28f), TextAnchor.MiddleCenter);
        embeddedIllustrationButton = MakeEmbeddedButton("Species Illustration Zoom", embeddedPhotoFrame, "확대",
            new Vector2(.90f, .25f), new Vector2(88f, 32f));
        embeddedIllustrationButton.transition = Selectable.Transition.None;
        embeddedIllustrationButton.GetComponent<Image>().color = new Color(.72f, .14f, .17f, .98f);
        embeddedIllustrationButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -3f);
        embeddedIllustrationButton.onClick.AddListener(ToggleSpeciesIllustration);
        embeddedPreviousButton.onClick.AddListener(() => MoveEmbeddedPhoto(-1));
        embeddedNextButton.onClick.AddListener(() => MoveEmbeddedPhoto(1));
        embeddedPreviousButton.gameObject.SetActive(false); embeddedNextButton.gameObject.SetActive(false); embeddedPageLabel.gameObject.SetActive(false);
        embeddedIllustrationButton.gameObject.SetActive(false);

        GameObject dividerObject = new GameObject("Photo And Catalogue Divider", typeof(RectTransform), typeof(Image));
        embeddedDivider = dividerObject.GetComponent<RectTransform>(); embeddedDivider.SetParent(panel, false);
        Image divider = dividerObject.GetComponent<Image>(); divider.color = new Color(.72f, .78f, .69f, .55f); divider.raycastTarget = false;
        dividerObject.transform.SetAsFirstSibling();
        PopulateEmbeddedPhotos();
    }

    public static void LayoutEmbedded(Vector2 position, Vector2 size, float dividerX)
    {
        if (embedded == null || embedded.embeddedGalleryRoot == null) return;
        embedded.embeddedGalleryRoot.anchoredPosition = position;
        embedded.embeddedGalleryRoot.sizeDelta = size;
        RectTransform headingRect = embedded.embeddedGalleryRoot.Find("Animal Photo Gallery Heading") as RectTransform;
        if (headingRect != null) headingRect.anchoredPosition = new Vector2(0f, -42f);
        if (embedded.embeddedStatus != null) embedded.embeddedStatus.rectTransform.anchoredPosition = new Vector2(0f, -72f);
        if (embedded.embeddedDivider != null)
        {
            embedded.embeddedDivider.anchorMin = embedded.embeddedDivider.anchorMax = new Vector2(0f, 1f);
            embedded.embeddedDivider.pivot = new Vector2(.5f, 1f);
            embedded.embeddedDivider.anchoredPosition = new Vector2(dividerX, -58f);
            embedded.embeddedDivider.sizeDelta = new Vector2(2f, Mathf.Max(100f, size.y - 60f));
        }
    }

    public static void RefreshEmbeddedGallery()
    {
        AnimalPhotoPickerUI gallery = embedded;
        if (gallery == null || gallery.embeddedContent == null) return;
        gallery.CloseEnlargedPhoto();
        gallery.photos = FieldEvidenceBook.GetAnimalPhotoSummaries();
        gallery.BuildEmbeddedPhotoGroups();
        foreach (Transform child in gallery.embeddedContent) Destroy(child.gameObject);
        foreach (Texture2D thumbnail in gallery.thumbnails) if (thumbnail != null) Destroy(thumbnail);
        gallery.thumbnails.Clear();
        if (gallery.embeddedPreviewTexture != null) Destroy(gallery.embeddedPreviewTexture);
        gallery.embeddedPreviewTexture = null;
        gallery.embeddedPreview.texture = null;
        gallery.selectedPhotoId = null; gallery.selectedGroupIndex = -1; gallery.selectedGroupPhotoIndex = 0;
        gallery.lastClickedPhoto = -1; gallery.lastPhotoClickTime = -1f;
        if (gallery.embeddedStatus != null) gallery.embeddedStatus.text = "생물 묶음을 선택해 사진을 살펴보세요";
        if (gallery.embeddedEmptyMessage != null) gallery.embeddedEmptyMessage.gameObject.SetActive(gallery.embeddedGroups.Count == 0);
        gallery.PopulateEmbeddedPhotos();
    }

    public static void RefreshEmbeddedMemoFor(string speciesId)
    {
        if (embedded == null || embedded.selectedGroupIndex < 0 || embedded.selectedGroupIndex >= embedded.embeddedGroups.Count)
            return;
        if (string.Equals(embedded.embeddedGroups[embedded.selectedGroupIndex].animalId, speciesId, System.StringComparison.OrdinalIgnoreCase))
            embedded.RefreshMemoText(speciesId);
    }

    private void BuildEmbeddedPhotoGroups()
    {
        embeddedGroups.Clear();
        var byAnimal = new Dictionary<string, PhotoGroup>();
        for (int photoOrder = 0; photoOrder < photos.Count; photoOrder++)
        {
            FieldEvidenceBook.AnimalPhotoSummary photo = photos[photoOrder];
            if (photo == null || string.IsNullOrEmpty(photo.id) || photo.animalIds == null) continue;
            foreach (string animalId in photo.animalIds)
            {
                if (string.IsNullOrWhiteSpace(animalId)) continue;
                if (!byAnimal.TryGetValue(animalId, out PhotoGroup group))
                {
                    string identifiedName = PlayerPrefs.GetString("Resolution.IdentifiedSpecies." + animalId, string.Empty);
                    group = new PhotoGroup
                    {
                        animalId = animalId,
                        title = string.IsNullOrWhiteSpace(identifiedName) ? "미확인 생물 [" + (embeddedGroups.Count + 1) + "]" : identifiedName,
                        lastSeenOrder = photoOrder
                    };
                    byAnimal.Add(animalId, group); embeddedGroups.Add(group);
                }
                if (!group.photos.Exists(item => item.id == photo.id)) group.photos.Add(photo);
                group.lastSeenOrder = photoOrder;
            }
        }
    }

    private void PopulateEmbeddedPhotos()
    {
        if (embeddedContent == null) return;
        const float rowHeight = 54f;
        const float gap = 7f;
        for (int i = 0; i < embeddedGroups.Count; i++)
        {
            int captured = i; PhotoGroup group = embeddedGroups[i];
            Button button = MakeEmbeddedButton("Unknown Animal Group " + (i + 1), embeddedContent,
                group.title, new Vector2(.5f, 1f), new Vector2(0f, rowHeight));
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(.04f, 1f); rect.anchorMax = new Vector2(.96f, 1f); rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -gap - i * (rowHeight + gap)); rect.sizeDelta = new Vector2(0f, rowHeight);
            Text label = button.GetComponentInChildren<Text>(); label.fontSize = Mathf.RoundToInt(15 * CodexFontScale); label.fontStyle = FontStyle.Bold;
            button.onClick.AddListener(() => SelectEmbeddedGroup(captured));
        }
        embeddedContent.sizeDelta = new Vector2(0f, embeddedGroups.Count * (rowHeight + gap) + gap);
        if (embeddedEmptyMessage != null) embeddedEmptyMessage.gameObject.SetActive(embeddedGroups.Count == 0);
        embeddedPreview.gameObject.SetActive(embeddedGroups.Count > 0);
        if (embeddedGroups.Count > 0)
        {
            // Show the newest saved observation as soon as the guide opens.
            int newestGroupIndex = 0;
            for (int i = 1; i < embeddedGroups.Count; i++)
                if (embeddedGroups[i].lastSeenOrder > embeddedGroups[newestGroupIndex].lastSeenOrder)
                    newestGroupIndex = i;
            SelectEmbeddedGroup(newestGroupIndex);
            PhotoGroup newestGroup = embeddedGroups[newestGroupIndex];
            selectedGroupPhotoIndex = Mathf.Max(0, newestGroup.photos.Count - 1);
            ShowEmbeddedGroupPhoto();
        }
    }

    private void SelectEmbeddedGroup(int index)
    {
        if (index < 0 || index >= embeddedGroups.Count) return;
        selectedGroupIndex = index; selectedGroupPhotoIndex = 0;
        ShowEmbeddedGroupPhoto();
        for (int i = 0; i < embeddedContent.childCount; i++)
        {
            Image background = embeddedContent.GetChild(i).GetComponent<Image>();
            if (background != null) background.color = i == index ? new Color(.11f, .24f, .23f, .98f) : new Color(.07f, .09f, .1f, .9f);
        }
    }

    private void MoveEmbeddedPhoto(int direction)
    {
        if (selectedGroupIndex < 0 || selectedGroupIndex >= embeddedGroups.Count) return;
        PhotoGroup group = embeddedGroups[selectedGroupIndex];
        if (group.photos.Count < 2) return;
        selectedGroupPhotoIndex = (selectedGroupPhotoIndex + direction + group.photos.Count) % group.photos.Count;
        ShowEmbeddedGroupPhoto();
    }

    private void ShowEmbeddedGroupPhoto()
    {
        if (selectedGroupIndex < 0 || selectedGroupIndex >= embeddedGroups.Count) return;
        PhotoGroup group = embeddedGroups[selectedGroupIndex];
        if (group.photos.Count == 0) return;
        selectedGroupPhotoIndex = Mathf.Clamp(selectedGroupPhotoIndex, 0, group.photos.Count - 1);
        FieldEvidenceBook.AnimalPhotoSummary photo = group.photos[selectedGroupPhotoIndex];
        RefreshMemoText(group.animalId);
        showingSpeciesIllustration = false;
        if (pixelatedIllustrationTexture != null) { Destroy(pixelatedIllustrationTexture); pixelatedIllustrationTexture = null; }
        if (embeddedPreviewTexture != null) Destroy(embeddedPreviewTexture);
        embeddedPreviewTexture = FieldEvidenceBook.LoadAnimalPhotoImage(photo.id);
        embeddedPreview.texture = embeddedPreviewTexture;
        embeddedPreview.uvRect = new Rect(0f, 0f, 1f, 1f);
        if (embeddedPreviewTexture != null)
        {
            embeddedPreview.GetComponent<AspectRatioFitter>().aspectRatio = (float)embeddedPreviewTexture.width / Mathf.Max(1, embeddedPreviewTexture.height);
        }
        selectedPhotoId = photo.id;
        if (embeddedStatus != null)
            embeddedStatus.text = group.title + " · 사진 " + (selectedGroupPhotoIndex + 1) + "/" + group.photos.Count;
        bool multiple = group.photos.Count > 1;
        embeddedPreviousButton.gameObject.SetActive(multiple); embeddedNextButton.gameObject.SetActive(multiple);
        embeddedPageLabel.gameObject.SetActive(multiple);
        if (embeddedPageLabel != null) embeddedPageLabel.text = (selectedGroupPhotoIndex + 1) + " / " + group.photos.Count;
        string resource = IllustrationResourceFor(group.animalId);
        embeddedIllustrationButton.gameObject.SetActive(!string.IsNullOrEmpty(resource));
        Text illustrationLabel = embeddedIllustrationButton.GetComponentInChildren<Text>();
        if (illustrationLabel != null) illustrationLabel.text = "확대";
    }

    private void ToggleSpeciesIllustration()
    {
        if (selectedGroupIndex < 0 || selectedGroupIndex >= embeddedGroups.Count || embeddedPreview == null) return;
        PhotoGroup group = embeddedGroups[selectedGroupIndex];
        string resource = IllustrationResourceFor(group.animalId);
        if (string.IsNullOrEmpty(resource)) return;

        if (!showingSpeciesIllustration)
        {
            Texture2D source = Resources.Load<Texture2D>(resource);
            if (source == null) return;
            if (pixelatedIllustrationTexture != null) Destroy(pixelatedIllustrationTexture);
            pixelatedIllustrationTexture = CreatePixelatedCopy(source);
            if (pixelatedIllustrationTexture == null) return;
            showingSpeciesIllustration = true;
            embeddedPreview.texture = pixelatedIllustrationTexture;
            // Crop around the bird in the supplied species reference image while preserving its aspect.
            Rect birdCrop = new Rect(.45f, .14f, .50f, .72f);
            embeddedPreview.uvRect = birdCrop;
            AspectRatioFitter fitter = embeddedPreview.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = (float)pixelatedIllustrationTexture.width / pixelatedIllustrationTexture.height * birdCrop.width / birdCrop.height;
            Text label = embeddedIllustrationButton.GetComponentInChildren<Text>();
            if (label != null) label.text = "사진 보기";
            if (embeddedStatus != null) embeddedStatus.text = group.title + " · 종별 확대 관찰 그림";
        }
        else
        {
            showingSpeciesIllustration = false;
            embeddedPreview.texture = embeddedPreviewTexture;
            embeddedPreview.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (embeddedPreviewTexture != null)
                embeddedPreview.GetComponent<AspectRatioFitter>().aspectRatio = (float)embeddedPreviewTexture.width / Mathf.Max(1, embeddedPreviewTexture.height);
            Text label = embeddedIllustrationButton.GetComponentInChildren<Text>();
            if (label != null) label.text = "확대";
            if (embeddedStatus != null) embeddedStatus.text = group.title + " · 사진 " + (selectedGroupPhotoIndex + 1) + "/" + group.photos.Count;
        }
    }

    private static string IllustrationResourceFor(string animalId)
    {
        string id = (animalId ?? string.Empty).ToLowerInvariant();
        if (id.Contains("nuthatch") || id.Contains("donggo")) return "SpeciesIllustrations/nuthatch_detail";
        if (id.Contains("variedtit") || id.Contains("varied_tit") || id.Contains("곤줄박이")) return "SpeciesIllustrations/variedtit_detail";
        if (id.Contains("woodpecker") || id.Contains("청딱다구리")) return "SpeciesIllustrations/woodpecker_detail";
        string identified = PlayerPrefs.GetString("Resolution.IdentifiedSpecies." + animalId, string.Empty);
        if (identified == "동고비") return "SpeciesIllustrations/nuthatch_detail";
        if (identified == "곤줄박이") return "SpeciesIllustrations/variedtit_detail";
        if (identified == "청딱다구리" || identified == "오색딱다구리") return "SpeciesIllustrations/woodpecker_detail";
        return null;
    }

    private static Texture2D CreatePixelatedCopy(Texture source)
    {
        if (source == null) return null;
        int width = 128;
        int height = Mathf.Clamp(Mathf.RoundToInt(width * source.height / Mathf.Max(1f, source.width)), 40, 96);
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        try
        {
            target.filterMode = FilterMode.Point;
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            Texture2D pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply(false, false);
            pixels.filterMode = FilterMode.Point;
            pixels.wrapMode = TextureWrapMode.Clamp;
            return pixels;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private IEnumerator ShowModelReveal(string speciesId, string speciesName)
    {
        Revealable animal = null;
        foreach (Revealable candidate in FindObjectsByType<Revealable>())
            if (candidate != null && string.Equals(candidate.RevealId, speciesId, System.StringComparison.OrdinalIgnoreCase)) { animal = candidate; break; }
        if (animal == null || embeddedPreview == null) yield break;
        CleanupIdentificationPreview();
        Texture previousTexture = embeddedPreview.texture;
        Rect previousUvRect = embeddedPreview.uvRect;
        embeddedPreview.uvRect = new Rect(0f, 0f, 1f, 1f);
        if (embeddedEmptyMessage != null) embeddedEmptyMessage.gameObject.SetActive(false);
        embeddedPreview.gameObject.SetActive(true);
        if (embeddedStatus != null) embeddedStatus.text = "정보 매칭 성공 · " + speciesName;

        Renderer[] sourceRenderers = animal.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = default;
        bool hasBounds = false;
        foreach (Renderer renderer in sourceRenderers)
        {
            if (renderer == null || !renderer.enabled) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!hasBounds)
        {
            embeddedPreview.uvRect = previousUvRect;
            yield break;
        }
        Vector3 center = bounds.center;
        identificationPreviewRoot = new GameObject("Codex Identified Model Preview");
        identificationPreviewRoot.transform.position = new Vector3(0f, -10000f, 0f);
        foreach (Renderer source in sourceRenderers)
        {
            if (source == null || !source.enabled) continue;
            Mesh sourceMesh = null;
            bool temporarySource = false;
            SkinnedMeshRenderer skinned = source as SkinnedMeshRenderer;
            if (skinned != null)
            {
                sourceMesh = new Mesh();
                sourceMesh.name = "Codex Baked Preview Mesh";
                skinned.BakeMesh(sourceMesh);
                temporarySource = true;
            }
            else
            {
                MeshFilter filter = source.GetComponent<MeshFilter>();
                if (filter != null) sourceMesh = filter.sharedMesh;
            }
            if (sourceMesh == null) continue;
            Mesh previewMesh = CopyToPreviewSpace(sourceMesh, source.transform, center);
            if (temporarySource) Destroy(sourceMesh);
            identificationPreviewMeshes.Add(previewMesh);
            GameObject part = new GameObject("Model Part", typeof(MeshFilter), typeof(MeshRenderer));
            part.layer = 31;
            part.transform.SetParent(identificationPreviewRoot.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = previewMesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
        }
        if (identificationPreviewMeshes.Count == 0)
        {
            embeddedPreview.texture = previousTexture;
            embeddedPreview.uvRect = previousUvRect;
            CleanupIdentificationPreview();
            yield break;
        }

        GameObject cameraObject = new GameObject("Codex Model Preview Camera", typeof(Camera));
        identificationPreviewCamera = cameraObject.GetComponent<Camera>();
        identificationPreviewCamera.enabled = false;
        identificationPreviewCamera.cullingMask = 1 << 31;
        identificationPreviewCamera.clearFlags = CameraClearFlags.SolidColor;
        identificationPreviewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        identificationPreviewCamera.orthographic = true;
        float height = Mathf.Max(bounds.size.y, bounds.size.x, bounds.size.z, .1f);
        identificationPreviewCamera.orthographicSize = height * .62f;
        Vector3 toward = animal.transform.forward.sqrMagnitude > .01f ? animal.transform.forward.normalized : Vector3.forward;
        identificationPreviewCamera.transform.position = identificationPreviewRoot.transform.position + Vector3.up * (bounds.center.y - center.y) + toward * height * 2.5f;
        identificationPreviewCamera.transform.rotation = Quaternion.LookRotation(-toward, Vector3.up);
        identificationPreviewCamera.nearClipPlane = .01f;
        identificationPreviewCamera.farClipPlane = height * 6f;

        float elapsed = 0f;
        float[] clarityStops = { 24f, 40f, 64f, 96f, 144f, 216f, 320f, 480f };
        int stop = 0;
        while (elapsed < 2f)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / 1f);
            int nextStop = Mathf.Min(clarityStops.Length - 1, Mathf.FloorToInt(progress * clarityStops.Length));
            if (nextStop != stop || identificationRenderTexture == null)
            {
                stop = nextStop;
                int width = Mathf.RoundToInt(clarityStops[stop]);
                int renderHeight = Mathf.Max(18, Mathf.RoundToInt(width / Mathf.Max(.1f, embeddedPreview.rectTransform.rect.width / Mathf.Max(1f, embeddedPreview.rectTransform.rect.height))));
                if (identificationRenderTexture != null) RenderTexture.ReleaseTemporary(identificationRenderTexture);
                identificationRenderTexture = RenderTexture.GetTemporary(width, renderHeight, 16, RenderTextureFormat.ARGB32);
                identificationRenderTexture.filterMode = FilterMode.Point;
                identificationPreviewCamera.targetTexture = identificationRenderTexture;
                identificationPreviewCamera.Render();
                embeddedPreview.texture = identificationRenderTexture;
            }
            yield return null;
        }
        if (embeddedStatus != null) embeddedStatus.text = "정보 매칭 성공 · " + speciesName;
        embeddedPreview.texture = previousTexture;
        embeddedPreview.uvRect = previousUvRect;
        CleanupIdentificationPreview();
        if (selectedGroupIndex >= 0 && selectedGroupIndex < embeddedGroups.Count)
            ShowEmbeddedGroupPhoto();
        identificationRevealRoutine = null;
    }

    private static Mesh CopyToPreviewSpace(Mesh source, Transform sourceTransform, Vector3 center)
    {
        Mesh copy = new Mesh { name = "Codex Identified Model Mesh" };
        Vector3[] vertices = source.vertices;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = sourceTransform.TransformPoint(vertices[i]) - center;
        copy.vertices = vertices;
        Vector3[] normals = source.normals;
        if (normals != null && normals.Length == vertices.Length)
        {
            Matrix4x4 normalMatrix = sourceTransform.localToWorldMatrix.inverse.transpose;
            for (int i = 0; i < normals.Length; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
            copy.normals = normals;
        }
        if (source.uv != null && source.uv.Length == vertices.Length) copy.uv = source.uv;
        copy.subMeshCount = source.subMeshCount;
        for (int i = 0; i < source.subMeshCount; i++) copy.SetTriangles(source.GetTriangles(i), i, false);
        copy.RecalculateBounds();
        if (copy.normals == null || copy.normals.Length != vertices.Length) copy.RecalculateNormals();
        return copy;
    }

    private void CleanupIdentificationPreview()
    {
        if (identificationPreviewCamera != null) Destroy(identificationPreviewCamera.gameObject);
        identificationPreviewCamera = null;
        if (identificationPreviewRoot != null) Destroy(identificationPreviewRoot);
        identificationPreviewRoot = null;
        if (identificationRenderTexture != null) RenderTexture.ReleaseTemporary(identificationRenderTexture);
        identificationRenderTexture = null;
        foreach (Mesh mesh in identificationPreviewMeshes) if (mesh != null) Destroy(mesh);
        identificationPreviewMeshes.Clear();
    }

    private void RefreshMemoText(string speciesId)
    {
        if (embeddedMemoText == null) return;
        string memo = ObservationDatabase.Instance != null ? ObservationDatabase.Instance.MemoFor(speciesId) : string.Empty;
        embeddedMemoText.text = string.IsNullOrWhiteSpace(memo) ? "아직 저장된 메모가 없습니다." : memo;
    }

    private Button MakeEmbeddedButton(string name, Transform parent, string label, Vector2 anchor, Vector2 size)
    {
        GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = item.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor; rect.pivot = new Vector2(.5f, anchor.y);
        rect.anchoredPosition = Vector2.zero; rect.sizeDelta = size;
        Image image = item.GetComponent<Image>(); image.sprite = FieldGuidePresentation.RoundedPanelSprite; image.type = Image.Type.Sliced;
        image.color = new Color(.07f, .09f, .1f, .9f);
        Button button = item.GetComponent<Button>(); button.targetGraphic = image;
        ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(.62f, .82f, .72f);
        colors.pressedColor = new Color(.42f, .73f, .63f); button.colors = colors;
        Text text = MakeText("Label", rect, label, 15, new Color(.95f, .96f, .91f), Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        text.raycastTarget = false; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
        return button;
    }
    private IList<string> SelectedGroupAnimalIds()
    {
        if (selectedGroupIndex < 0 || selectedGroupIndex >= embeddedGroups.Count) return photos != null && selectedPhotoId != null
            ? photos.Find(photo => photo != null && photo.id == selectedPhotoId)?.animalIds : null;
        return new List<string> { embeddedGroups[selectedGroupIndex].animalId };
    }

    private void BeginSubmission(string speciesId, string name, string photoId, IList<string> capturedAnimalIds = null)
    {
        FieldEvidenceBook.AnimalPhotoSummary photo = photos.Find(item => item != null && item.id == photoId);
        if (photo == null) return;
        AnimalIdentificationSession.Begin(speciesId, name, photo.id, capturedAnimalIds ?? photo.animalIds);
        if (blackoutGroup == null)
        {
            Image blackout = CreateBlackout(transform);
            blackoutGroup = blackout.gameObject.AddComponent<CanvasGroup>();
            blackoutGroup.alpha = 0f;
            blackoutGroup.blocksRaycasts = false;
        }
        StartCoroutine(FadeAndLoad());
    }

    private void Build()
    {
        photos = FieldEvidenceBook.GetAnimalPhotoSummaries();
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 500;
        gameObject.AddComponent<GraphicRaycaster>();
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        RectTransform root = transform as RectTransform;
        GameObject shadeObject = new GameObject("Photo Picker Backdrop", typeof(RectTransform), typeof(Image));
        RectTransform shadeRect = shadeObject.GetComponent<RectTransform>(); shadeRect.SetParent(root, false);
        shadeRect.anchorMin = Vector2.zero; shadeRect.anchorMax = Vector2.one; shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;
        shadeObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, .72f);

        Vector2 sharedPanelSize = FieldGuidePresentation.GetSharedPanelSize();
        GameObject screenObject = new GameObject("Photo Picker Dark Blue Screen", typeof(RectTransform), typeof(Image), typeof(Outline));
        RectTransform screen = screenObject.GetComponent<RectTransform>(); screen.SetParent(root, false);
        screen.anchorMin = screen.anchorMax = new Vector2(.5f, .5f); screen.pivot = new Vector2(.5f, .5f);
        screen.sizeDelta = sharedPanelSize;
        Image screenImage = screenObject.GetComponent<Image>(); screenImage.color = new Color(.025f, .11f, .17f, .95f); screenImage.raycastTarget = false;
        screenImage.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(sharedPanelSize.y); screenImage.type = Image.Type.Sliced;
        Outline outline = screenObject.GetComponent<Outline>(); outline.effectColor = new Color(.1f, .85f, 1f, .85f); outline.effectDistance = new Vector2(3f, -3f);

        GameObject contentObject = new GameObject("Animal Photo Picker Panel", typeof(RectTransform));
        RectTransform panel = contentObject.GetComponent<RectTransform>(); panel.SetParent(root, false);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f); panel.pivot = new Vector2(.5f, .5f);
        panel.sizeDelta = sharedPanelSize;

        Text heading = MakeText("Captured Animal Photos", panel, "촬영한 동물 사진을 선택하세요", 34, Color.white,
            Vector2.zero, Vector2.zero, new Vector2(36f, -28f), new Vector2(sharedPanelSize.x - 300f, 54f), TextAnchor.MiddleLeft);
        RectTransform headingRect = heading.rectTransform;
        headingRect.anchorMin = headingRect.anchorMax = new Vector2(0f, 1f);
        headingRect.pivot = new Vector2(0f, 1f);
        headingRect.anchoredPosition = new Vector2(36f, -28f);
        heading.fontStyle = FontStyle.Bold;
        if (photos.Count == 0)
        {
            MakeText("No Captured Animal Photos", panel, "동물이 70% 이상 담긴 사진이 없습니다", 24, new Color(.78f, .88f, .93f),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1300f, 80f), TextAnchor.MiddleCenter);
        }
        else
        {
            const int columns = 6;
            float gridWidth = Mathf.Min(1620f, sharedPanelSize.x - 120f), tileWidth = 254f, tileHeight = 186f, gapX = 16f, gapY = 22f;
            float gridLeft = (gridWidth - columns * tileWidth - (columns - 1) * gapX) * .5f;
            float top = -130f;
            for (int i = 0; i < photos.Count; i++)
            {
                int captured = i;
                var photo = photos[i];
                GameObject slot = new GameObject("Captured Photo " + i, typeof(RectTransform), typeof(Image), typeof(Button));
                RectTransform slotRect = slot.GetComponent<RectTransform>(); slotRect.SetParent(panel, false);
                slotRect.anchorMin = slotRect.anchorMax = new Vector2(0f, 1f); slotRect.pivot = new Vector2(0f, 1f);
                int col = i % columns, row = i / columns;
                slotRect.anchoredPosition = new Vector2((sharedPanelSize.x - gridWidth) * .5f + gridLeft + col * (tileWidth + gapX), top - row * (tileHeight + gapY));
                slotRect.sizeDelta = new Vector2(tileWidth, tileHeight);
                Image border = slot.GetComponent<Image>(); border.color = new Color(.07f, .18f, .24f, .95f);
                border.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(tileHeight); border.type = Image.Type.Sliced;
                Button button = slot.GetComponent<Button>(); button.targetGraphic = border;

                RawImage thumbnail = new GameObject("Animal Photo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                RectTransform photoRect = thumbnail.rectTransform; photoRect.SetParent(slotRect, false);
                photoRect.anchorMin = new Vector2(.04f, .20f); photoRect.anchorMax = new Vector2(.96f, .94f); photoRect.offsetMin = photoRect.offsetMax = Vector2.zero;
                thumbnail.texture = FieldEvidenceBook.LoadAnimalPhotoImage(photo.id);
                if (thumbnail.texture != null) thumbnails.Add(thumbnail.texture as Texture2D);
                Text label = MakeText("Photo Label", slotRect, photo.title, 17, Color.white,
                    new Vector2(0f, 0f), new Vector2(1f, .20f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                Outline selection = slot.AddComponent<Outline>(); selection.enabled = false;
                selection.effectColor = new Color(.25f, .95f, 1f, 1f); selection.effectDistance = new Vector2(4f, -4f);
                button.onClick.AddListener(() => HandlePhotoClick(captured, selection));
            }
        }

        Vector2 sendPosition = FieldGuidePresentation.GetMatchButtonCenterPosition();
        submitButton = MakeButton("Information Send Button", panel, "정보 보내기", new Vector2(.5f, .5f), new Vector2(.5f, .5f), sendPosition, new Vector2(300f, 70f));
        ApplyPhotoButtonHover(submitButton, new Color(.08f, .45f, .62f, .95f), new Color(.24f, .72f, .9f, 1f));
        submitButton.interactable = false;
        submitButton.onClick.AddListener(Submit);
        Button returnButton = MakeButton("Photo Picker Cancel Button", panel, "돌아가기", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(190f, 60f));
        RectTransform returnRect = returnButton.GetComponent<RectTransform>();
        returnRect.pivot = new Vector2(1f, 1f);
        returnRect.anchoredPosition = new Vector2(-28f, -28f);
        ApplyPhotoButtonHover(returnButton, new Color(.08f, .45f, .62f, .95f), new Color(.24f, .72f, .9f, 1f));
        returnButton.onClick.AddListener(() => Destroy(gameObject));
        Image blackout = CreateBlackout(root);
        blackoutGroup = blackout.gameObject.AddComponent<CanvasGroup>();
        blackoutGroup.alpha = 0f;
        blackoutGroup.blocksRaycasts = false;
    }

    private void SelectPhoto(int index, Outline selection)
    {
        selectedPhotoId = photos[index].id;
        foreach (Outline outline in GetComponentsInChildren<Outline>())
            if (outline != null && outline.gameObject.name == "Captured Photo " + index) outline.enabled = true;
            else if (outline != null && outline.gameObject.name.StartsWith("Captured Photo ")) outline.enabled = false;
        if (submitButton != null) submitButton.interactable = true;
    }

    private void HandlePhotoClick(int index, Outline selection)
    {
        SelectPhoto(index, selection);
        float now = Time.unscaledTime;
        if (lastClickedPhoto == index && now - lastPhotoClickTime <= .38f)
            ShowEnlargedPhoto(index);
        lastClickedPhoto = index;
        lastPhotoClickTime = now;
    }

    private void ShowEnlargedPhoto(int index)
    {
        if (index < 0 || index >= photos.Count) return;
        if (enlargedPhotoOverlay != null) Destroy(enlargedPhotoOverlay);
        if (enlargedPhotoTexture != null) Destroy(enlargedPhotoTexture);
        enlargedPhotoTexture = FieldEvidenceBook.LoadAnimalPhotoImage(photos[index].id);
        if (enlargedPhotoTexture == null) return;

        RectTransform root = transform as RectTransform;
        enlargedPhotoOverlay = new GameObject("Enlarged Animal Photo Overlay", typeof(RectTransform), typeof(Image));
        RectTransform overlayRect = enlargedPhotoOverlay.GetComponent<RectTransform>();
        overlayRect.SetParent(root, false); overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
        enlargedPhotoOverlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, .88f);

        RawImage enlarged = new GameObject("Large Captured Photo", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
        RectTransform photoRect = enlarged.rectTransform; photoRect.SetParent(overlayRect, false);
        photoRect.anchorMin = photoRect.anchorMax = new Vector2(.5f, .5f); photoRect.pivot = new Vector2(.5f, .5f);
        photoRect.sizeDelta = new Vector2(1500f, 820f); enlarged.texture = enlargedPhotoTexture; enlarged.raycastTarget = false;
        AspectRatioFitter aspect = enlarged.GetComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = (float)enlargedPhotoTexture.width / Mathf.Max(1, enlargedPhotoTexture.height);

        Button close = MakeButton("Close Enlarged Photo", overlayRect, "×",
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(760f, 410f), new Vector2(64f, 64f));
        Image closeImage = close.GetComponent<Image>(); closeImage.color = new Color(.78f, .12f, .12f, 1f);
        close.onClick.AddListener(CloseEnlargedPhoto);
        close.transform.SetAsLastSibling();
    }

    private void CloseEnlargedPhoto()
    {
        if (enlargedPhotoOverlay != null) Destroy(enlargedPhotoOverlay);
        enlargedPhotoOverlay = null;
        if (enlargedPhotoTexture != null) Destroy(enlargedPhotoTexture);
        enlargedPhotoTexture = null;
    }

    private void Submit()
    {
        if (string.IsNullOrEmpty(selectedPhotoId)) return;
        BeginSubmission(guessedSpeciesId, displayName, selectedPhotoId);
    }

    private IEnumerator FadeAndLoad()
    {
        blackoutGroup.blocksRaycasts = true;
        float elapsed = 0f;
        while (elapsed < .65f)
        {
            elapsed += Time.unscaledDeltaTime;
            blackoutGroup.alpha = Mathf.Clamp01(elapsed / .65f);
            yield return null;
        }
        SceneManager.LoadScene("CheckMatch");
    }

    private static Image CreateBlackout(Transform parent)
    {
        GameObject go = new GameObject("Submit Fade to Black", typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>(); image.color = Color.black; image.raycastTarget = false;
        return image;
    }

    private void ApplyPhotoButtonHover(Button button, Color normal, Color hover)
    {
        if (button == null) return;
        Image image = button.GetComponent<Image>();
        if (image != null) image.color = normal;
        ColorBlock colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.pressedColor = colors.selectedColor = Color.white;
        button.colors = colors;
        Outline outline = button.GetComponent<Outline>();
        if (outline == null) outline = button.gameObject.AddComponent<Outline>();
        outline.enabled = true;
        outline.effectColor = new Color(.1f, .85f, 1f, .85f);
        outline.effectDistance = new Vector2(2f, -2f);

        EventTrigger trigger = button.GetComponent<EventTrigger>();
        if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();
        if (trigger.triggers == null) trigger.triggers = new List<EventTrigger.Entry>();
        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => { if (image != null) image.color = hover; });
        trigger.triggers.Add(enter);
        EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => { if (image != null) image.color = normal; });
        trigger.triggers.Add(exit);
    }

    private Button MakeButton(string name, Transform parent, string text, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = new Vector2(.5f, anchorMax.y);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        Image image = go.GetComponent<Image>(); image.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(size.y); image.type = Image.Type.Sliced;
        image.color = new Color(.08f, .45f, .62f, .95f);
        Button button = go.GetComponent<Button>(); button.targetGraphic = image;
        ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(.5f, .9f, 1f); colors.pressedColor = new Color(.3f, .85f, 1f); button.colors = colors;
        MakeText("Label", rect, text, 24, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        return button;
    }

    private Text MakeText(string name, Transform parent, string value, int size, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 dimensions, TextAnchor alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position; rect.sizeDelta = dimensions;
        Text label = go.GetComponent<Text>(); label.text = value; label.font = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = Mathf.RoundToInt(size * CodexFontScale); label.color = color; label.alignment = alignment; label.raycastTarget = false;
        return label;
    }
}









