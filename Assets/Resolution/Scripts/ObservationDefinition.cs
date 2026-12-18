using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum ObservationKind
{
    Leaf,
    Tracks,
    Sound,
    Visual,
    Behavior
}

[Serializable]
public sealed class ObservationQuestionData
{
    public string id;
    [TextArea] public string prompt;
    public List<string> choices = new List<string>();
    public bool allowMultiple;
    public List<string> correctAnswers = new List<string>();
}

[CreateAssetMenu(menuName = "Nature Reveal/Observation Definition")]
public sealed class ObservationDefinition : ScriptableObject
{
    public ObservationKind kind;
    public string targetId;
    public string displayName;
    public string specimenVariant;
    public List<ObservationQuestionData> questions = new List<ObservationQuestionData>();

    public bool AnswersMatch(IList<HashSet<string>> answers)
    {
        if (answers == null || answers.Count != questions.Count) return false;
        for (int i = 0; i < questions.Count; i++)
        {
            var expected = new HashSet<string>(questions[i].correctAnswers, StringComparer.OrdinalIgnoreCase);
            var actual = answers[i] ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!expected.SetEquals(actual)) return false;
        }
        return true;
    }
}

[Serializable]
public sealed class ObservationAnswerRecord
{
    public string questionId;
    public string prompt;
    public List<string> selectedValues = new List<string>();
}

[Serializable]
public sealed class ObservationRecord
{
    public ObservationKind kind;
    public string targetId;
    public string displayName;
    public string recordedAtUtc;
    public Vector3 worldPosition;
    public bool profileMatch;
    public string fieldNote;
    public List<string> features = new List<string>();
    public List<ObservationAnswerRecord> answers = new List<ObservationAnswerRecord>();
}

[Serializable]
public sealed class ObservationRecordFile
{
    public List<ObservationRecord> records = new List<ObservationRecord>();
    public List<ObservationMemoRecord> memos = new List<ObservationMemoRecord>();
}

[Serializable]
public sealed class ObservationMemoRecord
{
    public string targetId;
    public string targetName;
    public string text;
    public string savedAtUtc;
}
