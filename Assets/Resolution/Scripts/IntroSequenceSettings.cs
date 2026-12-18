using UnityEngine;

[CreateAssetMenu(menuName = "Wildlife Slice/Intro Sequence Settings")]
public sealed class IntroSequenceSettings : ScriptableObject
{
    [Header("Start screen")]
    public Sprite titleArtwork;
    public string startButtonText = "게임 시작";
    public Color startButtonColor = new Color(0f, 0f, 0f, .4f);

    [Header("Helen Keller quote")]
    [TextArea(2, 5)] public string englishQuote = "The more I handled things and learned their names and uses, the more joyous and confident grew my sense of kinship with the rest of the world.";
    public string englishAttribution = "-Helen Keller";
    [TextArea(2, 5)] public string koreanQuote = "더 많은 것들을 직접 만져 보고, 그것들의 이름과 쓰임새를 알아 갈수록 세상 만물과 내가 서로 연결되어 있다는 느낌은 더욱 커졌고, 그 속에서 더 큰 기쁨과 확신을 느꼈다.";
    public string koreanAttribution = "-헬렌 켈러";

    [Header("Forest arrival")]
    public AudioClip startBuzz;
    public string firstThought = "뭐야, 왜 이러지? 왜 안보여?";
    public string missingInformation = "정보 인식 오류. 해상도 낮음. 정보를 수집하여 세상의 해상도를 높이시오.";
    public string secondThought = "뭐야... 왜 정보가 없어...";
    public string unidentifiedLabel = "[unidentified]";
    [Min(1)] public int fileIconCount = 5;
    public string notebookMessage = "아는 만큼 보인다. 사진과 관찰로 알아내고 정보를 입력해라";

    [Header("Sequence timing")]
    [Min(0)] public float fadeDuration = .75f;
    [Min(0)] public float quoteHoldSeconds = 5f;
    [Min(0)] public float instructionHoldSeconds = 2.5f;
    [Min(0)] public float buzzLeadSeconds = 2f;
    [Min(0)] public float arrivalLookDelaySeconds = 2f;
    [Min(0)] public float thoughtHoldSeconds = 2f;
    [Min(0)] public float filePanelHoldSeconds = 2f;
    [Min(0)] public float notebookHoldSeconds = 3f;
    public Font introFont;
}
