using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class WildlifeClueDatabaseFile
{
    public WildlifeClueEntry[] entries = Array.Empty<WildlifeClueEntry>();
}

[Serializable]
public sealed class WildlifeClueEntry
{
    public string speciesName;
    public string classification;
    public string colors;
    public string size;
    public string activityTime;
    public string habitat;
    public string trace;
    public string traceCharacteristic;
    public string distinctiveBehavior;
    public string unitySpeciesId;
}

public static class AnimalClueDatabase
{
    private static List<WildlifeClueEntry> entries;

    public static IReadOnlyList<WildlifeClueEntry> Entries
    {
        get
        {
            Load();
            return entries;
        }
    }

    public static List<WildlifeClueEntry> Search(string query)
    {
        Load();
        string[] tokens = ParseTokens(query);
        if (tokens.Length == 0) return new List<WildlifeClueEntry>();
        return entries.Where(entry => tokens.All(token => Matches(entry, token))).ToList();
    }

    public static string[] TraceCharacteristicOptions()
    {
        Load();
        return entries.SelectMany(entry => (entry.traceCharacteristic ?? string.Empty)
                .Split(new[] { ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries))
            .Select(value => value.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static string[] SearchTraceCharacteristics(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        string needle = Normalize(query);
        return TraceCharacteristicOptions()
            .Where(value => Normalize(value).Contains(needle))
            .Take(5)
            .ToArray();
    }

    private static void Load()
    {
        if (entries != null) return;
        TextAsset source = Resources.Load<TextAsset>("WildlifeSlice/EncyclopediaWildlife");
        WildlifeClueDatabaseFile file = source != null
            ? JsonUtility.FromJson<WildlifeClueDatabaseFile>(source.text)
            : null;
        entries = file != null && file.entries != null
            ? file.entries.Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.speciesName)).ToList()
            : new List<WildlifeClueEntry>();
    }

    private static string[] ParseTokens(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        var tokens = new List<string>();
        string[] groups = query.Split(new[] { ',', '，', ';', '|', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string group in groups)
        {
            string value = group.Trim();
            if (!string.IsNullOrEmpty(value)) tokens.Add(value);
        }
        return tokens.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static bool Matches(WildlifeClueEntry entry, string token)
    {
        string[] fields =
        {
            entry.speciesName, entry.classification, entry.colors, entry.size,
            entry.traceCharacteristic, entry.habitat
        };
        return AliasesFor(token).Any(alias =>
        {
            string needle = Normalize(alias);
            return fields.Any(value => Normalize(value).Contains(needle));
        });
    }

    private static IEnumerable<string> AliasesFor(string token)
    {
        if (Normalize(token) == "적갈색") return new[] { token, "빨간색", "붉은색" };
        return new[] { token };
    }

    private static string RemoveWhitespace(string value)
    {
        return new string((value ?? string.Empty).Where(character => !char.IsWhiteSpace(character)).ToArray());
    }

    private static string Normalize(string value)
    {
        return RemoveWhitespace(value).ToLowerInvariant();
    }
}
