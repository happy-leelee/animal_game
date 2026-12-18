using System;
using System.Collections.Generic;

/// <summary>Run-time handoff data shared by the reusable identification scenes.</summary>
public static class AnimalIdentificationSession
{
    public static string GuessedSpeciesId { get; private set; }
    public static string DisplayName { get; private set; }
    public static string EvidencePhotoId { get; private set; }
    public static string ActualSpeciesId { get; private set; }
    public static bool IsCorrect { get; private set; }

    public static void Begin(string guessedSpeciesId, string displayName, string photoId, IList<string> capturedSpeciesIds)
    {
        GuessedSpeciesId = CanonicalizeSpeciesId(guessedSpeciesId);
        DisplayName = displayName;
        EvidencePhotoId = photoId;
        IsCorrect = false;
        if (capturedSpeciesIds != null && !string.IsNullOrWhiteSpace(GuessedSpeciesId))
        {
            string guessedKey = SpeciesComparisonKey(GuessedSpeciesId);
            foreach (string capturedId in capturedSpeciesIds)
            {
                if (string.Equals(SpeciesComparisonKey(capturedId), guessedKey, StringComparison.Ordinal))
                {
                    IsCorrect = true;
                    break;
                }
            }
        }
        // The preview belongs to the animal(s) in the selected photo, not the label being guessed.
        ActualSpeciesId = capturedSpeciesIds != null && capturedSpeciesIds.Count > 0
            ? CanonicalizeSpeciesId(capturedSpeciesIds[0])
            : null;
    }

    private static string CanonicalizeSpeciesId(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string trimmed = value.Trim();
        switch (SpeciesComparisonKey(trimmed))
        {
            case "raccoondog":
            case "raccoondog01":
            case "racoondog":
            case "racoondog01":
            case "racoon":
            case "racoon01":
            case "raccoon":
            case "raccoon01":
            case "tanuki":
            case "nyctereutesprocyonoides":
            case "너구리":
                return "raccoon_dog_01";
            case "동고비":
                return "nuthatch_01";
            case "곤줄박이":
            case "variedtit":
            case "variedtit01":
            case "variedtitv4":
            case "parusvarius":
                return "variedtit_01";
            case "청딱다구리":
            case "woodpecker":
            case "greyheadedwoodpecker":
            case "picuscanus":
                return "woodpecker_01";
            default:
                return trimmed;
        }
    }

    private static string SpeciesComparisonKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        char[] compact = new char[value.Length];
        int count = 0;
        foreach (char character in value.Trim())
            if (char.IsLetterOrDigit(character)) compact[count++] = char.ToLowerInvariant(character);
        return new string(compact, 0, count);
    }

    public static void Clear()
    {
        GuessedSpeciesId = null;
        DisplayName = null;
        EvidencePhotoId = null;
        ActualSpeciesId = null;
        IsCorrect = false;
    }
}
