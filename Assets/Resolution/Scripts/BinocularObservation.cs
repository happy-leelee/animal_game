using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Camera))]
public sealed class BinocularObservation : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static bool IsCapturePaused { get; private set; }

    [SerializeField, Min(1f)] private float observationRange = 42f;
    [SerializeField, Min(.2f)] private float focusSeconds = 2.2f;
    [SerializeField, Min(.1f)] private float repeatObservationDelay = 5f;
    [SerializeField, Range(8f, 40f)] private float binocularFieldOfView = 22f;

    private Camera viewCamera;
    private Canvas scopeCanvas;
    private GameObject scopeRoot;
    private RawImage vignette;
    private Text alertText;
    private Text targetText;
    private Image focusFill;
    private readonly Dictionary<Revealable, Vector3> lastPositions = new Dictionary<Revealable, Vector3>();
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
            FieldEvidenceBook.IsOpen || ExplorerHud.IsExpanded || FieldGuideExperienceUI.IsOpen)
        {
            if (IsActive) SetActive(false);
            if (alertText != null) alertText.gameObject.SetActive(false);
            return;
        }
        if (alertText != null && !alertText.gameObject.activeSelf) alertText.gameObject.SetActive(true);

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.bKey.wasPressedThisFrame) SetActive(!IsActive);
        if (!IsActive) { UpdateMotionAlert(); return; }

        UpdateMotionAlert();
        Mouse mouse = Mouse.current;
        if (mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > .01f)
            desiredFov = Mathf.Clamp(desiredFov - mouse.scroll.ReadValue().y * .55f, 8f, 30f);
        Revealable nextTarget = FindCenteredTarget();
        if (nextTarget != target) targetDwell = 0f;
        target = nextTarget;
        if (target != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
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
            targetText.text = "생물의 중심에 조준점을 맞춰 보세요  ·  휠 확대";
            focusFill.fillAmount = 0f;
            return;
        }

        targetText.text = "미확인 생물 표본 · 초점을 맞추는 중  ·  좌클릭하여 기록";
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
            tracked = FindObjectsByType<Revealable>(FindObjectsSortMode.None);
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

        bool movingVisible = latestMovement > .32f;
        alertText.text = movingVisible ? "●  움직임 감지  ·  B 쌍안경으로 살펴보기" : (IsActive ? "관찰 중  ·  움직임이 보이면 표시됩니다" : "B  쌍안경 관찰");
        alertText.color = movingVisible ? new Color(1f, .83f, .47f) : new Color(.97f, .91f, .77f);
    }

    private Revealable FindCenteredTarget()
    {
        if (Time.unscaledTime >= refreshAt)
        {
            tracked = FindObjectsByType<Revealable>(FindObjectsSortMode.None);
            refreshAt = Time.unscaledTime + 2f;
        }
        Revealable best = null;
        float bestAngle = 4.5f;
        foreach (Revealable item in tracked)
        {
            if (item == null || item.IsRevealed || string.IsNullOrWhiteSpace(item.RevealId)) continue;
            Vector3 delta = item.transform.position - transform.position;
            float distance = delta.magnitude;
            if (distance > observationRange || distance < .5f) continue;
            Vector3 viewport = viewCamera.WorldToViewportPoint(item.transform.position);
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) continue;
            float angularOffset = Vector2.Distance(new Vector2(viewport.x, viewport.y), new Vector2(.5f, .5f)) * 100f;
            if (angularOffset < bestAngle) { bestAngle = angularOffset; best = item; }
        }
        return best;
    }

    private void CaptureTarget(Revealable item)
    {
        if (item == null || string.IsNullOrWhiteSpace(item.RevealId)) return;
        bool moving = latestMovement > .32f && motionSpeciesId == item.RevealId;
        ObservationKind kind = moving ? ObservationKind.Behavior : ObservationKind.Visual;
        string note = moving ? "쌍안경으로 이동 경로와 속도 변화를 확인했습니다." : "쌍안경으로 실루엣과 몸의 색 대비를 관찰했습니다.";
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
        yield return new WaitForEndOfFrame();

        try
        {
            capturedTexture = ScreenCapture.CaptureScreenshotAsTexture();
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
        if (captureCanvas != null) captureCanvas.gameObject.SetActive(true);
        if (!FieldObservationUI.IsOpen)
            FieldObservationUI.OpenFor(speciesId, worldPosition);

        float endTime = Time.unscaledTime + 3f;
        while (Time.unscaledTime < endTime)
        {
            if (captureCountdown != null)
                captureCountdown.text = "관찰 화면 고정  ·  " + Mathf.CeilToInt(endTime - Time.unscaledTime) + "초";
            yield return null;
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
        captureCanvas.sortingOrder = -10;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        captureRoot = new GameObject("Frozen Observation Frame", typeof(RectTransform), typeof(Image));
        RectTransform root = captureRoot.GetComponent<RectTransform>();
        root.SetParent(canvasObject.transform, false);
        Stretch(root);
        captureRoot.GetComponent<Image>().color = Color.black;

        GameObject imageObject = new GameObject("Captured Binocular Image", typeof(RectTransform), typeof(RawImage));
        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.SetParent(root, false);
        Stretch(imageRect);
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
        MakeText(bottomRect, "Capture Hint", "실루엣 · 색 대비 · 몸의 무늬와 움직임을 살펴보세요", 17, new Vector2(.04f, .1f), new Vector2(.96f, .9f), TextAnchor.MiddleCenter);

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
        if (active) desiredFov = binocularFieldOfView;
        if (scopeRoot != null) scopeRoot.SetActive(active);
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
        alertText = MakeText(canvasObject.transform, "Motion Alert", "B  쌍안경 관찰", 20, new Vector2(.08f,.86f), new Vector2(.92f,.94f), TextAnchor.MiddleCenter);
        targetText = MakeText(root, "Target Status", "생물 표본을 찾는 중", 16, new Vector2(.20f,.15f), new Vector2(.80f,.20f), TextAnchor.MiddleCenter);
        MakeText(root, "Scope Reticle", "＋", 28, new Vector2(.485f,.48f), new Vector2(.515f,.52f), TextAnchor.MiddleCenter);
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
            float alpha=radius>1f?.98f:radius>.88f?Mathf.InverseLerp(.88f,1f,radius)*.97f:Mathf.InverseLerp(.72f,.92f,radius)*.13f;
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
