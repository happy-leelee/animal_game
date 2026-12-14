using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class RevealManager : MonoBehaviour
{
    public static RevealManager Instance { get; private set; }
    public static event Action<string> OnIdRevealed;
    public static IReadOnlyCollection<string> RevealedIds => revealedIds;

    [Min(0.1f)] [SerializeField] private float revealDuration = 1.8f;
    [SerializeField] private AnimationCurve revealCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private string debugRevealId = "oak_01";

    private static readonly HashSet<string> revealedIds = new HashSet<string>();
    private readonly List<Revealable> revealables = new List<Revealable>();
    private readonly HashSet<string> sceneRevealIds = new HashSet<string>();
    private readonly Queue<string> pending = new Queue<string>();
    private readonly HashSet<string> queued = new HashSet<string>();
    private string activeId;
    private string identificationTargetId;
    public string IdentificationTargetId => identificationTargetId;
    private float elapsed;
    private float progress;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Shader.SetGlobalFloat("_BackgroundPixelationProgress", 0f);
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
        if (!string.IsNullOrWhiteSpace(item.RevealId))
            sceneRevealIds.Add(item.RevealId);
        if (revealedIds.Contains(item.RevealId))
            item.SetRevealedImmediate();
        UpdateBackgroundPixelationProgress();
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
    }

    public void SaveRevealed()
    {
        PlayerPrefs.SetString("NatureReveal.RevealedIds", string.Join(";", revealedIds));
        PlayerPrefs.Save();
    }

    public static void ResetProgressForNewRun()
    {
        revealedIds.Clear();
        PlayerPrefs.DeleteKey("NatureReveal.RevealedIds");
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
    }

    public void LoadSaved()
    {
        var value = PlayerPrefs.GetString("NatureReveal.RevealedIds", string.Empty);
        LoadRevealed(value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
    }

    private void Update()
    {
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
        if (sceneRevealIds.Count == 0)
        {
            Shader.SetGlobalFloat("_BackgroundPixelationProgress", 0f);
            return;
        }

        int completedCount = 0;
        foreach (string id in sceneRevealIds)
            if (revealedIds.Contains(id))
                completedCount++;

        float activeContribution = !string.IsNullOrEmpty(activeId) &&
                                   sceneRevealIds.Contains(activeId) &&
                                   !revealedIds.Contains(activeId)
            ? progress
            : 0f;

        float backgroundProgress = (completedCount + activeContribution) / sceneRevealIds.Count;
        Shader.SetGlobalFloat("_BackgroundPixelationProgress", Mathf.Clamp01(backgroundProgress));
    }
}

