using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public static class WildlifeUI
    {
        private static Font builtinFont;

        public static Canvas EnsureCanvas()
        {
            Canvas canvas = null;
            Canvas[] canvases = Object.FindObjectsByType<Canvas>();
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].gameObject.name == "Persistent Observation Clock Canvas")
                    continue;
                canvas = canvases[i];
                break;
            }

            if (canvas == null)
            {
                GameObject canvasObject = new GameObject("Wildlife UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 20;
                CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;

            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.GetComponent<EventSystem>().sendNavigationEvents = false;
            eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static GameObject CreatePanel(Transform parent, string name, Vector2 size, Vector2 position, Color color, bool fullScreen = false)
        {
            GameObject panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(parent, false);
            RectTransform rect = panel.GetComponent<RectTransform>();
            if (fullScreen)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            else
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = size;
                rect.anchoredPosition = position;
            }

            Image image = panel.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return panel;
        }

        public static Text CreateText(Transform parent, string name, string value, int fontSize, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter, Vector2? size = null, Vector2? position = null)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size ?? new Vector2(700f, 80f);
            rect.anchoredPosition = position ?? Vector2.zero;

            Text text = textObject.GetComponent<Text>();
            if (builtinFont == null)
                builtinFont = Resources.Load<Font>("WildlifeSlice/NotoSansKR");
            if (builtinFont == null)
                builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtinFont == null)
                throw new System.InvalidOperationException("Unity's LegacyRuntime.ttf built-in font could not be loaded.");
            text.font = builtinFont;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Button CreateButton(Transform parent, string name, string label, Vector2 size, Vector2 position,
            UnityEngine.Events.UnityAction onClick, bool enabled = true)
        {
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;

            Image image = buttonObject.GetComponent<Image>();
            image.color = enabled ? new Color(0.08f, 0.22f, 0.29f, 0.98f) : new Color(0.12f, 0.16f, 0.19f, 0.96f);
            Button button = buttonObject.GetComponent<Button>();
            button.interactable = enabled;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(0.65f, 0.94f, 1f, 1f),
                pressedColor = new Color(0.45f, 0.78f, 0.9f, 1f),
                selectedColor = Color.white,
                disabledColor = Color.white,
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
            if (onClick != null)
                button.onClick.AddListener(onClick);

            Text labelText = CreateText(buttonObject.transform, "Label", label, 28,
                enabled ? new Color(0.72f, 0.97f, 1f) : new Color(0.48f, 0.55f, 0.58f), TextAnchor.MiddleCenter, size, Vector2.zero);
            return button;
        }
    }
}
