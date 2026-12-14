using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Renders the shared check, correct, and failed identification screens.</summary>
public sealed class AnimalIdentificationSceneFlow : MonoBehaviour
{
    private CanvasGroup sceneGroup;
    private Text mainMessage;
    private Text animalName;
    private RawImage animalPreview;
    private Image technologyPanel;
    private Camera previewCamera;
    private RenderTexture previewTexture;
    private GameObject animalModel;
    private Renderer[] previewRenderers;
    private Material appearanceMaterial;
    private Material flatPixelMaterial;
    private bool appearanceMaterialApplied;
    private bool hasAnimalPreview;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Start()
    {
        FieldEvidenceBook.RemoveOpenButtonsOutsideForest();
        BuildScreen();
        StartCoroutine(RunSequence());
    }

    private void OnDestroy()
    {
        if (previewTexture != null) { previewTexture.Release(); Destroy(previewTexture); }
        if (animalModel != null) Destroy(animalModel);
        if (flatPixelMaterial != null) Destroy(flatPixelMaterial);
    }

    private void BuildScreen()
    {
        GameObject canvasObject = new GameObject("Identification Screen Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
        RectTransform root = canvasObject.GetComponent<RectTransform>();
        sceneGroup = canvasObject.AddComponent<CanvasGroup>();
        sceneGroup.alpha = 0f;

        Image black = CreateImage("Black Background", root, Vector2.zero, Vector2.one, Color.black);
        black.raycastTarget = false;
        technologyPanel = CreateImage("Blue Technology Screen", root, new Vector2(.025f, .08f), new Vector2(.975f, .92f), new Color(.015f, .10f, .15f, .97f));
        Outline border = technologyPanel.gameObject.AddComponent<Outline>(); border.effectColor = new Color(.05f, .82f, 1f, .9f); border.effectDistance = new Vector2(3f, -3f);
        AddFrameLine(root, new Vector2(.04f, .11f), new Vector2(.96f, .11f), 2f, new Color(.12f, .75f, .9f, .7f));
        AddFrameLine(root, new Vector2(.04f, .89f), new Vector2(.96f, .89f), 2f, new Color(.12f, .75f, .9f, .7f));
        mainMessage = CreateText("Status Message", root, string.Empty, 42, Color.white, new Vector2(.25f, .40f), new Vector2(.75f, .60f), TextAnchor.MiddleCenter);
        animalName = CreateText("Selected Animal Name", root, AnimalIdentificationSession.DisplayName ?? "", 34, new Color(.5f, .88f, 1f), new Vector2(.55f, .30f), new Vector2(.95f, .70f), TextAnchor.MiddleCenter);
        animalName.gameObject.AddComponent<CanvasGroup>();
        animalPreview = new GameObject("Pixelated Animal Preview", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
        animalPreview.gameObject.AddComponent<CanvasGroup>();
        animalPreview.rectTransform.SetParent(root, false); animalPreview.rectTransform.anchorMin = new Vector2(.05f, .25f); animalPreview.rectTransform.anchorMax = new Vector2(.45f, .75f); animalPreview.rectTransform.offsetMin = animalPreview.rectTransform.offsetMax = Vector2.zero;
        AspectRatioFitter fitter = animalPreview.GetComponent<AspectRatioFitter>(); fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fitter.aspectRatio = 1.1f;
        hasAnimalPreview = CreatePreviewModel();
        animalPreview.gameObject.SetActive(SceneManager.GetActiveScene().name == "CheckMatch" && hasAnimalPreview);

    }

    private IEnumerator RunSequence()
    {
        string scene = SceneManager.GetActiveScene().name;
        yield return Fade(0f, 1f, .8f);
        if (scene == "CheckMatch")
        {
            mainMessage.rectTransform.anchorMin = new Vector2(.25f, .78f);
            mainMessage.rectTransform.anchorMax = new Vector2(.75f, .90f);
            mainMessage.text = "수집 정보 확인 중...";
            animalName.text = AnimalIdentificationSession.DisplayName ?? "";
            animalPreview.gameObject.SetActive(hasAnimalPreview);
            animalName.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(5f);
            yield return Fade(1f, 0f, .75f);
            SceneManager.LoadScene(AnimalIdentificationSession.IsCorrect ? "Results_correct" : "Results_failed");
        }
        else if (scene == "Results_correct")
        {
            mainMessage.text = "정보 매칭 성공!";
            animalPreview.gameObject.SetActive(false);
            animalName.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(5f);
            yield return FadeMessageOut(.65f);
            mainMessage.gameObject.SetActive(false);
            animalPreview.gameObject.SetActive(hasAnimalPreview);
            animalName.text = AnimalIdentificationSession.DisplayName ?? "";
            animalName.gameObject.SetActive(true);
            yield return PixelateToClear(3f, .8f);
            RevealManager.PersistRevealedId(AnimalIdentificationSession.GuessedSpeciesId);
            AnimalIdentificationSession.Clear();
            yield return Fade(1f, 0f, .8f);
            SceneManager.LoadScene("Forest");
        }
        else if (scene == "Results_failed")
        {
            mainMessage.text = "정보 매칭 실패";
            animalPreview.gameObject.SetActive(false);
            animalName.gameObject.SetActive(false);
            float elapsed = 0f;
            float untilPulse = 0f;
            bool red = false;
            while (elapsed < 5f)
            {
                float delta = Time.unscaledDeltaTime;
                elapsed += delta;
                untilPulse -= delta;
                if (untilPulse <= 0f)
                {
                    red = !red;
                    untilPulse = .35f;
                    if (technologyPanel != null)
                    {
                        technologyPanel.color = red ? new Color(.34f, .015f, .04f, .98f) : new Color(.015f, .10f, .15f, .97f);
                        Outline outline = technologyPanel.GetComponent<Outline>();
                        if (outline != null) outline.effectColor = red ? new Color(1f, .1f, .16f, 1f) : new Color(.05f, .82f, 1f, .9f);
                    }
                }
                yield return null;
            }
            yield return Fade(1f, 0f, .8f);
            AnimalIdentificationSession.Clear();
            SceneManager.LoadScene("Forest");
        }
    }

    private bool CreatePreviewModel()
    {
        AnimalPresentationRegistry registry = Resources.Load<AnimalPresentationRegistry>("AnimalPresentationRegistry");
        string id = AnimalIdentificationSession.ActualSpeciesId;
        AnimalPresentationRegistry.Presentation presentation = registry != null ? registry.Find(id) : null;
        if (presentation == null || presentation.modelPrefab == null)
        {
            Debug.LogWarning($"No animal preview prefab is registered for '{id}'. Hiding the preview image instead of showing an empty white box.");
            return false;
        }

        animalModel = Instantiate(presentation.modelPrefab);
        animalModel.name = "Animal Identification Preview Model";
        animalModel.transform.position = Vector3.zero;
        animalModel.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        SetLayerRecursively(animalModel, 31);
        appearanceMaterial = presentation.displayMaterial;
        Animator animator = animalModel.GetComponentInChildren<Animator>();
        if (animator != null && presentation.idleController != null) animator.runtimeAnimatorController = presentation.idleController;
        Bounds animalBounds = new Bounds(animalModel.transform.position, Vector3.zero);
        bool hasRenderer = false;
        previewRenderers = animalModel.GetComponentsInChildren<Renderer>(true);
        bool hasVisibleRenderer = false;
        foreach (Renderer renderer in previewRenderers)
            if (renderer != null && renderer.enabled) { hasVisibleRenderer = true; break; }
        if (!hasVisibleRenderer)
        {
            Debug.LogWarning($"Animal preview prefab for '{id}' has no enabled renderer. Hiding the preview image.");
            Destroy(animalModel);
            animalModel = null;
            return false;
        }
        bool revealScene = SceneManager.GetActiveScene().name == "Results_correct";
        if (revealScene && appearanceMaterial != null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader != null)
            {
                flatPixelMaterial = new Material(shader) { name = "Flat Pixel Reveal Material" };
                if (flatPixelMaterial.HasProperty(BaseColorId)) flatPixelMaterial.SetColor(BaseColorId, new Color(.38f, .35f, .31f, 1f));
            }
        }
        foreach (Renderer renderer in previewRenderers)
        {
            if (renderer == null || !renderer.enabled) continue;
            Material startingMaterial = revealScene && flatPixelMaterial != null ? flatPixelMaterial : appearanceMaterial;
            if (startingMaterial != null)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = startingMaterial;
                renderer.sharedMaterials = materials;
            }
            if (!hasRenderer) { animalBounds = renderer.bounds; hasRenderer = true; }
            else animalBounds.Encapsulate(renderer.bounds);
        }

        previewCamera = new GameObject("Animal Preview Camera", typeof(Camera)).GetComponent<Camera>();
        foreach (Camera sceneCamera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (sceneCamera != null && sceneCamera != previewCamera)
                sceneCamera.cullingMask &= ~(1 << 31);
        const int pixelWidth = 36;
        const int pixelHeight = 27;
        float aspect = (float)pixelWidth / pixelHeight;
        float verticalFit = hasRenderer ? animalBounds.extents.y * 1.2f : .8f;
        float horizontalFit = hasRenderer ? animalBounds.extents.x / aspect * 1.2f : .6f;
        previewCamera.orthographic = true;
        previewCamera.orthographicSize = Mathf.Max(.05f, verticalFit, horizontalFit);
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color(.015f, .08f, .12f, 0f);
        previewCamera.cullingMask = 1 << 31;
        float cameraDistance = hasRenderer ? Mathf.Max(2f, animalBounds.extents.magnitude * 4f) : 4f;
        previewCamera.transform.position = animalBounds.center + new Vector3(0f, 0f, -cameraDistance);
        previewCamera.transform.LookAt(animalBounds.center);
        previewCamera.nearClipPlane = .01f;
        previewCamera.farClipPlane = 100f;
        previewTexture = new RenderTexture(pixelWidth, pixelHeight, 16, RenderTextureFormat.ARGB32); previewTexture.filterMode = FilterMode.Point; previewTexture.Create(); previewCamera.targetTexture = previewTexture;
        animalPreview.texture = previewTexture;
        appearanceMaterialApplied = !revealScene;
        return true;
    }

    private IEnumerator PixelateToClear(float duration, float revealAt)
    {
        if (previewCamera == null) yield break;
        float elapsed = 0f;
        while (elapsed < duration * revealAt)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Min(revealAt, Mathf.Clamp01(elapsed / duration));
            ApplyPreviewAppearance(t);
            int width = Mathf.RoundToInt(Mathf.Lerp(36f, 960f, Mathf.Clamp01(t / revealAt)));
            int height = Mathf.RoundToInt(width * .75f);
            if (previewTexture != null) { previewTexture.Release(); Destroy(previewTexture); }
            previewTexture = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32); previewTexture.filterMode = FilterMode.Point; previewTexture.Create();
            previewCamera.targetTexture = previewTexture; animalPreview.texture = previewTexture;
            yield return new WaitForSecondsRealtime(.08f);
        }
    }

    private void ApplyPreviewAppearance(float progress)
    {
        if (appearanceMaterial == null || previewRenderers == null || progress < .7f) return;
        if (!appearanceMaterialApplied)
        {
            foreach (Renderer renderer in previewRenderers)
            {
                if (renderer == null) continue;
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = appearanceMaterial;
                renderer.sharedMaterials = materials;
            }
            appearanceMaterialApplied = true;
        }

        float materialProgress = Mathf.Clamp01((progress - .7f) / .1f);
        Color tint = Color.Lerp(new Color(.12f, .11f, .10f, 1f), Color.white, materialProgress);
        var properties = new MaterialPropertyBlock();
        foreach (Renderer renderer in previewRenderers)
        {
            if (renderer == null) continue;
            renderer.GetPropertyBlock(properties);
            properties.SetColor(BaseColorId, tint);
            renderer.SetPropertyBlock(properties);
        }
    }

    private IEnumerator FadeMessageOut(float duration)
    {
        Color start = mainMessage.color; float elapsed = 0f;
        while (elapsed < duration) { elapsed += Time.unscaledDeltaTime; Color c = start; c.a = 1f - Mathf.Clamp01(elapsed / duration); mainMessage.color = c; yield return null; }
    }

    private IEnumerator FadeGroup(CanvasGroup group, float target, float duration)
    {
        float from = group.alpha, elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, target, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        group.alpha = target;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float elapsed = 0f; sceneGroup.alpha = from;
        while (elapsed < duration) { elapsed += Time.unscaledDeltaTime; sceneGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)); yield return null; }
        sceneGroup.alpha = to;
    }

    private static Image CreateImage(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false; return image;
    }

    private static Text CreateText(string name, Transform parent, string value, int size, Color color, Vector2 min, Vector2 max, TextAnchor align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text)); RectTransform rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Text text = go.GetComponent<Text>(); text.text = value; text.font = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold") ?? Resources.GetBuiltinResource<Font>("Arial.ttf"); text.fontSize = size; text.color = color; text.alignment = align; text.raycastTarget = false;
        return text;
    }

    private static void AddFrameLine(Transform parent, Vector2 min, Vector2 max, float thickness, Color color)
    {
        Image line = CreateImage("Technology Frame Trace", parent, min, max, color);
        if (Mathf.Abs(max.x - min.x) > Mathf.Abs(max.y - min.y)) { line.rectTransform.offsetMin = new Vector2(0f, -thickness * .5f); line.rectTransform.offsetMax = new Vector2(0f, thickness * .5f); }
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer; foreach (Transform child in root.transform) SetLayerRecursively(child.gameObject, layer);
    }
}
