using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Lets a player choose any captured animal photo before submitting a species guess.</summary>
public sealed class AnimalPhotoPickerUI : MonoBehaviour
{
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
    private readonly List<Outline> embeddedSelections = new List<Outline>();
    private readonly List<RectTransform> embeddedTileRects = new List<RectTransform>();

    public static string SelectedPhotoId => embedded != null ? embedded.selectedPhotoId : null;

    public static void AttachEmbedded(RectTransform panel)
    {
        if (panel == null) return;
        AnimalPhotoPickerUI gallery = panel.GetComponent<AnimalPhotoPickerUI>();
        if (gallery == null) gallery = panel.gameObject.AddComponent<AnimalPhotoPickerUI>();
        if (embedded == gallery && gallery.embeddedGalleryRoot != null) return;
        embedded = gallery;
        gallery.BuildEmbedded(panel);
    }

    public static void LayoutEmbedded(Vector2 position, Vector2 size, float dividerX)
    {
        if (embedded == null || embedded.embeddedGalleryRoot == null) return;
        embedded.embeddedGalleryRoot.anchoredPosition = position;
        embedded.embeddedGalleryRoot.sizeDelta = size;
        RectTransform headingRect = embedded.embeddedGalleryRoot.Find("Animal Photo Gallery Heading") as RectTransform;
        if (headingRect != null) headingRect.anchoredPosition = new Vector2(0f, -46f);
        if (embedded.embeddedStatus != null) embedded.embeddedStatus.rectTransform.anchoredPosition = new Vector2(0f, -80f);
        embedded.RelayoutEmbeddedPhotos();
        if (embedded.embeddedDivider != null)
        {
            embedded.embeddedDivider.anchorMin = embedded.embeddedDivider.anchorMax = new Vector2(0f, 1f);
            embedded.embeddedDivider.pivot = new Vector2(.5f, 1f);
            embedded.embeddedDivider.anchoredPosition = new Vector2(dividerX, -58f);
            embedded.embeddedDivider.sizeDelta = new Vector2(2f, Mathf.Max(100f, size.y - 60f));
        }
    }

    public static bool SubmitSelectedPhoto(string speciesId, string name)
    {
        if (embedded == null || string.IsNullOrEmpty(embedded.selectedPhotoId)) return false;
        embedded.BeginSubmission(speciesId, name, embedded.selectedPhotoId);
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
    }

    private void BuildEmbedded(RectTransform panel)
    {
        photos = GetRepresentativePhotos();
        GameObject galleryObject = new GameObject("Animal Photo Gallery", typeof(RectTransform));
        embeddedGalleryRoot = galleryObject.GetComponent<RectTransform>();
        embeddedGalleryRoot.SetParent(panel, false);
        embeddedGalleryRoot.anchorMin = embeddedGalleryRoot.anchorMax = new Vector2(0f, 1f);
        embeddedGalleryRoot.pivot = new Vector2(0f, 1f);
        GameObject frameObject = new GameObject("Animal Photo Gallery Dark Blue Frame", typeof(RectTransform), typeof(Image));
        embeddedPhotoFrame = frameObject.GetComponent<RectTransform>();
        embeddedPhotoFrame.SetParent(embeddedGalleryRoot, false);
        embeddedPhotoFrame.anchorMin = Vector2.zero; embeddedPhotoFrame.anchorMax = Vector2.one;
        embeddedPhotoFrame.offsetMin = new Vector2(0f, 12f); embeddedPhotoFrame.offsetMax = new Vector2(0f, -88f);
        Image galleryBackground = frameObject.GetComponent<Image>();
        galleryBackground.color = new Color(.015f, .12f, .19f, .48f);
        galleryBackground.raycastTarget = false;

        Text heading = MakeText("Animal Photo Gallery Heading", embeddedGalleryRoot,
            "촬영한 동물 사진", 19, new Color(.89f, .96f, 1f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -46f), new Vector2(0f, 32f), TextAnchor.MiddleCenter);
        heading.fontStyle = FontStyle.Bold;
        embeddedStatus = MakeText("Animal Photo Selection Status", embeddedGalleryRoot,
            "사진을 선택하세요", 13, new Color(.72f, .87f, .94f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -80f), new Vector2(0f, 26f), TextAnchor.MiddleCenter);

        GameObject viewportObject = new GameObject("Animal Photo Gallery Viewport", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
        embeddedPhotoViewport = viewportObject.GetComponent<RectTransform>(); embeddedPhotoViewport.SetParent(embeddedPhotoFrame, false);
        RectTransform viewport = embeddedPhotoViewport;
        viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(12f, 12f); viewport.offsetMax = new Vector2(-12f, -12f);
        Image viewportImage = viewportObject.GetComponent<Image>(); viewportImage.color = new Color(1f, 1f, 1f, .015f); viewportImage.raycastTarget = true;
        viewportObject.GetComponent<Mask>().showMaskGraphic = false;

        GameObject contentObject = new GameObject("Animal Photo Gallery Content", typeof(RectTransform));
        embeddedContent = contentObject.GetComponent<RectTransform>(); embeddedContent.SetParent(viewport, false);
        embeddedContent.anchorMin = new Vector2(0f, 1f); embeddedContent.anchorMax = new Vector2(1f, 1f);
        embeddedContent.pivot = new Vector2(.5f, 1f); embeddedContent.anchoredPosition = Vector2.zero;
        embeddedContent.sizeDelta = new Vector2(0f, 0f);
        ScrollRect scroll = viewportObject.GetComponent<ScrollRect>();
        scroll.content = embeddedContent; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        embeddedEmptyMessage = MakeText("No Captured Animal Photos", viewport, "동물이 담긴 사진이 없습니다.", 15,
            new Color(.75f, .88f, .94f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        embeddedEmptyMessage.rectTransform.offsetMin = embeddedEmptyMessage.rectTransform.offsetMax = Vector2.zero;
        embeddedEmptyMessage.gameObject.SetActive(photos.Count == 0);
        PopulateEmbeddedPhotos();

        GameObject dividerObject = new GameObject("Photo And Filter Divider", typeof(RectTransform), typeof(Image));
        embeddedDivider = dividerObject.GetComponent<RectTransform>(); embeddedDivider.SetParent(panel, false);
        Image divider = dividerObject.GetComponent<Image>(); divider.color = new Color(.62f, .91f, 1f, .8f); divider.raycastTarget = false;
        dividerObject.transform.SetAsFirstSibling();
    }

    public static void RefreshEmbeddedGallery()
    {
        AnimalPhotoPickerUI gallery = embedded;
        if (gallery == null || gallery.embeddedContent == null) return;
        gallery.CloseEnlargedPhoto();
        gallery.photos = gallery.GetRepresentativePhotos();
        foreach (Transform child in gallery.embeddedContent) Destroy(child.gameObject);
        foreach (Texture2D thumbnail in gallery.thumbnails) if (thumbnail != null) Destroy(thumbnail);
        gallery.thumbnails.Clear();
        gallery.embeddedSelections.Clear();
        gallery.embeddedTileRects.Clear();
        gallery.selectedPhotoId = null;
        gallery.lastClickedPhoto = -1;
        gallery.lastPhotoClickTime = -1f;
        if (gallery.embeddedStatus != null) gallery.embeddedStatus.text = "사진을 선택하세요";
        if (gallery.embeddedEmptyMessage != null) gallery.embeddedEmptyMessage.gameObject.SetActive(gallery.photos.Count == 0);
        gallery.PopulateEmbeddedPhotos();
    }

    private List<FieldEvidenceBook.AnimalPhotoSummary> GetRepresentativePhotos()
    {
        List<FieldEvidenceBook.AnimalPhotoSummary> all = FieldEvidenceBook.GetAnimalPhotoSummaries();
        var representatives = new List<FieldEvidenceBook.AnimalPhotoSummary>();
        var seenAnimals = new HashSet<string>();
        foreach (FieldEvidenceBook.AnimalPhotoSummary photo in all)
        {
            if (photo == null || string.IsNullOrEmpty(photo.id) || photo.animalIds == null) continue;
            bool representsNewAnimal = false;
            foreach (string id in photo.animalIds)
                if (!string.IsNullOrWhiteSpace(id) && !seenAnimals.Contains(id)) representsNewAnimal = true;
            if (!representsNewAnimal) continue;
            representatives.Add(photo);
            foreach (string id in photo.animalIds)
                if (!string.IsNullOrWhiteSpace(id)) seenAnimals.Add(id);
        }
        return representatives;
    }

    private void PopulateEmbeddedPhotos()
    {
        if (embeddedContent == null) return;
        const float tileHeight = 148f;
        const float gap = 10f;
        float availableWidth = embeddedPhotoViewport != null && embeddedPhotoViewport.rect.width > 0f
            ? embeddedPhotoViewport.rect.width : Mathf.Max(0f, embeddedGalleryRoot.rect.width - 48f);
        float tileWidth = Mathf.Max(110f, (availableWidth - gap * 3f) * .5f);
        for (int i = 0; i < photos.Count; i++)
        {
            int captured = i;
            FieldEvidenceBook.AnimalPhotoSummary photo = photos[i];
            GameObject tile = new GameObject("Embedded Captured Photo " + i, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            RectTransform tileRect = tile.GetComponent<RectTransform>(); tileRect.SetParent(embeddedContent, false);
            tileRect.anchorMin = new Vector2(0f, 1f); tileRect.anchorMax = new Vector2(0f, 1f); tileRect.pivot = new Vector2(0f, 1f);
            tileRect.anchoredPosition = new Vector2(gap + (i % 2) * (tileWidth + gap), -gap - (i / 2) * (tileHeight + gap));
            tileRect.sizeDelta = new Vector2(tileWidth, tileHeight);
            embeddedTileRects.Add(tileRect);
            Image background = tile.GetComponent<Image>(); background.color = new Color(.035f, .17f, .23f, .88f);
            background.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(tileHeight); background.type = Image.Type.Sliced;
            Button button = tile.GetComponent<Button>(); button.targetGraphic = background;

            RawImage thumbnail = new GameObject("Animal Photo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            RectTransform imageRect = thumbnail.rectTransform; imageRect.SetParent(tileRect, false);
            imageRect.anchorMin = new Vector2(.04f, .22f); imageRect.anchorMax = new Vector2(.96f, .95f); imageRect.offsetMin = imageRect.offsetMax = Vector2.zero;
            thumbnail.texture = FieldEvidenceBook.LoadAnimalPhotoImage(photo.id);
            if (thumbnail.texture != null) thumbnails.Add(thumbnail.texture as Texture2D);
            Text label = MakeText("Animal Photo Label", tileRect, photo.title, 12, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, .22f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            Outline selection = tile.GetComponent<Outline>(); selection.enabled = false;
            selection.effectColor = new Color(.25f, .95f, 1f, 1f); selection.effectDistance = new Vector2(3f, -3f);
            embeddedSelections.Add(selection);
            button.onClick.AddListener(() => HandleEmbeddedPhotoClick(captured));
        }
        embeddedContent.sizeDelta = new Vector2(0f, Mathf.Ceil(photos.Count / 2f) * (tileHeight + gap) + gap);
    }

    private void RelayoutEmbeddedPhotos()
    {
        if (embeddedGalleryRoot == null) return;
        const float tileHeight = 148f;
        const float gap = 10f;
        float availableWidth = embeddedPhotoViewport != null && embeddedPhotoViewport.rect.width > 0f
            ? embeddedPhotoViewport.rect.width : Mathf.Max(0f, embeddedGalleryRoot.rect.width - 48f);
        float tileWidth = Mathf.Max(110f, (availableWidth - gap * 3f) * .5f);
        for (int i = 0; i < embeddedTileRects.Count; i++)
        {
            RectTransform tile = embeddedTileRects[i];
            if (tile == null) continue;
            tile.anchoredPosition = new Vector2(gap + (i % 2) * (tileWidth + gap), -gap - (i / 2) * (tileHeight + gap));
            tile.sizeDelta = new Vector2(tileWidth, tileHeight);
        }
    }

    private void HandleEmbeddedPhotoClick(int index)
    {
        if (index < 0 || index >= photos.Count) return;
        selectedPhotoId = photos[index].id;
        for (int i = 0; i < embeddedSelections.Count; i++)
            if (embeddedSelections[i] != null) embeddedSelections[i].enabled = i == index;
        if (embeddedStatus != null) embeddedStatus.text = photos[index].title + " 선택됨 · 더블 클릭하여 확대";
        float now = Time.unscaledTime;
        if (lastClickedPhoto == index && now - lastPhotoClickTime <= .38f) ShowEnlargedPhoto(index);
        lastClickedPhoto = index;
        lastPhotoClickTime = now;
    }

    private void BeginSubmission(string speciesId, string name, string photoId)
    {
        FieldEvidenceBook.AnimalPhotoSummary photo = photos.Find(item => item != null && item.id == photoId);
        if (photo == null) return;
        AnimalIdentificationSession.Begin(speciesId, name, photo.id, photo.animalIds);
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
        label.fontSize = size; label.color = color; label.alignment = alignment; label.raycastTarget = false;
        return label;
    }
}
