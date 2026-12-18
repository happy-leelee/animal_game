using UnityEngine;
using UnityEngine.SceneManagement;
using System;

namespace WildlifeSlice
{
    public sealed class ForestAnimalEncounterController : MonoBehaviour
    {
        private AudioSource audioSource;
        private AudioClip birdCall;
        private DayOneFlowController flow;
        private BlurryBirdFlyby flyby;
        private GameObject birdCallEmitter;
        private float nextBirdCallAt;
        [SerializeField, Min(1f)] private float birdCallIntervalSeconds = 10f;
        [SerializeField, Min(1f)] private float birdCallAudibleRange = 22f;

        private void Start()
        {
            flow = DayOneFlowController.EnsureInstance();
            birdCallEmitter = new GameObject("Nearby Bird Call Emitter");
            audioSource = birdCallEmitter.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            audioSource.minDistance = 2f;
            audioSource.maxDistance = birdCallAudibleRange;
            audioSource.volume = .38f;
            birdCall = Resources.Load<AudioClip>("WildlifeSlice/NuthatcherCall");
            flyby = GetComponent<BlurryBirdFlyby>();
            flow.BirdCallDue += PlayBirdCall;
            flow.BlurredFlybyDue += PlayFlyby;
        }

        private void OnDestroy()
        {
            if (flow != null)
            {
                flow.BirdCallDue -= PlayBirdCall;
                flow.BlurredFlybyDue -= PlayFlyby;
            }
            if (birdCallEmitter != null) Destroy(birdCallEmitter);
        }

        private void PlayBirdCall()
        {
            if (SceneManager.GetActiveScene().name != "Forest" || birdCall == null || audioSource == null ||
                Time.unscaledTime < nextBirdCallAt)
                return;

            Camera listener = Camera.main;
            if (listener == null) return;
            Revealable nearestBird = null;
            float nearestDistance = birdCallAudibleRange;
            foreach (Revealable animal in FindObjectsByType<Revealable>(FindObjectsSortMode.None))
            {
                if (animal == null || !IsBird(animal.RevealId) || HasDedicatedSpeciesCall(animal.RevealId)) continue;
                float distance = Vector3.Distance(listener.transform.position, animal.transform.position);
                if (distance < nearestDistance)
                {
                    nearestBird = animal;
                    nearestDistance = distance;
                }
            }
            if (nearestBird == null) return;

            birdCallEmitter.transform.position = nearestBird.transform.position;
            audioSource.maxDistance = birdCallAudibleRange;
            audioSource.PlayOneShot(birdCall);
            nextBirdCallAt = Time.unscaledTime + birdCallIntervalSeconds;
        }

        private static bool IsBird(string id)
        {
            return !string.IsNullOrEmpty(id) &&
                (id.IndexOf("bird", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 id.IndexOf("robin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 id.IndexOf("nuthatch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 id.IndexOf("woodpecker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 id.IndexOf("variedtit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 id.IndexOf("tit", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool HasDedicatedSpeciesCall(string id)
        {
            return string.Equals(id, "variedtit_01", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(id, "woodpecker_01", StringComparison.OrdinalIgnoreCase);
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
