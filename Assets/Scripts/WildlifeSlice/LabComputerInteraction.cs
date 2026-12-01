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
            if (panel != null)
                panel.Open();
        }
    }
}
