using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WildlifeSlice
{
    public sealed class ForestAnimalEncounterController : MonoBehaviour
    {
        private AudioSource audioSource;
        private AudioClip birdCall;
        private DayOneFlowController flow;
        private BlurryBirdFlyby flyby;
        private GameObject firstFlybyNote;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            birdCall = Resources.Load<AudioClip>("WildlifeSlice/NuthatcherCall");
            flyby = GetComponent<BlurryBirdFlyby>();
            flow.BirdCallDue += PlayBirdCall;
            flow.BlurredFlybyDue += PlayFlyby;
            flow.FirstFlybySeen += ShowFirstFlybyNote;
        }

        private void OnDestroy()
        {
            if (flow == null) return;
            flow.BirdCallDue -= PlayBirdCall;
            flow.BlurredFlybyDue -= PlayFlyby;
            flow.FirstFlybySeen -= ShowFirstFlybyNote;
        }

        private void PlayBirdCall()
        {
            if (SceneManager.GetActiveScene().name == "Forest" && birdCall != null)
                audioSource.PlayOneShot(birdCall);
        }

        private void PlayFlyby()
        {
            if (SceneManager.GetActiveScene().name != "Forest" || flyby == null)
                return;
            Camera viewCamera = Camera.main;
            if (viewCamera == null)
                return;
            flyby.Play(viewCamera, () => flow.MarkFlybySeen());
        }

        private void ShowFirstFlybyNote()
        {
            Canvas canvas = WildlifeUI.EnsureCanvas();
            firstFlybyNote = WildlifeUI.CreatePanel(canvas.transform, "First Flyby Observation Note", new Vector2(800f, 125f),
                new Vector2(0f, 405f), new Color(0.015f, 0.035f, 0.045f, 0.82f));
            Text note = WildlifeUI.CreateText(firstFlybyNote.transform, "First Flyby Note Text",
                "너무 빨라 자세히 관찰하지 못했다. 카메라와 녹음기가 필요하다.", 24,
                new Color(0.82f, 0.93f, 0.86f), TextAnchor.MiddleCenter, new Vector2(740f, 90f), Vector2.zero);
            note.raycastTarget = false;
            Destroy(firstFlybyNote, 8f);
        }
    }
}
