using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
internal static class EndingSequenceAssetInstaller
{
    private const string Folder = "Assets/Resources/EndingSequence";
    private const string SettingsPath = Folder + "/EndingSequenceSettings.asset";
    private const string UiPrefabPath = Folder + "/EndingSequenceUI.prefab";
    private static bool queued;

    static EndingSequenceAssetInstaller() { QueueInstall(); }

    private static void QueueInstall()
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += Install;
    }

    private static void Install()
    {
        queued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            QueueInstall();
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateFolder("Assets/Resources", "EndingSequence");
        }
        EndingSequenceSettings settings = AssetDatabase.LoadAssetAtPath<EndingSequenceSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<EndingSequenceSettings>();
            settings.displayFont = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Created editable EndingSequenceSettings at Resources/EndingSequence.");
        }
        else if (settings.displayFont == null)
        {
            settings.displayFont = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }
        CreateUiPrefabIfMissing(settings);
    }

    private static void CreateUiPrefabIfMissing(EndingSequenceSettings settings)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath) != null)
        {
            RepairUiPrefabRoot();
            return;
        }
        GameObject root = new GameObject("Ending Sequence UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(EndingSequencePrefabView));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        Stretch(rootRect);
        rootRect.localScale = Vector3.one;
        rootRect.localPosition = Vector3.zero;
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 2100;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;
        EndingSequencePrefabView view = root.GetComponent<EndingSequencePrefabView>();
        view.canvas = canvas;
        view.blackScreen = MakeImage("Finale Fade to Black", root.transform, Color.black);
        Stretch(view.blackScreen.rectTransform);
        view.blackScreen.raycastTarget = false;
        view.choiceGroup = MakeGroup("Editable Final Choice UI", root.transform);
        view.choicePanelFill = MakeImage("Cyan Panel Fill", view.choiceGroup.transform, Color.white);
        view.choicePanelFill.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelFillBlue");
        view.choicePanelEdges = MakeImage("Cyan Panel Edges", view.choiceGroup.transform, Color.white);
        view.choicePanelEdges.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelEdgesCyan");
        view.invitation = MakeText("Editable Ending Invitation", view.choiceGroup.transform, settings.invitation, 48, settings);
        view.invitation.rectTransform.anchorMin = new Vector2(.15f, .49f);
        view.invitation.rectTransform.anchorMax = new Vector2(.85f, .78f);
        view.invitation.rectTransform.offsetMin = view.invitation.rectTransform.offsetMax = Vector2.zero;
        view.yesButton = MakeOctagonalButton("Yes Choice", view.choiceGroup.transform, settings.yesText, settings);
        view.noButton = MakeOctagonalButton("No Choice", view.choiceGroup.transform, settings.noText, settings);
        view.choiceGroup.gameObject.SetActive(false);

        view.photoGroup = MakeGroup("Editable Final Photo UI", root.transform);
        Image shade = MakeImage("Photo Stage Shade", view.photoGroup.transform, new Color(0f, 0f, 0f, .84f));
        Stretch(shade.rectTransform);
        view.photoPanelFill = MakeImage("Photo Panel Fill", view.photoGroup.transform, Color.white);
        view.photoPanelFill.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelFillBlue");
        view.photoPanelEdges = MakeImage("Photo Panel Edges", view.photoGroup.transform, Color.white);
        view.photoPanelEdges.sprite = Resources.Load<Sprite>("UI/IdentificationPanel/PanelEdgesCyan");
        GameObject photoObject = new GameObject("Final Photo Preview", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        photoObject.transform.SetParent(view.photoGroup.transform, false);
        view.photoPreview = photoObject.GetComponent<RawImage>();
        view.photoPreview.raycastTarget = false;
        view.photoPreview.rectTransform.anchorMin = new Vector2(.08f, .2f);
        view.photoPreview.rectTransform.anchorMax = new Vector2(.76f, .88f);
        view.photoPreview.rectTransform.offsetMin = view.photoPreview.rectTransform.offsetMax = Vector2.zero;
        photoObject.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        view.photoCaption = MakeText("Editable Final Photo Caption", view.photoGroup.transform, settings.photoCaption, 38, settings);
        view.photoCaption.rectTransform.anchorMin = new Vector2(.08f, .08f);
        view.photoCaption.rectTransform.anchorMax = new Vector2(.76f, .17f);
        view.photoCaption.rectTransform.offsetMin = view.photoCaption.rectTransform.offsetMax = Vector2.zero;
        view.saveButton = MakeOctagonalButton("Editable Save Photo Button", view.photoGroup.transform, settings.saveText, settings);
        view.saveButton.GetComponent<RectTransform>().anchorMin = new Vector2(.80f, .46f);
        view.saveButton.GetComponent<RectTransform>().anchorMax = new Vector2(.96f, .56f);
        view.saveButton.GetComponent<RectTransform>().offsetMin = view.saveButton.GetComponent<RectTransform>().offsetMax = Vector2.zero;
        view.photoStatus = MakeText("Editable Photo Export Status", view.photoGroup.transform, "", 17, settings);
        view.photoStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
        view.photoStatus.rectTransform.anchorMin = new Vector2(.79f, .22f);
        view.photoStatus.rectTransform.anchorMax = new Vector2(.97f, .42f);
        view.photoStatus.rectTransform.offsetMin = view.photoStatus.rectTransform.offsetMax = Vector2.zero;
        view.photoGroup.gameObject.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, UiPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Created editable ending UI prefab at Resources/EndingSequence/EndingSequenceUI.prefab.");
    }

    private static void RepairUiPrefabRoot()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(UiPrefabPath);
        if (root == null) return;
        RectTransform rect = root.GetComponent<RectTransform>();
        if (rect != null)
        {
            Stretch(rect);
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
        }
        Canvas canvas = root.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 2100;
        }
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
        }
        bool repairedGraphics = false;
        foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic == null || graphic.GetComponent<CanvasRenderer>() != null) continue;
            graphic.gameObject.AddComponent<CanvasRenderer>();
            repairedGraphics = true;
        }
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            if (button == null || button.targetGraphic != null) continue;
            Graphic target = button.GetComponent<Graphic>();
            if (target != null) button.targetGraphic = target;
            repairedGraphics = true;
        }
        PrefabUtility.SaveAsPrefabAsset(root, UiPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log(repairedGraphics ? "Repaired ending UI prefab graphics and CanvasRenderers." : "Repaired ending UI prefab root transform.");
    }

    private static Button MakeOctagonalButton(string name, Transform parent, string label, EndingSequenceSettings settings)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(OctagonalProgressGraphic), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(name == "Yes Choice" ? -190f : 190f, -125f);
        rect.sizeDelta = settings.choiceButtonSize;
        OctagonalProgressGraphic graphic = buttonObject.GetComponent<OctagonalProgressGraphic>();
        graphic.color = settings.buttonColor;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = graphic;
        ColorBlock colors = button.colors;
        colors.normalColor = settings.buttonColor;
        colors.highlightedColor = settings.buttonHighlight;
        colors.pressedColor = settings.buttonHighlight;
        button.colors = colors;
        Text text = MakeText("Editable Button Label", buttonObject.transform, label, 34, settings);
        Stretch(text.rectTransform);
        return button;
    }

    private static CanvasGroup MakeGroup(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect);
        CanvasGroup group = obj.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text MakeText(string name, Transform parent, string value, int size, EndingSequenceSettings settings)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Text text = obj.GetComponent<Text>();
        text.font = settings.displayFont != null ? settings.displayFont : Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = value;
        text.fontSize = size;
        text.color = settings.textColor;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

}
