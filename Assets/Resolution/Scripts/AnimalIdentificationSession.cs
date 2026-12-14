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
        GuessedSpeciesId = guessedSpeciesId;
        DisplayName = displayName;
        EvidencePhotoId = photoId;
        IsCorrect = capturedSpeciesIds != null && capturedSpeciesIds.Contains(guessedSpeciesId);
        // The preview belongs to the animal(s) in the selected photo, not the label being guessed.
        ActualSpeciesId = capturedSpeciesIds != null && capturedSpeciesIds.Count > 0
            ? capturedSpeciesIds[0]
            : null;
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
