public static class EndingSequenceState
{
    public enum Stage
    {
        None,
        ProgressFill,
        ForestCinematic,
        FinalScreen
    }

    public static Stage Current { get; private set; }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewSession() => Reset();
    public static bool IsActive => Current != Stage.None;
    public static bool IsForestCinematic => Current == Stage.ForestCinematic;
    public static bool IsPhotoMode { get; private set; }

    public static void Begin() { Current = Stage.ProgressFill; IsPhotoMode = false; }
    public static void BeginForestCinematic() { Current = Stage.ForestCinematic; IsPhotoMode = false; }
    public static void BeginPhotoMode() { IsPhotoMode = true; }
    public static void ShowFinalScreen() { Current = Stage.FinalScreen; IsPhotoMode = false; }
    public static void Reset() { Current = Stage.None; IsPhotoMode = false; }
}
