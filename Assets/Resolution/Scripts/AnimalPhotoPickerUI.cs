using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Lets a player choose any captured animal photo before submitting a species guess.</summary>
public sealed class AnimalPhotoPickerUI : MonoBehaviour
{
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
        foreach (Texture2D thumbnail in thumbnails) if (thumbnail != null) Destroy(thumbnail);
        if (enlargedPhotoTexture != null) Destroy(enlargedPhotoTexture);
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

        GameObject panelObject = new GameObject("Animal Photo Picker Panel", typeof(RectTransform), typeof(Image));
        RectTransform panel = panelObject.GetComponent<RectTransform>(); panel.SetParent(root, false);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f); panel.pivot = new Vector2(.5f, .5f);
        panel.sizeDelta = new Vector2(1800f, 920f);
        Image panelImage = panelObject.GetComponent<Image>(); panelImage.color = new Color(.025f, .11f, .17f, .95f);
        panelImage.sprite = FieldGuidePresentation.OctagonalButtonSpriteForHeight(920f); panelImage.type = Image.Type.Sliced;
        Outline outline = panelObject.AddComponent<Outline>(); outline.effectColor = new Color(.1f, .85f, 1f, .85f); outline.effectDistance = new Vector2(3f, -3f);

        Text heading = MakeText("Captured Animal Photos", panel, "촬영한 동물 사진을 선택하세요", 34, Color.white,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -32f), new Vector2(1600f, 54f), TextAnchor.MiddleCenter);
        heading.fontStyle = FontStyle.Bold;
        if (photos.Count == 0)
        {
            MakeText("No Captured Animal Photos", panel, "70% 이상 동물이 담긴 사진이 없습니다.", 24, new Color(.78f, .88f, .93f),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1300f, 80f), TextAnchor.MiddleCenter);
        }
        else
        {
            const int columns = 6;
            float gridWidth = 1620f, tileWidth = 254f, tileHeight = 186f, gapX = 16f, gapY = 22f;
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
                slotRect.anchoredPosition = new Vector2((1800f - gridWidth) * .5f + gridLeft + col * (tileWidth + gapX), top - row * (tileHeight + gapY));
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

        submitButton = MakeButton("Information Send Button", panel, "정보 보내기", new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 30f), new Vector2(300f, 70f));
        submitButton.interactable = false;
        submitButton.onClick.AddListener(Submit);
        MakeButton("Photo Picker Cancel Button", panel, "돌아가기", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-42f, -30f), new Vector2(190f, 60f)).onClick.AddListener(() => Destroy(gameObject));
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
        FieldEvidenceBook.AnimalPhotoSummary photo = photos.Find(item => item.id == selectedPhotoId);
        if (photo == null) return;
        AnimalIdentificationSession.Begin(guessedSpeciesId, displayName, photo.id, photo.animalIds);
        StartCoroutine(FadeAndLoad());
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
