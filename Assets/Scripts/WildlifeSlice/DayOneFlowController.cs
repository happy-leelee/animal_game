using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WildlifeSlice
{
    public enum FieldDevice
    {
        Camera,
        AudioRecorder
    }

    [DisallowMultipleComponent]
    public sealed class DayOneFlowController : MonoBehaviour
    {
        public static DayOneFlowController Instance { get; private set; }

        private const int StartMinute = 9 * 60;
        private const float RealSecondsPerGameMinute = 6f;
        private readonly Dictionary<string, List<FieldDevice>> installedByTree = new Dictionary<string, List<FieldDevice>>();
        private float minuteAccumulator;
        private int totalGameMinutes;
        private int minuteOfDay = StartMinute;
        private int nextCallAt;
        private int nextFlybyAt;
        private FieldDevice? selectedDevice;
        private bool hasSeenFlyby;
        private bool hasCamera;
        private bool hasRecorder;
        private bool playbackCompleted;

        public int MinuteOfDay => minuteOfDay;
        public int TotalGameMinutes => totalGameMinutes;
        public string TimeText => $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}";
        public bool HasSeenFlyby => hasSeenFlyby;
        public bool HasCamera => hasCamera && !CameraInstalled;
        public bool HasRecorder => hasRecorder && !RecorderInstalled;
        public bool CameraInstalled => IsInstalled(FieldDevice.Camera);
        public bool RecorderInstalled => IsInstalled(FieldDevice.AudioRecorder);
        public bool CanPlayRecording => CameraInstalled && RecorderInstalled;
        public bool PlaybackCompleted => playbackCompleted;
        public FieldDevice? SelectedDevice => selectedDevice;

        public event Action BirdCallDue;
        public event Action BlurredFlybyDue;
        public event Action StateChanged;
        public event Action FirstFlybySeen;

        public static DayOneFlowController EnsureInstance()
        {
            if (Instance != null)
                return Instance;
            GameObject service = new GameObject("Day One Flow");
            return service.AddComponent<DayOneFlowController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            nextCallAt = UnityEngine.Random.Range(20, 41);
            nextFlybyAt = UnityEngine.Random.Range(30, 41);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            minuteAccumulator += Time.unscaledDeltaTime;
            while (minuteAccumulator >= RealSecondsPerGameMinute)
            {
                minuteAccumulator -= RealSecondsPerGameMinute;
                totalGameMinutes++;
                minuteOfDay = (minuteOfDay + 1) % (24 * 60);
                StateChanged?.Invoke();
                DispatchScheduledEncounter();
            }
        }

        private void DispatchScheduledEncounter()
        {
            if (SceneManager.GetActiveScene().name != "Forest" || !IsObservationWindowOpen())
                return;

            if (totalGameMinutes >= nextCallAt)
            {
                nextCallAt = totalGameMinutes + UnityEngine.Random.Range(20, 41);
                BirdCallDue?.Invoke();
            }

            if (totalGameMinutes >= nextFlybyAt)
            {
                nextFlybyAt = totalGameMinutes + UnityEngine.Random.Range(30, 41);
                BlurredFlybyDue?.Invoke();
            }
        }

        private bool IsObservationWindowOpen()
        {
            return minuteOfDay >= 9 * 60 && minuteOfDay < 13 * 60;
        }

        private bool IsInstalled(FieldDevice device)
        {
            foreach (List<FieldDevice> devices in installedByTree.Values)
            {
                if (devices.Contains(device))
                    return true;
            }
            return false;
        }

        public void MarkFlybySeen()
        {
            if (hasSeenFlyby)
                return;
            hasSeenFlyby = true;
            FirstFlybySeen?.Invoke();
            StateChanged?.Invoke();
        }

        public bool TakeDevice(FieldDevice device)
        {
            if (!hasSeenFlyby)
                return false;

            if (device == FieldDevice.Camera)
            {
                if (hasCamera || CameraInstalled)
                    return false;
                hasCamera = true;
            }
            else
            {
                if (hasRecorder || RecorderInstalled)
                    return false;
                hasRecorder = true;
            }

            StateChanged?.Invoke();
            return true;
        }

        public bool SelectDevice(FieldDevice device)
        {
            if ((device == FieldDevice.Camera && !HasCamera) || (device == FieldDevice.AudioRecorder && !HasRecorder))
                return false;
            selectedDevice = device;
            StateChanged?.Invoke();
            return true;
        }

        public bool TryInstallSelectedDevice(string treeId, out FieldDevice installedDevice)
        {
            installedDevice = default;
            if (string.IsNullOrWhiteSpace(treeId) || !selectedDevice.HasValue)
                return false;

            FieldDevice device = selectedDevice.Value;
            if ((device == FieldDevice.Camera && !HasCamera) || (device == FieldDevice.AudioRecorder && !HasRecorder))
                return false;

            if (!installedByTree.TryGetValue(treeId, out List<FieldDevice> devices))
            {
                devices = new List<FieldDevice>();
                installedByTree.Add(treeId, devices);
            }
            if (devices.Contains(device))
                return false;

            devices.Add(device);
            if (device == FieldDevice.Camera) hasCamera = false;
            else hasRecorder = false;
            installedDevice = device;
            selectedDevice = null;
            StateChanged?.Invoke();
            return true;
        }

        public IEnumerable<FieldDevice> GetInstalledDevicesAtTree(string treeId)
        {
            if (!string.IsNullOrWhiteSpace(treeId) && installedByTree.TryGetValue(treeId, out List<FieldDevice> devices))
                return devices.ToArray();
            return Array.Empty<FieldDevice>();
        }

        public bool TryGetInstalledDevice(string treeId, out FieldDevice installedDevice)
        {
            installedDevice = default;
            if (string.IsNullOrWhiteSpace(treeId) || !installedByTree.TryGetValue(treeId, out List<FieldDevice> devices) || devices.Count == 0)
                return false;
            installedDevice = devices[0];
            return true;
        }

        public void ClearSelectedDevice()
        {
            if (!selectedDevice.HasValue)
                return;
            selectedDevice = null;
            StateChanged?.Invoke();
        }

        public void LoadScene(string sceneName)
        {
            if (!string.IsNullOrWhiteSpace(sceneName))
                SceneManager.LoadScene(sceneName);
        }

        public void MarkPlaybackCompleted()
        {
            if (!CanPlayRecording || playbackCompleted)
                return;
            playbackCompleted = true;
            StateChanged?.Invoke();
        }
    }
}
