using UnityEngine;

namespace WildlifeSlice
{
    public sealed class ForestInstalledCameraInteraction : WorldClickable
    {
        public override void Interact()
        {
            RecordingPlaybackPanel panel = FindAnyObjectByType<RecordingPlaybackPanel>();
            if (panel != null)
                panel.Open();
        }
    }
}
