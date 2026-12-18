using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Camera))]
public sealed class BinocularObservation : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static bool IsCapturePaused { get; private set; }
    public static string FocusedSpeciesId { get; private set; }

    [SerializeField, Min(1f)] private float observationRange = 42f;
    [SerializeField, Min(.2f)] private float focusSeconds = 2.2f;
    [SerializeField, Min(.1f)] private float repeatObservationDelay = 5f;
    [SerializeField, Range(8f, 40f)] private float binocularFieldOfView = 22f;
    [SerializeField, Min(.1f)] private float doubleClickWindow = .38f;

    private Camera viewCamera;
    private Canvas scopeCanvas;
    private GameObject scopeRoot;
    private RawImage vignette;
    private Text alertText;
    private Text targetText;
    private Text reticleText;
    private RectTransform reticleRect;
    private Vector2 reticleScreenPosition;
    private Image focusFill;
    private readonly Dictionary<Revealable, Vector3> lastPositions = new Dictionary<Revealable, Vector3>();
    private readonly Dictionary<Revealable, Renderer[]> rendererCache = new Dictionary<Revealable, Renderer[]>();
    private Revealable target;
    private float targetDwell;
    private float desiredFov;
    private float fovBeforeBinocular = 68f;
    private float nextScanAt;
    private float nextMotionSample;
    private float latestMovement;
    private string motionSpeciesId;
    private ExplorerCamera explorerCamera;
    private bool returnToThirdPerson;
    private Revealable[] tracked = new Revealable[0];
    private float refreshAt;
    private Canvas captureCanvas;
    private GameObject captureRoot;
    private RawImage captureFrame;
    private Text captureCountdown;
    private Coroutine captureRoutine;
    private Texture2D capturedTexture;
    private float timeScaleBeforeCapture = 1f;
    private Image captureFlash;
    private CanvasGroup captureCanvasGroup;
    private RectTransform captureRootRect;
    private RectTransform captureFrameRect;
    private Text photoSavedLabel;
    private float lastScopeClickAt = -1f;

    private void Awake()
    {
        viewCamera = GetComponent<Camera>();
        explorerCamera = GetComponent<ExplorerCamera>();
        BuildScope();
        BuildCaptureOverlay();
    }

    private void Update()
    {
        if (IsCapturePaused) return;
        if (OpeningCutscene.IsPlaying || EndingSequenceState.IsActive || ObservationUI.IsOpen || FieldObservationUI.IsOpen ||
            FieldEvidenceBook.IsOpen || ExplorerHud.IsExpanded || FieldGuideExperienceUI.IsOpen || FieldGuidePresentation.IsGuideOpen)
        {
            if (IsActive) SetActive(false);
            if (alertText != null) alertText.gameObject.SetActive(false);
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (!IsActive)
        {
            bool pointerOnUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!pointerOnUi && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetActive(true);
                lastScopeClickAt = -1f;
                UpdateMotionAlert();
                return;
            }
            UpdateMotionAlert();
            return;
        }
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;
        if (mouse != null && mouse.rightButton.wasPressedThisFrame)
        {
            SetActive(false);
            UpdateMotionAlert();
            return;
        }

        UpdateMotionAlert();
        UpdateReticlePosition(mouse);
        if (mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > .01f)
            desiredFov = Mathf.Clamp(desiredFov - mouse.scroll.ReadValue().y * .55f, 8f, 30f);
        Revealable nextTarget = FindCenteredTarget();
        if (explorerCamera != null) explorerCamera.SetBinocularTrackedTarget(nextTarget != null ? nextTarget.transform : null);
        if (nextTarget != target) targetDwell = 0f;
        target = nextTarget;
        FocusedSpeciesId = target != null ? target.RevealId : null;
        if (reticleText != null)
        {
            reticleText.text = "+";
            reticleText.fontSize = target != null ? 34 : 28;
            reticleText.color = target != null ? new Color(1f, .83f, .47f) : new Color(.97f, .93f, .82f);
        }
        bool capturePressed = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            capturePressed = lastScopeClickAt >= 0f && Time.unscaledTime - lastScopeClickAt <= doubleClickWindow;
            lastScopeClickAt = Time.unscaledTime;
        }
        if (target != null && capturePressed)
        {
            string focusedId = target.RevealId;
            Vector3 focusedPosition = target.transform.position;
            if (Time.unscaledTime >= nextScanAt)
            {
                CaptureTarget(target);
                nextScanAt = Time.unscaledTime + repeatObservationDelay;
            }
            if (alertText != null) alertText.gameObject.SetActive(false);
            if (captureRoutine == null)
                captureRoutine = StartCoroutine(CaptureAndOpenFieldNotes(focusedId, focusedPosition));
            return;
        }
        if (target == null)
        {
            targetDwell = 0f;
            targetText.text = capturePressed ? "촬영할 생물이 없습니다 · 십자선을 생물에 맞춰 주세요" : "생물의 중심에 조준점을 맞춰 보세요  ·  휠 확대";
            focusFill.fillAmount = 0f;
            return;
        }

        targetText.text = "대상 포착 · 십자선 추적 중  ·  더블클릭 / 스페이스 촬영";
        targetDwell += Time.unscaledDeltaTime;
        focusFill.fillAmount = Mathf.Clamp01(targetDwell / focusSeconds);
        if (targetDwell >= focusSeconds && Time.unscaledTime >= nextScanAt)
        {
            CaptureTarget(target);
            nextScanAt = Time.unscaledTime + repeatObservationDelay;
            targetDwell = 0f;
        }
    }

    private void LateUpdate()
    {
        if (IsActive && viewCamera != null) viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, desiredFov, Time.unscaledDeltaTime * 8f);
    }

    private void UpdateMotionAlert()
    {
        if (Time.unscaledTime < nextMotionSample) return;
        float delta = Mathf.Max(.05f, Time.unscaledTime - nextMotionSample + .35f);
        nextMotionSample = Time.unscaledTime + .35f;
        if (Time.unscaledTime >= refreshAt)
        {
            tracked = FindObjectsByType<Revealable>();
            rendererCache.Clear();
            refreshAt = Time.unscaledTime + 2f;
        }

        latestMovement = 0f;
        motionSpeciesId = null;
        foreach (Revealable item in tracked)
        {
            if (item == null || item.IsRevealed) continue;
            Vector3 position = item.transform.position;
            Vector3 previous;
            if (lastPositions.TryGetValue(item, out previous))
            {
                float speed = Vector3.Distance(position, previous) / delta;
                Vector3 to = position - transform.position;
                if (speed > latestMovement && to.magnitude < observationRange && Vector3.Dot(transform.forward, to.normalized) > .35f)
                {
                    latestMovement = speed;
                    motionSpeciesId = item.RevealId;
                }
            }
            lastPositions[item] = position;
        }

        Revealable movingTarget = !string.IsNullOrEmpty(motionSpeciesId)
            ? System.Array.Find(tracked, item => item != null && item.RevealId == motionSpeciesId) : null;
        Vector3 motionViewport = movingTarget != null ? viewCamera.WorldToViewportPoint(GetTargetPoint(movingTarget)) : Vector3.zero;
        bool movingVisible = latestMovement > .32f && movingTarget != null && motionViewport.z > 0f &&
            motionViewport.x >= 0f && motionViewport.x <= 1f && motionViewport.y >= 0f && motionViewport.y <= 1f;
        alertText.gameObject.SetActive(true);
        // Keep the original top-center guidance visible when no moving animal is detected.
        if (movingVisible)
            alertText.text = "● 움직임 포착  ·  좌클릭: 쌍안경 열기";
        else if (IsActive)
            alertText.text = "조준점을 생물에 맞추세요  ·  스페이스바: 촬영  ·  우클릭: 종료";
        else
            alertText.text = "마우스: 시점 조작  ·  움직임 포착 시 좌클릭: 쌍안경";
        alertText.color = movingVisible ? new Color(1f, .83f, .47f) : new Color(.97f, .91f, .77f);
    }

    private Vector3 GetTargetPoint(Revealable item)
    {
        if (item == null) return transform.position;
        if (!rendererCache.TryGetValue(item, out Renderer[] renderers))
        {
            renderers = item.GetComponentsInChildren<Renderer>();
            rendererCache[item] = renderers;
        }
        Bounds bounds = default;
        bool hasBounds = false;
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return hasBounds ? bounds.center : item.transform.position;
    }
    private Revealable FindCenteredTarget()
    {
        if (target != null && !target.IsRevealed)
        {
            Vector3 trackedPoint = GetTargetPoint(target);
            float trackedDistance = Vector3.Distance(trackedPoint, transform.position);
            Vector3 trackedViewport = viewCamera.WorldToViewportPoint(trackedPoint);
            if (trackedDistance <= observationRange && trackedViewport.z > 0f &&
                trackedViewport.x >= 0f && trackedViewport.x <= 1f && trackedViewport.y >= 0f && trackedViewport.y <= 1f)
                return target;
        }
        if (Time.unscaledTime >= refreshAt)
        {
            tracked = FindObjectsByType<Revealable>();
            rendererCache.Clear();
            refreshAt = Time.unscaledTime + 2f;
        }
        Revealable best = null;
        float bestDistance = 84f;
        foreach (Revealable item in tracked)
        {
            if (item == null || item.IsRevealed || string.IsNullOrWhiteSpace(item.RevealId)) continue;
            Vector3 delta = GetTargetPoint(item) - transform.position;
            float distance = delta.magnitude;
            if (distance > observationRange || distance < .5f) continue;
            Vector3 viewport = viewCamera.WorldToViewportPoint(GetTargetPoint(item));
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) continue;
            Vector2 screenPoint = viewCamera.WorldToScreenPoint(GetTargetPoint(item));
            float pointerDistance = Vector2.Distance(screenPoint, reticleScreenPosition);
            if (pointerDistance < bestDistance) { bestDistance = pointerDistance; best = item; }
        }
        return best;
    }

    private void UpdateReticlePosition(Mouse mouse)
    {
        if (reticleRect == null || mouse == null) return;
        if (reticleScreenPosition == Vector2.zero)
            reticleScreenPosition = new Vector2(Screen.width * .5f, Screen.height * .5f);
        Vector2 delta = mouse.delta.ReadValue();
        reticleScreenPosition += delta;
        reticleScreenPosition.x = Mathf.Clamp(reticleScreenPosition.x, 28f, Screen.width - 28f);
        reticleScreenPosition.y = Mathf.Clamp(reticleScreenPosition.y, 28f, Screen.height - 28f);
        reticleRect.position = reticleScreenPosition;
    }

    private void CaptureTarget(Revealable item)
    {
        if (item == null || string.IsNullOrWhiteSpace(item.RevealId)) return;
        bool moving = latestMovement > .32f && motionSpeciesId == item.RevealId;
        ObservationKind kind = moving ? ObservationKind.Behavior : ObservationKind.Visual;
        string note = moving ? "쌍안경으로 이동 경로와 속도 변화를 확인했습니다." : string.Empty;
        ObservationDatabase.Instance?.SaveFieldNote(item.RevealId, "미확인 생물 표본", kind, item.transform.position, note,
            moving ? "움직임" : "실루엣", moving ? "행동 관찰" : "색 대비");
        FieldGuideExperienceUI.RecordFieldObservation(item.RevealId, kind, note, item.transform.position);
        ExplorerHud.ReportEvidence(moving ? "움직임과 이동 행동을 기록했습니다" : "쌍안경 관찰 정보를 기록했습니다");
        targetText.text = moving ? "움직임 관찰 기록됨" : "형태 관찰 기록됨";
    }

    private IEnumerator CaptureAndOpenFieldNotes(string speciesId, Vector3 worldPosition)
    {
        IsCapturePaused = true;
        timeScaleBeforeCapture = Time.timeScale;
        Time.timeScale = 0f;
        if (captureRootRect != null) Stretch(captureRootRect);
        if (captureFrameRect != null) Stretch(captureFrameRect);
        if (photoSavedLabel != null) photoSavedLabel.gameObject.SetActive(false);
        yield return new WaitForEndOfFrame();

        bool savedPhoto = false;
        try
        {
            capturedTexture = ScreenCapture.CaptureScreenshotAsTexture();
            if (capturedTexture != null) savedPhoto = FieldEvidenceBook.SaveCapturedImage(capturedTexture, speciesId);
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("Could not capture binocular frame: " + exception.Message);
        }


        SetActive(false);
        if (alertText != null) alertText.gameObject.SetActive(false);
        if (captureFrame != null && capturedTexture != null)
        {
            captureFrame.texture = capturedTexture;
            captureFrame.color = Color.white;
        }
        if (captureCanvas != null)
        {
            captureCanvas.gameObject.SetActive(true);
            if (captureCanvasGroup != null) captureCanvasGroup.alpha = 1f;
        }
        if (captureFlash != null)
        {
            captureFlash.gameObject.SetActive(true);
            captureFlash.color = new Color(0f, 0f, 0f, .92f);
            yield return new WaitForSecondsRealtime(.045f);
            captureFlash.color = new Color(1f, 1f, 1f, .96f);
            float flashStart = Time.unscaledTime;
            while (Time.unscaledTime - flashStart < .15f)
            {
                Color flashColor = captureFlash.color;
                flashColor.a = Mathf.Lerp(.96f, 0f, (Time.unscaledTime - flashStart) / .15f);
                captureFlash.color = flashColor;
                yield return null;
            }
            captureFlash.gameObject.SetActive(false);
        }
        yield return AnimatePhotoToCorner(savedPhoto);
        if (!FieldObservationUI.IsOpen)
            FieldObservationUI.OpenFor(speciesId, worldPosition);

        float endTime = Time.unscaledTime + 3f;
        while (Time.unscaledTime < endTime)
        {
            if (captureCountdown != null)
                captureCountdown.text = "관찰 화면 고정  ·  " + Mathf.CeilToInt(endTime - Time.unscaledTime) + "초";
            yield return null;
        }

        if (captureCanvasGroup != null)
        {
            float fadeStart = Time.unscaledTime;
            while (Time.unscaledTime - fadeStart < .22f)
            {
                captureCanvasGroup.alpha = 1f - Mathf.Clamp01((Time.unscaledTime - fadeStart) / .22f);
                yield return null;
            }
        }

        if (captureFrame != null) captureFrame.texture = null;
        if (capturedTexture != null)
        {
            Destroy(capturedTexture);
            capturedTexture = null;
        }
        if (captureCanvas != null) captureCanvas.gameObject.SetActive(false);
        Time.timeScale = timeScaleBeforeCapture;
        IsCapturePaused = false;
        captureRoutine = null;
    }

    private void BuildCaptureOverlay()
    {
        GameObject canvasObject = new GameObject("Binocular Capture Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        captureCanvas = canvasObject.GetComponent<Canvas>();
        captureCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        captureCanvas.sortingOrder = 950;
        captureCanvasGroup = canvasObject.AddComponent<CanvasGroup>();
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        captureRoot = new GameObject("Frozen Observation Frame", typeof(RectTransform), typeof(Image));
        RectTransform root = captureRoot.GetComponent<RectTransform>();
        captureRootRect = root;
        root.SetParent(canvasObject.transform, false);
        Stretch(root);
        captureRoot.GetComponent<Image>().color = Color.white;

        GameObject imageObject = new GameObject("Captured Binocular Image", typeof(RectTransform), typeof(RawImage));
        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.SetParent(root, false);
        Stretch(imageRect);
        captureFrameRect = imageRect;
        captureFrame = imageObject.GetComponent<RawImage>();
        captureFrame.raycastTarget = true;

        GameObject topBand = new GameObject("Capture Header Band", typeof(RectTransform), typeof(Image));
        RectTransform topRect = topBand.GetComponent<RectTransform>();
        topRect.SetParent(root, false);
        topRect.anchorMin = new Vector2(0f, .88f);
        topRect.anchorMax = Vector2.one;
        topRect.offsetMin = topRect.offsetMax = Vector2.zero;
        topBand.GetComponent<Image>().color = new Color(.015f, .025f, .024f, .76f);
        captureCountdown = MakeText(topRect, "Capture Countdown", "관찰 화면 고정  ·  3초", 20, new Vector2(.04f, .08f), new Vector2(.96f, .92f), TextAnchor.MiddleCenter);

        GameObject bottomBand = new GameObject("Capture Hint Band", typeof(RectTransform), typeof(Image));
        RectTransform bottomRect = bottomBand.GetComponent<RectTransform>();
        bottomRect.SetParent(root, false);
        bottomRect.anchorMin = Vector2.zero;
        bottomRect.anchorMax = new Vector2(1f, .16f);
        bottomRect.offsetMin = bottomRect.offsetMax = Vector2.zero;
        bottomBand.GetComponent<Image>().color = new Color(.015f, .025f, .024f, .72f);
        MakeText(bottomRect, "Capture Hint", "실루엣 · 색 대비 · 몸의 무늬와 움직임을 살펴보세요  ·  더블클릭 / 스페이스 촬영", 17, new Vector2(.04f, .1f), new Vector2(.96f, .9f), TextAnchor.MiddleCenter);
        GameObject flashObject = new GameObject("Camera Shutter Flash", typeof(RectTransform), typeof(Image));
        RectTransform flashRect = flashObject.GetComponent<RectTransform>();
        flashRect.SetParent(root, false); Stretch(flashRect);
        captureFlash = flashObject.GetComponent<Image>();
        captureFlash.color = Color.clear; captureFlash.raycastTarget = false; captureFlash.gameObject.SetActive(false);

        photoSavedLabel = MakeText(canvasObject.transform, "Photo Saved Label", "저장되었습니다", 17,
            new Vector2(.285f, .075f), new Vector2(.47f, .14f), TextAnchor.MiddleLeft);
        photoSavedLabel.fontStyle = FontStyle.Bold;
        photoSavedLabel.color = Color.white;
        photoSavedLabel.gameObject.SetActive(false);

        canvasObject.SetActive(false);
    }

    private void SetActive(bool active)
    {
        if (active && explorerCamera != null)
        {
            returnToThirdPerson = explorerCamera.IsThirdPerson;
            if (viewCamera != null) fovBeforeBinocular = viewCamera.fieldOfView;
            if (returnToThirdPerson) explorerCamera.SetThirdPerson(false);
        }
        else if (active && viewCamera != null)
        {
            fovBeforeBinocular = viewCamera.fieldOfView;
        }

        IsActive = active;
        if (!active && explorerCamera != null) explorerCamera.SetBinocularTrackedTarget(null);
        if (!active) FocusedSpeciesId = null;
        if (active) desiredFov = binocularFieldOfView;
        if (active) reticleScreenPosition = new Vector2(Screen.width * .5f, Screen.height * .5f);
        if (scopeRoot != null) scopeRoot.SetActive(active);
        if (active && alertText != null) alertText.gameObject.SetActive(true);
        if (explorerCamera != null) explorerCamera.SetBinocularAiming(active);
        if (!active && explorerCamera != null && returnToThirdPerson)
        {
            explorerCamera.SetThirdPerson(true);
            returnToThirdPerson = false;
        }
        if (!active)
        {
            desiredFov = fovBeforeBinocular;
            if (viewCamera != null) viewCamera.fieldOfView = fovBeforeBinocular;
        }
        target = null; targetDwell = 0f;
    }

    private IEnumerator AnimatePhotoToCorner(bool saved)
    {
        if (captureRootRect == null || captureFrameRect == null) yield break;
        Transform headerBand = captureRootRect.Find("Capture Header Band");
        Transform hintBand = captureRootRect.Find("Capture Hint Band");
        if (headerBand != null) headerBand.gameObject.SetActive(false);
        if (hintBand != null) hintBand.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(.12f);
        Vector2 targetMin = new Vector2(.035f, .065f);
        Vector2 targetMax = new Vector2(.275f, .305f);
        float elapsed = 0f;
        const float duration = .28f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            captureRootRect.anchorMin = Vector2.Lerp(Vector2.zero, targetMin, t);
            captureRootRect.anchorMax = Vector2.Lerp(Vector2.one, targetMax, t);
            captureFrameRect.offsetMin = Vector2.Lerp(Vector2.zero, new Vector2(10f, 10f), t);
            captureFrameRect.offsetMax = Vector2.Lerp(Vector2.zero, new Vector2(-10f, -10f), t);
            yield return null;
        }
        captureRootRect.anchorMin = targetMin;
        captureRootRect.anchorMax = targetMax;
        captureFrameRect.offsetMin = new Vector2(10f, 10f);
        captureFrameRect.offsetMax = new Vector2(-10f, -10f);
        if (photoSavedLabel != null)
        {
            photoSavedLabel.text = saved ? "저장되었습니다" : "촬영되었지만 저장에 실패했습니다";
            photoSavedLabel.gameObject.SetActive(true);
        }
    }

    private void BuildScope()
    {
        GameObject canvasObject = new GameObject("Binocular Scope Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        scopeCanvas = canvasObject.GetComponent<Canvas>(); scopeCanvas.renderMode = RenderMode.ScreenSpaceOverlay; scopeCanvas.sortingOrder = 900;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
        scopeRoot = new GameObject("Binocular Scope Overlay", typeof(RectTransform));
        RectTransform root = scopeRoot.GetComponent<RectTransform>(); root.SetParent(canvasObject.transform, false); Stretch(root);
        GameObject mask = new GameObject("Rounded binocular vignette", typeof(RectTransform), typeof(RawImage));
        RectTransform maskRect = mask.GetComponent<RectTransform>(); maskRect.SetParent(root, false); Stretch(maskRect);
        vignette = mask.GetComponent<RawImage>(); vignette.texture = BuildVignette(); vignette.raycastTarget = false;
        alertText = MakeText(canvasObject.transform, "Motion Alert", "", 20, new Vector2(.08f,.86f), new Vector2(.92f,.94f), TextAnchor.MiddleCenter);
        alertText.gameObject.SetActive(false);
        targetText = MakeText(root, "Target Status", "생물 표본을 찾는 중", 16, new Vector2(.20f,.15f), new Vector2(.80f,.20f), TextAnchor.MiddleCenter);
        reticleText = MakeText(root, "Scope Reticle", "+", 28, new Vector2(.485f,.48f), new Vector2(.515f,.52f), TextAnchor.MiddleCenter);
        reticleRect = reticleText.rectTransform;
        MakeText(root, "Scope Compass", "─     N        ·        E        ·        S        ·        W     ─", 13, new Vector2(.28f,.96f), new Vector2(.72f,.995f), TextAnchor.MiddleCenter);
        MakeText(root, "Left Range Marks", "⌜\n│\n│\n⌞", 20, new Vector2(.055f,.38f), new Vector2(.09f,.62f), TextAnchor.MiddleCenter);
        MakeText(root, "Right Range Marks", "⌝\n│\n│\n⌟", 20, new Vector2(.91f,.38f), new Vector2(.945f,.62f), TextAnchor.MiddleCenter);
        GameObject bar = new GameObject("Focus Meter", typeof(RectTransform), typeof(Image));
        RectTransform barRect = bar.GetComponent<RectTransform>(); barRect.SetParent(root,false); barRect.anchorMin = new Vector2(.40f,.105f); barRect.anchorMax = new Vector2(.60f,.115f); barRect.offsetMin=barRect.offsetMax=Vector2.zero;
        bar.GetComponent<Image>().color = new Color(1f,1f,1f,.26f);
        GameObject fill = new GameObject("Focus Fill", typeof(RectTransform), typeof(Image));
        RectTransform fillRect=fill.GetComponent<RectTransform>();fillRect.SetParent(barRect,false);Stretch(fillRect);focusFill=fill.GetComponent<Image>();focusFill.color=new Color(.87f,.75f,.42f,.95f);focusFill.type=Image.Type.Filled;focusFill.fillMethod=Image.FillMethod.Horizontal;focusFill.fillAmount=0;
        scopeRoot.SetActive(false);
    }

    private static Texture2D BuildVignette()
    {
        const int size=512;Texture2D texture=new Texture2D(size,size,TextureFormat.RGBA32,false);texture.name="Binocular oval vignette";texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float dx=(x-size*.5f)/(size*.49f),dy=(y-size*.5f)/(size*.43f);float radius=Mathf.Sqrt(dx*dx+dy*dy);
            float edge=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.78f,1.03f,radius));
            float alpha=Mathf.Lerp(.015f,1f,edge);
            texture.SetPixel(x,y,new Color(.005f,.009f,.008f,alpha));
        }
        texture.Apply(false,true);return texture;
    }

    private static Text MakeText(Transform parent,string name,string value,int size,Vector2 min,Vector2 max,TextAnchor anchor)
    {
        GameObject go=new GameObject(name,typeof(RectTransform),typeof(Text));RectTransform rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;
        Text text=go.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.text=value;text.fontSize=size;text.color=new Color(.97f,.93f,.82f);text.alignment=anchor;text.raycastTarget=false;return text;
    }

    private static void Stretch(RectTransform rect){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;}

    private void OnDisable()
    {
        if (captureRoutine != null) StopCoroutine(captureRoutine);
        captureRoutine = null;
        if (IsCapturePaused)
        {
            Time.timeScale = timeScaleBeforeCapture;
            IsCapturePaused = false;
        }
        if (captureCanvas != null) captureCanvas.gameObject.SetActive(false);
        if (capturedTexture != null) { Destroy(capturedTexture); capturedTexture = null; }
        if (IsActive) SetActive(false);
    }
    private void OnDestroy()
    {
        if (scopeCanvas != null) Destroy(scopeCanvas.gameObject);
        if (captureCanvas != null) Destroy(captureCanvas.gameObject);
        if (vignette != null && vignette.texture != null) Destroy(vignette.texture);
    }
}



