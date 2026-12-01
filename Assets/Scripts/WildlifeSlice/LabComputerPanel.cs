using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class LabComputerPanel : MonoBehaviour
    {
        private enum Page { Off, Areas, ForestMap }

        private GameObject overlay;
        private Transform contentRoot;
        private Text clockText;
        private ObservationClock clock;
        private bool initialized;
        private bool canopySelected;

        private void Start()
        {
            clock = FindAnyObjectByType<ObservationClock>();
            Canvas canvas = WildlifeUI.EnsureCanvas();
            overlay = WildlifeUI.CreatePanel(canvas.transform, "Computer Overlay", Vector2.zero, Vector2.zero,
                new Color(0.008f, 0.025f, 0.035f, 0.9f), true);
            overlay.SetActive(false);

            GameObject frame = WildlifeUI.CreatePanel(overlay.transform, "Computer Frame", new Vector2(1280f, 820f), Vector2.zero,
                new Color(0.035f, 0.09f, 0.12f, 1f));
            WildlifeUI.CreateText(frame.transform, "Computer Header", "FIELD NETWORK   /   REGIONAL OBSERVATION", 30,
                new Color(0.56f, 0.91f, 0.94f), TextAnchor.MiddleLeft, new Vector2(950f, 60f), new Vector2(-80f, 354f));
            WildlifeUI.CreateButton(frame.transform, "Close Computer", "CLOSE", new Vector2(145f, 52f), new Vector2(550f, 354f), Close);
            WildlifeUI.CreatePanel(frame.transform, "Header Rule", new Vector2(1150f, 3f), new Vector2(0f, 310f),
                new Color(0.18f, 0.48f, 0.55f, 1f));
            clockText = WildlifeUI.CreateText(frame.transform, "Digital Clock", "05:45", 27,
                new Color(0.64f, 0.95f, 0.84f), TextAnchor.MiddleRight, new Vector2(190f, 50f), new Vector2(490f, -365f));
            WildlifeUI.CreateText(frame.transform, "Clock Label", "LOCAL TIME", 13,
                new Color(0.43f, 0.68f, 0.68f), TextAnchor.MiddleRight, new Vector2(190f, 28f), new Vector2(490f, -395f));

            GameObject content = new GameObject("Computer Content", typeof(RectTransform));
            content.transform.SetParent(frame.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = contentRect.anchorMax = new Vector2(0.5f, 0.5f);
            contentRect.sizeDelta = new Vector2(1120f, 590f);
            contentRect.anchoredPosition = new Vector2(0f, -5f);
            contentRoot = content.transform;
            if (clock != null)
                clock.Register(clockText);
            initialized = true;
        }

        public void Open()
        {
            if (!initialized || overlay == null || contentRoot == null)
                return;
            overlay.SetActive(true);
            ArrowKeyFirstPersonController.SetControlsPaused(true);
            Show(Page.Off);
        }

        private void Close()
        {
            if (overlay != null)
                overlay.SetActive(false);
            ArrowKeyFirstPersonController.SetControlsPaused(false);
        }

        private void Show(Page page)
        {
            if (contentRoot == null)
                return;
            for (int i = contentRoot.childCount - 1; i >= 0; i--)
                Destroy(contentRoot.GetChild(i).gameObject);

            switch (page)
            {
                case Page.Off: ShowOff(); break;
                case Page.Areas: ShowAreas(); break;
                case Page.ForestMap: ShowForestMap(); break;
            }
        }

        private void ShowOff()
        {
            WildlifeUI.CreateText(contentRoot, "Off Title", "SYSTEM STANDBY", 34, new Color(0.55f, 0.73f, 0.76f),
                TextAnchor.MiddleCenter, new Vector2(700f, 70f), new Vector2(0f, 150f));
            WildlifeUI.CreateText(contentRoot, "Off Copy", "Press the central control to power the station display.", 21,
                new Color(0.48f, 0.65f, 0.68f), TextAnchor.MiddleCenter, new Vector2(800f, 60f), new Vector2(0f, 70f));
            WildlifeUI.CreateButton(contentRoot, "Power Button", "POWER ON", new Vector2(330f, 100f), Vector2.zero,
                () => Show(Page.Areas));
        }

        private void ShowAreas()
        {
            WildlifeUI.CreateText(contentRoot, "Area Map Title", "SELECT A REGION", 34, new Color(0.64f, 0.93f, 0.94f),
                TextAnchor.MiddleCenter, new Vector2(700f, 70f), new Vector2(0f, 205f));
            RectTransform map = CreateWorldMap(contentRoot, new Vector2(540f, 540f), new Vector2(-285f, -15f));
            WildlifeUI.CreateText(contentRoot, "Map Source Note", "FIELD ATLAS   /   A1—P16 GRID", 15,
                new Color(0.57f, 0.72f, 0.72f), TextAnchor.MiddleLeft, new Vector2(430f, 34f), new Vector2(-285f, -285f));
            WildlifeUI.CreatePanel(contentRoot, "Region Notes Panel", new Vector2(430f, 490f), new Vector2(310f, -10f),
                new Color(0.025f, 0.065f, 0.078f, 0.96f));
            WildlifeUI.CreateText(contentRoot, "Regions Header", "REGIONAL INDEX", 25, new Color(0.78f, 0.87f, 0.78f),
                TextAnchor.MiddleLeft, new Vector2(370f, 52f), new Vector2(310f, 185f));
            WildlifeUI.CreateText(contentRoot, "Regions Help", "Select an active region on the map to review its field sectors and travel notes.",
                19, new Color(0.65f, 0.75f, 0.73f), TextAnchor.UpperLeft, new Vector2(360f, 100f), new Vector2(310f, 110f));
            WildlifeUI.CreateText(contentRoot, "Ocean Legend", "●  OCEAN     /     OFFLINE", 19, new Color(0.51f, 0.72f, 0.77f),
                TextAnchor.MiddleLeft, new Vector2(360f, 42f), new Vector2(310f, 15f));
            WildlifeUI.CreateText(contentRoot, "Forest Legend", "●  FOREST    /     AVAILABLE", 19, new Color(0.67f, 0.83f, 0.62f),
                TextAnchor.MiddleLeft, new Vector2(360f, 42f), new Vector2(310f, -40f));
            WildlifeUI.CreateText(contentRoot, "Lake Legend", "●  LAKESIDE   /     OFFLINE", 19, new Color(0.48f, 0.75f, 0.78f),
                TextAnchor.MiddleLeft, new Vector2(360f, 42f), new Vector2(310f, -95f));
            WildlifeUI.CreateText(contentRoot, "Map Instructions", "CURRENT ROUTE  /  FOREST\nOnly this region is open for observation.", 17,
                new Color(0.74f, 0.81f, 0.71f), TextAnchor.MiddleLeft, new Vector2(360f, 80f), new Vector2(310f, -180f));

            AddMapRegionButton(map, "Ocean Area", "O C E A N\nOFFLINE", new Vector2(-157f, -173f), null, false);
            AddMapRegionButton(map, "Forest Area", "F O R E S T\nAVAILABLE", new Vector2(-32f, -65f),
                () =>
                {
                    canopySelected = false;
                    Show(Page.ForestMap);
                });
            AddMapRegionButton(map, "Lakeside Area", "L A K E S I D E\nOFFLINE", new Vector2(66f, 78f), null, false);
        }

        private static RectTransform CreateWorldMap(Transform parent, Vector2 size, Vector2 position)
        {
            GameObject mapObject = new GameObject("Shaded Relief World Map", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            mapObject.transform.SetParent(parent, false);
            RectTransform rect = mapObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            RawImage image = mapObject.GetComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("WildlifeSlice/WorldRegionsMap");
            image.color = Color.white;
            image.raycastTarget = false;
            AddCoordinateLabels(rect);
            return rect;
        }

        private static void AddCoordinateLabels(Transform map)
        {
            const string columns = "ABCDEFGHIJKLMNOP";
            for (int i = 0; i < columns.Length; i++)
            {
                float coordinate = -250f + i * (500f / 15f);
                WildlifeUI.CreateText(map, "Map Column " + columns[i], columns[i].ToString(), 10,
                    new Color(0.78f, 0.84f, 0.79f, 0.85f), TextAnchor.MiddleCenter, new Vector2(18f, 15f),
                    new Vector2(coordinate, 263f));
                WildlifeUI.CreateText(map, "Map Row " + (i + 1), (i + 1).ToString("00"), 9,
                    new Color(0.78f, 0.84f, 0.79f, 0.8f), TextAnchor.MiddleCenter, new Vector2(20f, 15f),
                    new Vector2(-263f, 250f - i * (500f / 15f)));
            }
        }

        private static void AddMapRegionButton(RectTransform map, string objectName, string label, Vector2 position,
            UnityEngine.Events.UnityAction onClick, bool enabled = true)
        {
            WildlifeUI.CreateButton(map, objectName, label, new Vector2(185f, 68f), position, onClick, enabled);
        }

        private void ShowForestMap()
        {
            WildlifeUI.CreateText(contentRoot, "Forest Map Title", "FOREST  /  SECTOR MAP", 30, new Color(0.64f, 0.93f, 0.94f),
                TextAnchor.MiddleCenter, new Vector2(850f, 65f), new Vector2(0f, 230f));

            GameObject mapPanel = WildlifeUI.CreatePanel(contentRoot, "Forest Sector Map", new Vector2(500f, 390f), new Vector2(-300f, -10f),
                new Color(0.055f, 0.13f, 0.14f, 1f));
            WildlifeUI.CreateText(mapPanel.transform, "Map Label", "FIELD SECTORS", 19, new Color(0.54f, 0.8f, 0.7f),
                TextAnchor.MiddleCenter, new Vector2(400f, 40f), new Vector2(0f, 155f));
            WildlifeUI.CreateButton(mapPanel.transform, "Canopy Sector", canopySelected ? "NORTH CANOPY\nSELECTED" : "NORTH CANOPY",
                new Vector2(190f, 105f), new Vector2(-115f, 55f), SelectCanopy);
            WildlifeUI.CreateButton(mapPanel.transform, "Wetland Sector", "WETLAND EDGE", new Vector2(190f, 105f), new Vector2(115f, 55f), null, false);
            WildlifeUI.CreateButton(mapPanel.transform, "South Sector", "SOUTH GROVE", new Vector2(190f, 105f), new Vector2(0f, -75f), null, false);

            GameObject reportPanel = WildlifeUI.CreatePanel(contentRoot, "Forest Information Panel", new Vector2(510f, 390f), new Vector2(275f, -10f),
                new Color(0.06f, 0.15f, 0.18f, 1f));
            if (!canopySelected)
            {
                WildlifeUI.CreateText(reportPanel.transform, "Empty Report Title", "LATEST FIELD REPORT", 24,
                    new Color(0.64f, 0.93f, 0.94f), TextAnchor.MiddleCenter, new Vector2(440f, 60f), new Vector2(0f, 125f));
                WildlifeUI.CreateText(reportPanel.transform, "Empty Report Copy", "Select a forest sector to view its observation time and location notes.",
                    20, new Color(0.62f, 0.77f, 0.76f), TextAnchor.MiddleCenter, new Vector2(410f, 140f), new Vector2(0f, 15f));
            }
            else
            {
                WildlifeUI.CreateText(reportPanel.transform, "Field Report Title", "NORTH CANOPY  /  FIELD REPORT", 22,
                    new Color(0.64f, 0.93f, 0.94f), TextAnchor.MiddleCenter, new Vector2(450f, 60f), new Vector2(0f, 145f));
                WildlifeUI.CreateText(reportPanel.transform, "Observation Window", "LIKELY ACTIVITY   06:30 — 09:00", 19,
                    new Color(0.8f, 0.89f, 0.69f), TextAnchor.MiddleCenter, new Vector2(440f, 45f), new Vector2(0f, 88f));
                WildlifeUI.CreateText(reportPanel.transform, "Field Note", "Reports place the unknown visitor near tall trees. A distinct sound may be heard before it arrives.",
                    18, new Color(0.76f, 0.88f, 0.86f), TextAnchor.MiddleCenter, new Vector2(420f, 112f), new Vector2(0f, 10f));
                WildlifeUI.CreateButton(reportPanel.transform, "Travel To Forest", "TRAVEL TO FOREST", new Vector2(300f, 62f), new Vector2(0f, -125f),
                    TravelToForest);
            }

            WildlifeUI.CreateButton(contentRoot, "Back To Areas", "BACK", new Vector2(180f, 50f), new Vector2(-455f, -250f),
                () => Show(Page.Areas));
        }

        private void SelectCanopy()
        {
            canopySelected = true;
            Show(Page.ForestMap);
        }

        private void TravelToForest()
        {
            SceneManager.LoadScene("Forest");
        }
    }
}
