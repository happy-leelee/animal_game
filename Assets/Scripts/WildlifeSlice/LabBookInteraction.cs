using UnityEngine;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class LabBookInteraction : WorldClickable
    {
        private GameObject overlay;
        private bool initialized;

        private void Start()
        {
            Canvas canvas = WildlifeUI.EnsureCanvas();
            overlay = WildlifeUI.CreatePanel(canvas.transform, "Encyclopedia Overlay", Vector2.zero, Vector2.zero,
                new Color(0.015f, 0.035f, 0.045f, 0.86f), true);
            overlay.SetActive(false);

            GameObject spread = WildlifeUI.CreatePanel(overlay.transform, "Open Book", new Vector2(1120f, 700f), Vector2.zero,
                new Color(0.72f, 0.63f, 0.45f, 1f));
            WildlifeUI.CreateText(spread.transform, "Book Title", "FIELD ENCYCLOPEDIA", 38, new Color(0.13f, 0.18f, 0.16f),
                TextAnchor.MiddleCenter, new Vector2(900f, 70f), new Vector2(0f, 280f));

            WildlifeUI.CreatePanel(spread.transform, "Left Page", new Vector2(480f, 500f), new Vector2(-245f, -25f),
                new Color(0.92f, 0.87f, 0.73f, 1f));
            WildlifeUI.CreatePanel(spread.transform, "Right Page", new Vector2(480f, 500f), new Vector2(245f, -25f),
                new Color(0.92f, 0.87f, 0.73f, 1f));
            WildlifeUI.CreateText(spread.transform, "Left Page Label", "OBSERVATION NOTES", 23, new Color(0.24f, 0.3f, 0.25f),
                TextAnchor.UpperLeft, new Vector2(390f, 360f), new Vector2(-245f, -10f));
            WildlifeUI.CreateText(spread.transform, "Right Page Label", "SPECIES INDEX", 23, new Color(0.24f, 0.3f, 0.25f),
                TextAnchor.UpperLeft, new Vector2(390f, 360f), new Vector2(245f, -10f));
            WildlifeUI.CreateText(spread.transform, "Book Placeholder", "New observations will be recorded here.", 19,
                new Color(0.38f, 0.4f, 0.34f), TextAnchor.MiddleCenter, new Vector2(720f, 54f), new Vector2(0f, -250f));
            WildlifeUI.CreateButton(overlay.transform, "Close Book", "CLOSE", new Vector2(150f, 55f), new Vector2(0f, -420f), Close);
            initialized = true;
        }

        public override void Interact()
        {
            if (!initialized || overlay == null)
                return;

            bool open = !overlay.activeSelf;
            overlay.SetActive(open);
            ArrowKeyFirstPersonController.SetControlsPaused(open);
        }

        private void Close()
        {
            if (overlay != null)
                overlay.SetActive(false);
            ArrowKeyFirstPersonController.SetControlsPaused(false);
        }
    }
}
