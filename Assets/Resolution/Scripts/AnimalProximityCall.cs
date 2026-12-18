using UnityEngine;

/// <summary>Plays the matching species call only while the player is close enough to hear it.</summary>
[DisallowMultipleComponent]
public sealed class AnimalProximityCall : MonoBehaviour
{
    [SerializeField, Min(1f)] private float audibleDistance = 18f;
    [SerializeField, Min(0f)] private float minimumDistance = 2.5f;
    [SerializeField] private Vector2 intervalSeconds = new Vector2(12f, 18f);
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

    private AudioClip callClip;
    private AudioSource callSource;
    private Transform player;
    private bool wasInRange;
    private float nextCallTime;

    public void Configure(AudioClip clip)
    {
        callClip = clip;
        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }

        if (callSource == null)
        {
            Transform existing = transform.Find("Species Call Audio");
            GameObject audioObject = existing != null ? existing.gameObject : new GameObject("Species Call Audio");
            if (existing == null) audioObject.transform.SetParent(transform, false);
            callSource = audioObject.GetComponent<AudioSource>();
            if (callSource == null) callSource = audioObject.AddComponent<AudioSource>();
        }

        callSource.playOnAwake = false;
        callSource.loop = false;
        callSource.spatialBlend = 1f;
        callSource.rolloffMode = AudioRolloffMode.Logarithmic;
        callSource.minDistance = minimumDistance;
        callSource.maxDistance = audibleDistance;
        callSource.dopplerLevel = 0f;
        callSource.volume = volume;
    }

    private void Update()
    {
        if (callClip == null || callSource == null) return;
        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
            if (player == null) return;
        }

        bool inRange = Vector3.Distance(player.position, transform.position) <= audibleDistance;
        if (!inRange)
        {
            wasInRange = false;
            return;
        }

        if (!wasInRange)
        {
            wasInRange = true;
            nextCallTime = Time.time + Random.Range(0.6f, 1.8f);
        }

        if (Time.time < nextCallTime || callSource.isPlaying) return;
        callSource.PlayOneShot(callClip, volume);
        nextCallTime = Time.time + Random.Range(intervalSeconds.x, Mathf.Max(intervalSeconds.x, intervalSeconds.y));
    }
}
