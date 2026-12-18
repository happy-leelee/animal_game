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
    private Image technologyEdges;
    private Sprite panelFillBlue;
    private Sprite panelFillRed;
    private Sprite panelEdgesCyan;
    private Sprite panelEdgesRed;
    private Camera previewCamera;
    private RenderTexture previewTexture;
    private GameObject animalModel;
    private Renderer[] previewRenderers;
    private Material[][] originalPreviewMaterials;
    private Material appearanceMaterial;
    private Material flatPixelMaterial;
    private bool appearanceMaterialApplied;
    private bool hasAnimalPreview;
    private const float CheckMatchHoldDuration = 5f;
    private const float FailedResultHoldDuration = 5f;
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
        panelFillBlue = Resources.Load<Sprite>("UI/IdentificationPanel/PanelFillBlue");
        panelFillRed = Resources.Load<Sprite>("UI/IdentificationPanel/PanelFillRed");
        panelEdgesCyan = Resources.Load<Sprite>("UI/IdentificationPanel/PanelEdgesCyan");
        panelEdgesRed = Resources.Load<Sprite>("UI/IdentificationPanel/PanelEdgesRed");

        technologyPanel = CreateImage("Technology Panel Fill", root, Vector2.zero, Vector2.one, Color.white);
        technologyPanel.sprite = panelFillBlue;
        technologyPanel.type = Image.Type.Simple;
        technologyPanel.preserveAspect = false;
        technologyPanel.raycastTarget = false;
        technologyEdges = CreateImage("Technology Panel Edges", root, Vector2.zero, Vector2.one, Color.white);
        technologyEdges.sprite = panelEdgesCyan;
        technologyEdges.type = Image.Type.Simple;
        technologyEdges.preserveAspect = false;
        technologyEdges.raycastTarget = false;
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
        if (scene == "CheckMatch")
        {
            mainMessage.rectTransform.anchorMin = new Vector2(.25f, .78f);
            mainMessage.rectTransform.anchorMax = new Vector2(.75f, .90f);
            mainMessage.text = "수집 정보 확인 중...";
            animalName.text = AnimalIdentificationSession.DisplayName ?? "";
            animalPreview.gameObject.SetActive(hasAnimalPreview);
            animalName.gameObject.SetActive(true);
            yield return Fade(0f, 1f, .8f);
            yield return new WaitForSecondsRealtime(CheckMatchHoldDuration);
            yield return Fade(1f, 0f, .75f);
            SceneManager.LoadScene(AnimalIdentificationSession.IsCorrect ? "Results_correct" : "Results_failed");
        }
        else if (scene == "Results_correct")
        {
            mainMessage.text = "정보 매칭 성공!";
            animalPreview.gameObject.SetActive(false);
            animalName.gameObject.SetActive(false);
            yield return Fade(0f, 1f, .8f);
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
            // Return to the forest after each correct match. The discovery
            // progress UI starts the ending only when all four target animals
            // have been identified.
            SceneManager.LoadScene("Forest");
        }
        else if (scene == "Results_failed")
        {
            mainMessage.text = "정보 매칭 실패";
            animalPreview.gameObject.SetActive(false);
            animalName.gameObject.SetActive(false);
            yield return Fade(0f, 1f, .8f);
            float elapsed = 0f;
            float untilPulse = 0f;
            bool red = false;
            while (elapsed < FailedResultHoldDuration)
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
                        technologyPanel.sprite = red ? panelFillRed : panelFillBlue;
                        if (technologyEdges != null)
                            technologyEdges.sprite = red ? panelEdgesRed : panelEdgesCyan;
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
        if (revealScene)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader != null)
            {
                flatPixelMaterial = new Material(shader) { name = "Flat Pixel Reveal Material" };
                if (flatPixelMaterial.HasProperty(BaseColorId)) flatPixelMaterial.SetColor(BaseColorId, new Color(.38f, .35f, .31f, 1f));
            }
        }
        originalPreviewMaterials = new Material[previewRenderers.Length][];
        for (int rendererIndex = 0; rendererIndex < previewRenderers.Length; rendererIndex++)
        {
            Renderer renderer = previewRenderers[rendererIndex];
            if (renderer == null || !renderer.enabled) continue;
            originalPreviewMaterials[rendererIndex] = renderer.sharedMaterials;
            if (revealScene && flatPixelMaterial != null)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = flatPixelMaterial;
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
        if (previewRenderers == null || progress < .7f) return;
        if (!appearanceMaterialApplied)
        {
            for (int i = 0; i < previewRenderers.Length; i++)
            {
                Renderer renderer = previewRenderers[i];
                if (renderer == null) continue;
                Material[] original = originalPreviewMaterials != null && i < originalPreviewMaterials.Length
                    ? originalPreviewMaterials[i] : null;
                if (original != null && original.Length > 0)
                    renderer.sharedMaterials = original;
                else if (appearanceMaterial != null)
                    renderer.sharedMaterial = appearanceMaterial;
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

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer; foreach (Transform child in root.transform) SetLayerRecursively(child.gameObject, layer);
    }
}
