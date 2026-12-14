using UnityEngine;
using UnityEngine.SceneManagement;

namespace WildlifeSlice
{
    public sealed class ForestAnimalEncounterController : MonoBehaviour
    {
        private AudioSource audioSource;
        private AudioClip birdCall;
        private DayOneFlowController flow;
        private BlurryBirdFlyby flyby;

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
        }

        private void OnDestroy()
        {
            if (flow == null) return;
            flow.BirdCallDue -= PlayBirdCall;
            flow.BlurredFlybyDue -= PlayFlyby;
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

    }
}
