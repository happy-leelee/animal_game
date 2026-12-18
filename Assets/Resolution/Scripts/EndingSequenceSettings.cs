using UnityEngine;

[CreateAssetMenu(menuName = "Wildlife Slice/Ending Sequence Settings")]
public sealed class EndingSequenceSettings : ScriptableObject
{
    [Header("Text")]
    [TextArea(2, 4)] public string invitation = "내가 찾아낸 세상, 마지막으로 사진을 찍으시겠습니까?";
    public string yesText = "네";
    public string noText = "아니요";
    public string photoCaption = "내가 찾아낸 세상";
    public string saveText = "저장";
    public string savedPathPrefix = "저장 위치: ";
    public string saveFailedText = "사진을 저장하지 못했습니다. 다시 시도해 주세요.";
    public string endingTitle = "게임은 끝나도, 당신의 관찰과 탐험은 계속되길";
    public string exportFolderName = "FinalPhotos";
    public Font displayFont;

    [Header("Timing (seconds)")]
    [Min(0f)] public float progressFillDuration = 2.5f;
    [Min(0f)] public float fadeDuration = .8f;
    [Min(0f)] public float arrivalLookDuration = 2f;
    [Min(0f)] public float lookDownDuration = 1f;
    [Min(0f)] public float cameraWalkDuration = 2f;
    [Min(0f)] public float animalApproachDuration = 2.2f;
    [Min(0f)] public float animalZoomHoldDuration = 1.1f;
    [Min(0f)] public float groupHoldDuration = 1.5f;
    [Min(0f)] public float noChoiceWait = 3f;
    [Min(0f)] public float noChoiceBlackWait = 2f;
    [Min(0f)] public float photoDisplayDelay = 1f;
    [Min(0f)] public float afterSaveWait = 3f;

    [Header("Forest camera")]
    public Vector3 walkOffset = new Vector3(0f, 0f, 2f);
    public float lookAroundYawDegrees = 12f;
    public float lookDownPitchDegrees = 32f;
    public float animalZoomDistance = 2.5f;

    [Header("Animal order and staging")]
    public string[] animalIds = { "raccoon_dog_01", "weasel_01", "nuthatch_01", "woodpecker_01" };
    public bool hideAnimalsOutsideSequence = true;
    public float animalApproachDistance = 7f;
    public float animalGatherDistance = 3.5f;
    public float animalLineupDistance = 6.5f;
    public float playerApproachDistance = 1.6f;
    public float animalSpacing = 1.1f;
    public float lineupClearWidth = 12f;
    public float lineupClearDepth = 12f;
    public float lineupTreeClearance = 2f;
    public float groupCameraDistance = 5.2f;
    public float groundOffset = .08f;

    [Header("UI")]
    public Vector2 panelSize = new Vector2(1460f, 570f);
    public Vector2 choiceButtonSize = new Vector2(270f, 92f);
    public Color buttonColor = new Color32(8, 104, 144, 245);
    public Color buttonHighlight = new Color32(32, 203, 239, 255);
    public Color textColor = Color.white;
}
