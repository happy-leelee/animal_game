using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public enum WildlifeEvidenceType
{
    Tracks,
    Call
}

[RequireComponent(typeof(SphereCollider))]
[RequireComponent(typeof(Rigidbody))]
public sealed class WildlifeEvidence : MonoBehaviour
{
    [SerializeField] private string speciesId;
    [SerializeField] private WildlifeEvidenceType evidenceType;
    [SerializeField, TextArea] private string fieldClue;
    [SerializeField] private AudioSource audioSource;

    private static WildlifeEvidence activeEvidence;
    private static Transform activePlayer;
    private static readonly HashSet<WildlifeEvidence> nearbyEvidence = new HashSet<WildlifeEvidence>();
    private AudioClip generatedClip;
    private bool playerInside;
    private float nextManualCallAt;
    public string SpeciesId => speciesId;
    public WildlifeEvidenceType EvidenceType => evidenceType;
    public AudioClip GeneratedClip => generatedClip;
    public string FieldClue => fieldClue;

    public void Inspect()
    {
        if (evidenceType == WildlifeEvidenceType.Call && audioSource != null && generatedClip != null && Time.unscaledTime >= nextManualCallAt)
        {
            audioSource.PlayOneShot(generatedClip);
            nextManualCallAt = Time.unscaledTime + 10f;
        }
    }

    private void Awake()
    {
        var trigger = GetComponent<SphereCollider>();
        trigger.isTrigger = true;
        var body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeAll;

        if (evidenceType == WildlifeEvidenceType.Call)
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0.85f;
            audioSource.volume = 0.35f;
            audioSource.dopplerLevel = 0f;
            audioSource.maxDistance = 18f;
            generatedClip = CreateFieldCall(speciesId);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = true;
        nearbyEvidence.Add(this);
        activePlayer = other.transform;
        RefreshActiveEvidence();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = false;
        nearbyEvidence.Remove(this);
        RefreshActiveEvidence();
    }

    private void Update()
    {
        if (playerInside) RefreshActiveEvidence();
    }

    private static void RefreshActiveEvidence()
    {
        WildlifeEvidence nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (var item in nearbyEvidence)
        {
            if (item == null || !item.playerInside || activePlayer == null) continue;
            float distance = (item.transform.position - activePlayer.position).sqrMagnitude;
            if (distance < nearestDistance) { nearestDistance = distance; nearest = item; }
        }
        if (activeEvidence == nearest) return;
        activeEvidence = nearest;
        ExplorerHud.SetNearbyEvidencePrompt(nearest != null ? nearest.PromptText() : string.Empty);
    }

    private string PromptText()
    {
        // 사진 촬영은 어디서나 Space 키로 가능하므로 발자국 근처 안내는 표시하지 않습니다.
        return string.Empty;
    }

    private static AudioClip CreateFieldCall(string id)
    {
        bool bird = id == "nuthatch_01" || id == "woodpecker_01" || id == "robin_01";
        int sampleRate = 22050;
        float duration = bird ? 0.78f : 0.95f;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var data = new float[samples];
        int seed = id != null ? id.GetHashCode() : 37;
        var random = new System.Random(seed);
        int chirps = bird ? 4 : 3;
        for (int i = 0; i < samples; i++)
        {
            float time = (float)i / sampleRate;
            float value = 0f;
            for (int c = 0; c < chirps; c++)
            {
                float start = c * (bird ? 0.17f : 0.25f);
                float noteLength = bird ? 0.095f : 0.17f;
                float local = time - start;
                if (local < 0f || local > noteLength) continue;
                float t = local / noteLength;
                float envelope = Mathf.Sin(t * Mathf.PI);
                bool badger = id == "badger_01";
                float baseFrequency = bird ? 1450f + c * 210f : badger ? 190f + c * 35f : 360f + c * 95f;
                float sweep = bird ? 520f : badger ? 75f : 130f;
                float frequency = baseFrequency + sweep * t;
                float tonal = Mathf.Sin(2f * Mathf.PI * frequency * local);
                float harmonic = Mathf.Sin(2f * Mathf.PI * frequency * 1.47f * local) * 0.28f;
                float grit = bird ? 0f : ((float)random.NextDouble() * 2f - 1f) * 0.18f;
                value += (tonal + harmonic + grit) * envelope * (bird ? 0.38f : 0.27f);
            }
            data[i] = Mathf.Clamp(value, -0.8f, 0.8f);
        }
        var clip = AudioClip.Create("Field call - " + id, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
