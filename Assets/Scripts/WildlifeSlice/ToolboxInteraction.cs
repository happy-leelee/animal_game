using UnityEngine;

namespace WildlifeSlice
{
    public sealed class ToolboxInteraction : WorldClickable
    {
        private void Start()
        {
            if (GetComponent<LabEquipmentPickupSpawner>() == null)
                gameObject.AddComponent<LabEquipmentPickupSpawner>();
        }

        public override void Interact()
        {
            DayOneFlowController flow = DayOneFlowController.EnsureInstance();
            DeviceInventoryPanel panel = FindAnyObjectByType<DeviceInventoryPanel>();
            if (panel == null)
                return;
            if (!flow.HasSeenFlyby)
            {
                panel.ShowMessage("먼저 숲에서 빠르게 지나가는 흔적을 관찰해야 합니다.");
                return;
            }
            panel.Open();
        }
    }
}
