using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class RevealManager : MonoBehaviour
{
    public static RevealManager Instance { get; private set; }
    public static event Action<string> OnIdRevealed;
    public static event Action<int, int> OnProgressChanged;
    public static IReadOnlyCollection<string> RevealedIds => revealedIds;
    public static bool IsAlreadyRevealed(string id) => !string.IsNullOrWhiteSpace(id) && revealedIds.Contains(id);
    private static readonly HashSet<string> objectiveAnimalIds = new HashSet<string>
    {
        "raccoon_dog_01",
        "weasel_01",
        "nuthatch_01",
        "woodpecker_01",
        "variedtit_01"
    };

    public static bool AreAllKnownAnimalsRevealed
    {
        get
        {
            foreach (string id in objectiveAnimalIds)
                if (!revealedIds.Contains(id)) return false;
            return true;
        }
    }
    public int TotalAnimalCount => objectiveAnimalIds.Count;
    public int CompletedAnimalCount
    {
        get
        {
            int count = 0;
            foreach (string id in objectiveAnimalIds) if (revealedIds.Contains(id)) count++;
            return count;
        }
    }
    public bool ProgressRegistrationReady { get; private set; }

    [Min(0.1f)] [SerializeField] private float revealDuration = 1f;
    [SerializeField] private bool environmentPixelationEnabled = true;
    [SerializeField] private AnimationCurve revealCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private string debugRevealId = "oak_01";

    private static readonly HashSet<string> revealedIds = new HashSet<string>();
    private readonly List<Revealable> revealables = new List<Revealable>();
    private readonly Queue<string> pending = new Queue<string>();
    private readonly HashSet<string> queued = new HashSet<string>();
    private string activeId;
    private string identificationTargetId;
    public string IdentificationTargetId => identificationTargetId;
    private float elapsed;
    private float progress;

    private IEnumerator Start()
    {
        // Revealable.Start registers scene animals; wait until all Start methods have run.
        yield return null;
        ProgressRegistrationReady = true;
        PublishProgress();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        revealDuration = 1f;
        Shader.SetGlobalFloat("_EnvironmentPixelationScale", 0f);
        LoadSaved();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    internal void Register(Revealable item)
    {
        if (item == null)
            return;

        if (!revealables.Contains(item))
            revealables.Add(item);
        if (revealedIds.Contains(item.RevealId))
            item.SetRevealedImmediate();
        UpdateBackgroundPixelationProgress();
        if (ProgressRegistrationReady) PublishProgress();
    }

    public void SetIdentificationTarget(string id)
    {
        identificationTargetId = string.IsNullOrWhiteSpace(id) ? null : id;
    }

    public bool TryIdentify(string id)
    {
        if (string.IsNullOrWhiteSpace(identificationTargetId) || identificationTargetId != id)
            return false;
        identificationTargetId = null;
        Reveal(id);
        return true;
    }

    public void Reveal(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || revealedIds.Contains(id) || queued.Contains(id) || activeId == id)
            return;
        queued.Add(id);
        pending.Enqueue(id);
        if (string.IsNullOrEmpty(activeId))
            StartNextReveal();
    }

    public void LoadRevealed(IEnumerable<string> ids)
    {
        revealedIds.Clear();
        if (ids != null)
        {
            foreach (var id in ids)
            {
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                revealedIds.Add(id);
                foreach (var item in revealables)
                    if (item != null && item.RevealId == id)
                        item.SetRevealedImmediate();
            }
        }
        UpdateBackgroundPixelationProgress();
        if (ProgressRegistrationReady) PublishProgress();
    }

    public void SaveRevealed()
    {
        PlayerPrefs.SetString("NatureReveal.RevealedIds", string.Join(";", revealedIds));
        PlayerPrefs.Save();
    }

    public static void PersistRevealedId(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        revealedIds.Add(id);
        PlayerPrefs.SetString("NatureReveal.RevealedIds", string.Join(";", revealedIds));
        PlayerPrefs.Save();
        if (Instance != null && Instance.ProgressRegistrationReady)
            Instance.PublishProgress();
        else
            PublishKnownProgress();
    }

    public static void ResetProgressForNewRun()
    {
        revealedIds.Clear();
        PlayerPrefs.DeleteKey("NatureReveal.RevealedIds");
        DiscoveryProgressBar.ResetForNewRun();
        if (Instance == null)
            return;

        Instance.pending.Clear();
        Instance.queued.Clear();
        Instance.activeId = null;
        Instance.identificationTargetId = null;
        Instance.elapsed = 0f;
        Instance.progress = 0f;
        foreach (var item in Instance.revealables)
            if (item != null)
                item.ResetReveal();
        Instance.UpdateBackgroundPixelationProgress();
        if (Instance.ProgressRegistrationReady) Instance.PublishProgress();
    }

    public void LoadSaved()
    {
        var value = PlayerPrefs.GetString("NatureReveal.RevealedIds", string.Empty);
        LoadRevealed(value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
    }

    private void Update()
    {
        UpdateBackgroundPixelationProgress();
        if (string.IsNullOrEmpty(activeId))
            return;

        elapsed += Time.deltaTime;
        var t = Mathf.Clamp01(elapsed / revealDuration);
        progress = revealCurve.Evaluate(t);
        UpdateBackgroundPixelationProgress();

        if (t < 1f)
            return;

        foreach (var item in revealables)
            if (item != null && item.RevealId == activeId)
                item.CompleteReveal();
        revealedIds.Add(activeId);
        SaveRevealed();
        OnIdRevealed?.Invoke(activeId);
        PublishProgress();
        if (identificationTargetId == activeId) identificationTargetId = null;
        activeId = null;
        UpdateBackgroundPixelationProgress();
        StartNextReveal();
    }

    private void StartNextReveal()
    {
        while (pending.Count > 0)
        {
            var next = pending.Dequeue();
            queued.Remove(next);
            var targets = revealables.FindAll(item => item != null && item.RevealId == next && !item.IsRevealed);
            if (targets.Count == 0)
                continue;
            activeId = next;
            elapsed = 0f;
            progress = 0f;
            foreach (var item in targets)
                item.BeginReveal();
            UpdateBackgroundPixelationProgress();
            return;
        }
    }

    private void PublishProgress() => OnProgressChanged?.Invoke(CompletedAnimalCount, TotalAnimalCount);

    [ContextMenu("Debug: Reveal Id")]
    private void DebugRevealId()
    {
        Reveal(debugRevealId);
    }

    [ContextMenu("Debug: Reset All")]
    private void DebugResetAll()
    {
        ResetProgressForNewRun();
    }

    private void UpdateBackgroundPixelationProgress()
    {
        // The opening sequence owns this global while it is playing. Reapply the
        // discovery value after it ends so gameplay starts pixelated again.
        if (OpeningCutscene.IsPlaying)
            return;

        if (!environmentPixelationEnabled)
        {
            Shader.SetGlobalFloat("_EnvironmentPixelationScale", 0f);
            return;
        }

        int completedCount = CompletedAnimalCount;
        float remainingPixelation = 1f - completedCount / (float)objectiveAnimalIds.Count;
        // Four successful identifications bring the scale to zero (a one-pixel
        // sample in the shader), leaving the whole forest fully clear.
        Shader.SetGlobalFloat("_EnvironmentPixelationScale", Mathf.Clamp01(remainingPixelation));
    }

    private static void PublishKnownProgress()
    {
        int completed = 0;
        foreach (string id in objectiveAnimalIds)
            if (revealedIds.Contains(id)) completed++;
        OnProgressChanged?.Invoke(completed, objectiveAnimalIds.Count);
    }
}

