using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class LabBookInteraction : WorldClickable
    {
        [Serializable] private sealed class EncyclopediaDatabase { public EncyclopediaEntry[] entries; }
        [Serializable] private sealed class EncyclopediaEntry
        {
            public string speciesName;
            public string classification;
            public string colors;
            public string size;
            public string activityTime;
            public string habitat;
            public string trace;
            public string distinctiveBehavior;
        }

        private static readonly string[] SearchTerms =
        {
            "bird", "birds", "새", "조류", "포유류", "동고비", "너구리", "오소리", "딱새", "박새",
            "오색딱다구리", "물총새", "왜가리", "괭이갈매기", "주행성", "야행성", "큰 나무", "덤불",
            "땅속 굴", "물가", "해안", "울음소리", "발가락", "색깔", "크기", "사는 곳", "흔적", "행동"
        };

        private GameObject overlay;
        private InputField searchInput;
        private Text resultsText;
        private RectTransform resultsContent;
        private Transform suggestionsRoot;
        private readonly List<GameObject> suggestionObjects = new List<GameObject>();
        private EncyclopediaEntry[] entries = Array.Empty<EncyclopediaEntry>();
        private bool initialized;

        private void Start()
        {
            LoadDatabase();
            Canvas canvas = WildlifeUI.EnsureCanvas();
            overlay = WildlifeUI.CreatePanel(canvas.transform, "Encyclopedia Overlay", Vector2.zero, Vector2.zero,
                new Color(0.015f, 0.035f, 0.045f, 0.86f), true);
            overlay.SetActive(false);

            GameObject spread = WildlifeUI.CreatePanel(overlay.transform, "Open Book", new Vector2(1120f, 700f), Vector2.zero,
                new Color(0.72f, 0.63f, 0.45f, 1f));
            WildlifeUI.CreateText(spread.transform, "Book Title", "야생동물 도감", 38, new Color(0.13f, 0.18f, 0.16f),
                TextAnchor.MiddleCenter, new Vector2(900f, 70f), new Vector2(0f, 280f));

            GameObject leftPage = WildlifeUI.CreatePanel(spread.transform, "Left Page", new Vector2(480f, 500f), new Vector2(-245f, -25f),
                new Color(0.92f, 0.87f, 0.73f, 1f));
            GameObject rightPage = WildlifeUI.CreatePanel(spread.transform, "Right Page", new Vector2(480f, 500f), new Vector2(245f, -25f),
                new Color(0.92f, 0.87f, 0.73f, 1f));

            WildlifeUI.CreateText(leftPage.transform, "Search Page Label", "종별 찾아보기", 24, new Color(0.24f, 0.3f, 0.25f),
                TextAnchor.UpperLeft, new Vector2(400f, 48f), new Vector2(0f, 205f));
            CreateSearchField(leftPage.transform);
            WildlifeUI.CreateButton(leftPage.transform, "Search Button", "검색", new Vector2(160f, 52f), new Vector2(0f, 112f), Search);
            suggestionsRoot = new GameObject("Autocomplete Suggestions", typeof(RectTransform)).transform;
            suggestionsRoot.SetParent(leftPage.transform, false);
            RectTransform suggestionsRect = suggestionsRoot.GetComponent<RectTransform>();
            suggestionsRect.anchorMin = suggestionsRect.anchorMax = new Vector2(0.5f, 0.5f);
            suggestionsRect.sizeDelta = new Vector2(410f, 175f);
            suggestionsRect.anchoredPosition = new Vector2(0f, 15f);
            WildlifeUI.CreateText(leftPage.transform, "Search Help", "검색어를 입력하고 Enter를 누르세요.\n예: bird, 새, 동고비과", 17,
                new Color(0.43f, 0.45f, 0.39f), TextAnchor.MiddleCenter, new Vector2(400f, 70f), new Vector2(0f, -195f));

            WildlifeUI.CreateText(rightPage.transform, "Results Page Label", "검색 결과", 24, new Color(0.24f, 0.3f, 0.25f),
                TextAnchor.UpperLeft, new Vector2(400f, 48f), new Vector2(0f, 205f));
            CreateResultsScrollArea(rightPage.transform);
            UpdateResults("검색어를 입력하면 관련 관찰 정보가 여기에 표시됩니다.");

            WildlifeUI.CreateButton(overlay.transform, "Close Book", "닫기", new Vector2(150f, 55f), new Vector2(0f, -420f), Close);
            initialized = true;
        }

        private void LoadDatabase()
        {
            TextAsset databaseFile = Resources.Load<TextAsset>("WildlifeSlice/EncyclopediaWildlife");
            if (databaseFile == null)
            {
                Debug.LogError("Encyclopedia wildlife database was not found in Resources/WildlifeSlice.", this);
                entries = Array.Empty<EncyclopediaEntry>();
                return;
            }

            EncyclopediaDatabase database = JsonUtility.FromJson<EncyclopediaDatabase>(databaseFile.text);
            entries = database != null && database.entries != null ? database.entries : Array.Empty<EncyclopediaEntry>();
        }

        private void CreateSearchField(Transform parent)
        {
            GameObject fieldObject = new GameObject("Encyclopedia Search Input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField));
            fieldObject.transform.SetParent(parent, false);
            RectTransform fieldRect = fieldObject.GetComponent<RectTransform>();
            fieldRect.anchorMin = fieldRect.anchorMax = new Vector2(0.5f, 0.5f);
            fieldRect.sizeDelta = new Vector2(400f, 58f);
            fieldRect.anchoredPosition = new Vector2(0f, 155f);
            Image background = fieldObject.GetComponent<Image>();
            background.color = new Color(0.99f, 0.98f, 0.93f, 1f);

            Text valueText = WildlifeUI.CreateText(fieldObject.transform, "Input Text", "", 20, new Color(0.15f, 0.18f, 0.15f),
                TextAnchor.MiddleLeft, new Vector2(370f, 45f), Vector2.zero);
            Text placeholder = WildlifeUI.CreateText(fieldObject.transform, "Placeholder", "동물의 종을 적으세요", 20,
                new Color(0.48f, 0.49f, 0.46f, 0.7f), TextAnchor.MiddleLeft, new Vector2(370f, 45f), Vector2.zero);
            RectTransform textRect = valueText.rectTransform;
            RectTransform placeholderRect = placeholder.rectTransform;
            textRect.anchorMin = placeholderRect.anchorMin = Vector2.zero;
            textRect.anchorMax = placeholderRect.anchorMax = Vector2.one;
            textRect.offsetMin = placeholderRect.offsetMin = new Vector2(14f, 2f);
            textRect.offsetMax = placeholderRect.offsetMax = new Vector2(-14f, -2f);

            searchInput = fieldObject.GetComponent<InputField>();
            searchInput.textComponent = valueText;
            searchInput.placeholder = placeholder;
            searchInput.lineType = InputField.LineType.SingleLine;
            searchInput.characterLimit = 80;
            searchInput.targetGraphic = background;
            searchInput.onValueChanged.AddListener(UpdateSuggestions);
            searchInput.onEndEdit.AddListener(_ =>
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                    Search();
            });
        }

        private void CreateResultsScrollArea(Transform parent)
        {
            GameObject viewportObject = new GameObject("Results Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask), typeof(ScrollRect));
            viewportObject.transform.SetParent(parent, false);
            RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
            viewportRect.anchorMin = viewportRect.anchorMax = new Vector2(0.5f, 0.5f);
            viewportRect.sizeDelta = new Vector2(430f, 410f);
            viewportRect.anchoredPosition = new Vector2(0f, -15f);
            Image viewportImage = viewportObject.GetComponent<Image>();
            viewportImage.color = new Color(0.98f, 0.95f, 0.85f, 1f);
            viewportObject.GetComponent<Mask>().showMaskGraphic = false;

            GameObject contentObject = new GameObject("Results Content", typeof(RectTransform));
            contentObject.transform.SetParent(viewportObject.transform, false);
            resultsContent = contentObject.GetComponent<RectTransform>();
            resultsContent.anchorMin = new Vector2(0f, 1f);
            resultsContent.anchorMax = new Vector2(1f, 1f);
            resultsContent.pivot = new Vector2(0.5f, 1f);
            resultsContent.anchoredPosition = Vector2.zero;
            resultsContent.sizeDelta = new Vector2(-20f, 440f);

            resultsText = WildlifeUI.CreateText(contentObject.transform, "Results Text", "", 18, new Color(0.2f, 0.24f, 0.2f),
                TextAnchor.UpperLeft, new Vector2(390f, 440f), Vector2.zero);
            RectTransform resultsRect = resultsText.rectTransform;
            resultsRect.anchorMin = new Vector2(0f, 1f);
            resultsRect.anchorMax = new Vector2(1f, 1f);
            resultsRect.pivot = new Vector2(0.5f, 1f);
            resultsRect.anchoredPosition = new Vector2(0f, -12f);
            resultsText.verticalOverflow = VerticalWrapMode.Overflow;
            resultsText.horizontalOverflow = HorizontalWrapMode.Wrap;

            ScrollRect scroll = viewportObject.GetComponent<ScrollRect>();
            scroll.content = resultsContent;
            scroll.viewport = viewportRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
        }

        private void Update()
        {
            if (overlay == null || !overlay.activeSelf || searchInput == null || !searchInput.isFocused || Keyboard.current == null)
                return;

            if (Keyboard.current.tabKey.wasPressedThisFrame && suggestionObjects.Count > 0)
            {
                Text suggestion = suggestionObjects[0].GetComponentInChildren<Text>();
                if (suggestion != null)
                {
                    searchInput.text = suggestion.text;
                    searchInput.caretPosition = searchInput.text.Length;
                    searchInput.ActivateInputField();
                    searchInput.Select();
                    UpdateSuggestions(searchInput.text);
                }
            }
        }

        public override void Interact()
        {
            if (!initialized || overlay == null)
                return;

            bool open = !overlay.activeSelf;
            overlay.SetActive(open);
            ArrowKeyFirstPersonController.SetControlsPaused(open);
            if (open)
            {
                UpdateSuggestions(searchInput.text);
                searchInput.ActivateInputField();
            }
        }

        private void Search()
        {
            if (searchInput == null)
                return;
            string query = searchInput.text.Trim();
            if (string.IsNullOrEmpty(query))
            {
                UpdateResults("검색어를 입력해 주세요.");
                return;
            }
            if (string.Equals(query, "birds", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(query, "bird", StringComparison.OrdinalIgnoreCase))
                query = "조류";

            List<EncyclopediaEntry> matches = new List<EncyclopediaEntry>();
            for (int i = 0; i < entries.Length; i++)
            {
                EncyclopediaEntry entry = entries[i];
                if (Contains(entry.speciesName, query) || Contains(entry.classification, query) ||
                    Contains(entry.colors, query) || Contains(entry.size, query) ||
                    Contains(entry.activityTime, query) || Contains(entry.habitat, query) ||
                    Contains(entry.trace, query) || Contains(entry.distinctiveBehavior, query))
                    matches.Add(entry);
            }

            if (matches.Count == 0)
            {
                UpdateResults("‘" + query + "’ 검색 결과가 없습니다.");
                return;
            }

            StringBuilder output = new StringBuilder();
            output.Append("검색 결과  ").Append(matches.Count).Append("개\n\n");
            for (int i = 0; i < matches.Count; i++)
            {
                output.Append("▸ 종명: ").Append(matches[i].speciesName).Append('\n');
                output.Append("분류: ").Append(matches[i].classification).Append('\n');
                output.Append("색깔: ").Append(ShowValue(matches[i].colors)).Append('\n');
                output.Append("크기: ").Append(matches[i].size).Append('\n');
                output.Append("활동 시간: ").Append(matches[i].activityTime).Append('\n');
                output.Append("사는 곳: ").Append(matches[i].habitat).Append('\n');
                output.Append("흔적: ").Append(ShowValue(matches[i].trace)).Append('\n');
                output.Append("특징 행동: ").Append(ShowValue(matches[i].distinctiveBehavior)).Append("\n\n");
            }
            UpdateResults(output.ToString());
            UpdateSuggestions(string.Empty);
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ShowValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "기록 없음" : value;
        }

        private void UpdateResults(string value)
        {
            if (resultsText == null)
                return;
            resultsText.text = value;
            Canvas.ForceUpdateCanvases();
            float height = Mathf.Max(410f, resultsText.preferredHeight + 28f);
            resultsContent.sizeDelta = new Vector2(-20f, height);
            resultsText.rectTransform.sizeDelta = new Vector2(390f, height - 10f);
            ScrollRect scroll = resultsText.GetComponentInParent<ScrollRect>();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        private void UpdateSuggestions(string value)
        {
            for (int i = 0; i < suggestionObjects.Count; i++)
                Destroy(suggestionObjects[i]);
            suggestionObjects.Clear();
            if (suggestionsRoot == null || string.IsNullOrWhiteSpace(value))
                return;

            string query = value.Trim();
            int shown = 0;
            for (int i = 0; i < SearchTerms.Length && shown < 4; i++)
            {
                if (string.Equals(query, SearchTerms[i], StringComparison.OrdinalIgnoreCase) ||
                    !SearchTerms[i].StartsWith(query, StringComparison.OrdinalIgnoreCase))
                    continue;

                int suggestionIndex = shown;
                Button button = WildlifeUI.CreateButton(suggestionsRoot, "Suggestion " + shown, SearchTerms[i],
                    new Vector2(390f, 36f), new Vector2(0f, 65f - shown * 39f), () => ChooseSuggestion(suggestionIndex, query));
                suggestionObjects.Add(button.gameObject);
                shown++;
            }
        }

        private void ChooseSuggestion(int index, string currentQuery)
        {
            int match = 0;
            for (int i = 0; i < SearchTerms.Length; i++)
            {
                if (string.Equals(currentQuery, SearchTerms[i], StringComparison.OrdinalIgnoreCase) ||
                    !SearchTerms[i].StartsWith(currentQuery, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (match++ == index)
                {
                    searchInput.text = SearchTerms[i];
                    searchInput.caretPosition = searchInput.text.Length;
                    searchInput.ActivateInputField();
                    searchInput.Select();
                    return;
                }
            }
        }

        private void Close()
        {
            if (overlay != null)
                overlay.SetActive(false);
            ArrowKeyFirstPersonController.SetControlsPaused(false);
        }
    }
}
