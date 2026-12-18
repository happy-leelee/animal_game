using UnityEngine;

namespace WildlifeSlice
{
    /// <summary>Reusable data for a field device model and its pickup/installation behavior.</summary>
    [CreateAssetMenu(menuName = "Wildlife Slice/Field Device", fileName = "FieldDeviceDefinition")]
    public sealed class FieldDeviceDefinition : ScriptableObject
    {
        public FieldDevice device;
        public string displayName;
        [Tooltip("Path inside a Resources folder, without extension.")]
        public string modelResourcePath;
        [Tooltip("Position in the wooden box prefab's local coordinates.")]
        public Vector3 pickupPosition;
        [Tooltip("Rotation used to lay the device clearly inside the wooden box.")]
        public Vector3 pickupEulerAngles;
        [Tooltip("Model bounds before applying Pickup Scale.")]
        public Vector3 pickupColliderSize = Vector3.one;
        [Range(0.05f, 1f)] public float pickupScale = 0.2f;
        [Range(0.1f, 2f)] public float mountedScale = 1f;
        public Vector3 mountedColliderSize = Vector3.one;
        [Tooltip("Model-local offset from the device origin to the strap/back contact point on the trunk.")]
        public float mountedBackOffset = 0.128f;
        [Tooltip("Vertical offset from the tree trunk collider center; negative values place equipment lower.")]
        public float mountedHeightOffset;

        public static FieldDeviceDefinition Load(FieldDevice device)
        {
            string resourceName = device == FieldDevice.Camera ? "TrailCameraDefinition" : "SoundRecorderDefinition";
            return Resources.Load<FieldDeviceDefinition>("FieldEquipment/" + resourceName);
        }
    }
}
