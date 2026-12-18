using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed class ObservationDatabase : MonoBehaviour
{
    public static ObservationDatabase Instance { get; private set; }
    public static event Action RecordsChanged;

    [SerializeField] private List<ObservationRecord> records = new List<ObservationRecord>();
    [SerializeField] private List<ObservationMemoRecord> memos = new List<ObservationMemoRecord>();
    public IReadOnlyList<ObservationRecord> Records => records;
    public int Count => records.Count;
    public static string SavePath => Path.Combine(Application.persistentDataPath, "field-observations.json");

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Load();
    }

    public ObservationRecord Save(ObservationDefinition definition, IList<HashSet<string>> selected, Vector3 worldPosition)
    {
        if (definition == null) return null;
        var record = new ObservationRecord
        {
            kind = definition.kind,
            targetId = definition.targetId,
            displayName = definition.displayName,
            recordedAtUtc = DateTime.UtcNow.ToString("O"),
            worldPosition = worldPosition,
            profileMatch = definition.AnswersMatch(selected)
        };

        for (int i = 0; i < definition.questions.Count; i++)
        {
            ObservationQuestionData question = definition.questions[i];
            var values = selected != null && i < selected.Count && selected[i] != null
                ? new List<string>(selected[i])
                : new List<string>();
            values.Sort(StringComparer.Ordinal);
            record.answers.Add(new ObservationAnswerRecord
            {
                questionId = question.id,
                prompt = question.prompt,
                selectedValues = values
            });
            foreach (string value in values)
                if (!record.features.Contains(value, StringComparer.OrdinalIgnoreCase))
                    record.features.Add(value);
        }

        int existing = records.FindIndex(item => item.kind == record.kind && item.targetId == record.targetId);
        if (existing >= 0) records[existing] = record;
        else records.Add(record);
        Persist();
        RecordsChanged?.Invoke();
        return record;
    }

    public ObservationRecord SaveFieldNote(string targetId, string displayName, ObservationKind kind,
        Vector3 worldPosition, string note, params string[] features)
    {
        if (string.IsNullOrWhiteSpace(targetId)) return null;
        var record = records.FirstOrDefault(item => item.kind == kind &&
            string.Equals(item.targetId, targetId, StringComparison.OrdinalIgnoreCase));
        if (record == null)
        {
            record = new ObservationRecord { kind = kind, targetId = targetId, displayName = displayName };
            records.Add(record);
        }

        record.displayName = string.IsNullOrWhiteSpace(displayName) ? record.displayName : displayName;
        record.recordedAtUtc = DateTime.UtcNow.ToString("O");
        record.worldPosition = worldPosition;
        if (!string.IsNullOrWhiteSpace(note))
        {
            if (!string.IsNullOrWhiteSpace(record.fieldNote) && !record.fieldNote.Contains(note))
                record.fieldNote += "\n";
            if (string.IsNullOrWhiteSpace(record.fieldNote) || !record.fieldNote.Contains(note))
                record.fieldNote += note;
        }
        if (features != null)
            foreach (string value in features)
                if (!string.IsNullOrWhiteSpace(value) && !record.features.Contains(value, StringComparer.OrdinalIgnoreCase))
                    record.features.Add(value);
        Persist();
        RecordsChanged?.Invoke();
        return record;
    }

    public string MemoFor(string targetId)
    {
        ObservationMemoRecord memo = memos.FirstOrDefault(item =>
            string.Equals(item.targetId, targetId, StringComparison.OrdinalIgnoreCase));
        return memo != null ? memo.text : string.Empty;
    }

    public void SaveMemo(string targetId, string targetName, string text)
    {
        if (string.IsNullOrWhiteSpace(targetId)) return;
        ObservationMemoRecord memo = memos.FirstOrDefault(item =>
            string.Equals(item.targetId, targetId, StringComparison.OrdinalIgnoreCase));
        if (memo == null)
        {
            memo = new ObservationMemoRecord { targetId = targetId };
            memos.Add(memo);
        }
        memo.targetName = string.IsNullOrWhiteSpace(targetName) ? targetId : targetName;
        memo.text = text ?? string.Empty;
        memo.savedAtUtc = DateTime.UtcNow.ToString("O");
        Persist();
        RecordsChanged?.Invoke();
    }

    public static void ResetForNewRun()
    {
        if (Instance == null)
        {
            try { if (File.Exists(SavePath)) File.Delete(SavePath); }
            catch (Exception exception) { Debug.LogWarning("Could not clear saved observation progress: " + exception.Message); }
            return;
        }

        Instance.records.Clear();
        Instance.memos.Clear();
        Instance.Persist();
        RecordsChanged?.Invoke();
    }

    public static string[] KeywordsFor(ObservationKind kind)
    {
        if (Instance == null) return Array.Empty<string>();
        return Instance.records.Where(record => record.kind == kind)
            .SelectMany(record => record.features)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();
    }

    public static bool IsObservationFeature(string value)
    {
        if (Instance == null || string.IsNullOrWhiteSpace(value)) return false;
        return Instance.records.Any(record => record.features.Contains(value, StringComparer.OrdinalIgnoreCase));
    }

    public static bool HasAccurateFeature(string targetId, string value)
    {
        if (Instance == null || string.IsNullOrWhiteSpace(targetId) || string.IsNullOrWhiteSpace(value)) return false;
        return Instance.records.Any(record =>
            string.Equals(record.targetId, targetId, StringComparison.OrdinalIgnoreCase) &&
            (record.profileMatch || RevealManager.RevealedIds.Contains(targetId)) &&
            record.features.Contains(value, StringComparer.OrdinalIgnoreCase));
    }

    public static bool HasAccurateRecord(string targetId)
    {
        return Instance != null && Instance.records.Any(record =>
            string.Equals(record.targetId, targetId, StringComparison.OrdinalIgnoreCase) &&
            (record.profileMatch || RevealManager.RevealedIds.Contains(targetId)));
    }

    public static int CountForTargets(IEnumerable<string> targetIds)
    {
        if (Instance == null || targetIds == null) return 0;
        var ids = new HashSet<string>(targetIds, StringComparer.OrdinalIgnoreCase);
        return Instance.records.Where(record => ids.Contains(record.targetId))
            .Select(record => record.targetId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
    }

    public static string BuildRecordsSummary()
    {
        if (Instance == null || (Instance.records.Count == 0 && Instance.memos.Count == 0)) return "아직 저장된 관찰 기록이 없습니다.";
        var lines = new List<string>();
        foreach (ObservationRecord record in Instance.records.OrderByDescending(item => item.recordedAtUtc))
        {
            string kind = record.kind == ObservationKind.Leaf ? "잎" : record.kind == ObservationKind.Tracks ? "발자국" :
                record.kind == ObservationKind.Sound ? "소리" : record.kind == ObservationKind.Behavior ? "움직임" : "쌍안경";
            string date = record.recordedAtUtc;
            DateTime parsed;
            if (DateTime.TryParse(record.recordedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out parsed))
                date = parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            lines.Add(kind + " 관찰 · " + date);
            if (!string.IsNullOrWhiteSpace(record.fieldNote)) lines.Add("  " + record.fieldNote.Replace("\n", "\n  "));
            foreach (ObservationAnswerRecord answer in record.answers)
                lines.Add("  " + answer.prompt + "  " + string.Join(", ", answer.selectedValues));
            lines.Add("");
        }
        foreach (ObservationMemoRecord memo in Instance.memos.Where(item => !string.IsNullOrWhiteSpace(item.text)))
            lines.Add("나의 메모 · " + memo.targetName + "\n  " + memo.text + "\n");
        return string.Join("\n", lines);
    }

    public void Load()
    {
        records.Clear();
        memos.Clear();
        try
        {
            if (File.Exists(SavePath))
            {
                ObservationRecordFile data = JsonUtility.FromJson<ObservationRecordFile>(File.ReadAllText(SavePath));
                if (data != null && data.records != null) records.AddRange(data.records);
                if (data != null && data.memos != null) memos.AddRange(data.memos);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not load field observations: " + exception.Message);
        }
        RecordsChanged?.Invoke();
    }

    private void Persist()
    {
        try
        {
            var data = new ObservationRecordFile { records = records, memos = memos };
            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        }
        catch (Exception exception)
        {
            Debug.LogError("Could not save field observations: " + exception.Message);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
