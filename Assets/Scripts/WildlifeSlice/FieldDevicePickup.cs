using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Turns a placed field device into an inventory item when clicked.</summary>
    public sealed class FieldDevicePickup : WorldClickable
    {
        private FieldDeviceDefinition definition;

        public void Initialize(FieldDeviceDefinition value)
        {
            definition = value;
        }

        public override void Interact()
        {
            DayOneFlowController flow = DayOneFlowController.EnsureInstance();
            if (!flow.HasSeenFlyby)
            {
                DeviceInventoryPanel panel = FindAnyObjectByType<DeviceInventoryPanel>();
                if (panel != null) panel.ShowMessage("먼저 숲에서 빠르게 지나가는 흔적을 관찰해야 합니다.");
                return;
            }

            if (definition == null || !flow.TakeDevice(definition.device)) return;
            DeviceInventoryPanel inventory = FindAnyObjectByType<DeviceInventoryPanel>();
            if (inventory != null) inventory.Open();
        }
    }
}
