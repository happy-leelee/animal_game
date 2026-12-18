using UnityEngine;

namespace WildlifeSlice
{
    public sealed class LabComputerInteraction : WorldClickable
    {
        [SerializeField] private LabComputerPanel panel;

        private void Awake()
        {
            if (panel == null)
                panel = FindAnyObjectByType<LabComputerPanel>();
        }

        public override void Interact()
        {
            LabComputerPanel targetPanel = panel != null ? panel : FindAnyObjectByType<LabComputerPanel>();
            if (targetPanel != null)
                targetPanel.Open();
        }
    }
}
