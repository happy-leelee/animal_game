using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class RecordingPlaybackPanel : MonoBehaviour
    {
        private GameObject overlay;
        private Text statusText;
        private Button playButton;
        private AudioSource audioSource;
        private AudioClip birdCall;
        private DayOneFlowController flow;
        private bool initialized;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            birdCall = Resources.Load<AudioClip>("WildlifeSlice/NuthatcherCall");
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            Canvas canvas = WildlifeUI.EnsureCanvas();
            overlay = WildlifeUI.CreatePanel(canvas.transform, "Recording Playback Overlay", Vector2.zero, Vector2.zero,
                new Color(0.01f, 0.025f, 0.03f, 0.9f), true);
            overlay.SetActive(false);
            GameObject player = WildlifeUI.CreatePanel(overlay.transform, "Playback Screen", new Vector2(980f, 700f), Vector2.zero,
                new Color(0.035f, 0.075f, 0.08f, 1f));
            WildlifeUI.CreateText(player.transform, "Playback Title", "기록 파일", 34, new Color(0.75f, 0.93f, 0.87f),
                TextAnchor.MiddleCenter, new Vector2(840f, 65f), new Vector2(0f, 285f));
            GameObject frame = WildlifeUI.CreatePanel(player.transform, "Recorded Frame", new Vector2(760f, 360f), new Vector2(0f, 35f),
                new Color(0.12f, 0.16f, 0.16f, 1f));
            WildlifeUI.CreatePanel(frame.transform, "Blurred Recording", new Vector2(390f, 48f), new Vector2(-30f, 10f),
                new Color(0.9f, 0.97f, 1f, 0.45f));
            WildlifeUI.CreatePanel(frame.transform, "Blurred Recording Glow", new Vector2(540f, 135f), new Vector2(-30f, 10f),
                new Color(0.75f, 0.88f, 0.94f, 0.16f)).transform.SetAsFirstSibling();
            WildlifeUI.CreateText(player.transform, "Playback Status", "나무 사이를 빠르게 지나간 흐릿한 형체", 21, new Color(0.75f, 0.84f, 0.8f),
                TextAnchor.MiddleCenter, new Vector2(790f, 50f), new Vector2(0f, -185f));
            statusText = WildlifeUI.CreateText(player.transform, "Playback Result", "", 22, new Color(0.8f, 0.94f, 0.84f),
                TextAnchor.MiddleCenter, new Vector2(800f, 46f), new Vector2(0f, -227f));
            playButton = WildlifeUI.CreateButton(player.transform, "Play Recording", "재생", new Vector2(220f, 58f), new Vector2(-145f, -285f), Play);
            WildlifeUI.CreateButton(player.transform, "Close Playback", "닫기", new Vector2(190f, 58f), new Vector2(145f, -285f), Close);
            initialized = true;

            if (SceneManager.GetActiveScene().name == "Lab" && flow.ConsumePendingFootagePlayback())
            {
                PositionPlayerAtMonitor();
                Open();
            }
        }

        public void Open()
        {
            if (!initialized || flow == null) return;
            if (!flow.CanPlayRecording)
            {
                Canvas canvas = WildlifeUI.EnsureCanvas();
                GameObject hint = WildlifeUI.CreatePanel(canvas.transform, "Playback Setup Hint", new Vector2(650f, 90f),
                    new Vector2(0f, 360f), new Color(0.015f, 0.035f, 0.045f, 0.82f));
                WildlifeUI.CreateText(hint.transform, "Playback Setup Hint Text", "카메라와 녹음기를 나무에 설치해야 촬영 기록을 확인할 수 있습니다.", 22,
                    new Color(0.82f, 0.93f, 0.86f), TextAnchor.MiddleCenter, new Vector2(610f, 65f), Vector2.zero);
                Destroy(hint, 4f);
                return;
            }
            if (!flow.RecordingReady)
            {
                Canvas canvas = WildlifeUI.EnsureCanvas();
                GameObject hint = WildlifeUI.CreatePanel(canvas.transform, "Recording Wait Hint", new Vector2(700f, 90f),
                    new Vector2(0f, 360f), new Color(0.015f, 0.035f, 0.045f, 0.82f));
                WildlifeUI.CreateText(hint.transform, "Recording Wait Hint Text", "오후가 되면 카메라 기록을 기다립니다.", 22,
                    new Color(0.82f, 0.93f, 0.86f), TextAnchor.MiddleCenter, new Vector2(660f, 65f), Vector2.zero);
                Destroy(hint, 4f);
                return;
            }
            overlay.SetActive(true);
            statusText.text = flow.PlaybackCompleted ? "오늘 관찰 목표를 완료했습니다." : "";
            playButton.interactable = !flow.PlaybackCompleted;
            ArrowKeyFirstPersonController.SetControlsPaused(true);
        }

        private static void PositionPlayerAtMonitor()
        {
            ArrowKeyFirstPersonController controller = FindAnyObjectByType<ArrowKeyFirstPersonController>();
            if (controller == null)
                return;

            CharacterController character = controller.GetComponent<CharacterController>();
            if (character != null) character.enabled = false;
            controller.transform.SetPositionAndRotation(new Vector3(0f, 0f, 1.6f), Quaternion.identity);
            if (character != null) character.enabled = true;
        }

        private void Play()
        {
            if (birdCall == null)
            {
                statusText.text = "재생 파일을 불러오지 못했습니다.";
                return;
            }
            playButton.interactable = false;
            statusText.text = "녹음된 소리를 확인하고 있습니다…";
            audioSource.PlayOneShot(birdCall);
            StartCoroutine(FinishPlayback(birdCall.length));
        }

        private IEnumerator FinishPlayback(float duration)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, duration));
            flow.MarkPlaybackCompleted();
            statusText.text = "오늘 관찰 목표를 완료했습니다.";
        }

        private void Close()
        {
            if (overlay != null) overlay.SetActive(false);
            ArrowKeyFirstPersonController.SetControlsPaused(false);
        }
    }
}
