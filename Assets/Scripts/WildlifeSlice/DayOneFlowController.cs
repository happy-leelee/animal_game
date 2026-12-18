using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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

        private const int StartMinute = 6 * 60;
        private const int NoonMinute = 12 * 60;
        private const int EndOfDayMinute = 17 * 60;
        private const float RealSecondsPerGameMinute = 1.5f;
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
        private bool hasVisitedForest;
        private bool afternoonWaitStarted;
        private bool recordingReady;
        private bool recordingPopupShown;
        private bool pendingFootagePlayback;
        private int recordingReadyAtTotalMinutes = -1;
        private Transform globalClockCanvas;
        private GameObject recordingReadyPopup;

        public int MinuteOfDay => minuteOfDay;
        public int TotalGameMinutes => totalGameMinutes;
        public string TimeText
        {
            get
            {
                int visibleMinute = minuteOfDay / 20 * 20;
                return $"{visibleMinute / 60:00}:{visibleMinute % 60:00}";
            }
        }
        public string DayPeriodText => minuteOfDay < NoonMinute ? "아침  /  관찰 시간" : minuteOfDay < EndOfDayMinute ? "오후  /  관찰 시간" : "오후  /  관찰 종료";
        public bool HasSeenFlyby => hasSeenFlyby;
        public bool HasCamera => hasCamera && !CameraInstalled;
        public bool HasRecorder => hasRecorder && !RecorderInstalled;
        public bool CameraInstalled => IsInstalled(FieldDevice.Camera);
        public bool RecorderInstalled => IsInstalled(FieldDevice.AudioRecorder);
        public bool CanPlayRecording => CameraInstalled && RecorderInstalled;
        public bool RecordingReady => recordingReady;
        public bool PlaybackCompleted => playbackCompleted;
        public bool HasVisitedForest => hasVisitedForest;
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
            CreatePersistentOverlayCanvas();
            nextCallAt = UnityEngine.Random.Range(10, 21);
            nextFlybyAt = UnityEngine.Random.Range(30, 41);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnApplicationQuit()
        {
            global::FieldEvidenceBook.ClearSessionData();
        }

        private void Update()
        {
            if (global::EndingSequenceState.IsActive || global::OpeningCutscene.IsPlaying)
                return;

            if (minuteOfDay >= EndOfDayMinute)
            {
                minuteAccumulator = 0f;
                return;
            }

            minuteAccumulator += Time.unscaledDeltaTime;
            while (minuteAccumulator >= RealSecondsPerGameMinute)
            {
                if (minuteOfDay >= EndOfDayMinute)
                {
                    minuteAccumulator = 0f;
                    break;
                }
                minuteAccumulator -= RealSecondsPerGameMinute;
                totalGameMinutes++;
                minuteOfDay = Mathf.Min(minuteOfDay + 1, EndOfDayMinute);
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
                nextCallAt = totalGameMinutes + UnityEngine.Random.Range(10, 21);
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
            return minuteOfDay >= StartMinute && minuteOfDay < EndOfDayMinute;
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
            {
                if (sceneName == "Forest")
                    hasVisitedForest = true;
                SceneManager.LoadScene(sceneName);
            }
        }

        public bool ConsumePendingFootagePlayback()
        {
            bool requested = pendingFootagePlayback;
            pendingFootagePlayback = false;
            return requested;
        }

        private void UpdateAfternoonRecordingProgress()
        {
            if (minuteOfDay < NoonMinute || minuteOfDay >= EndOfDayMinute || !CanPlayRecording)
                return;

            if (!afternoonWaitStarted)
            {
                afternoonWaitStarted = true;
                recordingReadyAtTotalMinutes = totalGameMinutes + 60;
            }

            if (!recordingReady && totalGameMinutes >= recordingReadyAtTotalMinutes)
            {
                recordingReady = true;
                StateChanged?.Invoke();
            }

            if (recordingReady && !recordingPopupShown)
                ShowRecordingReadyPopup();
        }

        private void ShowRecordingReadyPopup()
        {
            if (globalClockCanvas == null)
                return;

            recordingPopupShown = true;
            recordingReadyPopup = WildlifeUI.CreatePanel(globalClockCanvas, "Recording Ready Popup", Vector2.zero, Vector2.zero,
                new Color(0.008f, 0.02f, 0.025f, 0.78f), true);
            GameObject card = WildlifeUI.CreatePanel(recordingReadyPopup.transform, "Recording Ready Card", new Vector2(760f, 330f),
                Vector2.zero, new Color(0.035f, 0.095f, 0.1f, 1f));
            WildlifeUI.CreateText(card.transform, "Recording Ready Title", "촬영 기록이 도착했습니다", 34,
                new Color(0.78f, 0.96f, 0.87f), TextAnchor.MiddleCenter, new Vector2(680f, 70f), new Vector2(0f, 95f));
            WildlifeUI.CreateText(card.transform, "Recording Ready Copy", "카메라에 무언가 찍혔습니다.", 24,
                new Color(0.72f, 0.84f, 0.79f), TextAnchor.MiddleCenter, new Vector2(680f, 58f), new Vector2(0f, 30f));
            WildlifeUI.CreateButton(card.transform, "Watch Footage", "영상보러가기", new Vector2(290f, 70f), new Vector2(0f, -78f),
                GoToMonitorForFootage);
        }

        private void GoToMonitorForFootage()
        {
            pendingFootagePlayback = true;
            if (recordingReadyPopup != null)
                recordingReadyPopup.SetActive(false);
            SceneManager.LoadScene("Lab");
        }

        private void CreatePersistentOverlayCanvas()
        {
            GameObject clockCanvasObject = new GameObject("Persistent Observation Clock Canvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            clockCanvasObject.transform.SetParent(transform, false);
            Canvas canvas = clockCanvasObject.GetComponent<Canvas>();
            globalClockCanvas = canvas.transform;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            CanvasScaler scaler = clockCanvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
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
